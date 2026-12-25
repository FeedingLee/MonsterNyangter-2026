using System.Collections;
using UnityEngine;

// 광폭화(2페이즈) 연출. 보스 프리팹에 붙임
// 1) 모으기: 머리를 낮추고 떨며 붉은 불티가 몸으로 빨려 들고 주변이 어두워짐
// 2) 폭발: 귀를 세우고 외치며 붉은 충격 고리·땅 터짐·양옆 불기둥. 그대로 잠깐 버틴 뒤 포효 패턴으로 이어짐
// 3) 2페이즈 내내: 몸이 붉게 달아올라 일렁이고, 불티가 피어오르고, 입에서 뜨거운 김이 나옴
// 플레이어에게 주는 피해는 없음. 1)~2) 동안 보스는 피해를 받지 않음 (사용자 지시, BossPattern.Invincible)
public class BossEnrageFx : MonoBehaviour
{
    [Header("1. 분노 모으기")]
    [Min(0f)] public float gatherTime = 0.9f;              // 모으는 시간 (0이면 생략)
    [Min(0f)] public float gatherRadius = 5.5f;            // 불티가 모여드는 거리 (월드)
    [Min(0.02f)] public float gatherEmberInterval = 0.035f;// 불티 간격 (초)
    [Min(0.05f)] public float gatherDustInterval = 0.2f;   // 발밑 먼지 간격 (초)
    [Min(0f)] public float gatherShake = 0.05f;            // 화면 떨림 (모일수록 커져 이 값까지)
    [Min(0f)] public float trembleWidth = 0.4f;            // 몸 떨림 폭 (그림만 이동)
    [Min(0f)] public float trembleSpeed = 45f;             // 몸 떨림 빠르기
    public Color dimColor = new Color(0.08f, 0f, 0.02f, 0.45f); // 주변을 어둡게 하는 색 (알파 0이면 없음)
    [Min(0.05f)] public float dimFadeTime = 0.6f;          // 폭발 뒤 다시 밝아지는 시간
    [Header("2. 폭발")]
    [Min(0f)] public float burstHoldTime = 0.9f;           // 폭발한 자세로 버티는 시간 (이 뒤에 포효 패턴)
    [Min(0f)] public float burstShake = 0.35f;             // 화면 흔들림
    [Min(0.1f)] public float ringSize = 11f;               // 붉은 충격 고리 지름 (월드)
    public Color ringColor = new Color(1f, 0.52f, 0.36f, 0.85f);
    [Min(0)] public int pillarCount = 3;                   // 한쪽 불기둥 수 (안쪽부터 바깥으로)
    [Min(0f)] public float pillarGap = 1.35f;              // 불기둥 사이 거리
    [Min(0.1f)] public float pillarSize = 2.4f;            // 불기둥 크기 (바깥으로 갈수록 작아짐)
    [Min(0f)] public float pillarDelay = 0.09f;            // 불기둥이 차례로 솟는 간격 (초)
    [Header("3. 2페이즈 동안 남는 모습")]
    public Color glowColor = new Color(1f, 0.16f, 0.05f, 1f);   // 몸에서 나는 빛 색
    [Range(0f, 2f)] public float glowMin = 0.22f;          // 빛 세기: 가장 약할 때
    [Range(0f, 2f)] public float glowMax = 0.5f;           // 빛 세기: 가장 셀 때
    [Range(0f, 3f)] public float glowBurst = 1.5f;         // 폭발하는 순간의 빛 세기
    [Min(0f)] public float glowPeriod = 1.6f;              // 빛이 일렁이는 주기 (초)
    [Range(0f, 1f)] public float restRate = 0.35f;         // 숨고르기 중 빛 세기 배율 (불티·김은 멈춤)
    [Min(0.02f)] public float emberInterval = 0.12f;       // 피어오르는 불티 간격 (초)
    [Min(0f)] public float emberSize = 0.42f;              // 불티 크기 (월드)
    [Min(0f)] public float emberRise = 1.8f;               // 불티가 떠오르는 속도 (초당 월드 칸)
    public Color emberColor = new Color(1f, 0.45f, 0.15f, 0.95f);
    [Min(0.1f)] public float hotBreathInterval = 2.4f;     // 뜨거운 김 간격 (초)
    [Min(0f)] public float hotBreathSize = 1.5f;           // 뜨거운 김 크기 (0이면 없음)
    public Color hotBreathColor = new Color(1f, 0.5f, 0.35f, 0.5f);

