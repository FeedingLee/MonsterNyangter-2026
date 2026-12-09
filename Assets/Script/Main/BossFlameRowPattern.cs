using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 중간급 패턴 '화염의 벽 2 : 3줄 순차 불길'
// 보스 정지 → 간격마다 맵 울타리(가장자리) 무작위 지점에서 그 순간 플레이어 발밑을 지나 반대쪽 울타리까지 직선 예고 1 → 2 → 3
// (줄마다 출발 지점이 플레이어 기준으로 flameRowMinAngle 이상 벌어지게) → 예고 순서대로 불길이 솟아 초기 피해, 유지 시간 동안 밟으면 도트 피해
public class BossFlameRowPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int flameRowCount = 3;             // 줄 수
    [Min(0f)] public float flameRowInterval = 0.4f;    // 줄 예고 간격 (불길도 같은 간격으로 순서대로)
    [Min(0f)] public float flameWarnTime = 0.8f;       // 줄마다 예고 → 불길 지연 (임시 값)
    [Min(0f)] public float flameRowTrackTime = 2f;     // 첫 번째 벽: 예고가 플레이어를 따라 도는 시간 (이 뒤 위치 확정, 사용자 결정 2초)
    [Min(0f)] public float flameRowScreenMargin = 1.5f; // 2·3번째 벽: 화면 가장자리에서 안쪽으로 둘 여백 (이 안의 무작위 점을 지남)
    [Min(0f)] public float flameDuration = 4f;         // 불길 유지 시간
    [Min(1f)] public float flameRowLength = 40f;       // 맵 크기를 못 구할 때 줄 길이 (플레이어 발밑 기준 양쪽으로 반씩)
    [Range(0f, 90f)] public float flameRowMinAngle = 35f; // 줄끼리 들어오는 각도 최소 차이 (플레이어 기준, 도)
    [Min(0.05f)] public float flameRowWidth = 1f;      // 줄 판정 폭 = 예고·불길 그림 폭
    [Min(0f)] public float flameHitDamage = 10f;       // 불길이 솟을 때 피해 (임시 값)
    [Min(0f)] public float flameDotDamage = 3f;        // 밟고 있을 때 한 번당 피해 (임시 값)
    [Min(0.05f)] public float flameDotInterval = 0.5f; // 도트 피해 간격
    public Color flameColor = new Color(1f, 0.5f, 0.1f, 0.75f);   // 불길 그림(BossFxArt)이 없을 때 선 색

    private struct Flame { public Vector2 start, dir; public float length, endTime; public GameObject go; }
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
        foreach (BossWarnLine w in warnings) if (w != null) Destroy(w.gameObject);
        warnings.Clear();
    }
    private static readonly List<BossWarnLine> warnings = new List<BossWarnLine>();
    public static readonly List<float> LastRowAngles = new List<float>(); // 확인용: 줄마다 들어오는 방향 (출발점→플레이어, 도)
    public static readonly List<float> LastRowLengths = new List<float>(); // 확인용: 줄 길이

    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        LastRowTimes.Clear(); LastBurstTimes.Clear(); LastRowAngles.Clear(); LastRowLengths.Clear(); LastScreenRowCenters.Clear(); LastHitCount = 0; LastDotCount = 0;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_FireShoot);
        float t = 0f;
        for (int i = 0; i < flameRowCount && boss.isBossLive; i++)
        {
            if (i == 0)
            {
                // 첫 번째 벽: 울타리 무작위 지점에서 플레이어를 조준, flameRowTrackTime 동안 플레이어를 따라 돈 뒤 확정
                PickRow(BossFireTrailPattern.PlayerPoint(), out Vector2 start, out Vector2 dir, out float length);
                bool locked = false; Vector2 lockedDir = dir; float lockedLength = length;
                StartCoroutine(TrackedRow(start, boss, (d, l) => { locked = true; lockedDir = d; lockedLength = l; }));
                float waitLock = 0f;   // 장판 정리(ClearAll)로 예고가 지워져도 멈춰 있지 않게
                while (!locked && boss.isBossLive && waitLock < flameRowTrackTime + 0.5f) { waitLock += Time.deltaTime; yield return null; }
                LastRowAngles.Add(Mathf.Atan2(lockedDir.y, lockedDir.x) * Mathf.Rad2Deg);
                LastRowLengths.Add(lockedLength);
            }
            else
            {
                // 2·3번째 벽: 지금 화면 안 무작위 점을 지나는 무작위 각도 직선 (울타리 끝에서 끝까지)
                ScreenRow(out Vector2 start, out Vector2 dir, out float length);
                LastRowAngles.Add(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                LastRowLengths.Add(length);
                StartCoroutine(Row(start, dir, length, boss));
            }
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

    // 첫 번째 벽 예고: start(울타리)에서 플레이어 쪽으로 flameRowTrackTime 동안 따라 돌다가 확정 → flameWarnTime 뒤 불길
    private IEnumerator TrackedRow(Vector2 start, BossPattern boss, System.Action<Vector2, float> onLock)
    {
        bool hasMap = OffscreenSpawn.TryGetMapRect(out Rect map);
        Vector2 dir = Vector2.right; float length = flameRowLength;
        void Aim()
        {
            Vector2 d = (Vector2)BossFireTrailPattern.PlayerPoint() - start;
            if (d.sqrMagnitude > 0.25f) dir = d.normalized;
            length = hasMap ? ExitDistance(map, start, dir) : flameRowLength;
        }
        Aim();
        BossWarnLine warn = BossWarnLine.Create(start, dir, length, flameRowWidth, 0f, boss.GetComponent<SpriteRenderer>());
        warnings.Add(warn);
        float t = 0f;
        while (t < flameRowTrackTime && boss.isBossLive && warn != null) { Aim(); warn.Set(start, dir, length); t += Time.deltaTime; yield return null; }
        warnings.Remove(warn);
        if (warn != null) Destroy(warn.gameObject);
        onLock(dir, length);
        if (!boss.isBossLive) yield break;
        yield return Row(start, dir, length, boss);   // 확정 위치로 예고 flameWarnTime → 불길
    }

    // 화면 안 무작위 점을 지나는 무작위 각도 직선 (앞 줄들과 flameRowMinAngle 이상 차이, 맵 사각형 끝에서 끝까지)
    private void ScreenRow(out Vector2 start, out Vector2 dir, out float length)
    {
        Camera cam = Camera.main;
        Vector2 c = cam != null ? (Vector2)cam.transform.position : (Vector2)BossFireTrailPattern.PlayerPoint();
        float hh = cam != null && cam.orthographic ? Mathf.Max(0f, cam.orthographicSize - flameRowScreenMargin) : 5f;
        float hw = cam != null && cam.orthographic ? Mathf.Max(0f, cam.orthographicSize * cam.aspect - flameRowScreenMargin) : 8f;
        bool hasMap = OffscreenSpawn.TryGetMapRect(out Rect map);
        Vector2 p = c; dir = Vector2.right;
        for (int n = 0; n < 20; n++)
        {
            p = new Vector2(Random.Range(c.x - hw, c.x + hw), Random.Range(c.y - hh, c.y + hh));
            if (hasMap) p = new Vector2(Mathf.Clamp(p.x, map.xMin + 0.5f, map.xMax - 0.5f), Mathf.Clamp(p.y, map.yMin + 0.5f, map.yMax - 0.5f));
            float ang = Random.Range(0f, 180f);
            dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            bool ok = true;
            foreach (float prev in LastRowAngles)
            {
                float diff = Mathf.Abs(Mathf.DeltaAngle(prev, ang));
                if (Mathf.Min(diff, 180f - diff) < flameRowMinAngle) { ok = false; break; }
            }
            if (ok) break;
        }
        if (hasMap)
        {
            start = p - dir * ExitDistance(map, p, -dir);
            length = ExitDistance(map, start, dir);
        }
        else { start = p - dir * flameRowLength * 0.5f; length = flameRowLength; }
        LastScreenRowCenters.Add(p);
    }
    public static readonly List<Vector2> LastScreenRowCenters = new List<Vector2>(); // 확인용: 2·3번째 벽이 지나는 화면 안 점

    // 첫 번째 벽 시작점 정하기: 맵 사각형 둘레(울타리)의 무작위 지점 → 플레이어 발밑 → 반대쪽 울타리. 앞 줄들과 들어오는 각도가 flameRowMinAngle 이상 차이 나게 (최대 20회 다시 뽑음)
    private void PickRow(Vector2 at, out Vector2 start, out Vector2 dir, out float length)
    {
        if (!OffscreenSpawn.TryGetMapRect(out Rect map) || !map.Contains(at))
        {
            // 맵 크기를 모르면 무작위 방향으로 플레이어를 지나는 직선
            float a = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            start = at - dir * flameRowLength * 0.5f;
            length = flameRowLength;
            return;
        }
        float perimeter = 2f * (map.width + map.height);
        start = at; dir = Vector2.right;
        for (int n = 0; n < 20; n++)
        {
            start = PerimeterPoint(map, Random.Range(0f, perimeter));
            dir = at - start;
            if (dir.sqrMagnitude < 1f) continue;   // 플레이어가 울타리에 붙어 있으면 다시
            dir.Normalize();
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            bool ok = true;
            foreach (float prev in LastRowAngles)
            {
                // 직선이라 반대 방향(180도)도 같은 줄로 봄
                float diff = Mathf.Abs(Mathf.DeltaAngle(prev, ang));
                if (Mathf.Min(diff, 180f - diff) < flameRowMinAngle) { ok = false; break; }
            }
            if (ok) break;
        }
        if (dir.sqrMagnitude < 0.5f) dir = Vector2.right;
        length = ExitDistance(map, start, dir);
    }

    // 사각형 둘레를 거리 d만큼 돈 지점 (왼쪽 아래에서 시계 반대 방향)
    private static Vector2 PerimeterPoint(Rect r, float d)
    {
        if (d < r.width) return new Vector2(r.xMin + d, r.yMin);
        d -= r.width;
        if (d < r.height) return new Vector2(r.xMax, r.yMin + d);
        d -= r.height;
        if (d < r.width) return new Vector2(r.xMax - d, r.yMax);
        d -= r.width;
        return new Vector2(r.xMin, r.yMax - Mathf.Min(d, r.height));
    }

    // 사각형 안의 start에서 dir로 나가 반대쪽 변에 닿는 거리
    private static float ExitDistance(Rect r, Vector2 start, Vector2 dir)
    {
        float tx = dir.x > 0.0001f ? (r.xMax - start.x) / dir.x : dir.x < -0.0001f ? (r.xMin - start.x) / dir.x : float.MaxValue;
        float ty = dir.y > 0.0001f ? (r.yMax - start.y) / dir.y : dir.y < -0.0001f ? (r.yMin - start.y) / dir.y : float.MaxValue;
        return Mathf.Max(1f, Mathf.Min(tx, ty));
    }

    private IEnumerator Row(Vector2 start, Vector2 dir, float length, BossPattern boss)
    {
        LastRowTimes.Add(GameClock);
        BossWarnLine warn = BossWarnLine.Create(start, dir, length, flameRowWidth, flameWarnTime, boss.GetComponent<SpriteRenderer>());   // 케스킹 돌진과 같은 화살표 예고
        warnings.Add(warn);
        float t = 0f;
        while (t < flameWarnTime && boss.isBossLive) { t += Time.deltaTime; yield return null; }
        warnings.Remove(warn);
        if (warn != null) Destroy(warn.gameObject);
        if (!boss.isBossLive) yield break;

        // 불길 (Boss1_firewall 그림을 줄 따라 세움, 판정 폭 = flameRowWidth)
        LastBurstTimes.Add(GameClock);
        BossFlameLine fire = BossFlameLine.Create(boss.GetComponent<BossFxArt>(), start, start + dir * length, flameRowWidth, flameDuration, boss, flameColor);
        flames.Add(new Flame { start = start, dir = dir, length = length, endTime = flameClock + flameDuration, go = fire.gameObject });
        CameraShake.Play(0.06f, 0.12f);
        if (InRow(BossFireTrailPattern.PlayerPoint(), start, dir, length))
        {
            if (BossPattern.HitPlayer(flameHitDamage)) LastHitCount++;
            nextDot = flameClock + flameDotInterval;   // 솟는 피해와 도트가 같은 순간 겹치지 않게
        }
    }

    private bool InRow(Vector2 point, Vector2 start, Vector2 dir, float length)
    {
        return BossLaserPattern.InLine(point, start, dir, length, flameRowWidth * 0.5f);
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
        foreach (Flame f in flames) if (InRow(p, f.start, f.dir, f.length)) { standing = true; break; }
        if (!standing) { nextDot = flameClock; return; }   // 밟는 순간 바로 1회
        if (flameClock < nextDot) return;
        nextDot = flameClock + flameDotInterval;
        if (BossPattern.HitPlayer(flameDotDamage)) LastDotCount++;
    }
}
