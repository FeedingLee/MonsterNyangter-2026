using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '연속 발자국 찍기'
public class BossStompPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int stompCountMin = 12; // 발자국 최소 수
    [Min(1)] public int stompCountMax = 16; // 발자국 최대 수
    [Min(0f)] public float stompSpawnInterval = 0.15f; // 예고 생성 간격
    [Range(0f, 1f)] public float stompTrackRatio = 0.5f; // 플레이어 추적 비율
    [Min(0f)] public float stompDelay = 0.6f; // 예고 뒤 폭발 지연
    [Min(0.1f)] public float stompRadius = 1.2f; // 판정 반경과 예고 원 반경
    [Min(0f)] public float stompDamage = 15f; // 폭발 피해 임시 값
    private static readonly List<GameObject> marks = new List<GameObject>();
    private static readonly List<BossStompPattern> owners = new List<BossStompPattern>();
    public static int ActiveCount { get { marks.RemoveAll(x => x == null); return marks.Count; } }
    public string PatternName => "연속 발자국 찍기";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) o.StopAllCoroutines(); foreach (var m in marks) if (m != null) Destroy(m); marks.Clear(); }
    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        int count = Random.Range(Mathf.Min(stompCountMin, stompCountMax), Mathf.Max(stompCountMin, stompCountMax) + 1);
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            Vector2 point;
            if (Random.value < stompTrackRatio) point = BossFireTrailPattern.PlayerPoint();
            else if (OffscreenSpawn.TryGetMapRect(out Rect map)) point = new Vector2(Random.Range(map.xMin, map.xMax), Random.Range(map.yMin, map.yMax));
            else point = BossFireTrailPattern.PlayerPoint();
            StartCoroutine(Stomp(point, boss));
            if (i + 1 < count) yield return Wait(stompSpawnInterval, boss);
        }
        yield return Wait(stompDelay, boss);
        boss.holdStill = false;
    }
    private IEnumerator Stomp(Vector2 point, BossPattern boss)
    {
        BossFireTrailPattern art = boss.GetComponent<BossFireTrailPattern>();
        GameObject warning = art != null && art.warningFrames != null && art.warningFrames.Length > 0 ? SpriteFx.Play(art.warningFrames, point, stompRadius * 2f / Mathf.Max(.05f, art.warningRingFill), art.warningFrames.Length / Mathf.Max(.05f, stompDelay), null, false, 0f, -1) : null;
        if (warning != null) marks.Add(warning);
        yield return Wait(stompDelay, boss);
        if (warning != null) { marks.Remove(warning); Destroy(warning); }
        if (!boss.isBossLive) yield break;
        GameObject explosion = art != null && art.explosionFrames != null && art.explosionFrames.Length > 0 ? SpriteFx.Play(art.explosionFrames, point, stompRadius * 2f * art.explosionSizeMul, 14f, null, false, .05f, 4) : null;
        if (explosion != null) marks.Add(explosion);
        if (InMark(BossFireTrailPattern.PlayerPoint(), point, art)) BossPattern.HitPlayer(stompDamage);
    }

    // 예고 그림(바닥 원근 타원, 가로 반경 stompRadius x 세로 비율)과 같은 타원 판정 (Claude 검토 수정)
    private bool InMark(Vector2 p, Vector2 c, BossFireTrailPattern art)
    {
        float ry = stompRadius * (art != null ? art.fireTrailHeightRatio : 1f);
        float dx = (p.x - c.x) / Mathf.Max(0.0001f, stompRadius), dy = (p.y - c.y) / Mathf.Max(0.0001f, ry);
        return dx * dx + dy * dy <= 1f;
    }
    private static IEnumerator Wait(float time, BossPattern boss) { float t = 0f; while (t < time && boss.isBossLive) { t += Time.deltaTime; yield return null; } }
}