    private BossPattern boss;
    private SpriteRenderer heat;
    private SpriteRenderer dim;
    private float glow, dimAlpha, emberClock, breathClock, pulseClock;
    private bool gathering;
    private int playStamp = -10;
    public bool Playing => boss != null && boss.isBossLive && Time.frameCount - playStamp <= 1;   // 광폭화 동작 중 (매 프레임 갱신이라 중간에 끊겨도 무적이 남지 않음)

    public bool Raging { get; private set; }               // 확인용: 폭발한 뒤 2페이즈 모습이 켜져 있음
    public float Glow => glow;                             // 확인용: 지금 빛 세기

    private void Awake() { boss = GetComponent<BossPattern>(); }
    private void OnEnable() { ResetAll(); }
    private void OnDisable() { ResetAll(); }

    private void ResetAll()
    {
        Raging = gathering = false;
        glow = dimAlpha = emberClock = breathClock = pulseClock = 0f;
        if (heat != null) Destroy(heat.gameObject);
        heat = null;
        if (dim != null) Destroy(dim.gameObject);
        dim = null;
        if (boss != null && boss.Body != null) HitFeedback.SetGlow(boss.Body, Color.clear);
    }

    public IEnumerator Enter()
    {
        boss.holdStill = true;
        gathering = true;
        float t = 0f, ember = 0f, dust = gatherDustInterval, shake = 0f;
        bool right = false;
        while (t < gatherTime && boss.isBossLive)
        {
            playStamp = Time.frameCount;
            float dt = TimeStop.Boss.deltaTime;
            t += dt; ember += dt; dust += dt; shake += dt;
            float k = Mathf.Clamp01(t / gatherTime);
            boss.ShowPose(0f);                             // 머리를 낮추고 웅크림
            boss.LeanTo(new Vector2(Mathf.Sin(t * trembleSpeed) * trembleWidth * k, 0f));
            glow = Mathf.Lerp(0f, glowMax, k * k);
            dimAlpha = Mathf.SmoothStep(0f, 1f, k * 1.6f);
            using (new TimeStop.FxScope(TimeStop.Boss))
            {
                while (ember >= gatherEmberInterval) { ember -= gatherEmberInterval; SpriteFx.RageGather(boss.transform.position, gatherRadius, emberSize * 1.3f, emberColor); }
                if (dust >= gatherDustInterval) { dust = 0f; right = !right; SpriteFx.BossStepDust(boss.Foot(right), Mathf.Lerp(1f, 1.8f, k), right); }
            }
            if (shake >= 0.1f) { shake = 0f; CameraShake.Play(gatherShake * k, 0.1f); }
            yield return null;
        }
        gathering = false;
        if (!boss.isBossLive) { boss.holdStill = false; yield break; }

        Raging = true;
        glow = glowBurst;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling);
        CameraShake.Play(burstShake, 0.5f);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.RageBurst(boss.Feet, ringSize, ringColor);
        t = 0f;
        int pillar = 0;
        bool second = false;
        while (t < burstHoldTime && boss.isBossLive)
        {
            playStamp = Time.frameCount;
            boss.ShowPose(5f);                             // 귀를 세우고 외치는 자세
            using (new TimeStop.FxScope(TimeStop.Boss))
            {
                while (pillar < pillarCount && t >= pillar * pillarDelay) { SpriteFx.RagePillars(boss.Feet, boss.footSpread + 1.2f + pillar * pillarGap, pillarSize * (1f - 0.18f * pillar)); pillar++; }
                if (!second && t >= 0.22f) { second = true; SpriteFx.RageRing(boss.Feet, ringSize * 0.7f, ringColor); }
            }
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }
        boss.holdStill = false;
    }

    private void LateUpdate()
    {
        if (boss == null) return;
        float dt = TimeStop.Boss.deltaTime;
        if (!boss.isBossLive)
        {
            Raging = gathering = false;                    // 쓰러짐: 몸과 땅의 빛이 서서히 꺼짐
            glow = Mathf.MoveTowards(glow, 0f, dt);
        }
        if (Raging)
        {
            bool rest = boss.Breathing;
            pulseClock += dt;
            float wave = glowPeriod > 0f ? 0.5f - 0.5f * Mathf.Cos(pulseClock / glowPeriod * Mathf.PI * 2f) : 1f;
            glow = Mathf.Lerp(glow, Mathf.Lerp(glowMin, glowMax, wave) * (rest ? restRate : 1f), 1f - Mathf.Exp(-4f * dt));
            if (!rest) RageSparks(dt);
        }
        if (!gathering && dimAlpha > 0f) dimAlpha = Mathf.MoveTowards(dimAlpha, 0f, dt / dimFadeTime);
        if (boss.Body != null) HitFeedback.SetGlow(boss.Body, new Color(glowColor.r, glowColor.g, glowColor.b, glow));
        ApplyHeat();
        ApplyDim();
    }

    private void RageSparks(float dt)
    {
        emberClock += dt; breathClock += dt;
        using (new TimeStop.FxScope(TimeStop.Boss))
        {
            while (emberClock >= emberInterval) { emberClock -= emberInterval; SpriteFx.RageEmber(boss.Body.bounds, emberSize, emberRise, emberColor); }
            if (breathClock < hotBreathInterval || hotBreathSize <= 0f || boss.IsBossDashing) return;
            breathClock = 0f;
            SpriteFx.BossBreath(boss.MouthPoint(), hotBreathSize, hotBreathColor);
        }
    }

    // 발밑 땅의 붉은 빛: 몸의 빛과 함께 세졌다 약해짐
    private void ApplyHeat()
    {
        float a = boss.auraColor.a * Mathf.Clamp01(glow / Mathf.Max(0.01f, glowMax));
        if (boss.Airborne) a = 0f;                         // 뛰어오른 동안에는 땅에 없음
        if (a <= 0.001f) { if (heat != null) heat.enabled = false; return; }
        if (heat == null) heat = SpriteFx.RageHeat(boss.Body);
        heat.enabled = true;
        heat.color = new Color(boss.auraColor.r, boss.auraColor.g, boss.auraColor.b, a);
        heat.transform.position = transform.position + Vector3.up * boss.auraOffsetY;
        Vector3 s = transform.lossyScale;
        heat.transform.localScale = new Vector3(boss.auraScale / Mathf.Max(0.01f, Mathf.Abs(s.x)), boss.auraScale / Mathf.Max(0.01f, Mathf.Abs(s.y)), 1f);
    }

    // 보스 뒤쪽 화면 전체를 어둡게 (보스·플레이어는 그대로 보임)
    private void ApplyDim()
    {
        float a = dimColor.a * dimAlpha;
        if (a <= 0.001f) { if (dim != null) dim.enabled = false; return; }
        if (dim == null) dim = SpriteFx.RageDim(boss.Body);
        Rect screen = SynergyAwakening.ScreenRect();
        dim.enabled = true;
        dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, a);
        dim.transform.position = new Vector3(screen.center.x, screen.center.y, 0f);
        dim.transform.localScale = new Vector3(screen.width + 4f, screen.height + 4f, 1f);
    }
}
