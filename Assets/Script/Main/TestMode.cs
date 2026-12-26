using UnityEngine;
using UnityEngine.SceneManagement;

// 테스트 모드 (개발 확인용)
// 게임을 실행할 때마다 무조건 꺼진 상태로 시작하며, 인스펙터에서 컴포넌트 체크박스를 직접 켜야 동작한다.
// 켜지면 화면 왼쪽 위에 테스트 패널이 나타나고, 끄면 모든 효과가 원래대로 돌아간다.
// 에디터에서는 Main 씬을 실행하면 "Test Mode" 오브젝트가 자동으로 만들어진다 (씬에 직접 붙여도 됨).
//
// 능력치 막대는 지금 캐릭터의 실제 능력치(레벨업으로 얻은 값)를 보여 주며, 막대를 움직이면 그 값이 되도록 보정한다.
// 원래 능력치를 직접 바꾸지 않으므로 테스트 모드를 끄면 원래 값으로 돌아간다. (필살기 버프는 표시에서 제외)
public class TestMode : MonoBehaviour
{
    [Header("# 피격 / 리롤 / 스킬")]
    public bool noHit;                                       // 켜면 플레이어가 피해를 받지 않음
    public bool bigHealth;                                   // 켜면 플레이어 최대 체력이 testHealth
    [Min(1f)] public float testHealth = 99999f;              // 측정용 체력 (플레이어·보스 공용)
    public bool infiniteReroll;                              // 켜면 레벨업 리롤 횟수 무한
    public bool noSkillCooldown;                             // 켜면 메인무기 전용 스킬 쿨타임 없음
    public bool noLevelUp;                                   // 켜면 경험치를 먹어도 레벨업하지 않음 ('레벨업 발동' 버튼은 동작)
    public bool spawnFast;                                   // 켜면 몬스터가 fastScale배로 나옴 (낮·밤)
    public bool monsterFast;                                 // 켜면 일반 몬스터 이동속도 fastScale배 (낮·밤, 중간보스·메인 보스 제외)
    [Min(1f)] public float fastScale = 5f;                   // 위 두 옵션의 배율

    [Header("# 패널")]
    public bool showPanel = true;                            // 화면 테스트 패널 표시
    [Min(0.5f)] public float panelScale = 1.5f;              // 패널 크기
    public bool collapsed;                                   // 패널 접기 (제목 줄만 표시)
    [Min(240f)] public float panelWidth = 470f;              // 펼쳤을 때 패널 가로 폭 (패널 크기 배율 적용 전)
    [Range(0.3f, 1f)] public float panelHeightRate = 0.75f;  // 화면 높이 중 패널이 차지하는 비율
    [Min(8)] public int panelFontSize = 15;                  // 글자 크기 (패널 크기 배율 적용 전)
    [Min(0.5f)] public float panelPixel = 1.4f;              // 양피지·버튼 그림의 도트 1칸 크기 (패널 크기 배율 적용 전)
    private string seedInput = "";                           // 맵 시드 입력칸
    private int _bossPatternIndex;                           // 지정 실행할 보스 패턴

    // 실제 능력치에 곱하는 보정값 (패널 막대로 조절)
    private float damageMultiplier = 1f;
    private float cooldownMultiplier = 1f;
    private float moveSpeedMultiplier = 1f;
    private float attackSpeedMultiplier = 1f;

    private static TestMode instance;
    private Rect windowRect = new Rect(10f, 10f, 340f, 0f);
    private Vector2 scroll;                                  // 패널 스크롤 위치

    // 패널 크기: 설정값을 기준 화면 높이(1280)에 맞춰 조절 (가로 1080 화면에서 너무 커져 잘리지 않게)
    private float PanelScale => Mathf.Max(0.5f, panelScale * Mathf.Min(1f, Screen.height / 1280f));

    // 다른 스크립트에서 읽는 값 (테스트 모드가 꺼져 있으면 항상 기본값)
    public static bool IsActive => instance != null && instance.isActiveAndEnabled;
    public static bool NoHit => IsActive && instance.noHit;
    // 큰 체력 (피해량 측정용): 켜져 있으면 플레이어 최대 체력이 이 값. 0이면 꺼짐
    public static float BigHealth => IsActive && instance.bigHealth ? instance.testHealth : 0f;
    public static bool InfiniteReroll => IsActive && instance.infiniteReroll;
    public static bool NoSkillCooldown => IsActive && instance.noSkillCooldown;
    public static bool NoLevelUp => IsActive && instance.noLevelUp;
    public static float DamageScale => IsActive ? instance.damageMultiplier : 1f;
    public static float CooldownScale => IsActive ? instance.cooldownMultiplier : 1f;
    public static float MoveSpeedScale => IsActive ? instance.moveSpeedMultiplier : 1f;
    public static float MonsterSpeedScale => IsActive && instance.monsterFast ? instance.fastScale : 1f;
    public static float SpawnScale => IsActive && instance.spawnFast ? instance.fastScale : 1f;
    public static float AttackSpeedScale => IsActive ? instance.attackSpeedMultiplier : 1f;

    // 마우스가 테스트 패널 위에 있는지 (패널 클릭이 메인무기 공격으로 이어지지 않도록)
    public static bool IsPointerOverPanel
    {
        get
        {
            if (!IsActive || !instance.showPanel)
                return false;

            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            return instance.windowRect.Contains(mouse);
        }
    }

    private void Awake()
    {
        instance = this;
        enabled = false;                                     // 실행할 때마다 무조건 OFF

        // 찾기 쉽도록 하이어라키 맨 위에 배치
        if (transform.parent == null)
        {
            transform.SetAsFirstSibling();
        }
    }

    private void OnDestroy()
    {
        ClearSkin();
        if (instance == this)
        {
            instance = null;
        }
    }

    // 패널은 IMGUI라 뒤에 있는 게임 버튼(ESC 설정 창의 탭 등)까지 함께 눌림 → 패널 자리에 투명한 막을 깔아 막음
    [Min(1)] public int blockerOrder = 30000;                // 막의 캔버스 순서 (모든 창보다 위)
    private RectTransform blocker;

