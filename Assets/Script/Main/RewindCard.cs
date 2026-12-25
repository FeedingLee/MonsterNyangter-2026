using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 되감기: 쓰러지는 순간 사망 대신 3초 전 위치·체력으로 되돌아감 (한 판에 1회, 쓰면 카드가 사라지고 다시 나오지 않음)
// - 가로채는 곳은 Player.Die 한 곳. 기지 함락·포기하기는 BlockRescue로 제외
// - 되돌리는 것은 플레이어의 위치와 체력뿐 (레벨·무기·카드·쿨타임·몬스터는 그대로)
// - 「세탁 중!」에는 ExtraCards.Level이 0이라 발동하지 않고 그대로 쓰러지며, 카드는 남음
// - 수치는 GimmickCatalog '16. 되감기'
public class RewindCard : MonoBehaviour
{
    private struct Sample
    {
        public float time;                                   // 게임이 진행된 시간 (레벨업·일시정지 제외)
        public Vector2 position;
        public float health;
    }

    private static RewindCard instance;
    private static readonly List<Sample> history = new List<Sample>();   // 오래된 것부터
    private static float clock;
    private static float nextSample;
    private static bool lastNight;
    private static bool blocked;
    private static float invincibleEnd;

    public static bool Playing { get; private set; }         // 거꾸로 되짚어 가는 중 (조작 불가·무적)
    public static bool Invincible => Playing || Time.time < invincibleEnd;
    public static bool Used { get; private set; }            // 이번 판에 썼는지
    public static int UseCount { get; private set; }         // 지금까지 발동한 수 (욕심쟁이의 가방 피격 판정, 확인용)
    public static int SampleCount => history.Count;          // 확인용

    // 새 판·테스트 모드 기믹 초기화
    public static void ResetRun()
    {
        Stop();
        history.Clear();
        clock = 0f;
        nextSample = 0f;
        blocked = false;
        invincibleEnd = 0f;
        Used = false;
    }

    // 기지 함락·포기하기: 이번 사망은 되감지 않음 (체력을 0으로 만들기 직전에 부름)
    public static void BlockRescue() { blocked = true; }

    // 사망 처리 직전. true면 쓰러지지 않음
    public static bool TryIntercept(Player player)
    {
        GameManager gm = GameManager.instance;
        if (blocked || instance == null || ExtraCards.Level(ItemData.ItemType.Rewind) <= 0)
            return false;
        if (!gm.isLive)
            return true;                                     // 같은 순간 레벨업 창 등이 열렸으면 닫힌 뒤에 되감음

        instance.Begin(gm, player);
        return true;
    }

