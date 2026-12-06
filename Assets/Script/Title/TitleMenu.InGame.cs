using System;
using UnityEngine;
using UnityEngine.UI;

// 인게임 설정 창: ESC 옵션에서 타이틀 [설정] 화면을 그대로 띄움 (뒤판 반투명 + 포기하기 버튼)
// Option이 열고 닫음. 돌아가기·ESC = 저장하지 않은 변경 취소 후 게임 재개, 적용 = 저장
public partial class TitleMenu
{
    private bool inGame;
    private Action onInGameClosed, onInGameGiveUp;
    private Sprite inGameGiveUpIcon;
    private Button giveUpMenuButton;
    private static TitleMenu inGameMenu;

    public static bool InGameSettingsOpen => inGameMenu != null && inGameMenu.root != null && inGameMenu.root.gameObject.activeSelf;

    public static void OpenInGameSettings(bool showGiveUp, Sprite giveUpIcon, Action onGiveUp, Action onClosed)
    {
        if (inGameMenu == null)
        {
            inGameMenu = new GameObject("InGame Settings").AddComponent<TitleMenu>();
            inGameMenu.inGame = true;                         // Start 전에 지정
        }
        TitleMenu m = inGameMenu;
        m.inGameGiveUpIcon = giveUpIcon;
        m.onInGameGiveUp = onGiveUp;
        m.onInGameClosed = onClosed;
        m.pendingGiveUp = showGiveUp;
        if (m.root != null) m.OpenInGame();                   // 이미 만들어졌으면 바로, 아니면 Start에서
    }

    // 창만 닫음 (Option이 게임 재개를 맡을 때)
    public static void CloseInGameSettings()
    {
        if (inGameMenu != null && inGameMenu.root != null) inGameMenu.CloseInGame(false);
    }

    private bool pendingGiveUp;

    private void StartInGame()
    {
        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.ignoreListenerPause = true;
        clickSource.clip = cat.clickSound;
        BuildCanvas();
        root.GetComponent<Canvas>().sortingOrder = cat.inGameSortingOrder;
        root.Find("Backdrop").GetComponent<Image>().color = cat.inGameBackdropColor;
        mainPanel = NewPanel("Closed").GetComponent<CanvasGroup>();                       // 돌아갈 화면 자리 (비어 있음)
        settingsPanel = BuildSettings();

        // 포기하기: 돌아가기 오른쪽
        Sprite icon = cat.iconGiveUp != null ? cat.iconGiveUp : inGameGiveUpIcon;
        Vector2 pos = new Vector2(cat.bottomButtonMargin.x + cat.bottomButtonSize.x + 40f, cat.bottomButtonMargin.y);
        giveUpMenuButton = MakeButton(cat.giveUpLabel, settingsPanel.transform, cat.giveUpLabel, cat.bottomButtonFontSize, false,
            Vector2.zero, pos, cat.bottomButtonSize, () => { if (onInGameGiveUp != null) onInGameGiveUp(); }, icon);
        OpenInGame();
    }

    private void OpenInGame()
    {
        StopAllCoroutines();
        busy = false;
        root.gameObject.SetActive(true);
        giveUpMenuButton.gameObject.SetActive(pendingGiveUp);
        backdrop.alpha = 1f;
        mainPanel.gameObject.SetActive(false);
        mainPanel.alpha = 0f;
        settingsPanel.gameObject.SetActive(true);
        settingsPanel.alpha = 1f;
        settingsPanel.blocksRaycasts = true;
        ((RectTransform)settingsPanel.transform).anchoredPosition = Vector2.zero;
        current = settingsPanel;
        OnSettingsOpen();
        SetBgmMuffle(true);
    }

    // 인게임 배경음 먹먹하게: 배경음 저역 통과 필터는 DayNightCycle(밤 먹먹함)이 매 프레임 정하므로
    // 여기서는 기준 주파수만 알려 주고 DayNightCycle이 밤 값과 더 낮은 쪽을 씀 (효과음은 그대로)
    private float muffle;                                     // 0 = 원래 소리, 1 = 먹먹
    private bool muffleOn;
    private void SetBgmMuffle(bool on)
    {
        muffleOn = on;
        if (on) { muffle = 1f; SettingsBgmCutoff = cat.inGameBgmMuffleCutoff; }   // 열 때는 바로 먹먹하게 (닫을 때만 서서히)
    }

    // 설정 창이 요구하는 배경음 기준 주파수 (먹먹함 없음 = 22000)
    public static float SettingsBgmCutoff { get; private set; } = 22000f;

    private void LateUpdate()
    {
        if (!inGame) return;
        float target = muffleOn ? 1f : 0f;
        muffle = Mathf.MoveTowards(muffle, target, cat.inGameBgmMuffleFade > 0f ? Time.unscaledDeltaTime / cat.inGameBgmMuffleFade : 1f);
        SettingsBgmCutoff = 22000f * Mathf.Pow(cat.inGameBgmMuffleCutoff / 22000f, muffle);   // 귀에 자연스럽게 비율로
    }

    private void OnDestroy()
    {
        if (inGame) SettingsBgmCutoff = 22000f;
    }

    private void CloseInGame(bool notify)
    {
        if (root == null || !root.gameObject.activeSelf) return;
        PreviewVolume(MenuCatalog.SavedBgmVolume, MenuCatalog.SavedSfxVolume);   // 적용하지 않은 변경 취소
        root.gameObject.SetActive(false);
        SetBgmMuffle(false);
        Action closed = onInGameClosed;
        onInGameClosed = null;
        if (notify && closed != null) closed();
    }

    // 슬라이더를 움직이면 바로 들리게 (AudioSettings와 같은 계산, 저장은 적용 버튼)
    private void PreviewInGameVolume(float bgm, float sfx)
    {
        AudioManager am = AudioManager.instance;
        if (am == null) return;
        float output = bgm * cat.bgmOutputScale;
        am.bgmVolume = output;
        if (am.bgmPlayer != null) am.bgmPlayer.volume = output;
        if (am.WaitingbgmPlayer != null) am.WaitingbgmPlayer.volume = output;
        am.sfxVolume = sfx;
        if (am.sfxPlayers != null)
            foreach (AudioSource s in am.sfxPlayers) if (s != null) s.volume = sfx;
    }
}
