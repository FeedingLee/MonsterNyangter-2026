using System.Collections.Generic;
using UnityEngine;

// 상점 강화용 코인 보유량
public static class CoinWallet
{
    public static int Coins { get; private set; }

    public static void Reset()
    {
        Coins = 0;
    }

    public static void Add(int amount)
    {
        Coins = Mathf.Max(0, Coins + amount);
    }

    public static bool TrySpend(int amount)
    {
        if (Coins < amount)
            return false;

        Coins -= amount;
        return true;
    }

    // 몬스터 처치 시 코인 드롭 (밤에 더 많이, 엘리트는 추가)
    public static void OnEnemyKilled(Vector3 position, bool isElite)
    {
        RunConfig config = RunConfig.Instance;

        float chance;
        if (DayNightCycle.IsNight)
        {
            chance = config.nightCoinChance * RunStats.Get(RunStat.NightCoinDrop);
        }
        else
        {
            chance = config.dayCoinChance;
        }
        chance *= RunStats.Get(RunStat.CoinDrop);

        // 확률이 1을 넘으면 그만큼 여러 개
        int count = Mathf.FloorToInt(chance);
        if (Random.value < chance - count)
        {
            count++;
        }

        if (isElite)
        {
            count += config.eliteCoins + Mathf.RoundToInt(RunStats.Get(RunStat.EliteBonusCoins));
        }

        if (count > 0)
        {
            Coin.Drop(position, count);
        }
    }
}

// 필드에 떨어지는 코인. 경험치 구슬과 같은 레이어라 플레이어의 흡수 범위에 끌려온다.
public class Coin : MonoBehaviour
{
    private static readonly Stack<Coin> pool = new Stack<Coin>();
    private static Transform root;

    private SpriteRenderer spriteRenderer;
    private float age;
    private float popTime;
    private Vector3 baseScale;
    private bool picked;
    private float flyTime = -1f;                             // 상자에서 튀어나오는 중 (0보다 작으면 아님)
    private Vector3 flyPath;

    // 보물상자: from에서 튀어나와 to에 떨어짐
    public static void Burst(Vector3 from, Vector3 to)
    {
        if (RunConfig.Instance.chestCoinFlyTime <= 0f) { Drop(to, 1); return; }
        Coin coin = Spawn();
        coin.transform.position = from;
        coin.Begin();
        coin.flyPath = CampZone.FreeSpot(to, 0.25f) - from;
        coin.flyTime = 0f;
    }

    // 남은 길만큼 더해 움직임 (끌려오는 중이어도 이어짐). 상자를 여는 것은 플레이어라 시간 정지 중에도 나옴
    private void Fly()
    {
        RunConfig c = RunConfig.Instance;
        float before = Mathf.Clamp01(flyTime / c.chestCoinFlyTime);
        flyTime += Time.deltaTime;
        float now = Mathf.Clamp01(flyTime / c.chestCoinFlyTime);
        float lift = (Mathf.Sin(now * Mathf.PI) - Mathf.Sin(before * Mathf.PI)) * c.chestCoinFlyHeight;
        transform.position += flyPath * (now - before) + Vector3.up * lift;
        if (now >= 1f) flyTime = -1f;
    }

