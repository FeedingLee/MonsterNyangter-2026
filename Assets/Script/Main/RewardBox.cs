using UnityEngine;

// 중간보스 무리 보상 상자 (Reward_box 시트 애니메이션)
// 위에서 떨어져 한 번 튀고, 다가가면 바닥 마법진이 빛남. 플레이어가 닿으면 뚜껑이 흔들리다 열리고, 능력치 성장용 코인을 주변에 흩뿌린 뒤 사라짐
public class RewardBox : MonoBehaviour
{
    private SpriteRenderer sr;
    private MiniBossConfig config;
    private Vector2Int coinRange;
    private bool opened;
    private float time;
    private float openTime;
    private bool coinsDropped;
    private RunConfig rc;
    private Vector3 ground;                              // 놓일 자리
    private SpriteRenderer shadow;
    private Vector3 shadowSpot;
    private bool landed, settled, soundDone;
    private SpriteFxAnimator glow;                       // 다가갔을 때 바닥 마법진
    private float nextSparkle;

    public static void Spawn(Vector3 position, Vector2Int coins)
    {
        MiniBossConfig c = MiniBossConfig.Instance;
        GameObject go = new GameObject("Reward Box");
        position = CampZone.FreeSpot(position, 0.8f);           // 텐트·동굴 등에 끼지 않게
        go.transform.position = position;
        RewardBox box = go.AddComponent<RewardBox>();
        box.config = c;
        box.coinRange = coins;
        box.sr = go.AddComponent<SpriteRenderer>();
        box.sr.sortingLayerName = "Player";                     // 플레이어보다 뒤
        box.sr.sortingOrder = -10;
        Sprite first = c.boxIdle != null && c.boxIdle.Length > 0 ? c.boxIdle[0] : null;
        box.sr.sprite = first;
        if (first != null)
        {
            go.transform.localScale = Vector3.one * (c.boxSize / Mathf.Max(0.01f, first.bounds.size.x));
        }
        RunConfig rc = RunConfig.Instance;
        box.rc = rc;
        box.ground = position;
        box.shadow = GroundShadow.Attach(go, rc.rewardBoxShadowSize, rc.rewardBoxShadowOffsetY);   // 발밑 그림자
        box.shadowSpot = box.shadow.transform.position;
        box.Place(Vector3.up * rc.chestDropHeight);
    }

    // 몸만 옮기고 그림자는 바닥에 둠
    private void Place(Vector3 offset)
    {
        transform.position = ground + offset;
        shadow.transform.position = shadowSpot;
    }

