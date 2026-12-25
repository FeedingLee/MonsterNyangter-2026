using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 플레이어 피격 등급. 경상: 일반 몬스터 / 중상: 중간보스 / 치명: 메인 보스
public enum PlayerHitGrade { Light, Medium, Fatal }

// 피해 종류. 한 번: 투사체·패턴 / 접촉: 닿아 있는 동안 이어짐 / 지속: 불길처럼 일정 간격으로 들어옴 (흔들림 없음)
public enum PlayerHitKind { Single, Contact, Dot }

// 플레이어 피격 연출 (수치는 WeaponSynergyData '타격감: 플레이어 피격')
// - 체력을 실제로 깎은 바로 뒤에만 Play를 부름 (회피 무적·패링·보호막·기지 함락·최대 체력 변화에는 부르지 않음)
// - 전 등급: 캐릭터 붉은 플래시 + 화면 가장자리 붉은 테두리 / 경상: 움찔·불꽃 / 중상·치명: 화면 흔들림. 히트스톱은 쓰지 않음
// - 체력이 lowHpRatio 이하면 테두리를 약하게 계속 유지
// - 시간은 플레이어 쪽(Unity Time)만 씀. 시간 정지의 적 시계는 읽지 않음
[DefaultExecutionOrder(8900)]   // 공격 흔들림을 모으는 HitFeedback(9000)보다 먼저: 같은 프레임의 공격 흔들림과 더해지지 않고 센 쪽만
public class PlayerHitFeedback : MonoBehaviour
{
    private const int GradeCount = 3;
    private const int NormalOrder = -8;                      // 밤 어둠(-10) 위, 되감기 시계(-5)·HUD(0)·상점(20)·레벨업(30) 아래
    private const float ContactHold = 0.1f;                  // 접촉 피해는 매 물리 프레임 들어오므로 이만큼 끊기면 끝난 것으로 봄
    private const float SustainMargin = 0.1f;                // 이어지는 피해 간격에 더하는 여유 (프레임 간격 때문에 늦게 들어와도 끊기지 않게)

    private static PlayerHitFeedback instance;
    private static WeaponSynergyData Data => WeaponSynergy.Data;

    // 확인용
    public static readonly int[] Calls = new int[GradeCount];   // 등급별로 불린 횟수
    public static int EffectCount { get; private set; }      // 플래시가 시작된 횟수 (playerHitInterval마다 1번)
    public static int WeakShakeCount { get; private set; }
    public static int StrongShakeCount { get; private set; }
    public static PlayerHitGrade LastGrade { get; private set; }
    public static bool Flashing => instance != null && instance.FlashOn;
    public static float VignetteAlpha => instance != null && instance.vignette != null && instance.vignette.enabled ? instance.vignette.color.a : 0f;
    public static int VignetteOrder => instance != null && instance.canvas != null ? instance.canvas.sortingOrder : 0;

    private SpriteRenderer body;
    private Canvas canvas;
    private RawImage vignette;
    private Texture2D texture;

    private float nextEffect;                                // 다음 플래시·테두리가 가능한 시각
    private PlayerHitGrade effectGrade;                      // 이번 간격에 나간 가장 높은 등급
    private float flashEnd;
    private readonly float[] borderUntil = new float[GradeCount];   // 등급별: 이 시각까지 테두리 유지, 그 뒤 vignetteTime에 걸쳐 사라짐
    private readonly float[] lastContact = new float[GradeCount];   // 등급별: 마지막으로 닿아 있던 시각
    private float nextShake;
    private float pendingShake;
    private bool pendingStrong;
    private bool waitedDeath;                                // 체력 0: 되감기가 시작되는지 한 프레임 기다렸는지
    private bool ended;                                      // 사망·클리어 뒤

    // 플레이어가 켜질 때 만듦 (맞기 전에도 체력이 낮으면 테두리가 보이게)
    public static void Create(Player player)
    {
        if (instance == null) instance = new GameObject("Player Hit Feedback").AddComponent<PlayerHitFeedback>();
        instance.body = player.GetComponent<SpriteRenderer>();
        if (Data.hitMaterial != null) instance.body.sharedMaterial = Data.hitMaterial;   // 몬스터와 같은 재질: 흰 번쩍임·찌그러짐을 쓸 수 있게 (평소 그림은 그대로)
    }