    public static void Drop(Vector3 position, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Coin coin = Spawn();
            Vector2 scatter = count > 1 ? Random.insideUnitCircle * 0.6f : Vector2.zero;
            coin.transform.position = CampZone.FreeSpot(position + (Vector3)scatter, 0.25f);   // 텐트·동굴 등에 끼지 않게
            coin.Begin();
        }
    }

    private static Coin Spawn()
    {
        while (pool.Count > 0)
        {
            Coin pooled = pool.Pop();
            if (pooled != null)
            {
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        if (root == null)
        {
            root = new GameObject("Coins").transform;
        }

        RunConfig config = RunConfig.Instance;
        GameObject go = new GameObject("Coin");
        go.transform.SetParent(root, false);

        // 경험치 구슬과 같은 레이어 (자석 범위에 끌려오도록)
        PoolManager pools = GameManager.instance.pool;
        if (pools.enemyPrefabs.Length > 0 && pools.enemyPrefabs[0] != null)
        {
            go.layer = pools.enemyPrefabs[0].layer;
        }

        SpriteRenderer playerSprite = GameManager.instance.player.GetComponent<SpriteRenderer>();
        Coin coin = go.AddComponent<Coin>();
        coin.spriteRenderer = go.AddComponent<SpriteRenderer>();
        coin.spriteRenderer.sprite = config.coinSprite;
        coin.spriteRenderer.sharedMaterial = playerSprite.sharedMaterial;
        coin.spriteRenderer.sortingLayerID = playerSprite.sortingLayerID;
        coin.spriteRenderer.sortingOrder = 1;

        Rigidbody2D rigid = go.AddComponent<Rigidbody2D>();
        rigid.bodyType = RigidbodyType2D.Kinematic;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        coin.baseScale = Vector3.one * config.coinScale;
        return coin;
    }

    private float fadeTime = -1f;                        // 보스 등장 정리: 스르륵 사라지는 중
    private float fadeDuration;

    // 필드의 코인을 모두 보상 없이 스르륵 사라지게 함
    public static void FadeAll(float duration)
    {
        if (root == null)
            return;
        foreach (Coin coin in root.GetComponentsInChildren<Coin>(false))
        {
            if (coin.picked || coin.fadeTime >= 0f)
                continue;
            coin.fadeTime = 0f;
            coin.fadeDuration = Mathf.Max(0.01f, duration);
        }
    }

    private void Begin()
    {
        fadeTime = -1f;
        flyTime = -1f;
        age = 0f;
        popTime = 0f;
        picked = false;
        transform.localScale = baseScale;
        spriteRenderer.color = Color.white;
    }

    private void Update()
    {
        if (!GameManager.instance.isLive)
            return;

        float delta = picked ? Time.deltaTime : TimeStop.World.deltaTime;   // 바닥의 코인은 시간 정지 중 멈춤 (줍는 것은 그대로)
        age += delta;

        if (fadeTime >= 0f)
        {
            fadeTime += delta;
            float k = Mathf.Clamp01(fadeTime / fadeDuration);
            spriteRenderer.color = new Color(1f, 1f, 1f, 1f - k);
            if (k >= 1f) Release();
            return;
        }

        if (picked)
        {
            // 주웠을 때: 살짝 커지며 위로 떠오르고 사라짐
            popTime += delta;
            float p = popTime / 0.2f;
            transform.localScale = baseScale * (1f + p * 0.6f);
            transform.position += Vector3.up * (delta * 3f);
            spriteRenderer.color = new Color(1f, 1f, 1f, 1f - p);
            if (p >= 1f)
            {
                Release();
            }
            return;
        }

        if (flyTime >= 0f) Fly();

        // 떨어진 직후 튀어나오는 효과 + 반짝임
        float spawnPop = Mathf.Clamp01(age / 0.15f);
        float shine = 1f + Mathf.Sin(age * 8f) * 0.06f;
        transform.localScale = baseScale * Mathf.Lerp(1.6f, 1f, spawnPop) * shine;

        // 사라지기 전 깜빡임
        float lifetime = RunConfig.Instance.coinLifetime;
        if (age > lifetime - 5f)
        {
            spriteRenderer.color = new Color(1f, 1f, 1f, Mathf.PingPong(age * 4f, 1f) * 0.7f + 0.3f);
        }
        if (age >= lifetime)
        {
            Release();
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (picked || fadeTime >= 0f || !collision.CompareTag("Player") || !GameManager.instance.isLive)
            return;

        picked = true;
        CoinWallet.Add(1);
        SpriteFx.GoldSpark(transform.position, 0.55f);                    // 금빛 반짝임

        AudioManager.instance.PlayPickup(RunConfig.Instance.coinSound);   // 이어서 주울수록 높아짐
    }

    private void Release()
    {
        gameObject.SetActive(false);
        pool.Push(this);
    }
}
