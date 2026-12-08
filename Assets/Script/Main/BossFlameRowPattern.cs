using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 중간급 패턴 '화염의 벽 2 : 3줄 순차 불길'
// 보스 정지 → 간격마다 그 순간 플레이어 발밑을 지나는 보스→플레이어 방향 직선 예고 1 → 2 → 3
// → 예고 순서대로 불길이 솟아 초기 피해, 유지 시간 동안 밟고 있으면 도트 피해 (남은 불길이 보스 둘레를 막는 벽이 됨)
public class BossFlameRowPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int flameRowCount = 3;             // 줄 수
    [Min(0f)] public float flameRowInterval = 0.4f;    // 줄 예고 간격 (불길도 같은 간격으로 순서대로)
    [Min(0f)] public float flameWarnTime = 0.8f;       // 줄마다 예고 → 불길 지연 (임시 값)
    [Min(0f)] public float flameDuration = 4f;         // 불길 유지 시간
    [Min(1f)] public float flameRowLength = 40f;       // 줄 길이 (플레이어 발밑 기준 양쪽으로 반씩, 맵 끝까지)
    [Min(0.05f)] public float flameRowWidth = 1f;      // 줄 판정 폭 = 예고·불길 그림 폭
    [Min(0f)] public float flameHitDamage = 10f;       // 불길이 솟을 때 피해 (임시 값)
    [Min(0f)] public float flameDotDamage = 3f;        // 밟고 있을 때 한 번당 피해 (임시 값)
    [Min(0.05f)] public float flameDotInterval = 0.5f; // 도트 피해 간격
    [Min(0.5f)] public float burstSpacing = 2.5f;      // 불길 솟을 때 폭발 그림 간격 (임시 연출)
    public Color warnColor = new Color(1f, 0.2f, 0.1f, 0.35f);
    public Color flameColor = new Color(1f, 0.5f, 0.1f, 0.75f);

    private struct Flame { public Vector2 center, dir; public float endTime; public GameObject go; }
    private static readonly List<Flame> flames = new List<Flame>();
    private static readonly List<BossFlameRowPattern> owners = new List<BossFlameRowPattern>();
    private float flameClock;      // 게임 시간 (일시정지 중 멈춤)
    private float nextDot;

    public static bool FlamesActive { get { Prune(); return flames.Count > 0; } }
    public static int ActiveCount { get { Prune(); return flames.Count; } }
    public static readonly List<float> LastRowTimes = new List<float>();   // 확인용: 줄마다 예고 시각 (게임 시간)
    public static readonly List<float> LastBurstTimes = new List<float>(); // 확인용: 줄마다 불길 시각
    public static int LastHitCount { get; private set; }
    public static int LastDotCount { get; private set; }

    public string PatternName => "화염의 벽 2 : 3줄 순차 불길";
    public BossPatternTier Tier => BossPatternTier.Mid;

    private void OnEnable() { owners.RemoveAll(o => o == null); if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }

    private static void Prune() { flames.RemoveAll(f => f.go == null); }

    // 예고·불길 전부 제거 (불길 대기 중인 줄도 취소)
    public static void ClearAll()
    {
        owners.RemoveAll(o => o == null);
        foreach (BossFlameRowPattern o in owners) o.StopAllCoroutines();
        foreach (Flame f in flames) if (f.go != null) Destroy(f.go);
        flames.Clear();
        foreach (GameObject w in warnings) if (w != null) Destroy(w);
        warnings.Clear();
    }
    private static readonly List<GameObject> warnings = new List<GameObject>();

    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        LastRowTimes.Clear(); LastBurstTimes.Clear(); LastHitCount = 0; LastDotCount = 0;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_FireShoot);
        float t = 0f;
        for (int i = 0; i < flameRowCount && boss.isBossLive; i++)
        {
            Vector2 at = BossFireTrailPattern.PlayerPoint();
            Vector2 dir = at - (Vector2)boss.transform.position;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            StartCoroutine(Row(at, dir, boss));
            if (i < flameRowCount - 1)
            {
                t = 0f;
                while (t < flameRowInterval && boss.isBossLive) { t += Time.deltaTime; yield return null; }
            }
        }
        // 마지막 줄 불길이 솟을 때까지 정지 (불길은 패턴이 끝난 뒤에도 유지)
        t = 0f;
        while (t < flameWarnTime && boss.isBossLive) { t += Time.deltaTime; yield return null; }
        boss.holdStill = false;
    }

    private IEnumerator Row(Vector2 center, Vector2 dir, BossPattern boss)
    {
        LastRowTimes.Add(GameClock);
        LineRenderer warn = BossLaserPattern.NewLine("BossFlameRow_Warning", warnColor, flameRowWidth, boss);
        BossLaserPattern.SetLine(warn, center - dir * flameRowLength * 0.5f, dir, flameRowLength);
        warnings.Add(warn.gameObject);
        float t = 0f;
        while (t < flameWarnTime && boss.isBossLive) { t += Time.deltaTime; yield return null; }
        warnings.Remove(warn.gameObject);
        Destroy(warn.gameObject);
        if (!boss.isBossLive) yield break;

        // 불길 (전용 직선 불길 타일 없음: 주황 선 + 추적 불폭발 폭발 그림을 줄 따라 임시 사용)
        LastBurstTimes.Add(GameClock);
        LineRenderer fire = BossLaserPattern.NewLine("BossFlameRow_Flame", flameColor, flameRowWidth, boss);
        Vector2 start = center - dir * flameRowLength * 0.5f;
        BossLaserPattern.SetLine(fire, start, dir, flameRowLength);
        flames.Add(new Flame { center = center, dir = dir, endTime = flameClock + flameDuration, go = fire.gameObject });
        CameraShake.Play(0.06f, 0.12f);
        BossFireTrailPattern trail = boss.GetComponent<BossFireTrailPattern>();
        if (trail != null && trail.explosionFrames != null)
            for (float d = 0f; d <= flameRowLength; d += burstSpacing)
                SpriteFx.Play(trail.explosionFrames, start + dir * d, flameRowWidth * 1.4f, 14f, null, false, 0.05f, 4);
        if (InRow(BossFireTrailPattern.PlayerPoint(), center, dir))
        {
            if (BossPattern.HitPlayer(flameHitDamage)) LastHitCount++;
            nextDot = flameClock + flameDotInterval;   // 솟는 피해와 도트가 같은 순간 겹치지 않게
        }
    }

    private bool InRow(Vector2 point, Vector2 center, Vector2 dir)
    {
        return BossLaserPattern.InLine(point, center - dir * flameRowLength * 0.5f, dir, flameRowLength, flameRowWidth * 0.5f);
    }

    private static float GameClock => Time.time;

    // 불길 유지·도트 피해 (게임 시간 기준, 일시정지 중 멈춤)
    private void Update()
    {
        flameClock += Time.deltaTime;
        Prune();
        for (int i = flames.Count - 1; i >= 0; i--)
        {
            if (flameClock < flames[i].endTime) continue;
            Destroy(flames[i].go);
            flames.RemoveAt(i);
        }
        if (flames.Count == 0 || owners.Count == 0 || owners[0] != this) return;   // 도트는 한 곳에서만

        bool standing = false;
        Vector2 p = BossFireTrailPattern.PlayerPoint();
        foreach (Flame f in flames) if (InRow(p, f.center, f.dir)) { standing = true; break; }
        if (!standing) { nextDot = flameClock; return; }   // 밟는 순간 바로 1회
        if (flameClock < nextDot) return;
        nextDot = flameClock + flameDotInterval;
        if (BossPattern.HitPlayer(flameDotDamage)) LastDotCount++;
    }
}