    private void Awake()
    {
        for (int i = 0; i < GradeCount; i++) lastContact[i] = borderUntil[i] = float.NegativeInfinity;
        System.Array.Clear(Calls, 0, GradeCount);
        EffectCount = WeakShakeCount = StrongShakeCount = 0;

        canvas = RunUI.CreateCanvas("Player Hit Vignette", NormalOrder, false);
        vignette = canvas.gameObject.AddComponent<RawImage>();   // 캔버스 크기 = 화면 전체
        texture = CreateTexture(128);
        vignette.texture = texture;
        vignette.raycastTarget = false;
        vignette.enabled = false;
    }

    private void OnDestroy()
    {
        RestoreBody();
        if (texture != null) Destroy(texture);
        if (instance == this) instance = null;
    }

    // 가운데는 비고 가장자리로 갈수록 진해지는 둥근 네모 테두리
    private static Texture2D CreateTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                float d = Mathf.Pow(Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 4f), 0.25f);   // 화면 변의 가운데 = 1
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1.02f, d)));
            }
        }
        t.SetPixels(pixels);
        t.Apply(false, true);
        return t;
    }

    // ---------------------------------------------------------------
    // 부르는 곳
    // ---------------------------------------------------------------

    // 플레이어 체력을 깎은 바로 뒤에 1번
    // sustain: 이어지는 피해가 다시 들어오는 간격(초). 그동안 테두리를 유지해 깜빡이지 않게 함 (접촉은 0이면 매 물리 프레임으로 봄)
    // shake: 공격 쪽에 이미 흔들림이 있으면 끔 (포효 실패 충격파)
    public static void Play(PlayerHitGrade grade, PlayerHitKind kind = PlayerHitKind.Single, float sustain = 0f, bool shake = true)
    {
        if (instance != null && !instance.ended && !RewindCard.Playing) instance.Hit(grade, kind, sustain, shake);
    }

    // 닿아 있지만 무적·보호막으로 피해가 없는 동안: 이미 이어지던 접촉이면 계속 닿아 있는 것으로 봄 (무적이 풀릴 때 또 흔들리지 않게)
    public static void KeepContact(PlayerHitGrade grade)
    {
        if (instance == null) return;
        int g = (int)grade;
        if (Time.time - instance.lastContact[g] < Data.contactBreakTime) instance.lastContact[g] = Time.time;
    }

    // 되감기 시작: 플래시·테두리와 아직 나가지 않은 흔들림을 지움
    public static void Clear()
    {
        if (instance == null) return;
        instance.ResetEffects();
        instance.pendingShake = 0f;
    }

    // 사망·클리어: 지우고 이번 판에는 더 표시하지 않음 (쓰러뜨린 공격의 흔들림은 남김)
    public static void End()
    {
        if (instance == null) return;
        instance.ended = true;
        instance.ResetEffects();
    }

    private void ResetEffects()
    {
        flashEnd = 0f;
        HitFeedback.StopBody(body);
        for (int i = 0; i < GradeCount; i++) borderUntil[i] = float.NegativeInfinity;
        RestoreBody();
        vignette.enabled = false;
    }

    // ---------------------------------------------------------------
    // 판정
    // ---------------------------------------------------------------
    private void Hit(PlayerHitGrade grade, PlayerHitKind kind, float sustain, bool shake)
    {
        WeaponSynergyData d = Data;
        int g = (int)grade;
        float now = Time.time;
        LastGrade = grade;
        Calls[g]++;

        // 플래시·테두리: playerHitInterval초마다 1번. 그 안에 더 높은 등급이 들어오면 테두리만 그 진하기로 올림
        bool start = now >= nextEffect;
        if (start)
        {
            nextEffect = now + d.playerHitInterval;
            flashEnd = now + d.playerFlashTime;
            EffectCount++;
            if (grade == PlayerHitGrade.Light) Punch();
        }
        if (start || grade > effectGrade)
        {
            effectGrade = grade;
            borderUntil[g] = Mathf.Max(borderUntil[g], now);
        }

        // 이어지는 피해: 다음 피해가 들어올 때까지 진하기 유지
        float hold = sustain > 0f ? sustain + SustainMargin : kind == PlayerHitKind.Contact ? ContactHold : 0f;
        if (hold > 0f) borderUntil[g] = Mathf.Max(borderUntil[g], now + hold);

        // 흔들림: 위 간격과 관계없이 따로 판단. 접촉은 등급별로 처음 닿을 때 1번
        bool newContact = kind != PlayerHitKind.Contact || now - lastContact[g] >= d.contactBreakTime;
        if (kind == PlayerHitKind.Contact) lastContact[g] = now;
        if (!shake || grade == PlayerHitGrade.Light || kind == PlayerHitKind.Dot || !newContact || now < nextShake)
            return;
        nextShake = now + d.playerShakeCooldown;
        pendingStrong = grade == PlayerHitGrade.Fatal;
        pendingShake = pendingStrong ? d.shakeStrongPower : d.shakeWeakPower;
        waitedDeath = false;
    }

    // 경상: 붉은 플래시만으로는 약해서, 흔들림 대신 몸이 움찔하고 불꽃이 튐 (그림만, 충돌체·위치는 그대로)
    private void Punch()
    {
        if (body == null) return;
        if (Data.playerLightPunch) HitFeedback.Play(HitGrade.Weak, body.bounds.center, body);
        if (Data.playerSparkSize > 0f) SpriteFx.HitSpark(body.bounds.center, Data.playerSparkSize);
    }

    // ---------------------------------------------------------------
    // 그리기
    // ---------------------------------------------------------------
    private bool FlashOn => !ended && !RewindCard.Playing && Time.time < flashEnd && Time.timeScale > 0f;   // 창이 열리면 붉게 멈춰 있지 않게 끔

    private void LateUpdate()
    {
        RestoreBody();
        GameManager gm = GameManager.instance;
        if (gm == null) return;

        UpdateShake(gm);
        UpdateVignette(gm);
        if (FlashOn && gm.health > 0f && body != null) TintBody();
    }

    private void UpdateShake(GameManager gm)
    {
        if (pendingShake <= 0f) return;
        if (gm.health <= 0f && !ended && !waitedDeath)       // 쓰러지는 대신 되감기가 시작될 수 있으므로 한 프레임 뒤에
        {
            waitedDeath = true;
            return;
        }
        HitFeedback.Shake(pendingShake);
        if (pendingStrong) StrongShakeCount++;
        else WeakShakeCount++;
        pendingShake = 0f;
    }

    private void UpdateVignette(GameManager gm)
    {
        WeaponSynergyData d = Data;
        float alpha = 0f;
        if (!ended && !RewindCard.Playing && gm.health > 0f)
        {
            alpha = Mathf.Max(BorderAlpha(PlayerHitGrade.Light, d.vignetteLight), BorderAlpha(PlayerHitGrade.Medium, d.vignetteMid), BorderAlpha(PlayerHitGrade.Fatal, d.vignetteMax));
            if (gm.health <= gm.maxHealth * d.lowHpRatio + 0.01f) alpha = Mathf.Max(alpha, d.vignetteLowHp);   // 0.01: 되감기가 정확히 30%로 채울 때 소수점 오차
        }

        bool scoping = MainWeaponController.Scoping;
        if (scoping) alpha *= d.vignetteScopeMul;             // 조준 화면은 바깥이 어두워 같은 진하기도 훨씬 붉어 보임
        vignette.enabled = alpha > 0f;
        if (alpha <= 0f) return;
        Color c = d.vignetteColor;
        vignette.color = new Color(c.r, c.g, c.b, alpha);

        // 저격 중에는 스코프 바깥 어둠보다 위
        int order = scoping ? gm.mainWeapon.heavyBowgun.scopeSortingOrder + 1 : NormalOrder;
        if (canvas.sortingOrder != order) canvas.sortingOrder = order;
    }

    private float BorderAlpha(PlayerHitGrade grade, float strength)
    {
        float over = Time.time - borderUntil[(int)grade];
        if (over <= 0f) return strength;
        return over < Data.vignetteTime ? strength * (1f - over / Data.vignetteTime) : 0f;
    }

    // 그릴 때만 지금 색에 붉은색을 곱하고, 그린 뒤 되돌림 (은신 투명도 등 다른 곳이 정한 색을 바꾸지 않음)
    private bool tinted;
    private Color original;
    private readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();

    private void TintBody()
    {
        original = body.color;
        Color c = Data.playerFlashColor;
        body.color = new Color(original.r * c.r, original.g * c.g, original.b * c.b, original.a);
        tinted = true;
        StartCoroutine(RestoreAfterRender());
    }

    private IEnumerator RestoreAfterRender()
    {
        yield return endOfFrame;
        RestoreBody();
    }

    private void RestoreBody()
    {
        if (!tinted) return;
        tinted = false;
        if (body != null) body.color = original;
    }
}