    private Player player;
    private readonly List<Vector2> path = new List<Vector2>();   // 지금 위치 → 3초 전 위치
    private float playTime;
    private float nextGhost;
    private RewindFx fx;                                     // 시계·빛줄기 연출
    private float grayLeft;                                  // 끝난 뒤 회색이 풀리는 남은 시간

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;
        instance = null;
        Playing = false;
    }

    private void Begin(GameManager gm, Player target)
    {
        TimeStop.ReleaseNow();                               // 시간 정지 중이었으면 쌓인 피해를 넣고 풀기
        GimmickCatalog c = GimmickCatalog.Instance;
        player = target;
        Trim();
        path.Clear();
        path.Add(player.transform.position);
        for (int i = history.Count - 1; i >= 0; i--) path.Add(history[i].position);
        float past = history.Count > 0 ? history[0].health : 0f;

        gm.health = Mathf.Min(gm.maxHealth, Mathf.Max(past, gm.maxHealth * c.rewindMinHealthRatio));
        ExtraCards.RemoveCard(ItemData.ItemType.Rewind);
        Used = true;
        UseCount++;
        GimmickCards.OnRewind();
        history.Clear();

        Playing = true;
        PlayerHitFeedback.Clear();                           // 맞은 순간의 붉은 플래시·테두리를 바로 지움
        playTime = 0f;
        nextGhost = 0f;
        player.BeginRewind();
        fx = RewindFx.Begin(player.transform, path);
        AudioManager.instance.HoldBgm(c.rewindBgmStopTime);
        AudioManager.instance.PlayClip(c.rewindSfx, c.rewindSfxVolume);
    }

    private void Update()
    {
        if (!Playing) FadeGray();                            // 게임이 끝나는 중에도 색은 돌아오게 (일시정지는 deltaTime이 0)
        GameManager gm = GameManager.instance;
        if (gm == null || !gm.isLive || gm.player == null)   // 레벨업·상점·일시정지 중에는 멈춤
            return;
        if (Playing) UpdatePlay();
        else Record(gm);
    }

    private void Record(GameManager gm)
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        bool night = DayNightCycle.IsNight;
        if (night != lastNight)
        {
            lastNight = night;
            history.Clear();                                 // 낮밤이 바뀌면 이전 낮·밤 위치로는 돌아가지 않음
        }
        clock += Time.deltaTime;
        if (clock < nextSample || gm.health <= 0f || !gm.player.gameObject.activeInHierarchy)
            return;
        nextSample = Mathf.Max(nextSample + c.rewindSampleInterval, clock);   // 프레임 간격 때문에 기록 간격이 밀리지 않게

        Vector2 now = gm.player.transform.position;
        if (history.Count > 0 && (history[history.Count - 1].position - now).sqrMagnitude > c.rewindBreakDistance * c.rewindBreakDistance)
            history.Clear();                                 // 순간이동
        history.Add(new Sample { time = clock, position = now, health = gm.health });
        Trim();
    }

    // 맨 앞이 rewindSeconds초 전 기록이 되도록 더 오래된 것을 버림
    private static void Trim()
    {
        float limit = clock - GimmickCatalog.Instance.rewindSeconds;
        while (history.Count > 1 && history[1].time <= limit) history.RemoveAt(0);
    }

    private void UpdatePlay()
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        playTime += Time.deltaTime;
        float moving = playTime - c.rewindFreezeTime;        // 0보다 작으면 멈칫하는 중
        float k = Mathf.Clamp01(moving / c.rewindPlayTime);
        float eased = Mathf.SmoothStep(0f, 1f, k);           // 서서히 출발해 빨라졌다가 부드럽게 도착
        float at = eased * (path.Count - 1);
        int i = Mathf.Min(Mathf.FloorToInt(at), path.Count - 1);
        player.RewindTo(Vector2.Lerp(path[i], path[Mathf.Min(i + 1, path.Count - 1)], at - i));
        float on = c.rewindFreezeTime > 0f ? Mathf.Clamp01(playTime / c.rewindFreezeTime) : 1f;
        ScreenGray.Set(on, c.rewindSaturation);
        ScreenGray.Warp(c.rewindTint, c.rewindWarp * Mathf.Sin(k * Mathf.PI), c.rewindAberration, c.rewindVignette);
        if (fx != null) fx.Show(on, eased);
        if (moving > 0f && playTime >= nextGhost)
        {
            nextGhost = playTime + c.rewindGhostInterval;
            SynergyAwakening.Afterimage(player.GetComponent<SpriteRenderer>(), c.rewindGhostLife);
        }
        if (k < 1f)
            return;

        Stop();
        invincibleEnd = Time.time + c.rewindInvincibleTime;
        RewindText.Show(player.transform);
        SpriteFx.RewindArrive(player.transform.position, c.rewindArriveSize, c.rewindClockColor);
        CameraShake.Play(c.rewindShake, 0.2f);
        AudioManager.instance.PlayClip(c.rewindEndSfx, c.rewindEndSfxVolume);
    }

    // 되짚어 가기 끝 (다 갔거나, 도중에 기지 함락·포기·새 판)
    public static void Stop()
    {
        if (!Playing)
            return;
        Playing = false;
        if (instance == null)
            return;
        if (instance.player != null) instance.player.EndRewind();
        if (instance.fx != null) instance.fx.Finish();
        instance.fx = null;
        if (AudioManager.instance != null) AudioManager.instance.ReleaseBgm(GimmickCatalog.Instance.rewindBgmResumeTime);
        instance.grayLeft = GimmickCatalog.Instance.rewindGrayFade;
        if (instance.grayLeft <= 0f) ScreenGray.Set(0f);
    }

    private void FadeGray()
    {
        if (grayLeft <= 0f)
            return;
        GimmickCatalog c = GimmickCatalog.Instance;
        grayLeft -= Time.deltaTime;
        ScreenGray.Set(grayLeft / Mathf.Max(0.01f, c.rewindGrayFade), c.rewindSaturation);
    }
}

// 머리 위 "되감기!" 글자: 살짝 떠오르며 사라짐
public class RewindText : MonoBehaviour
{
    private Transform target;
    private Text label;
    private float time;

    public static void Show(Transform player)
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        SpriteRenderer body = player.GetComponent<SpriteRenderer>();
        GameObject go = new GameObject("Rewind Text", typeof(RectTransform));
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        int weaponLayer = SortingLayer.NameToID("Weapon");
        bool valid = SortingLayer.IsValid(weaponLayer);
        canvas.sortingLayerID = valid ? weaponLayer : body.sortingLayerID;
        canvas.sortingOrder = valid ? 61 : body.sortingOrder + 61;   // 머리 위 다른 표시(기믹 51, 포효 키 60) 위
        go.transform.localScale = Vector3.one * 0.01f;

        RewindText t = go.AddComponent<RewindText>();
        t.target = player;
        t.label = RunUI.Label("Text", go.transform, c.rewindText, c.rewindTextSize, c.rewindTextColor, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 80f));
        RunUI.ApplyPanelFont(t.label);
        t.LateUpdate();
    }

    private void LateUpdate()
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        time += Time.deltaTime;
        float k = Mathf.Clamp01(time / c.rewindTextTime);
        if (target == null || k >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        transform.position = target.position + Vector3.up * (c.rewindTextHeight + 0.35f * k);
        Color color = c.rewindTextColor;
        color.a *= 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
        label.color = color;
    }
}
