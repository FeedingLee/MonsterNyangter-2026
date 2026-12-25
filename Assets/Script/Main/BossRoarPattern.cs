using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 중간급 패턴 '포효' (입력 QTE): 필드의 보스 투사체·장판을 지우고 플레이어를 멈춘 뒤 W/A/S/D 커맨드 입력
// 성공 = 정지 해제만 (공격속도 버프 없음, 사용자 결정), 시간 초과 = 충격파 피해 + 넉백
// 포효 중에는 플레이어 조작(이동·회피·공격·필살기·아이템)이 전부 멈추고 QTE 입력만 받는다. 보스도 이동·다른 패턴 없음
public class BossRoarPattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float roarInputGrace = 0.4f;      // 시작 후 입력을 무시하는 시간 (커맨드는 이 뒤에 표시)
    [Min(1)] public int roarCommandMin = 4;            // 커맨드 개수 최소
    [Min(1)] public int roarCommandMax = 5;            // 커맨드 개수 최대
    [Min(0.1f)] public float roarTimeLimit = 3f;       // 제한시간
    public bool roarWrongInputFails = false;           // 켜면 오입력 즉시 실패 (기본: 그 키만 무시)
    [Min(0f)] public float roarDamage = 15f;           // 실패 충격파 피해 (임시 값)
    [Min(0f)] public float roarKnockbackSpeed = 15f;   // 실패 넉백 속도 (보스 돌진 넉백과 같음)
    [Min(0f)] public float roarKnockbackTime = 0.8f;   // 실패 넉백 이동 불가 시간
    [Header("커맨드 표시")]
    [Min(1f)] public float keySize = 84f;              // 키 칸 크기 (px, 캔버스 1px = 0.01 월드)
    [Min(0f)] public float keyGap = 12f;
    [Min(1f)] public int keyFontSize = 54;             // 키 글자 크기
    [Min(1f)] public float gaugeHeight = 18f;          // 제한시간 게이지 높이 (px)
    public float headGap = 1.45f;                      // 캐릭터 머리 위 간격 (월드, 기절 별 표시 위)
    public Color keyDoneTint = new Color(0.55f, 1f, 0.55f, 1f);    // 입력 완료 칸 색
    public Color keyDoneText = new Color(0.1f, 0.45f, 0.1f, 1f);   // 입력 완료 글자 색

    private static readonly KeyCode[] Keys = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D };

    public static bool PlayerLocked { get; private set; }   // 플레이어 조작 정지 (QTE 입력만)
    public static bool Running { get; private set; }        // 포효 진행 중
    public static string LastResult { get; private set; } = ""; // 확인용: 성공 / 시간 초과 / 오입력 실패
    public static int LastCommandCount { get; private set; }
    public static float LastElapsed { get; private set; }     // 확인용: 표시 후 입력에 쓴 게임 시간
    public static float LastFirstInputAt { get; private set; } // 확인용: 포효 시작부터 첫 입력이 받아들여진 게임 시간 (-1 = 없음)
    public static KeyCode ExpectedKey { get; private set; }    // 확인용: 지금 눌러야 할 키
    public static System.Func<KeyCode, bool> KeyDownSource;    // 상태값 측정용 입력 대체 (null = 실제 키보드 Input.GetKeyDown)

    [System.NonSerialized] public bool skipYell;                    // 다음 포효 1번은 외침 소리 생략 (광폭화 연출이 이미 냄)
    public string PatternName => "포효";
    public BossPatternTier Tier => BossPatternTier.Mid;

    private readonly List<KeyCode> command = new List<KeyCode>();
    private readonly List<Image> keyBoxes = new List<Image>();
    private readonly List<Text> keyTexts = new List<Text>();
    private GameObject uiRoot;
    private Image gaugeFill;
    private int inputIndex;

    private void OnDisable() { ResetState(); StopStun(); }   // 보스 비활성화·다시하기(씬 다시 불러오기) 때 정지가 남지 않게

    private void ResetState()
    {
        PlayerLocked = false;
        Running = false;
        if (uiRoot != null) Destroy(uiRoot);
        uiRoot = null;
    }

    [Header("포효 연출")]
    [Min(0.05f)] public float roarWaveInterval = 0.55f;   // 포효하는 동안 파동이 퍼지는 간격
    [Min(0.1f)] public float roarWaveSize = 9f;           // 파동 크기 (월드)
    [Min(0f)] public float roarWaveShake = 0.03f;         // 파동마다 화면 흔들림 (0이면 없음)
    [Min(0.05f)] public float roarPoseTime = 0.45f;       // 귀를 세운 포효 자세가 되기까지
    [Min(0f)] public float roarLoopFps = 3f;              // 포효 중 머리 움직임 빠르기 (초당 장수, 0이면 자세 유지)

    // 포효하는 동안 매 프레임: 귀를 세운 자세(코 빛이 일렁임) + 일정 간격으로 퍼지는 파동
    private void RoarPose(BossPattern boss, float elapsed, ref float wave)
    {
        float rise = Mathf.Clamp01(elapsed / roarPoseTime);
        if (rise < 1f || roarLoopFps <= 0f) boss.ShowPose(5f); // 귀를 세운 포효 자세로
        else boss.LoopPose(4, 5, roarLoopFps);                 // 포효하는 동안 머리를 내밀었다 드는 두 그림을 천천히 왕복
        wave += TimeStop.Boss.deltaTime;
        if (wave < roarWaveInterval) return;
        wave = 0f;
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossRoarWave(boss.transform.position + new Vector3(0f, -2.5f, 0f), roarWaveSize);
        if (roarWaveShake > 0f) CameraShake.Play(roarWaveShake, 0.1f);
    }

    public IEnumerator Run(BossPattern boss)
    {
        Running = true;
        PlayerLocked = true;
        boss.holdStill = true;
        LastResult = ""; LastElapsed = 0f; LastFirstInputAt = -1f;
        BossPattern.ClearHazards(true);                    // 보스 투사체·불길 장판 전부 제거
        Player player = GameManager.instance.player;
        player.StopForRoar();                              // 회피·넉백 이동 중이면 그 자리에서 멈춤
        BossFxArt art = boss.GetComponent<BossFxArt>();
        DizzyStars.Stop(playerStun);
        playerStun = art != null ? art.StunOn(player.transform, false) : null;   // 움직일 수 없는 동안 머리 위 기절 별

        // 준비 자세 (전용 그림 없음: 발사 애니 + 외침 + 흔들림 임시 사용)
        boss.GetComponent<Animator>().SetTrigger("BossFire");
        if (!skipYell) AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling);
        skipYell = false;
        CameraShake.Play(0.2f, 0.4f);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(boss.Feet, 1.2f, true);

        float t = 0f, wave = roarWaveInterval;                // 첫 파동은 바로
        while (t < roarInputGrace && boss.isBossLive) { t += TimeStop.Boss.deltaTime; RoarPose(boss, t, ref wave); yield return null; }
        float graceUsed = t;

        command.Clear();
        int count = Random.Range(roarCommandMin, Mathf.Max(roarCommandMin, roarCommandMax) + 1);
        for (int i = 0; i < count; i++) command.Add(Keys[Random.Range(0, Keys.Length)]);
        LastCommandCount = count;
        inputIndex = 0;
        BuildUI(player);

        bool wrongFail = false;
        t = 0f;
        while (t < roarTimeLimit && inputIndex < command.Count && boss.isBossLive && GameManager.instance.health > 0f)
        {
            ExpectedKey = command[inputIndex];
            if (GameManager.instance.isLive)               // 일시정지 중 입력은 받지 않음 (제한시간도 멈춤)
            {
                foreach (KeyCode k in Keys)
                {
                    if (!(KeyDownSource != null ? KeyDownSource(k) : Input.GetKeyDown(k))) continue;
                    if (k == command[inputIndex])
                    {
                        if (inputIndex == 0) LastFirstInputAt = graceUsed + t;
                        inputIndex++;
                        break;
                    }
                    if (roarWrongInputFails) { wrongFail = true; break; }
                }
            }
            if (wrongFail) break;
            t += TimeStop.Boss.deltaTime;
            RoarPose(boss, graceUsed + t, ref wave);
            UpdateUI(player, 1f - t / roarTimeLimit);
            yield return null;
        }
        LastElapsed = t;

        bool success = inputIndex >= command.Count;
        ResetState();
        boss.holdStill = false;
        if (!boss.isBossLive) { LastResult = "중단"; StopStun(); yield break; }
        LastResult = success ? "성공" : wrongFail ? "오입력 실패" : "시간 초과";
        if (success) { StopStun(); yield break; }
        if (Shockwave(boss, player)) StartCoroutine(StunDuringKnockback());   // 패턴은 바로 끝내고 별만 넉백 동안 유지
        else StopStun();
    }

    // 실패 넉백으로 움직일 수 없는 동안 기절 별 유지
    private IEnumerator StunDuringKnockback()
    {
        float t = 0f;
        while (t < roarKnockbackTime && playerStun != null) { t += Time.deltaTime; yield return null; }
        StopStun();
    }

    private DizzyStars playerStun;
    public static bool PlayerStunShown { get; private set; }   // 확인용: 플레이어 머리 위 기절 별 표시 중
    private void StopStun() { DizzyStars.Stop(playerStun); playerStun = null; PlayerStunShown = false; }
    private void LateUpdate() { PlayerStunShown = playerStun != null; }

    // 실패: 충격파 피해 + 보스 반대쪽 넉백 (피격 판정 OFF·회피 무적 중이면 없음)
    private bool Shockwave(BossPattern boss, Player player)
    {
        CameraShake.Play(0.25f, 0.3f);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossDustBurst(BossFireTrailPattern.PlayerPoint(), 1f);
        if (GameManager.instance.health <= 0f || player.IsInvincible) return false;
        GameManager.instance.health -= roarDamage * MainWeaponController.DamageTakenScale;
        PlayerHitFeedback.Play(PlayerHitGrade.Fatal, shake: false);   // 흔들림은 위 충격파에 이미 있음
        player.PlayHitSound();
        player.GetComponent<Animator>().SetTrigger("Damage");
        player.KnockBackFrom(boss.transform.position, roarKnockbackSpeed, roarKnockbackTime);
        return true;
    }

    // 머리 위 커맨드 (양피지 칸 + 키 글자) + 제한시간 게이지 (기지 체력 바 그림)
    private void BuildUI(Player player)
    {
        if (uiRoot != null) Destroy(uiRoot);
        keyBoxes.Clear(); keyTexts.Clear();
        RunConfig cfg = RunConfig.Instance;
        SpriteRenderer body = player.GetComponent<SpriteRenderer>();

        uiRoot = new GameObject("Boss Roar Command", typeof(RectTransform));
        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        int weaponLayer = SortingLayer.NameToID("Weapon");
        bool valid = SortingLayer.IsValid(weaponLayer);
        canvas.sortingLayerID = valid ? weaponLayer : body.sortingLayerID;
        canvas.sortingOrder = valid ? 60 : body.sortingOrder + 60;   // 우클릭·버프 표시 위
        RectTransform root = (RectTransform)uiRoot.transform;
        float width = command.Count * keySize + (command.Count - 1) * keyGap;
        root.sizeDelta = new Vector2(width + 20f, keySize + gaugeHeight + 30f);
        root.localScale = Vector3.one * 0.01f;

        for (int i = 0; i < command.Count; i++)
        {
            Vector2 pos = new Vector2(-width * 0.5f + keySize * 0.5f + i * (keySize + keyGap), gaugeHeight * 0.5f + 4f);
            Image box = RunUI.AssetPanel("Key", root, cfg.slotSprite, cfg.slotBorder, new Color(0.95f, 0.88f, 0.72f, 1f),
                new Vector2(0.5f, 0.5f), pos, Vector2.one * keySize);
            box.raycastTarget = false;
            Text label = RunUI.Label("Letter", box.transform, command[i].ToString(), keyFontSize, cfg.parchmentTextColor,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * keySize, 0f);
            RunUI.ApplyPanelFont(label);
            keyBoxes.Add(box); keyTexts.Add(label);
        }

        Vector2 barSize = new Vector2(width, gaugeHeight);
        Vector2 barPos = new Vector2(0f, -keySize * 0.5f + 2f);
        Image back = RunUI.Panel("Gauge Back", root, new Color(0.08f, 0.05f, 0.04f, 0.85f), new Vector2(0.5f, 0.5f), barPos, barSize);
        back.raycastTarget = false;
        if (cfg.baseHpBackSprite != null) { back.sprite = cfg.baseHpBackSprite; back.type = Image.Type.Simple; back.color = Color.white; }
        gaugeFill = RunUI.Panel("Gauge Fill", root, new Color(1f, 0.82f, 0.3f, 1f), new Vector2(0.5f, 0.5f), barPos, barSize);
        gaugeFill.raycastTarget = false;
        if (cfg.baseHpFillSprite != null) { gaugeFill.sprite = cfg.baseHpFillSprite; gaugeFill.color = new Color(1f, 0.82f, 0.3f, 1f); }
        gaugeFill.type = Image.Type.Filled;
        gaugeFill.fillMethod = Image.FillMethod.Horizontal;
        gaugeFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        UpdateUI(player, 1f);
    }

    private void UpdateUI(Player player, float timeLeft)
    {
        if (uiRoot == null) return;
        Bounds b = player.GetComponent<SpriteRenderer>().bounds;
        uiRoot.transform.position = new Vector3(b.center.x, b.max.y + headGap, 0f);
        gaugeFill.fillAmount = Mathf.Clamp01(timeLeft);
        for (int i = 0; i < keyBoxes.Count; i++)
        {
            bool done = i < inputIndex;
            keyBoxes[i].color = done ? keyDoneTint : Color.white;
            keyTexts[i].color = done ? keyDoneText : RunConfig.Instance.parchmentTextColor;
            keyBoxes[i].rectTransform.localScale = Vector3.one * (i == inputIndex ? 1.15f : 1f);   // 다음에 누를 키를 조금 크게
        }
    }
}
