using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '광폭 연속 돌진'
public class BossRushPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int rushDashCount1 = 2; // 1페이즈 돌진 수
    [Min(1)] public int rushDashCount2 = 3; // 2페이즈 돌진 수
    [Min(0f)] public float rushWindup = 0.6f; // 첫 돌진 예고
    [Min(0f)] public float rushRetargetPause = 0.15f; // 착지 후 재조준 정지
    [Min(0f)] public float rushSpeed = 18f; // 돌진 속도
    [Min(0f)] public float rushDistance = 12f; // 최대 돌진 거리
    [Min(0.1f)] public float rushHitWidth = 3f; // 돌진 판정 폭
    [Min(1f)] public float rushEnrageSpeedMul = 1.4f; // 광폭 속도 배율
    [Min(1f)] public float rushEnrageWidthMul = 1.5f; // 광폭 폭 배율
    [Min(0f)] public float rushTrailTime = 2f; // 화염 흔적 유지
    [Min(0f)] public float rushTrailWidth = 1.5f; // 화염 흔적 폭
    [Min(0f)] public float rushDamage = 20f; // 돌진 피해 임시 값
    [Min(0f)] public float rushTrailDotDamage = 3f; // 흔적 도트 피해 임시 값
    [Min(0.01f)] public float rushTrailDotInterval = 0.5f; // 흔적 도트 간격
    private static readonly List<GameObject> trails = new List<GameObject>();
    private static readonly List<BossRushPattern> owners = new List<BossRushPattern>();
    public static int LastDashCount { get; private set; } // 확인용: 최근 실행의 실제 돌진 수
    public static int TrailCount { get { trails.RemoveAll(x => x == null); return trails.Count; } }
    public string PatternName => "광폭 연속 돌진";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) o.StopAllCoroutines(); foreach (var t in trails) if (t != null) Destroy(t); trails.Clear(); }
    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        int count = boss.Phase == 2 ? rushDashCount2 : rushDashCount1;
        LastDashCount = 0;
        Rigidbody2D rb = boss.GetComponent<Rigidbody2D>();
        CapsuleCollider2D body = boss.GetComponent<CapsuleCollider2D>();
        bool wasTrigger = body != null && body.isTrigger;
        if (body != null) body.isTrigger = true;   // 기존 돌진처럼 몸 충돌을 끄고 통과 (플레이어를 밀고 가며 접촉 피해가 겹치지 않게, Claude 검토 수정)
        if (rushWindup > 0f) yield return Wait(rushWindup, boss);
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            if (i > 0) yield return Wait(rushRetargetPause, boss);
            Vector2 dir = ((Vector2)boss.TargetPosition - rb.position).normalized;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.right;
            bool enrage = boss.Phase == 2 && i == 2;
            float speed = rushSpeed * (enrage ? rushEnrageSpeedMul : 1f);
            float width = rushHitWidth * (enrage ? rushEnrageWidthMul : 1f);
            Vector2 start = rb.position;
            Vector2 end = start + dir * rushDistance;
            if (OffscreenSpawn.TryGetMapRect(out Rect map)) end = new Vector2(Mathf.Clamp(end.x, map.xMin, map.xMax), Mathf.Clamp(end.y, map.yMin, map.yMax));
            LastDashCount++;
            bool hit = false;
            float moved = 0f, limit = Vector2.Distance(start, end), elapsed = 0f;
            float maxTime = limit / Mathf.Max(0.01f, speed) + 0.5f;   // 몸이 막혀도 끝나도록 (Claude 검토 수정)
            Vector2 prev = start;
            LineRenderer trail = enrage ? NewTrail(start) : null;      // 광폭 돌진 화염 흔적: 돌진 1회 = 선 1개
            while (moved < limit && elapsed < maxTime && boss.isBossLive)
            {
                float step = speed * Time.deltaTime;
                elapsed += Time.deltaTime;
                Vector2 next = Vector2.MoveTowards(prev, end, step);
                rb.MovePosition(next);
                moved += Vector2.Distance(prev, next);
                Vector2 p = BossFireTrailPattern.PlayerPoint();
                if (!hit && DistanceToSegment(p, prev, next) <= width * 0.5f) { hit = BossPattern.HitPlayer(rushDamage); }
                if (trail != null) trail.SetPosition(1, next);
                prev = next;
                yield return new WaitForFixedUpdate();
            }
            rb.velocity = Vector2.zero;
            if (trail != null) StartCoroutine(TrailLife(trail.gameObject, start, prev));
        }
        if (body != null) body.isTrigger = wasTrigger;
        boss.holdStill = false;
    }
    private LineRenderer NewTrail(Vector2 a)
    {
        LineRenderer lr = BossLaserPattern.NewLine("BossRush_FlameTrail", new Color(1f, .3f, .05f, .7f), rushTrailWidth, GetComponent<BossPattern>());
        lr.SetPosition(0, a); lr.SetPosition(1, a);
        trails.Add(lr.gameObject);
        return lr;
    }
    // 흔적 유지 + 도트 (판정 폭 = 흔적 그림 폭 rushTrailWidth)
    private IEnumerator TrailLife(GameObject go, Vector2 a, Vector2 b)
    {
        float t = 0f, dot = 0f;
        while (t < rushTrailTime && go != null) { t += Time.deltaTime; dot += Time.deltaTime; if (dot >= rushTrailDotInterval) { dot = 0f; if (DistanceToSegment(BossFireTrailPattern.PlayerPoint(), a, b) <= rushTrailWidth * .5f) BossPattern.HitPlayer(rushTrailDotDamage); } yield return null; }
        if (go != null) { trails.Remove(go); Destroy(go); }
    }
    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b) { return Vector2.Distance(p, a + Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.0001f, (b - a).sqrMagnitude)) * (b - a)); }
    private static IEnumerator Wait(float time, BossPattern boss) { float t = 0f; while (t < time && boss.isBossLive) { t += Time.deltaTime; yield return null; } }
}