    // 떨어짐 → 착지(반짝임·먼지·등장음) → 작게 한 번 튀기
    private void Drop()
    {
        float t = time - rc.chestDropTime;
        if (t < 0f)
        {
            float k = time / rc.chestDropTime;
            Place(Vector3.up * rc.chestDropHeight * (1f - k * k));
            return;
        }
        if (!landed)
        {
            landed = true;
            using (new TimeStop.FxScope(TimeStop.World))
            {
                SpriteFx.ChestLand(ground, rc.chestDustSize);
                SpriteFx.GoldSpark(ground + Vector3.up * 1.3f, 0.9f);
            }
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Chest_Appear);
        }
        float b = Mathf.Clamp01(t / rc.chestBounceTime);
        Place(Vector3.up * Mathf.Sin(b * Mathf.PI) * rc.chestBounceHeight);
        settled = b >= 1f;
    }

    // 다가가면 상자 뒤 바닥 마법진과 양옆의 반짝임, 멀어지면 사라짐
    private void UpdateGlow(bool near)
    {
        if (!near)
        {
            StopGlow();
            return;
        }
        using (new TimeStop.FxScope(TimeStop.World))
        {
            if (glow == null) glow = SpriteFx.ChestGlow(ground + Vector3.up * rc.chestGlowOffsetY, rc.chestGlowSize, rc.chestGlowPulse, rc.chestGlowPulseSpeed);
            if (time < nextSparkle) return;
            nextSparkle = time + rc.chestSparkleInterval;
            SpriteFx.GoldSpark(ground + new Vector3(Random.Range(0.8f, 1.3f) * (Random.value < 0.5f ? -1f : 1f), Random.Range(0.3f, 1.5f), 0f), Random.Range(0.5f, 0.8f));
        }
    }

    private void StopGlow()
    {
        if (glow != null) SpriteFx.Stop(glow);
        glow = null;
    }

    private void OnDestroy() { StopGlow(); }

    private float fadeTime = -1f;                        // 보스 등장 정리: 열지 않은 채 스르륵 사라지는 중
    private float fadeDuration;

    // 보상 없이 투명해지며 사라짐 (그림자 포함)
    public void FadeOut(float duration)
    {
        if (fadeTime >= 0f || coinsDropped)                  // 이미 열려 코인을 뿌린 상자는 원래대로 사라짐 (코인은 따로 정리)
            return;
        fadeTime = 0f;
        fadeDuration = Mathf.Max(0.01f, duration);
        StopGlow();
    }

    private void Update()
    {
        time += opened ? Time.deltaTime : TimeStop.World.deltaTime;   // 닫힌 상자의 반짝임은 시간 정지 중 멈춤 (여는 것은 그대로)
        GameManager gm = GameManager.instance;
        if (gm == null)
            return;

        if (fadeTime >= 0f)
        {
            fadeTime += Time.deltaTime;
            float k = Mathf.Clamp01(fadeTime / fadeDuration);
            foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>())
            {
                Color c = r.color;
                r.color = new Color(c.r, c.g, c.b, Mathf.Min(c.a, 1f - k));
            }
            if (k >= 1f) Destroy(gameObject);
            return;
        }

        if (!opened)
        {
            Loop(config.boxIdle, 6f);
            if (!settled)
            {
                Drop();
                return;                                  // 다 내려앉은 뒤부터 열 수 있음
            }
            float distance = Vector2.Distance(gm.player.transform.position, ground + Vector3.up * 0.4f);
            UpdateGlow(distance < rc.chestGlowRange);
            // 플레이어가 닿으면 열림
            if (gm.isLive && distance < 1.1f)
            {
                opened = true;
                openTime = time;                         // 마법진은 뚜껑이 열릴 때까지 바닥에 그대로
            }
            return;
        }

        float t = time - openTime - rc.chestShakeTime;
        if (t < 0f)
        {
            // 뚜껑 흔들림: 갈수록 세게
            float k = 1f + t / Mathf.Max(0.01f, rc.chestShakeTime);
            float wave = Mathf.Sin(time * 55f) * (0.4f + 0.6f * k);
            transform.rotation = Quaternion.Euler(0f, 0f, wave * rc.chestShakeAngle);
            Place(Vector3.right * wave * rc.chestShakeWidth);
            return;
        }
        if (!soundDone)
        {
            soundDone = true;
            transform.rotation = Quaternion.identity;
            Place(Vector3.zero);
            StopGlow();
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Chest_Open);
        }
        int openFrames = config.boxOpen != null ? config.boxOpen.Length : 0;
        float openDuration = openFrames / 14f;
        if (t < openDuration && openFrames > 0)
        {
            sr.sprite = config.boxOpen[Mathf.Min(openFrames - 1, Mathf.FloorToInt(t * 14f))];
            return;
        }

        if (!coinsDropped)
        {
            coinsDropped = true;
            DropCoins();
        }

        // 터지는 프레임 → 마지막 프레임 유지하며 사라짐
        int burstFrames = config.boxBurst != null ? config.boxBurst.Length : 0;
        float bt = t - openDuration;
        if (burstFrames > 0)
        {
            sr.sprite = config.boxBurst[Mathf.Min(burstFrames - 1, Mathf.FloorToInt(bt * 12f))];
        }
        float fade = Mathf.Clamp01((bt - 1.2f) / 0.6f);
        sr.color = new Color(1f, 1f, 1f, 1f - fade);
        if (fade >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void Loop(Sprite[] frames, float fps)
    {
        if (frames == null || frames.Length == 0)
            return;
        sr.sprite = frames[Mathf.FloorToInt(time * fps) % frames.Length];
    }

    // 코인을 상자 주변에 흩뿌림 (기존 코인처럼 직접 줍거나 흡수 범위에 끌려옴)
    private void DropCoins()
    {
        int count = Random.Range(coinRange.x, Mathf.Max(coinRange.x, coinRange.y) + 1);
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Random.insideUnitCircle * config.coinScatterRadius;
            Coin.Burst(transform.position + Vector3.up * 0.5f, transform.position + Vector3.up * 0.3f + (Vector3)offset);
        }
        SpriteFx.StarBurst(transform.position + Vector3.up * 0.6f, 2.6f);
    }
}
