using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '중앙 회전 불길'
public class BossSpinFlamePattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float spinJumpTime = 1f; // 중앙 도약 시간
    [Min(0f)] public float spinPrepTime = 1.2f; // 불길 예고 시간
    public float spinAngle = 360f; // 회전 각도
    [Min(0f)] public float spinDuration = 8f; // 한 줄 회전 시간
    [Min(0f)] public float spinDurationTwoBeams = 13f; // 두 줄 회전 시간
    [Range(1, 2)] public int spinBeamCount = 1; // 회전 불길 수
    [Min(.05f)] public float spinBeamWidth = 1.2f; // 판정·그림 폭
    [Min(1f)] public float spinLength = 40f; // 불길 길이
    [Min(0f)] public float spinDamage = 20f; // 불길 피해 임시 값
    [Min(.01f)] public float spinHitCooldown = .5f; // 같은 플레이어 재피격 간격
    public Color spinWarnColor = new Color(1f, .2f, .1f, .45f); // 예고선 색
    public Color spinFireColor = new Color(1f, .45f, .05f, .8f); // 불길 색
    private static readonly List<GameObject> lines = new List<GameObject>();
    private static readonly List<BossSpinFlamePattern> owners = new List<BossSpinFlamePattern>();
    public static int ActiveCount { get { lines.RemoveAll(x => x == null); return lines.Count; } }
    public static float CurrentAngle { get; private set; }
    public string PatternName => "중앙 회전 불길";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) o.StopAllCoroutines(); foreach (var l in lines) if (l != null) Destroy(l); lines.Clear(); }
    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        CurrentAngle = 0f;   // 지난 실행 각도가 남지 않게 (Claude 검토 수정)
        Rigidbody2D rb = boss.GetComponent<Rigidbody2D>();
        DayNightCycle cycle = FindObjectOfType<DayNightCycle>();
        Vector2 center = cycle != null ? (Vector2)cycle.MapCenter : Vector2.zero;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Jump);
        SpriteFx.GroundBurst(boss.transform.position + Vector3.down * 2f, 5f);
        float t = 0f; Vector2 start = rb.position;
        while (t < spinJumpTime && boss.isBossLive) { t += Time.deltaTime; rb.MovePosition(Vector2.Lerp(start, center, Mathf.Clamp01(t / Mathf.Max(.01f, spinJumpTime)))); yield return null; }
        SpriteFx.BossDustBurst(center, 5f);
        LineRenderer[] beams = new LineRenderer[spinBeamCount];
        for (int i = 0; i < beams.Length; i++) { beams[i] = BossLaserPattern.NewLine("BossSpin_Warning", spinWarnColor, spinBeamWidth, boss); if (beams[i] != null) lines.Add(beams[i].gameObject); }
        t = 0f;
        while (t < spinPrepTime && boss.isBossLive) { t += Time.deltaTime; for (int i=0;i<beams.Length;i++) SetBeam(beams[i], center, i*180f); yield return null; }
        float duration = spinBeamCount == 2 ? spinDurationTwoBeams : spinDuration;
        t = 0f; float nextHit = 0f;
        while (t < duration && boss.isBossLive)
        {
            t += Time.deltaTime; CurrentAngle = spinAngle * Mathf.Clamp01(t / Mathf.Max(.01f, duration));
            for (int i=0;i<beams.Length;i++) { if (beams[i] != null) { beams[i].startColor = beams[i].endColor = spinFireColor; SetBeam(beams[i], center, i*180f + CurrentAngle); } }
            if (Time.time >= nextHit && PlayerOnBeam(center, CurrentAngle)) { if (BossPattern.HitPlayer(spinDamage)) nextHit = Time.time + spinHitCooldown; }
            yield return null;
        }
        foreach (var beam in beams) if (beam != null) { lines.Remove(beam.gameObject); Destroy(beam.gameObject); }
        boss.holdStill = false;
    }
    private void SetBeam(LineRenderer lr, Vector2 center, float angle) { if (lr == null) return; Vector2 dir = new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad), Mathf.Sin(angle*Mathf.Deg2Rad)); BossLaserPattern.SetLine(lr, center, dir, spinLength); }
    private bool PlayerOnBeam(Vector2 center, float angle)
    {
        Vector2 p = BossFireTrailPattern.PlayerPoint();
        for (int i=0;i<spinBeamCount;i++) { float a=(angle+i*180f)*Mathf.Deg2Rad; Vector2 d=new Vector2(Mathf.Cos(a),Mathf.Sin(a)); if (BossLaserPattern.InLine(p, center, d, spinLength, spinBeamWidth*.5f)) return true; }
        return false;
    }
}
