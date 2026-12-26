using System.Collections.Generic;
using UnityEngine;

// 날려 보내기: 플레이어 공격으로 죽은 일반·엘리트 몬스터의 그림 복사본이 돌면서 날아가 다른 적을 맞힘
// - 시작: GimmickCards.AfterHit, 칼날 중량탄(SynergyProjectile). 번개·폭발·날아온 적에 맞아 죽은 적은 부르지 않아 연달아 날아가지 않음
// - 죽은 몬스터는 기존 사망 처리(경험치·코인·풀 반환)를 그대로 하고 몸 그림만 숨김. 여기서는 그림과 위치만 다루므로 풀에서 다시 나온 몬스터와 상관없음
// - 피해·넉백은 GimmickCards.LaunchHit, 수치는 GimmickCatalog '15. 날려 보내기'
public class LaunchedEnemy : MonoBehaviour
{
    private static readonly List<LaunchedEnemy> active = new List<LaunchedEnemy>();

    // 확인용: 지금 날아가는 수, 이번 판에 날아간 수·맞힌 수, 동시에 가장 많았던 수
    public static int ActiveCount => active.Count;
    public static int LaunchCount { get; private set; }
    public static int HitCount { get; private set; }
    public static int PeakCount { get; private set; }

    private Vector2 direction;
    private float remaining;
    private int hitsLeft;
    private float spin;
    private readonly HashSet<Component> struck = new HashSet<Component>();

    public static void TryLaunch(Enemy dead)
    {
        GameManager gm = GameManager.instance;
        if (dead == null || dead.IsAlive || dead.BossUnit || gm == null || !gm.isLive || gm.player == null)
            return;
        GimmickCatalog c = GimmickCatalog.Instance;
        int level = GimmickCards.Level(ItemData.ItemType.Launch);
        if (level <= 0 || active.Count >= c.launchMaxActive)
            return;

        SpriteRenderer body = dead.GetComponent<SpriteRenderer>();
        if (body == null || body.sprite == null || !body.enabled)
            return;                                          // 이미 몸이 숨겨진 처치(두 동강)는 그대로

        // 몸 가운데를 축으로 돌도록, 가운데에 부모를 두고 그림은 그 아래에
        Vector3 center = body.bounds.center;
        GameObject go = new GameObject("Launched Enemy");
        go.transform.position = center;
        GameObject image = new GameObject("Body");
        image.transform.SetParent(go.transform, false);
        image.transform.position = body.transform.position;
        image.transform.rotation = body.transform.rotation;
        image.transform.localScale = body.transform.lossyScale;
        SpriteRenderer copy = image.AddComponent<SpriteRenderer>();
        copy.sprite = body.sprite;
        copy.flipX = body.flipX;
        copy.flipY = body.flipY;
        copy.sharedMaterial = gm.player.GetComponent<SpriteRenderer>().sharedMaterial;
        copy.sortingLayerID = body.sortingLayerID;
        copy.sortingOrder = 3;                               // 살아 있는 일반 몬스터(2) 바로 위
        Color color = body.color;
        color.a = 1f;                                        // 쓰러지며 투명해지기 시작한 값은 쓰지 않음
        copy.color = color;
        dead.HideBody();

        Vector2 away = (Vector2)(dead.transform.position - gm.player.transform.position);
        LaunchedEnemy launched = go.AddComponent<LaunchedEnemy>();
        launched.direction = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right;
        launched.remaining = c.launchDistance[Mathf.Min(level, c.launchDistance.Length) - 1];
        launched.hitsLeft = c.launchHits[Mathf.Min(level, c.launchHits.Length) - 1];
        launched.spin = launched.direction.x >= 0f ? -c.launchSpin : c.launchSpin;   // 날아가는 쪽으로 구름
        active.Add(launched);
        LaunchCount++;
        PeakCount = Mathf.Max(PeakCount, active.Count);
    }

    // 새 판·게임 끝: 날아가던 것을 모두 지움
    public static void ClearAll()
    {
        foreach (LaunchedEnemy l in active)
        {
            if (l != null) Destroy(l.gameObject);
        }
        active.Clear();
        LaunchCount = 0;
        HitCount = 0;
        PeakCount = 0;
    }

    private void OnDestroy()
    {
        active.Remove(this);
    }

    private void Update()
    {
        GameManager gm = GameManager.instance;
        if (gm == null || !gm.isLive || TimeStop.World.scale <= 0f)   // 레벨업·상점·일시정지, 시간 정지 중에는 멈춤
            return;
        if (GimmickCards.Level(ItemData.ItemType.Launch) <= 0)
        {
            Destroy(gameObject);                             // 세탁 중!: 날아가던 것도 멈춤
            return;
        }

        GimmickCatalog c = GimmickCatalog.Instance;
        Vector2 from = transform.position;
        float step = Mathf.Min(c.launchSpeed * TimeStop.World.deltaTime, remaining);
        bool blocked = Blocked(from, ref step);

        // 이번 프레임에 지나간 길의 적을 가까운 순서로
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(from, c.launchHitRadius, direction, step))
        {
            Component target = GimmickCards.LiveTarget(hit.collider);
            if (target == null || !struck.Add(target)) continue;
            HitCount++;
            GimmickCards.LaunchHit(target, direction);
            if (--hitsLeft <= 0)
            {
                transform.position = from + direction * hit.distance;
                Finish();
                return;
            }
        }

        transform.position = from + direction * step;
        transform.Rotate(0f, 0f, spin * TimeStop.World.deltaTime);
        remaining -= step;
        if (blocked || remaining <= 0.0001f) Finish();
    }

    // 맵 바깥 벽이나 텐트 울타리에 닿으면 그 앞까지만 가고 멈춤
    private bool Blocked(Vector2 from, ref float step)
    {
        Vector2 to = from + direction * step;
        if (CampZone.Instance != null && !CampZone.Overlaps(from, 0f) && CampZone.LineBlocked(from, to, 0f))
        {
            step = 0f;
            return true;
        }
        if (!OffscreenSpawn.TryGetWallInner(out Rect inner) || inner.Contains(to))
            return false;
        Vector2 inside = new Vector2(Mathf.Clamp(to.x, inner.xMin, inner.xMax), Mathf.Clamp(to.y, inner.yMin, inner.yMax));
        step = Mathf.Clamp(Vector2.Dot(inside - from, direction), 0f, step);
        return true;
    }

    private void Finish()
    {
        SpriteFx.GroundBurst(transform.position, GimmickCatalog.Instance.launchEndFxSize);
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Launch_Land);
        Destroy(gameObject);
    }
}
