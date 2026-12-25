using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '중앙 회전 불길'
public class BossSpinFlamePattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float spinJumpTime = 1f; // 중앙 도약 시간
    [Min(0f)] public float spinPrepTime = 1.2f; // 불길 예고 시간
    public float spinAngle = 360f; // 회전 각도
    [Min(0f)] public float spinDuration = 8f; // 회전 시간 (spinSpeedFromPlayer를 끄면 이 값 사용)
    [Tooltip("켜면 회전 속도를 플레이어 기본 이동속도로 계산: 기준 반경에서 불길 끝 속도 = 기본속도 x 비율 (아슬아슬하게 피할 수 있게)")]
    public bool spinSpeedFromPlayer = true;
    [Min(0.1f)] public float spinDodgeSpeed = 2.55f;    // 기준 이동속도 = 가장 느린 캐릭터(2번: Player.speed 3 x 0.85, 사용자 결정)
    [Min(0.5f)] public float spinDodgeRadius = 6f;      // 기준 반경 (보스 중심에서, 월드). 이보다 안쪽이면 더 쉽게 피함
    [Range(0.1f, 3f)] public float spinDodgeRatio = 1.6f; // 기준 반경에서 불길이 움직이는 속도 / 기본 이동속도 (0.8 → 1.6: 회전 시간 절반, 사용자 결정)
    public float SpinDegPerSec => spinSpeedFromPlayer ? spinDodgeSpeed * spinDodgeRatio / spinDodgeRadius * Mathf.Rad2Deg : spinAngle / Mathf.Max(.01f, spinDuration);
    [Min(1)] public int spinArmCount = 7; // 불길 갈래 수 (사용자 결정 6→7, 360/갈래 간격으로 고르게)
    [Min(.05f)] public float spinBeamWidth = 1.2f; // 판정·그림 폭
    [Min(0f)] public float spinCenterGap = 3.5f; // 갈래 불길이 보스 몸에 겹치지 않도록 중심에 두는 간격
    [Min(1f)] public float spinLength = 40f; // 불길 최소 길이
    public bool spinReachMapEdge = true;     // 켜면 착지 지점에서 맵 사각형의 가장 먼 모서리까지 닿게 늘림 (맵 끝 안전지대 없음)
    [Min(0f)] public float spinEdgeMargin = 2f; // 맵 모서리 너머로 더 늘리는 길이
    private float beamLength = 40f;          // 이번 실행의 실제 불길 길이
    public static float LastBeamLength { get; private set; } // 확인용
    [Min(0f)] public float spinDamage = 20f; // 불길 피해 임시 값
    [Min(.01f)] public float spinHitCooldown = .5f; // 같은 플레이어 재피격 간격
    public Color spinWarnColor = new Color(1f, .2f, .1f, .45f); // 예고선 색
    public Color spinFireColor = new Color(1f, .45f, .05f, .8f); // 불길 색
    [Header("보스 동작: 땅을 찍어 불길을 켜고, 귀를 세워 포효한 채 천천히 발을 옮기며 불길을 휘두름")]
    [Min(0f)] public float spinPawFps = 6f; // 예고 동안 땅 긁기 빠르기 (초당 장수)
    [Min(0f)] public float spinSlamHeight = 1.3f; // 불길을 켤 때 뛰어오르는 높이 (월드)
    [Min(0f)] public float spinSlamShake = 0.22f; // 그때 화면 흔들림 세기
    [Min(0f)] public float spinWalkFps = 6f; // 포효한 채 발을 옮기는 빠르기 (초당 장수, 12 = 달리기)
    [Min(0f)] public float spinSway = 0.18f; // 불길이 도는 쪽으로 몸이 쏠리는 거리 (월드)
    [Min(0.2f)] public float spinWaveInterval = 1.6f; // 발밑 파동 간격 (초)
    [Min(0.1f)] public float spinWaveSize = 7f; // 발밑 파동 크기 (월드)
    private static readonly List<GameObject> lines = new List<GameObject>();
    private static readonly List<BossSpinFlamePattern> owners = new List<BossSpinFlamePattern>();
    public static int ActiveCount { get { lines.RemoveAll(x => x == null); return lines.Count; } }
    public static float CurrentAngle { get; private set; }
    public string PatternName => "중앙 회전 불길";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) o.StopAllCoroutines(); foreach (var l in lines) if (l != null) Destroy(l); lines.Clear(); }
    public static int AirAbortCount;   // 확인용: 재배치 점프와 겹쳐 회전 불길을 멈춘 횟수

    public IEnumerator Run(BossPattern boss)
    {
        // 재배치 점프 중(하늘)에는 시작하지 않고 착지를 기다림, 진행 중 점프가 시작되면 그 자리에서 중단
        BossReposition repo = boss.GetComponent<BossReposition>();
        bool Airborne() => repo != null && repo.IsBossFalling;
        while (boss.isBossLive && Airborne()) yield return null;
        boss.holdStill = true;
        CurrentAngle = 0f;   // 지난 실행 각도가 남지 않게 (Claude 검토 수정)
        Rigidbody2D rb = boss.GetComponent<Rigidbody2D>();
        DayNightCycle cycle = FindObjectOfType<DayNightCycle>();
        Vector2 center = cycle != null ? (Vector2)cycle.MapCenter : Vector2.zero;
        float t = 0f;
        if (repo != null)
        {
            // 맵 중앙으로 점프 → 착지(착지 돌 발사 없음)한 뒤 불길. 패턴이 끝날 때까지 제자리
            yield return StartCoroutine(repo.RunJumpTo(center, false));
            if (!boss.isBossLive) { boss.holdStill = false; yield break; }
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            // 재배치 컴포넌트가 없으면 spinJumpTime 동안 미끄러지듯 이동
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Jump);
            Vector2 start = rb.position;
            while (t < spinJumpTime && boss.isBossLive) { t += TimeStop.Boss.deltaTime; rb.MovePosition(Vector2.Lerp(start, center, Mathf.Clamp01(t / Mathf.Max(.01f, spinJumpTime)))); yield return null; }
            using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(center, 5f);
        }
        center = rb.position;   // 실제 착지 지점 기준으로 불길
        beamLength = spinLength;
        if (spinReachMapEdge && OffscreenSpawn.TryGetMapRect(out Rect map))
        {
            float far = 0f;
            foreach (Vector2 c in new[] { new Vector2(map.xMin, map.yMin), new Vector2(map.xMax, map.yMin), new Vector2(map.xMin, map.yMax), new Vector2(map.xMax, map.yMax) })
                far = Mathf.Max(far, Vector2.Distance(center, c));
            beamLength = Mathf.Max(spinLength, far + spinEdgeMargin);
        }
        LastBeamLength = beamLength;
        // 예고: 갈래마다 케스킹 돌진과 같은 화살표 줄 (보스 중심에서 맵 끝까지)
        float step = 360f / Mathf.Max(1, spinArmCount);
        SpriteRenderer body = boss.GetComponent<SpriteRenderer>();
        for (int i = 0; i < spinArmCount; i++)
        {
            float a = i * step * Mathf.Deg2Rad;
            BossWarnLine.Create(center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), beamLength, spinBeamWidth, spinPrepTime, body).AvoidBody(boss.transform, boss.warnBodyHalf, boss.warnBodyGap);
        }
        t = 0f;
        boss.SlamAt(spinPrepTime, spinSlamHeight, () => SlamHit(boss));   // 불길이 켜지는 순간에 맞춰 땅을 찍음
        while (t < spinPrepTime && boss.isBossLive && !Airborne()) { boss.LoopPose(boss.dashPawFrom, boss.dashPawTo, spinPawFps); t += TimeStop.Boss.deltaTime; yield return null; }
        if (Airborne()) { boss.holdStill = false; AirAbortCount++; yield break; }
        float duration = Mathf.Abs(spinAngle) / Mathf.Max(.01f, SpinDegPerSec);
        BossFlameLine[] beams = new BossFlameLine[spinArmCount];
        BossFxArt flameArt = boss.GetComponent<BossFxArt>();
        for (int i = 0; i < beams.Length; i++)
        {
            float a = i * step * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float gap = Mathf.Min(spinCenterGap, beamLength * 0.8f);
            beams[i] = BossFlameLine.Create(flameArt, center + dir * gap, center + dir * beamLength, spinBeamWidth, duration, boss, spinFireColor);
            if (beams[i] != null) lines.Add(beams[i].gameObject);
        }
        AudioManager.instance.PlaySfxPriority(AudioManager.Sfx.Anj_FireShoot); // 예고가 끝나고 불길이 실제로 켜질 때 한 번 재생
        t = 0f; float nextHit = 0f, nextWave = spinWaveInterval;
        bool airAbort = false;
        while (t < duration && boss.isBossLive)
        {
            if (Airborne()) { airAbort = true; break; }
            t += TimeStop.Boss.deltaTime; CurrentAngle = spinAngle * Mathf.Clamp01(t / Mathf.Max(.01f, duration));
            boss.RoarWalk(spinWalkFps);                      // 가만히 서서 눈만 깜빡이지 않게: 포효한 채 발을 옮김
            boss.LeanTo(new Vector2(Mathf.Cos(CurrentAngle * Mathf.Deg2Rad), 0f) * spinSway);
            if (t >= nextWave) { nextWave += spinWaveInterval; using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossRoarWave(boss.transform.position + Vector3.down * 2.5f, spinWaveSize); }
            for (int i=0;i<beams.Length;i++) SetBeam(beams[i], center, i*step + CurrentAngle);
            if (TimeStop.Boss.time >= nextHit && PlayerOnBeam(center, CurrentAngle)) { if (BossPattern.HitPlayer(spinDamage, spinHitCooldown)) nextHit = TimeStop.Boss.time + spinHitCooldown; }
            yield return null;
        }
        foreach (var beam in beams) if (beam != null) { lines.Remove(beam.gameObject); Destroy(beam.gameObject); }
        boss.holdStill = false;
        if (airAbort) { AirAbortCount++; yield break; }
        if (repo != null) repo.HoldAfterDash();   // 중앙으로 옮겨 멀어져도 바로 도약하지 않게
    }
    private void SlamHit(BossPattern boss)
    {
        Vector3 feet = boss.transform.position + Vector3.down * 2.5f;
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossRoarWave(feet, spinWaveSize);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(boss.Feet, 1.6f, true);
        CameraShake.Play(spinSlamShake, 0.25f);
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
    }
    private void SetBeam(BossFlameLine fire, Vector2 center, float angle) { if (fire == null) return; Vector2 dir = new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad), Mathf.Sin(angle*Mathf.Deg2Rad)); float gap = Mathf.Min(spinCenterGap, beamLength * 0.8f); fire.SetLine(center + dir * gap, center + dir * beamLength); }
    private bool PlayerOnBeam(Vector2 center, float angle)
    {
        Vector2 p = BossFireTrailPattern.PlayerPoint();
        float step = 360f / Mathf.Max(1, spinArmCount);
        float gap = Mathf.Min(spinCenterGap, beamLength * 0.8f);
        for (int i=0;i<spinArmCount;i++) { float a=(angle+i*step)*Mathf.Deg2Rad; Vector2 d=new Vector2(Mathf.Cos(a),Mathf.Sin(a)); if (BossLaserPattern.InLine(p, center + d * gap, d, beamLength - gap, spinBeamWidth*.5f)) return true; }
        return false;
    }
}
