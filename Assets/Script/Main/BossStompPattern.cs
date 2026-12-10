using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 대형급 패턴 '연속 발자국 찍기'
public class BossStompPattern : MonoBehaviour, IBossPattern
{
    [Min(1)] public int stompCountMin = 12; // 발자국 최소 수
    [Min(1)] public int stompCountMax = 16; // 발자국 최대 수
    [Range(0f, 1f)] public float stompComboChance = 0.5f; // 광폭화(2페이즈)에서 화염의 벽 2·중앙 회전 불길·추적 불폭발과 동시 발동할 확률 (사용자 지시 50%)
    [Min(0f)] public float stompComboDelay = 0.2f;  // 동시 발동 때 상대 패턴 시작 뒤 기다리는 시간 (회전 불길은 점프 착지까지 추가로 기다림)
    [Min(0f)] public float stompRoarTime = 0.8f; // 시작 포효 시간 (외침·흔들림, 이 동안 발자국 없음)
    [Min(0f)] public float stompSpawnInterval = 0.3f; // 예고 생성 간격 (= 보스가 땅을 한 번 구르는 간격)
    [Min(0f)] public float stompStepShake = 0.08f; // 땅 구를 때 화면 흔들림 세기
    [Range(0f, 1f)] public float stompTrackRatio = 0f; // 플레이어 발밑에 찍는 비율 (0 = 전부 화면 안 무작위, 사용자 결정)
    [Min(0f)] public float stompScreenMargin = 1.5f;   // 무작위 발자국: 생성 순간 화면 가장자리에서 안쪽으로 둘 여백 (월드)
    [Min(0f)] public float stompDelay = 0.6f; // 예고 뒤 폭발 지연
    [Min(0.1f)] public float stompRadius = 1.2f; // 판정 반경과 예고 원 반경
    [Min(0f)] public float stompDamage = 15f; // 폭발 피해 임시 값
    [Min(0.1f)] public float stompArtSizeMul = 1.6f; // 발자국 폭발 그림 가로 = 판정 지름 x 배율 (칸 여백 포함)
    private static readonly List<GameObject> marks = new List<GameObject>();
    private static readonly List<BossStompPattern> owners = new List<BossStompPattern>();
    public static int ActiveCount { get { marks.RemoveAll(x => x == null); return marks.Count; } }
    public string PatternName => "연속 발자국 찍기";
    public BossPatternTier Tier => BossPatternTier.Big;
    private void OnEnable() { if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }
    public static void ClearAll() { foreach (var o in owners) if (o != null) o.StopAllCoroutines(); foreach (var m in marks) if (m != null) Destroy(m); marks.Clear(); }
    public IEnumerator Run(BossPattern boss) { return Body(boss, true); }

    // 광폭화 동시 발동: 다른 패턴과 함께 돌므로 보스 정지(holdStill)를 건드리지 않음. 재배치 점프(하늘) 중이면 착지 뒤 시작
    public static int ComboCount;   // 확인용: 동시 발동 횟수
    public void StartCombo(BossPattern boss) { ComboCount++; StartCoroutine(Combo(boss)); }
    private IEnumerator Combo(BossPattern boss)
    {
        BossReposition repo = boss.GetComponent<BossReposition>();
        yield return Wait(stompComboDelay, boss);
        while (boss.isBossLive && repo != null && repo.IsBossFalling) yield return null;
        if (boss.isBossLive) yield return Body(boss, false);
    }