    private void LateUpdate()
    {
        if (blocker == null)
        {
            GameObject root = new GameObject("Panel Click Blocker", typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = blockerOrder;
            UnityEngine.UI.Image image = new GameObject("Area").AddComponent<UnityEngine.UI.Image>();
            image.color = Color.clear;
            blocker = image.rectTransform;
            blocker.SetParent(root.transform, false);
            blocker.anchorMin = blocker.anchorMax = blocker.pivot = new Vector2(0f, 1f);
        }
        if (blocker.gameObject.activeSelf != showPanel) blocker.gameObject.SetActive(showPanel);
        blocker.anchoredPosition = new Vector2(windowRect.x, -windowRect.y);
        blocker.sizeDelta = windowRect.size;
    }

    private void OnDisable()
    {
        if (blocker != null) blocker.gameObject.SetActive(false);
    }

#if UNITY_EDITOR
    // 에디터에서 GameManager가 있는 씬을 실행하면 꺼진 테스트 모드 오브젝트를 자동으로 만들어 둠
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterAutoCreate()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindObjectOfType<GameManager>() == null || FindObjectOfType<TestMode>(true) != null)
            return;

        new GameObject("Test Mode").AddComponent<TestMode>();
    }
#endif

    // ---------------------------------------------------------------
    // 기능 (패널 버튼, 컴포넌트 우클릭 메뉴에서 실행)
    // ---------------------------------------------------------------
    [ContextMenu("레벨업 발동")]
    public void TriggerLevelUp()
    {
        GameManager gm = GameManager.instance;
        if (!IsActive || gm == null || !gm.isLive || LevelUp.instance == null || !LevelUp.instance.LevelUpFinish)
            return;

        gm.level++;
        gm.exp = 0;
        gm.uiLevelUp.Show();
    }

    [ContextMenu("보스 즉시 소환")]
    public void SpawnBoss()
    {
        GameManager gm = GameManager.instance;
        if (!IsActive || gm == null || !gm.isLive)
            return;

        if (gm.isBossSpawn)
        {
            Debug.Log("[TestMode] 보스가 이미 소환되었습니다.");
            return;
        }

        // 시간이 다 됐을 때와 같은 방식으로 소환 (남은 시간 표시도 보스전으로 전환)
        gm.isBossSpawn = true;
        gm.gameTime = gm.maxGameTime;
        gm.player.GetComponentInChildren<Spawner>().BossSpawn();
    }

    // 보스 체력을 큰 값으로 (준 피해량 측정용). 체력 비율로 바뀌는 페이즈도 이 값 기준
    [ContextMenu("보스 체력 99999로")]
    public void BossBigHealth()
    {
        BossPattern boss = BossPattern.Current;
        if (!IsActive || boss == null || !boss.isBossLive) return;
        boss.maxHp = boss.currentHp = testHealth;
    }

    [ContextMenu("보스 체력 50%로")]
    public void BossHalfHealth()
    {
        BossPattern boss = BossPattern.Current;
        if (boss != null) boss.TakeDamage(Mathf.Max(0f, boss.currentHp - boss.maxHp * 0.5f), true);
    }

    [ContextMenu("보스 숨고르기 시작")]
    public void BossBreather()
    {
        BossPattern boss = BossPattern.Current;
        if (boss != null && boss.isBossLive) boss.StartBreatherForTest();
    }

    // 보스 패턴 지정 실행 (인자가 있어 ContextMenu는 쓰지 않음, 패널 버튼에서 호출)
    public void RunBossPattern(int patternIndex)
    {
        BossPattern boss = BossPattern.Current;
        if (boss != null) boss.RunPatternOnce(patternIndex);
    }

    // 메인무기를 빼고 그 무기를 처음 상태(0레벨)로 되돌림. 남은 무기가 없으면 나무 막대기로 시작 상태
    [ContextMenu("메인무기 제거")]
    public void RemoveMainWeapon()
    {
        MainWeaponController main = MainWeaponController.Current;
        if (main == null)
            return;
        Weapon weapon = main.GetComponent<Weapon>();
        GameManager gm = GameManager.instance;
        ItemData dual = null;
        foreach (Item item in gm.uiLevelUp.Items)
        {
            if (item.data.itemType == ItemData.ItemType.DualBlades) dual = item.data;
            if (item.weapon == weapon)
            {
                item.weapon = null;
                item.level = 0;                              // 다시 얻을 수 있게
            }
        }
        DestroyImmediate(main);                              // 메인무기 기능 정리 (게이지·스킬 버튼 등)
        Weapon.RemoveForTest(weapon);

        bool anyWeapon = false;
        foreach (Weapon w in FindObjectsOfType<Weapon>())
        {
            if (w != weapon && !w.IsStarter) anyWeapon = true;
        }
        if (!anyWeapon && dual != null && RunConfig.Instance.woodStickSprite != null)
        {
            Weapon.CreateStarter(dual, RunConfig.Instance.woodStickSprite);   // 무기가 하나도 없으면 시작 나무 막대기
        }
        Debug.Log("[TestMode] 메인무기를 제거했습니다.");
    }

    // 가진 무기를 전부(메인·보조) 빼고 처음 상태로: 무기 레벨 0, 시너지 초기화, 시작 나무 막대기만 남김
    // (메인무기만 빼면 보조무기와 시너지 단계가 남아 다음 확인이 꼬임)
    [ContextMenu("가진 모든 무기 초기화")]
    public void ResetAllWeapons()
    {
        GameManager gm = GameManager.instance;
        if (gm == null)
            return;
        MainWeaponController main = MainWeaponController.Current;
        if (main != null) DestroyImmediate(main);            // 메인무기 기능 정리 (게이지·스킬 버튼 등)
        ItemData dual = null;
        foreach (Item item in gm.uiLevelUp.Items)
        {
            if (item == null || item.data == null) continue;
            if (item.data.itemType == ItemData.ItemType.DualBlades) dual = item.data;
            if (item.weapon != null)
            {
                item.weapon = null;
                item.level = 0;                              // 다시 얻을 수 있게
            }
        }
        foreach (Weapon w in FindObjectsOfType<Weapon>(true)) Weapon.RemoveForTest(w);
        WeaponSynergy.ResetRun();
        if (dual != null && RunConfig.Instance.woodStickSprite != null)
        {
            Weapon.CreateStarter(dual, RunConfig.Instance.woodStickSprite);   // 시작 나무 막대기
        }
        Debug.Log("[TestMode] 가진 무기를 모두 초기화했습니다.");
    }

    [ContextMenu("체력 회복")]
    public void HealFull()
    {
        GameManager gm = GameManager.instance;
        if (!IsActive || gm == null || !gm.isLive)
            return;

        gm.health = gm.maxHealth;
    }

    // 지정한 무기를 메인무기 레벨까지 올려 바로 메인무기로 만듦 (이미 메인무기가 있으면 동작 안 함)
    public void GiveMainWeapon(ItemData.ItemType type)
    {
        GameManager gm = GameManager.instance;
        if (!IsActive || gm == null || !gm.isLive || LevelUp.instance == null || MainWeaponController.Current != null)
            return;

        foreach (Item item in LevelUp.instance.Items)
        {
            if (item.data.itemType != type)
                continue;

            // 레벨업 카드를 고른 것과 같은 방식으로 레벨을 올림 (메인무기 레벨에 닿으면 자동으로 메인무기가 됨)
            int guard = 0;
            while (MainWeaponController.Current == null && item.level < item.data.damages.Length && guard++ < 20)
            {
                item.OnClick();
            }
            return;
        }
    }

    // 지정한 무기 레벨을 1 올림 (레벨업 카드를 고른 것과 같음, 만렙이면 동작 안 함)
    public void LevelUpWeapon(ItemData.ItemType type)
    {
        GameManager gm = GameManager.instance;
        if (!IsActive || gm == null || !gm.isLive || LevelUp.instance == null)
            return;

        foreach (Item item in LevelUp.instance.Items)
        {
            if (item.data.itemType == type && item.level < item.data.damages.Length && (item.weapon == null || !item.weapon.IsMain))   // 메인무기 제외
            {
                item.OnClick();
                return;
            }
        }
    }

    private static string SynergyStageName()
    {
        switch (WeaponSynergy.Current)
        {
            case WeaponSynergy.Stage.Resonance: return "공명";
            case WeaponSynergy.Stage.Awakening: return "각성";
            default: return "없음";
        }
    }

    [ContextMenu("능력치 원래대로")]
    public void ResetStats()
    {
        damageMultiplier = 1f;
        cooldownMultiplier = 1f;
        moveSpeedMultiplier = 1f;
        attackSpeedMultiplier = 1f;
    }

    // ---------------------------------------------------------------
    // 화면 패널 (게임이 멈춘 레벨업 중에도 동작)
    // ---------------------------------------------------------------
    private void OnGUI()
    {
        if (!showPanel)
            return;

        BuildSkin();
        GUISkin previous = GUI.skin;
        GUI.skin = skin;
        if (collapsed) windowRect.height = 0f;                // 접으면 버튼 하나 높이로
        windowRect.width = U(collapsed ? 170f : panelWidth);  // 인스펙터에서 폭을 바꾸면 바로 반영
        windowRect = GUILayout.Window(GetHashCode(), windowRect, DrawWindow, GUIContent.none, collapsed ? smallWindow : skin.window);
        GUI.skin = previous;
    }

    // 패널 크기 배율을 곱한 화면 픽셀 값 (그림을 늘리지 않고 글자 크기 자체를 키워 또렷하게)
    private float U(float value) => Mathf.Round(value * PanelScale);

    // 양피지 판넬·버튼 바 스프라이트로 만든 패널 모양 (크기가 바뀌면 다시 만듦)
    private GUISkin skin;
    private GUIStyle smallWindow, section, header, title, danger, tab, small;
    private readonly System.Collections.Generic.List<Object> skinObjects = new System.Collections.Generic.List<Object>();
    private Vector4 skinKey;

    private void ClearSkin()
    {
        foreach (Object o in skinObjects) Destroy(o);
        skinObjects.Clear();
        skin = null;
    }

    // 스프라이트 한 칸을 도트 크기에 맞춰 복사 (IMGUI는 색 변환 없이 그리므로 linear로 만들어야 원본 색이 나옴. GUIStyle은 스프라이트를 바로 쓸 수 없음). 에셋 도트 1칸 = 5픽셀
    private const float ArtPixel = 5f;
    private int DotSize => Mathf.Max(1, Mathf.RoundToInt(panelPixel * PanelScale));
    private Texture2D Piece(Sprite sprite)
    {
        if (sprite == null) return null;
        Texture src = sprite.texture;
        Rect r = sprite.rect;
        int w = Mathf.Max(1, Mathf.RoundToInt(r.width / ArtPixel) * DotSize), h = Mathf.Max(1, Mathf.RoundToInt(r.height / ArtPixel) * DotSize);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        RenderTexture prev = RenderTexture.active;
        Graphics.Blit(src, rt, new Vector2(r.width / src.width, r.height / src.height), new Vector2(r.x / src.width, r.y / src.height));
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
        tex.Apply(false);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        skinObjects.Add(tex);
        return tex;
    }

    // 테두리 (왼쪽, 아래, 오른쪽, 위 에셋 픽셀) → 복사한 그림 픽셀
    private RectOffset Border(Vector4 b)
    {
        float k = DotSize / ArtPixel;
        return new RectOffset(Mathf.CeilToInt(b.x * k), Mathf.CeilToInt(b.z * k), Mathf.CeilToInt(b.w * k), Mathf.CeilToInt(b.y * k));
    }

    private RectOffset Pad(float x, float y) => new RectOffset((int)U(x), (int)U(x), (int)U(y), (int)U(y));

    // 상태마다 그림과 글자 색을 정함 (hover: 마우스를 올렸을 때, on: 켜짐·선택됨)
    private static void Paint(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D on, Color text)
    {
        s.normal.background = s.focused.background = normal;
        s.hover.background = s.active.background = hover;
        s.onNormal.background = s.onHover.background = s.onActive.background = s.onFocused.background = on;
        foreach (GUIStyleState st in new[] { s.normal, s.focused, s.hover, s.active, s.onNormal, s.onHover, s.onActive, s.onFocused })
        {
            st.textColor = text;
            st.scaledBackgrounds = new Texture2D[0];
        }
    }

    private void BuildSkin()
    {
        Vector4 key = new Vector4(PanelScale, panelFontSize, panelPixel, 1f);
        if (skin != null && skinKey == key)
            return;
        ClearSkin();
        skinKey = key;

        RunConfig c = RunConfig.Instance;
        Color ink = c.parchmentTextColor;
        Texture2D paper = Piece(c.panelSprite), card = Piece(c.cardSprite), row = Piece(c.rowSprite);
        Texture2D brown = Piece(c.buttonBrown), green = Piece(c.buttonGreen), yellow = Piece(c.buttonYellow), red = Piece(c.buttonRed);
        RectOffset bar = Border(c.buttonBorder);

        skin = Instantiate(GUI.skin);
        skin.hideFlags = HideFlags.DontSave;
        skinObjects.Add(skin);
        skin.font = c.panelFont != null ? c.panelFont : c.font;
        int font = Mathf.RoundToInt(panelFontSize * PanelScale);

        skin.window = new GUIStyle(skin.window) { border = Border(c.panelBorder), padding = Pad(20f, 40f), overflow = new RectOffset(), contentOffset = Vector2.zero };
        Paint(skin.window, paper, paper, paper, ink);
        smallWindow = new GUIStyle(skin.window) { border = Border(c.cardBorder), padding = Pad(10f, 10f) };
        Paint(smallWindow, card, card, card, ink);

        skin.label = new GUIStyle(skin.label) { fontSize = font, wordWrap = true, margin = Pad(3f, 2f), padding = Pad(2f, 1f), alignment = TextAnchor.MiddleLeft };
        skin.label.normal.textColor = skin.label.hover.textColor = ink;
        title = new GUIStyle(skin.label) { fontSize = Mathf.RoundToInt(font * 1.3f) };
        header = new GUIStyle(skin.label) { fontSize = Mathf.RoundToInt(font * 1.1f), margin = Pad(3f, 3f) };
        small = new GUIStyle(skin.label) { fontSize = Mathf.RoundToInt(font * 0.9f) };

        skin.button = new GUIStyle(skin.button) { fontSize = font, wordWrap = true, border = bar, margin = Pad(3f, 3f), padding = Pad(6f, 6f), overflow = new RectOffset(), alignment = TextAnchor.MiddleCenter };
        Paint(skin.button, brown, yellow, green, ink);
        danger = new GUIStyle(skin.button);
        Paint(danger, red, yellow, red, ink);
        tab = new GUIStyle(skin.button) { padding = Pad(2f, 8f) };
        skin.toggle = new GUIStyle(skin.button) { alignment = TextAnchor.MiddleLeft, padding = Pad(10f, 6f) };

        skin.textField = new GUIStyle(skin.textField) { fontSize = font, border = Border(c.rowBorder), margin = Pad(3f, 3f), padding = Pad(9f, 6f), overflow = new RectOffset(), alignment = TextAnchor.MiddleLeft };
        Paint(skin.textField, row, row, row, ink);
        section = new GUIStyle { border = Border(c.rowBorder), padding = Pad(10f, 9f), margin = Pad(0f, 4f) };
        section.normal.background = row;

        // 막대·스크롤바: 갈색 바 위에 초록 손잡이
        skin.horizontalSlider = new GUIStyle(skin.horizontalSlider) { border = bar, fixedHeight = U(14f), margin = Pad(4f, 4f), overflow = new RectOffset(), padding = new RectOffset() };
        Paint(skin.horizontalSlider, brown, brown, brown, ink);
        skin.horizontalSliderThumb = new GUIStyle(skin.horizontalSliderThumb) { border = bar, fixedHeight = U(14f), fixedWidth = U(22f), overflow = new RectOffset(), padding = new RectOffset() };
        Paint(skin.horizontalSliderThumb, green, yellow, green, ink);
        skin.verticalScrollbar = new GUIStyle(skin.verticalScrollbar) { border = bar, fixedWidth = U(14f), margin = new RectOffset((int)U(4f), 0, 0, 0), overflow = new RectOffset(), padding = new RectOffset() };
        Paint(skin.verticalScrollbar, brown, brown, brown, ink);
        skin.verticalScrollbarThumb = new GUIStyle(skin.verticalScrollbarThumb) { border = bar, fixedWidth = U(14f), overflow = new RectOffset(), padding = new RectOffset() };
        Paint(skin.verticalScrollbarThumb, green, yellow, green, ink);
    }

    // 묶음 상자 (제목 + 내용)
    private void BeginSection(string name)
    {
        GUILayout.BeginVertical(section);
        GUILayout.Label(name, header);
    }

    private static void EndSection() => GUILayout.EndVertical();

    // 켜고 끄는 줄: 켜지면 초록색 + '켜짐'
    private static bool Switch(bool value, string label) => GUILayout.Toggle(value, (value ? "[켜짐]  " : "[꺼짐]  ") + label);

    private static readonly ItemData.ItemType[] MainWeaponTypes =
    {
        ItemData.ItemType.DualBlades, ItemData.ItemType.HuntingBow, ItemData.ItemType.SniperHBG,
        ItemData.ItemType.GreatSword, ItemData.ItemType.Lance,
    };
    private static readonly string[] MainWeaponNames = { "쌍검", "활", "헤비보우건", "대검", "랜스" };

    // 같은 폭 버튼을 한 줄에 n개씩. 누른 번호를 돌려줌 (안 눌렀으면 -1)
    [Min(1)] public int buttonsPerRow = 3;
    private int ButtonGrid(string[] names) => names.Length > 0 ? GUILayout.SelectionGrid(-1, names, Mathf.Max(1, buttonsPerRow)) : -1;

    private static readonly string[] TabNames = { "성장", "낮·밤", "전투", "무기", "능력치", "소리" };
    private int tabIndex;

    private void DrawWindow(int windowId)
    {
        GameManager gm = GameManager.instance;
        bool live = gm != null && gm.isLive;

        // 접기 / 열기
        if (collapsed)
        {
            if (GUILayout.Button("▶ 테스트 모드 열기"))
            {
                collapsed = false;
                windowRect.height = 0f;                      // 창 높이를 다시 계산
            }
            GUI.DragWindow();
            return;
        }
        GUILayout.BeginHorizontal();
        GUILayout.Label("테스트 모드", title);
        if (GUILayout.Button("▼ 접기", GUILayout.Width(U(80f))))
        {
            collapsed = true;
            windowRect.height = 0f;
        }
        GUILayout.EndHorizontal();

        // 갈래 (고른 갈래는 초록색)
        int picked = GUILayout.SelectionGrid(tabIndex, TabNames, TabNames.Length, tab);
        if (picked != tabIndex)
        {
            tabIndex = picked;
            scroll = Vector2.zero;
        }

        // 내용이 길면 위아래로 스크롤 (마우스 휠 또는 오른쪽 스크롤바). 높이를 고정해야 창이 찌그러지지 않음
        float viewHeight = Mathf.Max(U(160f), Mathf.Min(Screen.height * panelHeightRate, Screen.height - windowRect.y - U(10f)) - U(172f));
        scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.Height(viewHeight));   // 세로 스크롤만
        switch (tabIndex)
        {
            case 0: DrawGrowthTab(gm, live); break;
            case 1: DrawDayTab(gm, live); break;
            case 2: DrawBattleTab(gm, live); break;
            case 3: DrawWeaponTab(live); break;
            case 4: DrawStatTab(gm, live); break;
            default: DrawSoundTab(); break;
        }
        GUI.enabled = true;
        GUILayout.EndScrollView();
        GUI.DragWindow();
    }

    // 갈래 1: 레벨업·기믹 카드·젬·코인·아침 선택지
    private void DrawGrowthTab(GameManager gm, bool live)
    {
        BeginSection("레벨업");
        GUI.enabled = live;
        if (GUILayout.Button("레벨업 발동")) TriggerLevelUp();
        // 지정한 레벨의 선택 규칙으로 레벨업 (17의 배수·5의 배수·짝수·홀수 확인)
        GUILayout.BeginHorizontal();
        GUILayout.Label("레벨", GUILayout.Width(U(40f)));
        levelInput = GUILayout.TextField(levelInput, GUILayout.Width(U(70f)));
        if (GUILayout.Button("이 레벨로 레벨업") && int.TryParse(levelInput.Trim(), out int targetLevel) && gm != null && LevelUp.instance != null && LevelUp.instance.LevelUpFinish)
        {
            gm.level = Mathf.Max(0, targetLevel - 1);
            TriggerLevelUp();
        }
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        infiniteReroll = Switch(infiniteReroll, "리롤 횟수 무한");
        noLevelUp = Switch(noLevelUp, "레벨업 불가 (경험치로 레벨업 안 함)");
        // 전투 기믹 카드 1단계 올리기
        showGimmicks = Switch(showGimmicks, "전투 기믹 카드 올리기");
        if (showGimmicks && LevelUp.instance != null)
        {
            foreach (ItemData.ItemType type in GimmickCatalog.Order)
            {
                Item card = System.Array.Find(LevelUp.instance.Items, x => x != null && x.data != null && x.data.itemType == type);
                if (card == null) continue;
                bool max = card.level >= card.data.damages.Length;
                GUI.enabled = live && !max;
                if (GUILayout.Button(card.data.itemName + " (" + card.level + "/" + card.data.damages.Length + ")")) card.OnClick();
            }
        }
        GUI.enabled = live && !TimeStop.Active;
        if (GUILayout.Button("시간 정지 즉시 발동")) TimeStop.CastForTest();   // 지금 단계의 시간만큼 (카드가 없으면 완성 시간)
        GUI.enabled = live && LevelUp.instance != null && LevelUp.instance.LevelUpFinish;
        if (GUILayout.Button("전투 기믹 카드 초기화", danger)) GimmickCards.ResetOwned();   // 모두 0단계로 (효과·4종 제한도 처음 상태)
        GUI.enabled = true;
        EndSection();

        BeginSection("코인 · 아침 선택지");
        GUILayout.BeginHorizontal();
        GUI.enabled = live;
        if (GUILayout.Button("코인 +100")) CoinWallet.Add(100);
        GUI.enabled = live && !MorningChoice.IsOpen;
        if (GUILayout.Button("아침 선택지 열기")) MorningChoice.Open(1);
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        showMorningCards = Switch(showMorningCards, "아침 카드 골라서 제시");
        if (showMorningCards)
        {
            foreach (System.Collections.Generic.KeyValuePair<string, string> card in MorningChoice.CardList())
            {
                GUI.enabled = live && !MorningChoice.IsOpen;
                if (GUILayout.Button(card.Value))
                {
                    MorningChoice.ForcedId = card.Key;       // 그 등급 자리에 이 카드
                    MorningChoice.Open(1);
                }
            }
            GUI.enabled = true;
        }
        EndSection();

        // 캐릭터 강화(젬) 저장 데이터
        BeginSection("젬 (저장 " + GemSave.Current.clearCount + "회 클리어)");
        GUI.enabled = live;
        GUILayout.Label("특수 젬 " + GemSave.Current.specials.Count + "개 · 조각 " + GemSave.Current.shards, small);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("젬 +5 지급")) GemSave.AddGems(5);
        if (GUILayout.Button("젬 +16 (전종)"))
        {
            for (int i = 0; i < GemCatalog.Instance.gems.Count; i++) GemSave.Current.gemCounts[i]++;
            GemSave.Save();
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("특수 젬 +1 생성")) GemSave.CreateSpecial();
        if (GUILayout.Button("조각 +50")) GemSave.AddShards(50);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("클리어 횟수", GUILayout.Width(U(90f)));
        for (int n = 0; n <= 2; n++)
        {
            if (GUILayout.Button(n.ToString(), GUILayout.Width(U(40f)))) { GemSave.Current.clearCount = n; GemSave.Save(); }
        }
        if (GUILayout.Button("저장 초기화", danger)) GemSave.ResetAll();
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        EndSection();
    }

    // 갈래 2: 낮밤·기지·군락·포탑·캠프 처벌·맵
    private void DrawDayTab(GameManager gm, bool live)
    {
        DayNightCycle cycle = DayNightCycle.Instance;
        bool day = live && cycle != null && cycle.CurrentPhase == DayNightCycle.Phase.Day;

        BeginSection("낮 · 밤");
        GUILayout.BeginHorizontal();
        GUI.enabled = live && cycle != null && !gm.isBossSpawn;
        string phaseName = cycle != null && cycle.CurrentPhase == DayNightCycle.Phase.Night ? "밤" : "낮";
        if (GUILayout.Button(phaseName + " 넘기기")) cycle.SkipPhase();
        if (GUILayout.Button("밤 즉시 시작")) cycle.StartReturnPrepNow();   // 귀환 준비부터 바로 시작
        GUI.enabled = day;
        if (GUILayout.Button("낮 즉시 종료")) cycle.StartReturnPrepNow();   // 군락 미처치 페널티 확인
        GUILayout.EndHorizontal();
        GUI.enabled = live && NightDefense.Instance != null && DayNightCycle.IsNight;
        if (GUILayout.Button("대장 몬스터 즉시 소환 (밤)")) NightDefense.Instance.SpawnBossUnitNow();
        GUI.enabled = live && NightDefense.Instance != null;
        if (GUILayout.Button("기지 체력 -10", danger)) NightDefense.Instance.Damage(10);
        GUI.enabled = true;
        EndSection();

        BeginSection("군락");
        GUILayout.BeginHorizontal();
        GUI.enabled = day && ColonySystem.Instance != null;
        if (GUILayout.Button("군락 즉시 생성")) ColonySystem.Instance.SpawnNow();
        GUI.enabled = live && ColonySystem.Instance != null && ColonyNest.Alive.Count > 0;
        if (GUILayout.Button("군락 파괴", danger)) ColonySystem.Instance.BreakAllNow();
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        ColonySystem.ShowZones = Switch(ColonySystem.ShowZones, "[임시] 군락 생성 제외 구역 표시");
        EndSection();

        BeginSection("포탑");
        GUILayout.BeginHorizontal();
        GUI.enabled = live && TurretSystem.Instance != null;
        if (GUILayout.Button("포탑 전체 건설")) TurretSystem.Instance.BuildAllFree();
        if (GUILayout.Button("포탑 초기화", danger)) TurretSystem.Instance.ResetTurrets();
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        TurretSystem.ShowRange = Switch(TurretSystem.ShowRange, "포탑 사거리 원 표시 (임시)");
        EndSection();

        BeginSection("캠프 처벌");
        GUILayout.BeginHorizontal();
        GUI.enabled = live && CampLoiterPenalty.Instance != null;
        if (GUILayout.Button("캠프 처벌 +10초")) CampLoiterPenalty.Instance.AddTestSeconds(10f);   // 처벌 전: 누적 +10초 / 처벌 중: 게이지 +10
        if (GUILayout.Button("버틴 시간 +10초")) CampLoiterPenalty.Instance.AddTestOvertime(10f);  // 처벌 중: 스택 +1
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        // [임시 확인용] 캠프 처벌 확인창 (경고 영역·상점 예외 영역·수치) - CampLoiterDebug를 지울 때 같이 지울 것
        if (GUILayout.Button(CampLoiterDebug.Visible ? "캠프 처벌 확인창 닫기" : "캠프 처벌 확인창 열기")) CampLoiterDebug.Visible = !CampLoiterDebug.Visible;
        EndSection();

        // 맵 장식 시드 (같은 시드 = 같은 배치)
        BeginSection("맵 시드 : " + (MapDecorGenerator.Generated ? MapDecorGenerator.CurrentSeed.ToString() : "없음"));
        GUILayout.BeginHorizontal();
        seedInput = GUILayout.TextField(seedInput, GUILayout.Width(U(120f)));
        if (GUILayout.Button("이 시드로 생성") && int.TryParse(seedInput.Trim(), out int seed)) MapDecorGenerator.Generate(seed);
        if (GUILayout.Button("새 시드"))
        {
            MapDecorGenerator.GenerateRandom();
            seedInput = MapDecorGenerator.CurrentSeed.ToString();
        }
        GUILayout.EndHorizontal();
        EndSection();
    }

    // 갈래 3: 플레이어 상태·메인 보스·중간보스
    private void DrawBattleTab(GameManager gm, bool live)
    {
        BeginSection("플레이어");
        noHit = Switch(noHit, "피격 판정 OFF (무적)");
        GUI.enabled = live;
        bigHealth = Switch(bigHealth, "내 체력 " + testHealth.ToString("0") + " (받는 피해 측정용)");
        if (GUILayout.Button("체력 회복")) HealFull();
        GUI.enabled = true;
        EndSection();

        BeginSection("메인 보스");
        GUILayout.BeginHorizontal();
        GUI.enabled = live && !gm.isBossSpawn;
        if (GUILayout.Button(gm != null && gm.isBossSpawn ? "보스 소환됨" : "보스 즉시 소환")) SpawnBoss();
        BossPattern boss = BossPattern.Current;
        GUI.enabled = live && boss != null;
        if (GUILayout.Button("보스 체력 50%로 (광폭화 보기)")) BossHalfHealth();
        GUILayout.EndHorizontal();
        GUI.enabled = live && boss != null;
        if (GUILayout.Button("보스 체력 " + testHealth.ToString("0") + "로 (주는 피해 측정용)")) BossBigHealth();
        if (GUILayout.Button("보스 숨고르기 시작")) BossBreather();   // 지금 패턴이 끝나면(간격 대기 중이면 바로) 숨고르기
        if (boss != null && boss.Patterns.Count > 0)
        {
            string[] names = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(boss.Patterns, p => p.PatternName));
            _bossPatternIndex = GUILayout.SelectionGrid(Mathf.Clamp(_bossPatternIndex, 0, names.Length - 1), names, 2);
            if (GUILayout.Button("보스 패턴 지정 실행")) RunBossPattern(_bossPatternIndex);
        }
        GUI.enabled = true;
        EndSection();

        BeginSection("몬스터 (낮·밤)");
        spawnFast = Switch(spawnFast, "몬스터 스폰 " + fastScale.ToString("0.#") + "배");
        monsterFast = Switch(monsterFast, "몬스터 이동속도 " + fastScale.ToString("0.#") + "배 (일반 몬스터)");
        EndSection();

        // 중간보스 단계 강제 시작 (이름은 MiniBossConfig 의 표시 이름)
        BeginSection("중간보스 (다음 단계: " + (MiniBossDirector.NextStage + 1) + ")");
        GUI.enabled = live && !gm.isBossSpawn;
        MiniBossConfig.Species[] species = MiniBossConfig.Instance != null ? MiniBossConfig.Instance.species : null;
        string[] stages = new string[species != null ? species.Length : 0];
        for (int i = 0; i < stages.Length; i++) stages[i] = (i + 1) + " " + species[i].displayName;
        int stage = ButtonGrid(stages);
        if (stage >= 0) MiniBossDirector.ForceStage(stage);
        if (GUILayout.Button("보물상자 떨어뜨리기 (무리 보상)")) RewardBox.Spawn(gm.player.transform.position + Vector3.right * 4f, new Vector2Int(5, 5));
        GUI.enabled = true;
        EndSection();
    }

    // 갈래 4: 메인무기·시너지
    private void DrawWeaponTab(bool live)
    {
        bool hasMain = MainWeaponController.Current != null;
        BeginSection(hasMain ? "메인무기 확정됨" : "메인무기로 얻기");
        GUI.enabled = live && !hasMain;
        int give = ButtonGrid(MainWeaponNames);
        if (give >= 0) GiveMainWeapon(MainWeaponTypes[give]);
        GUI.enabled = live;
        if (GUILayout.Button("가진 모든 무기 초기화", danger)) ResetAllWeapons();   // 메인·보조 전부 처음 상태로
        GUI.enabled = true;
        noSkillCooldown = Switch(noSkillCooldown, "전용 스킬 쿨타임 없음");
        EndSection();

        BeginSection("무기 레벨 +1 (시너지: " + SynergyStageName() + ")");
        GUI.enabled = live;
        string[] levels = new string[MainWeaponTypes.Length];
        for (int i = 0; i < levels.Length; i++) levels[i] = MainWeaponNames[i] + " " + WeaponSynergy.Level(MainWeaponTypes[i]);
        int up = ButtonGrid(levels);
        if (up >= 0) LevelUpWeapon(MainWeaponTypes[up]);
        GUI.enabled = live && MainWeaponController.Current != null && WeaponSynergy.IsAwakening;
        if (GUILayout.Button("각성 효과 즉시 발동")) MainWeaponController.Current.TestAwakening();
        GUI.enabled = true;
        EndSection();
    }

    // 갈래 5: 능력치 막대·세부 능력치
    private void DrawStatTab(GameManager gm, bool live)
    {
        BeginSection("캐릭터 전체 능력치 (막대로 조절)");
        if (gm != null && gm.player != null) DrawStats(gm.player);
        if (GUILayout.Button("능력치 원래대로", danger)) ResetStats();
        EndSection();

        BeginSection("세부 능력치");
        showStatAdd = Switch(showStatAdd, "세부 능력치 더하기 (상점 출처로 적용)");
        if (showStatAdd) DrawStatAdd(live);
        showFinalStats = Switch(showFinalStats, "최종 능력치 확인 (출처별)");
        if (showFinalStats) DrawFinalStats();
        EndSection();
    }

    // 갈래 6: 효과음이 언제 나는지 보고 듣기
    [Range(1, 12)] public int recentSounds = 6;              // '방금 난 소리'에 보이는 줄 수
    private SfxGuide sfxGuide;
    private AudioManager.Heard[] heard = new AudioManager.Heard[0];

    private void DrawSoundTab()
    {
        AudioManager am = AudioManager.instance;
        if (am == null) return;
        if (sfxGuide == null) sfxGuide = new SfxGuide();
        // 줄 수가 그리는 도중 바뀌지 않게 배치를 정할 때만 새로 읽음
        if (Event.current.type == EventType.Layout) heard = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(am.Recent, recentSounds));

        BeginSection("방금 난 소리 (새것이 위)");
        if (heard.Length == 0) GUILayout.Label("아직 난 소리가 없습니다. 게임을 하면 여기에 이름이 나옵니다.", small);
        foreach (AudioManager.Heard h in heard)
            GUILayout.Label(Mathf.FloorToInt(Time.unscaledTime - h.time) + "초 전  " + sfxGuide.When(h) + "\n<" + SfxGuide.Name(h.clip) + ">", small);
        EndSection();

        string group = null;
        foreach (SfxGuide.Entry e in sfxGuide.entries)
        {
            if (e.group != group)
            {
                if (group != null) EndSection();
                group = e.group;
                BeginSection(group + " (누르면 재생)");
            }
            string more = e.clips.Length > 1 ? "  누를 때마다 다음 소리" : "";
            if (GUILayout.Button("▶ " + e.when + "\n<" + e.Files + ">" + more, GUI.skin.toggle)) e.Play();
        }
        if (group != null) EndSection();
    }

    private bool showMorningCards;

    // 세부 능력치(무기·총알 크기 등) 하나씩 더하거나 빼기. 상점 출처로 들어가 RunStats 규칙 그대로 계산됨
    private bool showStatAdd;
    [Min(0.001f)] public float statStepPercent = 0.05f;      // 퍼센트 능력치 한 번에 (0.05 = 5%)
    [Min(0.1f)] public float statStepFlat = 5f;              // 고정값 능력치 한 번에
    [Min(1f)] public float statStepCount = 1f;               // 횟수 능력치 한 번에

    private void DrawStatAdd(bool live)
    {
        StatCatalog sc = StatCatalog.Instance;
        GUI.enabled = live;
        foreach (StatCatalog.StatDef d in sc.stats)
        {
            if (d == null) continue;
            float v = RunStats.Get(d.stat);
            float shown = d.direction == StatDirection.Additive ? v : v - 1f;
            float step = d.unit == StatUnit.Percent ? statStepPercent : d.unit == StatUnit.Flat ? statStepFlat : statStepCount;
            GUILayout.BeginHorizontal();
            GUILayout.Label(d.name + " : " + sc.FormatDelta(d.stat, shown));
            if (GUILayout.Button("-", GUILayout.Width(U(36f)))) RunStats.AddValue(d.stat, -step, StatSource.Shop);
            if (GUILayout.Button("+", GUILayout.Width(U(36f)))) RunStats.AddValue(d.stat, step, StatSource.Shop);
            GUILayout.EndHorizontal();
        }
        GUI.enabled = true;
    }

    // 캐릭터 전체 능력치(캐릭터 기본 x 레벨업으로 얻은 능력치 x 필살기 버프)를 계산해 표시하고,
    // 막대로 정한 값이 되도록 보정값을 역산
    private void DrawStats(Player player)
    {
        GameManager gm = GameManager.instance;
        GUILayout.Label("체력 : " + Mathf.CeilToInt(gm.health) + " / " + Mathf.CeilToInt(gm.maxHealth));

        // 공격력 (기본 100%)
        float totalDamage = Mathf.Max(0.01f, Character.Damage * (1f + Gear.damage_stat) * PlayerBuff.RawDamage * RunStats.Get(RunStat.Damage));
        float damage = Slider("공격력", totalDamage * damageMultiplier, 0.1f, Mathf.Max(6f, totalDamage * 2f), v => FormatPercent(v), FormatPercent(totalDamage));
        damageMultiplier = damage / totalDamage;

        // 쿨타임 감소 (남는 쿨타임 비율로 계산, 음수면 기본보다 느림)
        float totalRemain = Mathf.Max(0.01f, Character.WeaponRate * Mathf.Max(0.05f, 1f - Gear.rate_stat) * PlayerBuff.RawRateScale * RunStats.Get(RunStat.Cooldown));
        float reduction = Slider("쿨타임 감소", 1f - totalRemain * cooldownMultiplier, -1f, 0.95f, v => FormatPercent(v), FormatPercent(1f - totalRemain));
        cooldownMultiplier = (1f - reduction) / totalRemain;

        // 스테미나 = 근접 무기 공격 속도 (기본 100%)
        float totalStamina = Mathf.Max(0.01f, Character.WeaponSpeed * (1f + Gear.stamina_stat) * PlayerBuff.RawStamina * RunStats.Get(RunStat.AttackSpeed));
        float stamina = Slider("스테미나 (공격 속도)", totalStamina * attackSpeedMultiplier, 0.1f, Mathf.Max(5f, totalStamina * 2f), v => FormatPercent(v), FormatPercent(totalStamina));
        attackSpeedMultiplier = stamina / totalStamina;

        // 이동속도 (실제 값, 메인무기 모드의 증감 포함)
        float totalMove = Mathf.Max(0.01f, player.memoryspeed * PlayerBuff.RawMoveSpeed * MainWeaponController.MoveSpeedScale * RunStats.Get(RunStat.MoveSpeed));
        float move = Slider("이동속도", totalMove * moveSpeedMultiplier, 0.5f, Mathf.Max(15f, totalMove * 2f), v => v.ToString("0.0"), totalMove.ToString("0.0"));
        moveSpeedMultiplier = move / totalMove;

        // 보유 무기의 실제 피해량
        GUILayout.Label("보유 무기 피해량", header);
        foreach (Weapon weapon in player.GetComponentsInChildren<Weapon>())
        {
            if (weapon.Data == null)
                continue;

            string main = weapon.IsMain ? " [메인]" : "";
            GUILayout.Label(weapon.Data.itemName.Trim() + main + " : " + (weapon.BaseDamage * PlayerBuff.Damage).ToString("0.#"));
        }
    }

    private bool showFinalStats;
    private bool showGimmicks;
    private string levelInput = "17";

    // 능력치 16종: 출처별 누적값(상점 / 젬 / 특수 젬 / 아침)과 계산 규칙을 거친 최종값
    private void DrawFinalStats()
    {
        StatCatalog cat = StatCatalog.Instance;
        GUILayout.Label("상점 / 젬 / 특수 젬 / 아침 → 최종", small);
        GUILayout.Label("상점 구매 " + RunStats.ShopPurchases + "회, 다음 가격 " + cat.Price(RunStats.ShopPurchases) + " 냥냥코인");
        foreach (StatCatalog.StatDef d in cat.stats)
        {
            string sources = "";
            foreach (StatSource s in (StatSource[])System.Enum.GetValues(typeof(StatSource)))
            {
                float v = RunStats.SourceTotal(d.stat, s);
                sources += (sources.Length > 0 ? " / " : "") + (Mathf.Approximately(v, 0f) ? "0" : cat.FormatDelta(d.stat, v));
            }
            float final = RunStats.Get(d.stat);
            string result = d.direction == StatDirection.Additive ? cat.FormatDelta(d.stat, final) : "x" + final.ToString("0.###");
            GUILayout.Label(d.name + " : " + sources + " → " + result);
        }
        GUILayout.Label("최대 체력 (실제) : " + Mathf.RoundToInt(GameManager.instance != null ? GameManager.instance.maxHealth : 0f));
    }

    private static float Slider(string label, float value, float min, float max, System.Func<float, string> format, string original)
    {
        GUILayout.Label(label + " : " + format(value) + "   (원래 " + original + ")");
        return GUILayout.HorizontalSlider(value, min, max);
    }

    private static string FormatPercent(float value)
    {
        return Mathf.RoundToInt(value * 100f) + "%";
    }
}
