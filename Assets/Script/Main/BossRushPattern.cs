using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '광폭 연속 돌진'
public class BossRushPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int rushDashCount1 = 2; // 1페이즈 돌진 수
    [Min(1)] public int rushDashCount2 = 3; // 2페이즈 돌진 수
    [Min(0f)] public float rushWindup = 1.2f; // 1번째 돌진 예고: 화살표가 플레이어를 따라가는 시간, 끝나면 바로 돌진 (사용자 결정 0.6→1.2초)
    [Min(0f)] public float rushRetargetPause = 0.3f; // 2번째부터: 멈춘 뒤 화살표가 플레이어를 따라가는 시간 (이 뒤 방향 확정, 사용자 결정)
    [Min(0f)] public float rushLockWait = 1f; // 2번째부터: 방향 확정 뒤 고정 화살표를 보여 주고 기다리는 시간 (사용자 지시 1초)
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
    [Min(0f)] public float rushEnrageRoarTime = 0.5f; // 2페이즈 3차 광폭 돌진 전 포효 시간 (재조준 정지에 더함)
    public Color rushGlowColor = new Color(1f, 0.55f, 0.5f, 1f); // 패턴 중 보스 몸 색 (붉게 빛남)
    [Min(0f)] public float rushGlowPulse = 8f; // 붉은 빛 깜빡임 속도
    private static readonly List<GameObject> trails = new List<GameObject>();
    private static readonly List<BossRushPattern> owners = new List<BossRushPattern>();
    public static int LastDashCount { get; private set; } // 확인용: 최근 실행의 실제 돌진 수
    public static int TrailCount { get { trails.RemoveAll(x => x == null); return trails.Count; } }
    public string PatternName => "광폭 연속 돌진";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) { o.StopAllCoroutines(); if (o.glowing && o.glowTarget != null) o.glowTarget.color = Color.white; o.glowing = false; } foreach (var t in trails) if (t != null) Destroy(t); trails.Clear(); }
    public static int AirAbortCount;   // 확인용: 재배치 점프와 겹쳐 돌진을 멈춘 횟수

    public IEnumerator Run(BossPattern boss)
    {
        // 재배치 점프 중(하늘)에는 시작하지 않고 착지를 기다림 (하늘에서 시작하면 끝점이 맵 안으로 당겨져 수천 칸 돌진이 됨)
        BossReposition repo = boss.GetComponent<BossReposition>();
        bool Airborne() => repo != null && repo.IsBossFalling;
        while (boss.isBossLive && Airborne()) yield return null;
        bool aborted = false;
        boss.holdStill = true;
        int count = boss.Phase == 2 ? rushDashCount2 : rushDashCount1;
        LastDashCount = 0;
        Rigidbody2D rb = boss.GetComponent<Rigidbody2D>();
        CapsuleCollider2D body = boss.GetComponent<CapsuleCollider2D>();
        bool wasTrigger = body != null && body.isTrigger;
        if (body != null) body.isTrigger = true;   // 기존 돌진처럼 몸 충돌을 끄고 통과 (플레이어를 밀고 가며 접촉 피해가 겹치지 않게, Claude 검토 수정)
        Animator anim = boss.GetComponent<Animator>();
        SpriteRenderer sprite = boss.GetComponent<SpriteRenderer>();
        glowTarget = sprite; glowing = true;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling);
        anim.SetBool("isBossDashReady", true);
        Vector2 dir = Vector2.right;
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            bool enrage = boss.Phase == 2 && i == 2;
            float speed = rushSpeed * (enrage ? rushEnrageSpeedMul : 1f);
            float width = rushHitWidth * (enrage ? rushEnrageWidthMul : 1f);
            float pause = i == 0 ? rushWindup : rushRetargetPause + (enrage ? rushEnrageRoarTime : 0f);
            float lockWait = i == 0 ? 0f : rushLockWait;
            if (enrage)
            {
                // 3차: 더 크게 포효
                AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling);
                CameraShake.Play(0.25f, 0.4f);
                using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(boss.Feet, 1.5f, true);
            }
            // 예고: 돌진 준비 자세 + 케스킹 돌진과 같은 화살표 줄이 플레이어를 따라 돌다가 출발 순간 고정
            anim.SetBool("isBossDash", false);
            anim.SetBool("isBossDashReady", true);
            BossWarnLine warn = BossWarnLine.Create(rb.position, dir, rushDistance, width, pause + lockWait, sprite);
            warn.FromHead(boss.dashWarnHead, boss.dashWarnBlend, boss.dashWarnGap);
            float wt = 0f;
            do
            {
                dir = AimDir(boss, rb);
                if (warn != null) warn.Set(rb.position, dir, Vector2.Distance(rb.position, DashEnd(rb.position, dir)));
                if (Airborne()) { aborted = true; break; }   // 돌진 준비 중 재배치 점프가 시작되면 패턴 중단
                boss.ShowDashReady(wt, pause + lockWait);   // 땅을 긁다가 출발 직전 귀를 세움
                if (wt >= pause) break;
                wt += TimeStop.Boss.deltaTime;
                yield return null;
            } while (boss.isBossLive);
            // 2번째부터: 방향 확정 → 고정 화살표로 lockWait 동안 대기 (확정 경로를 보고 피할 수 있게)
            wt = 0f;
            while (!aborted && wt < lockWait && boss.isBossLive)
            {
                if (Airborne()) { aborted = true; break; }
                boss.ShowDashReady(pause + wt, pause + lockWait);
                wt += TimeStop.Boss.deltaTime;
                yield return null;
            }
            if (warn != null) warn.Stop();
            if (aborted) break;
            Vector2 start = rb.position;
            Vector2 end = DashEnd(start, dir);
            LastDashCount++;
            anim.SetBool("isBossDashReady", false);
            anim.SetBool("isBossDash", true);
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Dash);
            using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.GroundBurst((Vector3)start + Vector3.down * boss.footDrop, enrage ? 8f : 6f, true);
            CameraShake.Play(enrage ? 0.2f : 0.12f, 0.2f);
            bool hit = false;
            float moved = 0f, limit = Mathf.Min(Vector2.Distance(start, end), rushDistance), elapsed = 0f;   // 1회 돌진 거리는 rushDistance를 넘지 않음
            float maxTime = limit / Mathf.Max(0.01f, speed) + 0.5f;   // 몸이 막혀도 끝나도록 (Claude 검토 수정)
            Vector2 prev = start;
            while (moved < limit && elapsed < maxTime && boss.isBossLive && !Airborne())
            {
                float step = speed * TimeStop.Boss.deltaTime;
                elapsed += TimeStop.Boss.deltaTime;
                Vector2 next = Vector2.MoveTowards(prev, end, step);
                rb.MovePosition(next);
                moved += Vector2.Distance(prev, next);
                Vector2 p = BossFireTrailPattern.PlayerPoint();
                if (!hit && DistanceToSegment(p, prev, next) <= width * 0.5f) { hit = BossPattern.HitPlayer(rushDamage); }
                prev = next;
                yield return new WaitForFixedUpdate();
            }
            if (Airborne()) { aborted = true; break; }   // 돌진 중 재배치 점프가 시작되면 이 자리에서 중단 (흔적 없음)
            rb.linearVelocity = Vector2.zero;
            using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust((Vector3)prev + new Vector3(-boss.footSpread, -boss.footDrop, 0f), 1.4f, false);   // 멈춘 자리 흙먼지
            if (enrage && boss.isBossLive)
            {
                // 광폭 돌진 화염 흔적: 지나간 궤적에 FireWall_1 불길 (돌진 1회 = 1줄)
                BossFlameLine trail = BossFlameLine.Create(boss.GetComponent<BossFxArt>(), start, prev, rushTrailWidth, rushTrailTime, boss, new Color(1f, .3f, .05f, .7f));
                trails.Add(trail.gameObject);
                StartCoroutine(TrailLife(trail.gameObject, start, prev));
            }
        }
        anim.SetBool("isBossDashReady", false);
        anim.SetBool("isBossDash", false);
        anim.SetTrigger("isBossDashDone");
        glowing = false;
        if (sprite != null) sprite.color = Color.white;
        boss.holdStill = false;
        if (aborted) { AirAbortCount++; yield break; }   // 충돌체는 재배치가 착지 때 되돌림
        if (body != null) body.isTrigger = wasTrigger;
        if (repo != null) repo.HoldAfterDash();   // 돌진으로 멀어져도 바로 도약하지 않게
    }

    private SpriteRenderer glowTarget;
    private bool glowing;

    // 패턴 중 붉게 빛남 (피격 색 복구가 덮어써도 매 프레임 다시 칠함)
    private void LateUpdate()
    {
        if (!glowing || glowTarget == null) return;
        float k = 0.5f + 0.5f * Mathf.Sin(TimeStop.Boss.time * rushGlowPulse);
        glowTarget.color = Color.Lerp(Color.white, rushGlowColor, 0.5f + 0.5f * k);
    }

    // 플레이어(미끼 포함) 쪽 방향
    private static Vector2 AimDir(BossPattern boss, Rigidbody2D rb)
    {
        Vector2 d = (Vector2)boss.TargetPosition - rb.position;
        return d.sqrMagnitude < 0.001f ? Vector2.right : d.normalized;
    }

    // 돌진 끝 지점 (맵 사각형 안으로 제한)
    private Vector2 DashEnd(Vector2 start, Vector2 dir)
    {
        Vector2 end = start + dir * rushDistance;
        if (OffscreenSpawn.TryGetMapRect(out Rect map)) end = new Vector2(Mathf.Clamp(end.x, map.xMin, map.xMax), Mathf.Clamp(end.y, map.yMin, map.yMax));
        return end;
    }

    // 흔적 유지 + 도트 (판정 폭 = 흔적 그림 폭 rushTrailWidth)
    private IEnumerator TrailLife(GameObject go, Vector2 a, Vector2 b)
    {
        float t = 0f, dot = 0f;
        while (t < rushTrailTime && go != null) { t += TimeStop.Boss.deltaTime; dot += TimeStop.Boss.deltaTime; if (dot >= rushTrailDotInterval) { dot = 0f; if (DistanceToSegment(BossFireTrailPattern.PlayerPoint(), a, b) <= rushTrailWidth * .5f) BossPattern.HitPlayer(rushTrailDotDamage, rushTrailDotInterval, true); } yield return null; }
        if (go != null) { trails.Remove(go); Destroy(go); }
    }
    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b) { return Vector2.Distance(p, a + Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(.0001f, (b - a).sqrMagnitude)) * (b - a)); }
    private static IEnumerator Wait(float time, BossPattern boss) { float t = 0f; while (t < time && boss.isBossLive) { t += TimeStop.Boss.deltaTime; yield return null; } }
}