    private IEnumerator Body(BossPattern boss, bool hold)
    {
        if (hold) boss.holdStill = true;
        Animator anim = boss.GetComponent<Animator>();
        // 제자리 포효 (전용 그림 없음: 발사 애니 + 외침 + 흔들림)
        anim.SetTrigger("BossFire");
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling);
        CameraShake.Play(0.2f, 0.35f);
        SpriteFx.BossDustBurst(Feet(boss), 1.2f);
        yield return Wait(stompRoarTime, boss);
        int count = Random.Range(Mathf.Min(stompCountMin, stompCountMax), Mathf.Max(stompCountMin, stompCountMax) + 1);
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            // 땅 구르기: 발밑 먼지 + 약한 흔들림 + 쿵 소리 (발을 번갈아 구르듯 좌우로)
            anim.SetTrigger("BossFire");
            SpriteFx.BossStepDust(Feet(boss) + Vector3.right * (i % 2 == 0 ? -1.2f : 1.2f), 1.2f, i % 2 == 1);
            CameraShake.Play(stompStepShake, 0.1f);
            if (i % 2 == 0) AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
            Vector2 point;
            if (Random.value < stompTrackRatio) point = BossFireTrailPattern.PlayerPoint();
            else point = ScreenPoint();
            StartCoroutine(Stomp(point, boss));
            if (i + 1 < count) yield return Wait(stompSpawnInterval, boss);
        }
        yield return Wait(stompDelay, boss);
        if (hold) boss.holdStill = false;
    }
    private IEnumerator Stomp(Vector2 point, BossPattern boss)
    {
        BossFireTrailPattern art = boss.GetComponent<BossFireTrailPattern>();
        Sprite[] warnFrames = art != null && art.stompWarningFrames != null && art.stompWarningFrames.Length > 0 ? art.stompWarningFrames : (art != null ? art.warningFrames : null);
        GameObject warning = warnFrames != null && warnFrames.Length > 0 ? SpriteFx.Play(warnFrames, point, stompRadius * 2f, warnFrames.Length / Mathf.Max(.05f, stompDelay), null, false, 0f, SpriteFx.Ground) : null;
        if (warning != null) marks.Add(warning);
        yield return Wait(stompDelay, boss);
        if (warning != null) { marks.Remove(warning); Destroy(warning); }
        if (!boss.isBossLive) yield break;
        // 폭발: boss1_footprint 터짐(세로로 솟음) + 바닥 금 + 흙먼지. 그림이 없으면 추적 불폭발 폭발 그림
        BossFxArt fx = boss.GetComponent<BossFxArt>();
        float size = stompRadius * 2f * stompArtSizeMul;
        if (fx != null && fx.footprintBurst != null && fx.footprintBurst.Length > 0 && fx.footprintBurst[0] != null)
        {
            AddMark(SpriteFx.Play(fx.footprintCrack, point, size, fx.footprintFps * 0.5f, null, false, 0.3f, -1));
            AddMark(SpriteFx.Play(fx.footprintDust, point, size, fx.footprintFps, null, false, 0.1f, 3));
            AddMark(SpriteFx.Play(fx.footprintBurst, point + Vector2.up * size * 0.25f, size, fx.footprintFps, null, false, 0.05f, 4));
        }
        else if (art != null && art.explosionFrames != null && art.explosionFrames.Length > 0)
            AddMark(SpriteFx.Play(art.explosionFrames, point, stompRadius * 2f * art.explosionSizeMul, 14f, null, false, .05f, 4));
        if (InMark(BossFireTrailPattern.PlayerPoint(), point, art)) BossPattern.HitPlayer(stompDamage);
    }

    // 예고 그림(바닥 원근 타원, 가로 반경 stompRadius x 세로 비율)과 같은 타원 판정 (Claude 검토 수정)
    private bool InMark(Vector2 p, Vector2 c, BossFireTrailPattern art)
    {
        float ry = stompRadius * (art != null ? art.fireTrailHeightRatio : 1f);
        float dx = (p.x - c.x) / Mathf.Max(0.0001f, stompRadius), dy = (p.y - c.y) / Mathf.Max(0.0001f, ry);
        return dx * dx + dy * dy <= 1f;
    }
    private static void AddMark(GameObject go) { if (go != null) marks.Add(go); }
    private static Vector3 Feet(BossPattern boss) => boss.transform.position + new Vector3(0f, -2.5f, 0f);

    // 무작위 발자국 지점: 지금 화면(메인 카메라)에서 여백 안쪽, 맵 사각형이 있으면 그 안과 겹치는 곳
    public static bool LastPointOnScreen { get; private set; } = true;   // 확인용: 마지막 무작위 지점이 화면 안이었는지
    public static int RandomCount, RandomOnScreen;                       // 확인용: 무작위 지점 수 / 그중 화면 안
    private Vector2 ScreenPoint()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return BossFireTrailPattern.PlayerPoint();
        float h = Mathf.Max(0f, cam.orthographicSize - stompScreenMargin), w = Mathf.Max(0f, cam.orthographicSize * cam.aspect - stompScreenMargin);
        Vector2 c = cam.transform.position;
        Rect view = Rect.MinMaxRect(c.x - w, c.y - h, c.x + w, c.y + h);
        if (OffscreenSpawn.TryGetMapRect(out Rect map))
        {
            Rect both = Rect.MinMaxRect(Mathf.Max(view.xMin, map.xMin), Mathf.Max(view.yMin, map.yMin), Mathf.Min(view.xMax, map.xMax), Mathf.Min(view.yMax, map.yMax));
            if (both.width > 0f && both.height > 0f) view = both;
        }
        Vector2 p = new Vector2(Random.Range(view.xMin, view.xMax), Random.Range(view.yMin, view.yMax));
        Vector3 vp = cam.WorldToViewportPoint(p);
        LastPointOnScreen = vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
        RandomCount++; if (LastPointOnScreen) RandomOnScreen++;
        return p;
    }
    private static IEnumerator Wait(float time, BossPattern boss) { float t = 0f; while (t < time && boss.isBossLive) { t += Time.deltaTime; yield return null; } }
}
