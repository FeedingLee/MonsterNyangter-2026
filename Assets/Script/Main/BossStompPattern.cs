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
    [Range(0f, 1f)] public float stompAimRatio = 0.4f; // 플레이어가 가는 쪽을 노려 찍는 비율 (나머지는 플레이어 둘레에 찍어 도망갈 길을 막음)
    [Min(0f)] public float stompAimLead = 0.25f;       // 노릴 때 플레이어 이동을 미리 읽는 정도 (1 = 폭발 순간의 예상 위치, 0 = 지금 발밑)
    [Min(0f)] public float stompAimSpread = 0.5f;      // 노릴 때 흩어지는 거리 (월드)
    public Vector2 stompNearRange = new Vector2(1.6f, 5f); // 둘레에 찍을 때 플레이어와의 거리 범위 (월드)
    [Min(0f)] public float stompScreenMargin = 1.5f;   // 발자국: 생성 순간 화면 가장자리에서 안쪽으로 둘 여백 (월드)
    [Range(0.1f, 1f)] public float stompHeightRatio = 1f; // 판정 세로 반경 비율 (1 = 예고 고리와 같은 원)
    [Range(0.1f, 1f)] public float stompRingFill = 0.52f; // 예고 그림 칸 가로폭 중 고리 선 지름의 비율 (Range_effect_3: 132/256px). 고리 선이 판정 범위가 되게 그림 크기를 정함
    [Range(0f, 1f)] public float stompFillAlpha = 0.3f; // 예고 동안 고리 안에서 차오르는 붉은 바탕 진하기 (다 차면 폭발)
    public Color stompFillColor = new Color(1f, 0.22f, 0.15f, 1f); // 차오르는 바탕 색
    [Min(1)] public int stompSlamEvery = 3;             // 발자국 몇 개마다 보스가 뛰어올라 땅을 찍는지 (0.3초 x 3 = 0.9초마다)
    [Min(0f)] public float stompSlamHeight = 0.9f;      // 뛰어오르는 높이 (월드)
    [Min(0f)] public float stompSlamShake = 0.16f;      // 땅을 찍을 때 화면 흔들림 세기
    [Min(0.1f)] public float stompWaveSize = 6f;        // 보스 발밑 파동 크기 (월드)
    [Min(0f)] public float stompRingFadeTime = 0.2f;   // 폭발 뒤 예고 고리가 사라지는 시간 (바로 지우면 폭발과 끊겨 보임)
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
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(Feet(boss), 1.2f);
        float roar = 0f;
        while (roar < stompRoarTime && boss.isBossLive)
        {
            roar += TimeStop.Boss.deltaTime;
            if (hold) boss.ShowPose(5f);                     // 귀를 세우며 포효 (사이 그림을 지나 자세를 잡음)
            yield return null;
        }
        int count = Random.Range(Mathf.Min(stompCountMin, stompCountMax), Mathf.Max(stompCountMin, stompCountMax) + 1);
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            // 몸 전체로 뛰어올라 땅을 찍고(stompSlamEvery개마다), 그 울림으로 발자국이 이어서 터짐
            // (제자리에서 빠르게 발을 구르면 떼쓰는 것처럼, 머리만 움직이면 입을 여닫는 것처럼 보임)
            int every = Mathf.Max(1, stompSlamEvery);
            if (hold && i % every == 0 && i + every < count) boss.SlamAt(stompSpawnInterval * every, stompSlamHeight, () => SlamHit(boss));
            using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(Feet(boss) + Vector3.right * (i % 2 == 0 ? -1.2f : 1.2f), 1.2f, i % 2 == 1);
            CameraShake.Play(stompStepShake, 0.1f);
            if (!hold && i % 2 == 0) AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
            StartCoroutine(Stomp(NextPoint(), boss));
            float wait = 0f;
            while (i + 1 < count && wait < stompSpawnInterval && boss.isBossLive)
            {
                wait += TimeStop.Boss.deltaTime;
                if (hold) boss.ShowPose(i < every ? 5f : 0f);   // 첫 찍기 전까지는 포효 자세, 그 뒤로는 머리를 낮춘 자세
                yield return null;
            }
        }
        float tail = 0f;
        while (tail < stompDelay && boss.isBossLive)
        {
            tail += TimeStop.Boss.deltaTime;
            // 자세 지정을 멈추면 보스가 알아서 서 있는 그림까지 되돌아감
            yield return null;
        }
        if (hold) boss.holdStill = false;
    }
    // 땅을 찍는 순간: 파동 + 먼지 + 흔들림 + 쿵 소리
    private void SlamHit(BossPattern boss)
    {
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossRoarWave(Feet(boss), stompWaveSize);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(Feet(boss), 1.2f);
        CameraShake.Play(stompSlamShake, 0.18f);
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
    }
    private IEnumerator Stomp(Vector2 point, BossPattern boss)
    {
        BossFireTrailPattern art = boss.GetComponent<BossFireTrailPattern>();
        Sprite[] warnFrames = art != null && art.stompWarningFrames != null && art.stompWarningFrames.Length > 0 ? art.stompWarningFrames : (art != null ? art.warningFrames : null);
        // 예고: 고리 선이 판정 범위. 고리 안에서 붉은 바탕이 차오르다가 다 차는 순간 폭발 (언제 터지는지 보이게)
        warnFrames = SpriteFx.Recut(warnFrames);
        float ringSize = stompRadius * 2f / Mathf.Max(0.1f, stompRingFill);
        GameObject warning = warnFrames != null && warnFrames.Length > 0 ? SpriteFx.Play(warnFrames, point, ringSize, warnFrames.Length / Mathf.Max(.05f, stompDelay), null, false, stompRingFadeTime, SpriteFx.Ground) : null;
        SpriteRenderer fill = null;
        if (warning != null)
        {
            TimeStop.Follow(warning, TimeStop.Boss);
            marks.Add(warning);                              // 고리는 폭발 뒤 서서히 사라지고 스스로 지워짐
            BossDepthSort.Attach(warning, true);             // 보스와 겹치면 보스 아래에
            SpriteRenderer ring = warning.GetComponent<SpriteRenderer>();
            fill = new GameObject("BossStomp_Fill").AddComponent<SpriteRenderer>();
            fill.sprite = FillSprite;
            fill.sharedMaterial = ring.sharedMaterial;
            fill.sortingLayerID = ring.sortingLayerID;
            fill.sortingOrder = ring.sortingOrder - 1;
            fill.transform.position = point;
            marks.Add(fill.gameObject);
            BossDepthSort.Attach(fill.gameObject, true);
        }
        float wait = 0f;
        while (wait < stompDelay && boss.isBossLive)
        {
            wait += TimeStop.Boss.deltaTime;
            if (fill != null)
            {
                float k = Mathf.Clamp01(wait / Mathf.Max(0.01f, stompDelay));
                float d = stompRadius * 2f * Mathf.Lerp(0.2f, 1f, k) / Mathf.Max(0.0001f, fill.sprite.bounds.size.x);
                fill.transform.localScale = new Vector3(d, d * stompHeightRatio, 1f);
                fill.color = new Color(stompFillColor.r, stompFillColor.g, stompFillColor.b, stompFillAlpha * Mathf.Lerp(0.5f, 1f, k));
            }
            yield return null;
        }
        if (fill != null) { marks.Remove(fill.gameObject); Destroy(fill.gameObject); }
        if (!boss.isBossLive) yield break;
        SynergyAwakening.ShockRing(point, stompRadius * 3.2f, 0.3f);   // 찍히는 순간 퍼지는 충격 고리
        // 폭발: boss1_footprint 터짐(세로로 솟음) + 바닥 금 + 흙먼지. 그림이 없으면 추적 불폭발 폭발 그림
        BossFxArt fx = boss.GetComponent<BossFxArt>();
        float size = stompRadius * 2f * stompArtSizeMul;
        if (fx != null && fx.footprintBurst != null && fx.footprintBurst.Length > 0 && fx.footprintBurst[0] != null)
        {
            AddMark(SpriteFx.Play(SpriteFx.Soften(fx.footprintCrack), point, size, fx.footprintFps * 0.5f, null, false, 0.3f, -1), true, 0f);
            AddMark(SpriteFx.Play(SpriteFx.Soften(fx.footprintDust), point, size, fx.footprintFps, null, false, 0.1f, 3), false, 0f);
            AddMark(SpriteFx.Play(SpriteFx.Soften(fx.footprintBurst), point + Vector2.up * size * 0.25f, size, fx.footprintFps, null, false, 0.05f, 4), false, -size * 0.25f);
        }
        else if (art != null && art.explosionFrames != null && art.explosionFrames.Length > 0)
            AddMark(SpriteFx.Play(art.explosionFrames, point, stompRadius * 2f * art.explosionSizeMul, 14f, null, false, .05f, 4));
        if (InMark(BossFireTrailPattern.PlayerPoint(), point, art)) BossPattern.HitPlayer(stompDamage);
    }

    // 예고 그림(바닥 원근 타원, 가로 반경 stompRadius x 세로 비율)과 같은 타원 판정 (Claude 검토 수정)
    private bool InMark(Vector2 p, Vector2 c, BossFireTrailPattern art)
    {
        float ry = stompRadius * stompHeightRatio;
        float dx = (p.x - c.x) / Mathf.Max(0.0001f, stompRadius), dy = (p.y - c.y) / Mathf.Max(0.0001f, ry);
        return dx * dx + dy * dy <= 1f;
    }
    private static void AddMark(GameObject go) { if (go != null) marks.Add(go); TimeStop.Follow(go, TimeStop.Boss); }
    // 보스와 겹칠 때 앞뒤 정렬까지 (flat: 바닥에 깔린 그림, baseOffset: 그림이 땅에 닿는 높이)
    private static void AddMark(GameObject go, bool flat, float baseOffset) { AddMark(go); BossDepthSort.Attach(go, flat, baseOffset); }
    private static Vector3 Feet(BossPattern boss) => boss.transform.position + new Vector3(0f, -2.5f, 0f);

    // 무작위 발자국 지점: 지금 화면(메인 카메라)에서 여백 안쪽, 맵 사각형이 있으면 그 안과 겹치는 곳
    public static bool LastPointOnScreen { get; private set; } = true;   // 확인용: 마지막 무작위 지점이 화면 안이었는지
    public static int RandomCount, RandomOnScreen;                       // 확인용: 무작위 지점 수 / 그중 화면 안
    public static int AimedCount, NearCount;                             // 확인용: 노려 찍은 수 / 둘레에 찍은 수
    private static Sprite fillSprite;
    private static Sprite FillSprite { get { if (fillSprite == null) fillSprite = UiCircleSprite.Create(); return fillSprite; } }

    // 다음 발자국 지점: 일부는 플레이어가 가는 쪽을 노리고, 나머지는 플레이어 둘레에 찍어 도망갈 길을 좁힘 (가만히 서 있으면 맞음)
    private Vector2 NextPoint()
    {
        Vector2 feet = BossFireTrailPattern.PlayerPoint();
        Player player = GameManager.instance.player;
        Vector2 p;
        if (Random.value < stompAimRatio)
        {
            Vector2 move = player.inputVec.sqrMagnitude > 0.01f ? player.inputVec.normalized * player.speed : Vector2.zero;
            p = feet + move * (stompDelay * stompAimLead) + Random.insideUnitCircle * stompAimSpread;
            AimedCount++;
        }
        else
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            float d = Random.Range(Mathf.Min(stompNearRange.x, stompNearRange.y), Mathf.Max(stompNearRange.x, stompNearRange.y));
            p = feet + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            NearCount++;
        }
        return ClampToView(p);
    }

    // 화면(여백 안쪽)과 맵 사각형 안으로
    private Vector2 ClampToView(Vector2 p)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return p;
        float h = Mathf.Max(0f, cam.orthographicSize - stompScreenMargin), w = Mathf.Max(0f, cam.orthographicSize * cam.aspect - stompScreenMargin);
        Vector2 c = cam.transform.position;
        Rect view = Rect.MinMaxRect(c.x - w, c.y - h, c.x + w, c.y + h);
        if (OffscreenSpawn.TryGetMapRect(out Rect map))
        {
            Rect both = Rect.MinMaxRect(Mathf.Max(view.xMin, map.xMin), Mathf.Max(view.yMin, map.yMin), Mathf.Min(view.xMax, map.xMax), Mathf.Min(view.yMax, map.yMax));
            if (both.width > 0f && both.height > 0f) view = both;
        }
        p = new Vector2(Mathf.Clamp(p.x, view.xMin, view.xMax), Mathf.Clamp(p.y, view.yMin, view.yMax));
        Vector3 vp = cam.WorldToViewportPoint(p);
        LastPointOnScreen = vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
        RandomCount++; if (LastPointOnScreen) RandomOnScreen++;
        return p;
    }

    private static IEnumerator Wait(float time, BossPattern boss) { float t = 0f; while (t < time && boss.isBossLive) { t += TimeStop.Boss.deltaTime; yield return null; } }
}
