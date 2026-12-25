using System.Collections;
using UnityEngine;

public class BossPattern : MonoBehaviour
{
    Rigidbody2D BossRigid;                   // 발사 오브젝트(Boss) 의 Rigidbody2D
    Animator anim;
    SpriteRenderer spriter;
    Collider2D coll;

    public Rigidbody2D targetRigid;          // 플레이어 추적
    public Spawner spawner;                  // 보스스폰을 위해 선언

    [Header("# Multi-Directional Firing")]   // 전방향 발사 관련 변수
    public int MBulletCount;                 // 발사 갯수
    public float MBossBulletDamage;          // 발사 데미지
    public float MFireSpeed;                 // 발사 속도

    [Header("# One-Directional Firing")]     // 단일방향 발사 관련 변수
    public int OBulletCount;                 // 발사 갯수
    public float OBossBulletDamage;          // 발사 데미지
    public float OFireSpeed;                 // 발사 속도

    [Header("# BossDash")]
    public float DashSpeed;                  // 돌진 속도
    public bool IsBossDashing;               // 보스 돌진 상태 체크
    public float BossDashDamage;             // 보스 돌진 데미지
    public float BossDashDelay;              // 보스 돌진 대기 시간
    [Min(0.1f)] public float dashTime = 2.3f;  // 돌진 최대 시간 (예고 화살표 길이 = 속도 x 시간). 속도 30% 올리며 거리는 그대로 두려고 3 → 2.3
    [Min(0.1f)] public float dashWarnWidth = 3f; // 돌진 예고 화살표 크기 (월드, 몸 판정 폭)
    public Vector2 warnBodyHalf = new Vector2(2.6f, 3.8f);  // 예고 화살표가 비켜 갈 보스 몸 크기의 절반 (가로, 세로. 돌진·광폭 돌진·레이저·회전 불길 공용)
    [Min(0f)] public float warnBodyGap = 0.1f;              // 몸 가장자리와 첫 화살표 사이 간격 (월드)
    [Header("# 발 위치 (발밑 먼지·땅 튀김·착지 불꽃을 두는 자리)")]
    [Min(0f)] public float hitSparkScale = 2f;       // 맞을 때 튀는 별빛 크기 (일반 몬스터 = 1)
    [Min(0f)] public float footDrop = 3.2f;                 // 몸 가운데에서 발끝까지 거리 (월드). 2.5는 주둥이 높이라 이펙트가 얼굴을 가림
    [Min(0f)] public float footSpread = 2.1f;               // 몸 가운데에서 양발까지 가로 거리 (월드)
    public Vector3 Feet => transform.position + Vector3.down * footDrop;
    public Vector3 Foot(bool right) => Feet + Vector3.right * (right ? footSpread : -footSpread);
    [Min(1f)] public float bossMass = 100000f;  // 보스 질량: 플레이어(15)가 몸으로 밀어도 움직이지 않게 (돌진·이동은 속도·MovePosition이라 영향 없음)

    [Header("# BossState")]
    public float interval;                   // 사용 안 함(patternInterval로 대체)
    public float BossSpeed;                  // 보스 이동 속도
    public float currentHp;                  // 보스 현재 체력
    public float maxHp;                      // 보스 최대 체력
    public bool isBossLive;                  // 보스 생존 확인
    public bool isBossTired;                 // 보스 지침 상태 확인
    public bool isBossAttacking;             // 보스 공격 상태 확인
    public float MaxDamage;                  // 보스가 한번에 입을 수 있는 최대 피해량
    [Header("칼날 연속 쏘기")]
    [Min(0f)] public float bladeTurnSpeedMax = 23f; // 발사 중 조준 회전 상한(도/초)
    [Min(1)] public int bladeCountMin = 8; // 1페이즈 발사 수 최소
    [Min(1)] public int bladeCountMax = 12; // 1페이즈 발사 수 최대
    [Min(0f)] public float bladeInterval = 0.1f; // 1페이즈 발사 간격(초)
    [Min(1)] public int enrageBladeCountMin = 12; // 2페이즈 발사 수 최소
    [Min(1)] public int enrageBladeCountMax = 18; // 2페이즈 발사 수 최대
    [Min(0f)] public float enrageBladeInterval = 0.0667f; // 2페이즈 발사 간격(초)
    [Header("보스 패턴 사이클")]
    [Min(0f)] public float patternInterval = 4f; // 패턴 사이 간격(초)
    [Min(0f)] public float enrageIntervalMul = 0.75f; // 2페이즈 간격 배율
    [Min(0f)] public float breatherMaxTime = 6f; // 1페이즈 숨고르기 최대 시간
    [Min(0f)] public float breatherBreakDamage = 200f; // 1페이즈 숨고르기 종료 피해
    [Min(0f)] public float enrageBreatherMaxTime = 4f; // 2페이즈 숨고르기 최대 시간
    [Min(0f)] public float enrageBreatherBreakDamage = 150f; // 2페이즈 숨고르기 종료 피해
    [Range(0f, 1f)] public float enragePhaseRatio = 0.5f; // 광폭화 진입 체력 비율
    [Range(0.1f, 2f)] public float enrageMoveMul = 0.7f; // 체력 절반 아래에서 걷는 속도 배율 (예전 0.5)
    [Min(0)] public int cycleSideCount = 2; // 견제 패턴 횟수
    [Min(0)] public int cycleMidCountMin = 1; // 중간급 최소 횟수
    [Min(0)] public int cycleMidCountMax = 2; // 중간급 최대 횟수
    public bool logCycle; // 사이클 로그
    [Header("칼날 연속 쏘기 연출")]
    [Min(0f)] public float bladeWindup = 0.35f; // 첫 칼날 전 준비 시간 (입 앞에 빛이 모이고 먼지가 일어남)
    [Min(0f)] public float bladeSlashSize = 3.6f;            // 칼날을 뒤따르는 큰 초승달 바람 크기
    [Min(0f)] public float bladeWindSize = 3.2f;             // 칼날을 뒤따르는 작은 초승달 바람 크기 (칼날 폭 3.1과 비슷하게)
    [Min(0f)] public float bladeWindSpeed = 6f;              // 뒤따르는 바람이 흘러가는 속도 (초당 월드 칸. 칼날 속도 OFireSpeed 6.5보다 조금 느리게)
    [Min(1f)] public float bladeWindFps = 14f;               // 바람 그림 넘김 속도 (7장. 낮을수록 오래 따라감)
    public Color bladeWindColor = new Color(1f, 1f, 1f, 0.55f);   // 바람 색·진하기
    [Min(0.01f)] public float bladeGhostInterval = 0.04f; // 날아가는 칼날이 잔상을 남기는 간격
    [Min(0.01f)] public float bladeGhostLife = 0.22f; // 잔상이 사라지는 시간
    [Min(0f)] public float bladeTrailTime = 1.5f; // 발사 뒤 잔상을 남기는 시간
    public Color bladeGhostColor = new Color(0.8f, 0.92f, 1f, 0.4f); // 잔상 색
    [Header("제자리 연출")]
    [Min(0f)] public float stillFrameDelay = 0.12f; // 이 시간 동안 위치가 그대로면 서 있는 그림으로 고정 (제자리에서 다리가 움직이지 않게)
    public string[] stillFramePrefixes = { "Anjanath_move_", "Anjanath_tired_" }; // 걷는 그림 이름 앞부분 (이 그림들만 첫 장 '00'으로 고정)
    [Min(0.05f)] public float breathInterval = 1.7f; // 숨고르기 입김 간격
    [Min(0.1f)] public float breathSize = 1.1f; // 숨고르기 입김 크기 (월드)
    [Range(0f, 0.5f)] public float breathMouthDrop = 0.24f; // 입 위치: 그림 가운데에서 그림 높이의 이 비율만큼 아래
    [Range(0f, 0.2f)] public float stillChestWiden = 0.035f; // 서 있는 동안 숨쉬기: 몸통이 옆으로 넓어지는 정도 (그림 폭 대비, 발과 머리 끝은 그대로)
    [Range(0f, 0.1f)] public float stillBodyRise = 0.009f; // 서 있는 동안 숨쉬기: 몸통이 위로 올라가는 정도 (그림 높이 대비)
    [Min(0.2f)] public float stillBreathPeriod = 2.8f; // 숨 한 번 주기 (초)
    [Min(1f)] public float tiredBreathScale = 1.4f; // 숨고르기 중에는 숨이 이 배율만큼 빠름
    public Vector2 blinkInterval = new Vector2(2.2f, 4.5f); // 서 있는 동안 눈 깜빡임 간격 범위 (초)
    [Min(0f)] public float blinkTime = 0.13f; // 눈을 감고 있는 시간 (0이면 깜빡이지 않음)
    [Min(0.1f)] public float walkStepsPerSecond = 1.2f; // 걷는 애니가 기본 속도일 때 1초에 딛는 걸음 수 (발 구르기 속도를 맞출 때 기준)
    [Min(0f)] public float dashReadyDustInterval = 0.6f; // 돌진 준비 동안 발밑 먼지가 이는 간격 (0이면 없음)
    [Min(1f)] public float poseFps = 12f; // 자세 그림을 넘기는 빠르기 (초당 장수). 자세를 잡을 때·풀 때 사이 그림을 이 속도로 지나가 애니메이션처럼 보임
    [Min(0)] public int dashPawFrom = 0; // 돌진 준비 '땅 긁기' 반복: 준비 그림 이 번호부터
    [Min(0)] public int dashPawTo = 2; // 이 번호까지 왕복 (머리를 낮췄다 드는 3장. 귀를 세운 그림은 넣지 않음: 반복에 넣으면 깜빡거림)
    [Min(1f)] public float dashPawFps = 7f; // 땅 긁기 반복 빠르기 (초당 장수)
    [Min(0f)] public float dashReadySnapTime = 0.45f; // 돌진 직전 이 시간 동안 귀를 세운 마지막 자세로 넘어감 (곧 달려온다는 신호)
    [Range(0f, 0.5f)] public float breathRestRate = 0.22f; // 숨쉬기: 숨을 내쉰 뒤 쉬는 구간 비율 (쉼 없이 부풀면 심장이 뛰는 것처럼 보임)
    [Header("몸 전체 동작: 내려찍기·몸 당기기 (그림만 움직이고 충돌체는 그대로)")]
    [Min(0.05f)] public float slamAirTime = 0.42f; // 내려찍기: 떠 있는 시간
    [Range(0.2f, 0.9f)] public float slamRiseRatio = 0.66f; // 떠 있는 시간 중 올라가는 비율 (클수록 떨어질 때 빠르고 무거움)
    [Min(0f)] public float slamCrouchTime = 0.24f; // 뛰기 전에 머리를 낮추고 웅크리는 시간
    [Min(0f)] public float slamHoldTime = 0.24f; // 찍은 뒤 웅크린 채 버티는 시간
    public float slamFrameDrop = 8f; // 내려찍는 그림 높이 보정 (그림 픽셀, 양수 = 아래로)
    public Vector2 slamShadowOffset = new Vector2(2f, -100f); // 그림자 위치 (보스 그림 중심 기준 픽셀)
    [Range(0.3f, 1f)] public float slamShadowShrink = 0.8f; // 가장 높이 떴을 때 그림자 크기
    [Min(0.1f)] public float leanSpeed = 9f; // 몸을 당기거나 내미는 빠르기
    [Header("플레이어를 벽으로 밀지 않기")]
    [Min(0f)] public float pinTouchGap = 0.12f; // 보스와 플레이어 사이가 이 거리 안이면 닿은 것으로 봄
    [Min(0f)] public float pinWallGap = 0.2f; // 플레이어가 밀리는 쪽으로 이 거리 안에 벽이 있으면 보스가 더 나아가지 않음
    [Min(0f)] public float shakeDuration = 0.3f; // 몸 털기 시간
    [Min(0f)] public float shakeWidth = 0.12f; // 몸 털기 좌우 폭
    [Min(0f)] public float auraScale = 8f; // 광폭화 때 발밑 땅의 붉은 빛 크기 (월드 단위 폭)
    public float auraOffsetY = -2.7f; // 발밑 붉은 빛 위치 (보스 중심 기준)
    public Color auraColor = new Color(1f, 0.2f, 0.1f, 0.5f); // 발밑 붉은 빛 색 (가장 셀 때)

    public Coroutine repeatActionCoroutine;  // 실행 중인 코루틴을 저장할 변수

    public static BossPattern Current { get; private set; } // 현재 활성화된 보스

    // 보스가 향할 위치 (미끼의 보스 적용 시간 동안은 미끼 위치)
    public Vector2 TargetPosition => Decoy.GetBossTarget(targetRigid.position);

    private RigidbodyConstraints2D defaultConstraints; // 돌진 대기 전 Rigidbody 제약
    private int phase = 1, cycleStep, remaining;
    private float breatherDamage;
    private bool breathing;
    private bool phaseRoarPending;
    private int manualIndex = -1;            // 테스트 모드 지정 실행 대기 패턴 (사이클이 간격 대기 중이면 바로, 패턴·숨고르기 중이면 끝난 직후 실행. 병렬 실행 없음)
    public static int RunningCount { get; internal set; }   // 확인용: 지금 실행 중인 패턴 수 (1을 넘으면 겹침)
    public static int MaxRunningCount;                      // 확인용: 측정 동안 동시에 실행된 최대 패턴 수
    [HideInInspector] public bool holdStill; // 패턴 중 제자리 정지 (포효·화염의 벽)
    private IBossPattern previousPattern;
    private readonly System.Collections.Generic.List<IBossPattern> patterns = new System.Collections.Generic.List<IBossPattern>();
    public int Phase => phase;
    public bool Breathing => breathing;
    private BossEnrageFx enrageFx;
    public bool Invincible => enrageFx != null && enrageFx.Playing;   // 광폭화 동작(모으기~폭발) 동안만 피해를 받지 않음
    public SpriteRenderer Body => spriter;                 // 보스 그림 (바닥 이펙트 앞뒤 정렬 기준)
    public float FeetY => transform.position.y - 2.5f;     // 발 높이 (이펙트가 이보다 위에 있으면 보스 뒤)
    public System.Collections.Generic.IReadOnlyList<IBossPattern> Patterns => patterns;

    private void Awake()
    {
        enrageFx = GetComponent<BossEnrageFx>();
        coll = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();
        spriter = GetComponent<SpriteRenderer>();
        BossRigid = GetComponent<Rigidbody2D>();
        targetRigid = GameManager.instance.player.GetComponent<Rigidbody2D>();
        defaultConstraints = BossRigid.constraints;
        BossRigid.mass = bossMass;
        baseMaxHp = maxHp;
        patterns.Add(new BuiltinPattern("돌 던지기", BossPatternTier.Side, b => { b.Fire(); return null; }));
        patterns.Add(new BuiltinPattern("칼날 연속 쏘기", BossPatternTier.Side, b => b.BladePattern()));
        patterns.Add(new BuiltinPattern("돌진", BossPatternTier.Mid, b => b.DashPattern()));
        patterns.Add(new BuiltinPattern("점프 착지", BossPatternTier.Mid, b => b.GetComponent<BossReposition>().RunLandingPattern()));
        foreach (IBossPattern p in GetComponents<IBossPattern>()) if (p != null && !patterns.Contains(p)) patterns.Add(p);
    }

    private float baseMaxHp;                     // 인스펙터에 설정한 원래 최대 체력 (맹수의 분노 배율 적용 전)
    private float stunEndTime;                   // 마비 두꺼비로 이동이 멈춘 시각까지

    // seconds초 동안 이동만 멈춤 (돌진 등 패턴은 그대로)
    public void Stun(float seconds)
    {
        if (isBossLive && seconds > 0f)
        {
            stunEndTime = Mathf.Max(stunEndTime, TimeStop.Boss.time + seconds);
        }
    }

    private void OnEnable()
    {
        phase = 1; cycleStep = 0; remaining = 0; previousPattern = null; breatherDamage = 0f; breathing = false; phaseRoarPending = false;
        manualIndex = -1; RunningCount = 0; holdStill = false; eyesClosed = false;
        IsBossDashing = false;
        maxHp = baseMaxHp * RunStats.Get(RunStat.BossHp);   // 맹수의 분노: 보스 체력 증가 (밤 강화는 적용 안 됨)
        currentHp = maxHp;
        isBossLive = true;
        isBossTired = false;
        isBossAttacking = false;
        coll.enabled = true;
        BossRigid.simulated = true;
        BossRigid.constraints = defaultConstraints;
        spriter.color = Color.white;
        spriter.sortingOrder = 2;
        anim.SetBool("Dead", false);
        anim.SetBool("isBossDash", false);
        anim.SetBool("isBossDashReady", false);
        anim.SetBool("isBossTired", false);
        dashVelocity = Vector2.zero;
        SetAnimSpeed(1f);
        stepApplied = false;
        slamClock = -1f; slamLand = null; roarWalkStamp = -10; lean = Vector2.zero;
        nextBlink = TimeStop.Boss.time + 2f;
        HitFeedback.RegisterBoss(spriter);                   // 보스는 피격 플래시·찌그러짐을 약하게

        // 이미 나와 있는 잡몹과 충돌하지 않도록 설정 (이후 스폰되는 잡몹은 Enemy.OnEnable에서 처리)
        Current = this;
        foreach (Enemy enemy in FindObjectsOfType<Enemy>())
        {
            IgnoreCollisionWith(enemy.GetComponent<Collider2D>());
        }
    }

    private void OnDisable()
    {
        repeatActionCoroutine = null;                        // 꺼지면 코루틴도 멈추므로 다시 켜졌을 때 새로 시작
        ClearHazards(false);
        if (slamShadow != null) slamShadow.enabled = false;
        if (spriter != null) HitFeedback.SetOffset(spriter, Vector2.zero);
        if (Current == this)
        {
            Current = null;
        }
    }

    // 보스와 지정한 콜라이더의 충돌을 무시
    public void IgnoreCollisionWith(Collider2D other)
    {
        Physics2D.IgnoreCollision(coll, other, true);
    }

    private void FixedUpdate()
    {
        if (!GameManager.instance.isLive)
            return;

        // 보스가 돌진 패턴시 or 보스 사망시 이동 막음
        if (IsBossDashing || !isBossLive || breathing || holdStill ||   // 숨고르기·포효·화염의 벽 중에는 제자리 대기
            !transform.GetComponent<BossReposition>().isBossMove)
        {
            if (!IsBossDashing) BossRigid.linearVelocity = Vector2.zero;   // 멈춰 있는 동안 부딪혀 생긴 속도가 남아 밀려나지 않게
            return;
        }

        // 마비 두꺼비: 이동만 멈춤 (원거리 패턴은 계속)
        if (TimeStop.Boss.time < stunEndTime)
            return;

        // 보스 이동 로직
        Vector2 dirVec = TargetPosition - BossRigid.position;   // 큰 몬스터라 텐트 울타리는 그냥 지나감 (CampZone이 충돌을 꺼 줌)
        Vector2 nextVec = dirVec.normalized * BossSpeed * TimeStop.Boss.fixedDeltaTime;
        if (PlayerPinned(dirVec.normalized, nextVec.magnitude))
        {
            BossRigid.linearVelocity = Vector2.zero;                  // 벽에 막힌 플레이어를 더 밀면 벽 밖으로 밀려남
            return;
        }
        BossRigid.MovePosition(BossRigid.position + nextVec);
    }

    private static readonly RaycastHit2D[] pinHits = new RaycastHit2D[8];
    private Collider2D targetCollider;
    public static int PinnedStopCount;   // 확인용: 벽에 막힌 플레이어 앞에서 멈춘 물리 프레임 수

    // 보스가 밀고 있는 플레이어가 그 방향으로 벽에 막혀 있는지
    private bool PlayerPinned(Vector2 dir, float step)
    {
        if (targetCollider == null) targetCollider = targetRigid.GetComponent<Collider2D>();
        if (targetCollider == null || dir == Vector2.zero) return false;
        if (Vector2.Dot(targetRigid.position - BossRigid.position, dir) <= 0f) return false;
        if (coll.Distance(targetCollider).distance > pinTouchGap) return false;
        // 몸 충돌체만, 통과 영역(트리거)은 빼고 확인 (플레이어에는 재배치용 큰 영역 충돌체도 붙어 있어 전부 던지면 멀리 있는 벽까지 걸림)
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = Physics2D.GetLayerCollisionMask(targetCollider.gameObject.layer) };
        int n = targetCollider.Cast(dir, filter, pinHits, step + pinWallGap, true);
        for (int i = 0; i < n; i++)
        {
            Collider2D c = pinHits[i].collider;
            if (c != null && c.CompareTag("Wall")) { PinnedStopCount++; return true; }
        }
        return false;
    }

    public IEnumerator RepeatAction()
    {
        while (isBossLive)
        {
            if (breathing) { yield return StartCoroutine(Breather()); continue; }
            // 패턴 간격 (지정 실행이 들어오면 대기를 끊고 바로 실행)
            float wait = patternInterval * (phase == 2 ? enrageIntervalMul : 1f), waited = 0f;
            // 광폭화는 남은 간격을 기다리지 않고 바로 시작
            while (waited < wait && manualIndex < 0 && !breathing && !phaseRoarPending) { waited += TimeStop.Boss.deltaTime; yield return null; }
            if (breathing) continue;                         // 테스트 모드 '보스 숨고르기 시작': 간격 대기 중이면 바로 숨고르기
            if (manualIndex >= 0)
            {
                // 테스트 모드 지정 실행: 사이클 위치·횟수는 그대로, 한 번에 하나만
                IBossPattern manual = manualIndex < patterns.Count ? patterns[manualIndex] : null;
                manualIndex = -1;
                if (manual != null && isBossLive)
                {
                    if (logCycle) Debug.Log($"[BossCycle] t={Time.time:F2} 지정 실행 {manual.PatternName} {Phase}");
                    previousPattern = manual;
                    yield return RunPattern(manual);
                }
                continue;
            }
            if (phaseRoarPending)
            {
                // 2페이즈 진입 직후 포효 확정 시전 (포효가 없으면 바로 다음 패턴). 사이클 횟수에는 넣지 않음
                if (logCycle) Debug.Log($"[BossCycle] t={Time.time:F2} {(phaseRoarPending ? "2페이즈 확정" : "지정 실행")} 포효 {Phase}");
                phaseRoarPending = false;
                IEnumerator roar = OnEnragePhase();
                if (roar != null) { previousPattern = GetComponent<BossRoarPattern>(); yield return RunTracked(roar); continue; }
            }
            IBossPattern chosen = ChoosePattern();
            if (chosen == null) continue;
            if (logCycle) Debug.Log($"[BossCycle] t={Time.time:F2} {(cycleStep == 0 ? "견제" : cycleStep == 1 ? "중간급" : "대형급")} {chosen.PatternName} {Phase}");
            previousPattern = chosen;
            yield return RunPattern(chosen);
            remaining--;
            if (remaining <= 0)
            {
                if (cycleStep == 2) { cycleStep = 0; breathing = patterns.Exists(p => p.Tier == BossPatternTier.Big); breatherDamage = 0f; }
                else cycleStep++;
            }

            // 2페이즈 연계: 화염의 벽 2 뒤 불길이 남아 있으면 간격 없이 견제 패턴 1회 (사이클 횟수에는 넣지 않음)
            if (phase == 2 && chosen is BossFlameRowPattern && BossFlameRowPattern.FlamesActive && isBossLive && !breathing)
            {
                var sides = patterns.FindAll(p => p.Tier == BossPatternTier.Side);
                if (sides.Count > 1) sides.Remove(previousPattern);
                if (sides.Count > 0)
                {
                    IBossPattern side = sides[Random.Range(0, sides.Count)];
                    if (logCycle) Debug.Log($"[BossCycle] t={Time.time:F2} 연계견제 {side.PatternName} {Phase}");
                    previousPattern = side;
                    yield return RunPattern(side);
                }
            }
        }
    }

    private IBossPattern ChoosePattern()
    {
        for (int n = 0; n < 3; n++)
        {
            if (remaining <= 0) remaining = cycleStep == 0 ? cycleSideCount : cycleStep == 1 ? Random.Range(cycleMidCountMin, cycleMidCountMax + 1) : 1;
            BossPatternTier tier = cycleStep == 0 ? BossPatternTier.Side : cycleStep == 1 ? BossPatternTier.Mid : BossPatternTier.Big;
            var candidates = patterns.FindAll(p => p.Tier == tier);
            if (candidates.Count > 1) candidates.Remove(previousPattern);
            if (candidates.Count > 0) return candidates[Random.Range(0, candidates.Count)];
            remaining = 0; cycleStep = (cycleStep + 1) % 3;
            }
        return null;
    }

    private IEnumerator Breather()
    {
        float t = 0f, huff = breathInterval * 0.6f; isBossAttacking = true;
        // 숨고르기 표시: 눈 감은 그림(LateUpdate에서 같은 이름 프레임으로 바꿈) + 머리 위 기절 별
        eyesClosed = true;
        BossFxArt art = GetComponent<BossFxArt>();
        DizzyStars.Stop(breatherStun);
        breatherStun = art != null ? art.StunOn(transform, true) : null;
        breatherFrame = Time.frameCount;
        while (isBossLive && t < (phase == 2 ? enrageBreatherMaxTime : breatherMaxTime) && breatherDamage < (phase == 2 ? enrageBreatherBreakDamage : breatherBreakDamage))
        {
            t += TimeStop.Boss.deltaTime; huff += TimeStop.Boss.deltaTime; breatherFrame = Time.frameCount;
            if (huff >= breathInterval) { using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossBreath(MouthPoint(), breathSize); huff = 0f; }   // 입에서 나오는 김
            yield return null;
        }
        eyesClosed = false;
        DizzyStars.Stop(breatherStun); breatherStun = null;

        // 피해 누적으로 풀렸으면 짧게 몸 털기 (좌우로 흔든 뒤 제자리)
        if (breatherDamage >= (phase == 2 ? enrageBreatherBreakDamage : breatherBreakDamage) && isBossLive)
        {
            Vector3 basePos = transform.position;
            float s = 0f;
            while (s < shakeDuration && isBossLive)
            {
                s += TimeStop.Boss.deltaTime;
                float side = Mathf.Sin(s / Mathf.Max(0.01f, shakeDuration) * Mathf.PI * 6f) * shakeWidth;
                transform.position = basePos + new Vector3(side, 0f, 0f);
                yield return null;
            }
            transform.position = basePos;
        }
        breathing = false; isBossAttacking = false;
    }

    // 입 위치 (정면 그림: 가운데보다 조금 아래)
    public Vector3 MouthPoint()
    {
        Bounds b = spriter.bounds;
        return b.center + Vector3.down * (b.size.y * breathMouthDrop);
    }

    // 제자리에 서 있는 동안에는 걷는 그림을 첫 장으로 고정
    // (서기·지침 애니가 걷는 그림이라, 숨고르기·포효·패턴 대기처럼 멈춰 있을 때도 다리가 움직여 보였음)
    private Vector2 lastSeenPos;
    private float lastMoveTime;
    private Texture bodyTexture;
    private readonly System.Collections.Generic.Dictionary<string, Sprite> seenFrames = new System.Collections.Generic.Dictionary<string, Sprite>();
    public bool StillFrameShown { get; private set; }   // 확인용: 이번 프레임에 서 있는 그림으로 고정했는지

    private bool breathApplied;
    private float breathClock;

    // 서 있는 그림으로 고정된 동안만: 발과 머리 끝은 그대로 두고 몸통이 아주 조금 넓어졌다 줄어 숨쉬는 것처럼 (셰이더에서 그림 안쪽만 움직임)
    // 들이쉼 → 내쉼 → 잠깐 쉼 순서라 일정하게 뛰는 것처럼 보이지 않음. 패턴 자세를 잡는 동안에는 하지 않음
    private void BreatheWhenStill()
    {
        Sprite s = spriter.sprite;
        if (!StillFrameShown || posing || s == null || (stillChestWiden <= 0f && stillBodyRise <= 0f))
        {
            if (breathApplied) { HitFeedback.ClearBreath(spriter); breathApplied = false; breathClock = 0f; }
            return;
        }
        breathClock += TimeStop.Boss.deltaTime * (breathing ? tiredBreathScale : 1f);
        float phase = Mathf.Repeat(breathClock / Mathf.Max(0.2f, stillBreathPeriod), 1f);
        float inhale = 0.4f, exhaleEnd = 1f - Mathf.Clamp(breathRestRate, 0f, 0.5f);
        float k = phase < inhale ? Mathf.SmoothStep(0f, 1f, phase / inhale)
            : phase < exhaleEnd ? 1f - Mathf.SmoothStep(0f, 1f, (phase - inhale) / Mathf.Max(0.01f, exhaleEnd - inhale))
            : 0f;
        Rect tr = s.textureRect;
        float tw = s.texture.width, th = s.texture.height;
        HitFeedback.SetBreath(spriter, new Vector4(tr.xMin / tw, tr.yMin / th, tr.xMax / tw, tr.yMax / th), new Vector2(stillChestWiden * k, stillBodyRise * k));
        breathApplied = true;
    }

    // 서 있는 동안 가끔 눈을 깜빡임 (눈 감은 그림을 잠깐 씀)
    private float nextBlink, blinkEnd;
    private bool Blinking()
    {
        if (!StillFrameShown || blinkTime <= 0f) return false;
        if (TimeStop.Boss.time >= nextBlink)
        {
            blinkEnd = TimeStop.Boss.time + blinkTime;
            nextBlink = TimeStop.Boss.time + Random.Range(Mathf.Min(blinkInterval.x, blinkInterval.y), Mathf.Max(blinkInterval.x, blinkInterval.y));
        }
        return TimeStop.Boss.time < blinkEnd;
    }

    // 패턴 자세: 준비 그림 6장(0 머리 낮춤 → 1·2 머리를 들며 기울임 → 3 코가 빛남 → 4·5 귀를 세움)을 실제 애니메이션처럼 넘김.
    // 패턴이 매 프레임 '어느 자세'(ShowPose) 또는 '어느 구간 왕복'(LoopPose)을 알려 주면, 지금 그림에서 그 자세까지
    // 사이 그림을 poseFps 속도로 차례로 지나간 뒤 그 자세로 멈춰 있음. 알려 주기를 멈추면 같은 속도로 서 있는 그림까지 되돌아감.
    // (그림을 띄엄띄엄 한 장씩 오래 보이면 프레임이 끊겨 보이고, 두 장을 겹치면 잔상, 몸을 부풀리면 심장처럼 보여서 이 방식으로 정함)
    private int poseStamp = -10;
    private float poseTarget, poseValue;
    private bool poseLoop, posing;
    private int loopFrom, loopTo;
    private float loopFps, loopClock;
    private BossFxArt fxArt;
    public bool PoseActive => Time.frameCount - poseStamp <= 1;
    public string DashReadyShown { get; private set; }   // 확인용: 이번 프레임에 쓴 자세 그림 이름

    public void ShowPose(float frame)
    {
        poseTarget = Mathf.Max(0f, frame);
        poseLoop = false;
        poseStamp = Time.frameCount;
    }

    // from~to 그림을 fps 속도로 왕복 (from → to → from …)
    public void LoopPose(int from, int to, float fps)
    {
        if (!poseLoop || loopFrom != from || loopTo != to) loopClock = 0f;
        loopFrom = Mathf.Min(from, to);
        loopTo = Mathf.Max(from, to);
        loopFps = fps;
        poseLoop = true;
        poseStamp = Time.frameCount;
    }

    // 돌진 준비 (돌진·광폭 연속 돌진 공용): 머리를 낮췄다 드는 그림을 왕복하며 땅을 긁다가, 출발 직전 귀를 세움
    public void ShowDashReady(float elapsed, float total)
    {
        if (elapsed < total - dashReadySnapTime) LoopPose(dashPawFrom, dashPawTo, dashPawFps);
        else ShowPose(5f);
    }

    private void ApplyPose()
    {
        DashReadyShown = null;
        if (fxArt == null) fxArt = GetComponent<BossFxArt>();
        Sprite[] f = fxArt != null ? fxArt.dashReadyFrames : null;
        if (f == null || f.Length == 0 || !isBossLive || spriter.sprite == null) { posing = false; return; }
        if (SlamCrouching) ShowPose(0f);                     // 뛰기 직전: 머리를 낮추고 웅크림
        if (PoseActive)
        {
            if (poseLoop)
            {
                // 지금 그림이 구간 밖이면 먼저 구간 시작까지 이동한 뒤 왕복
                if (!posing || poseValue < loopFrom - 0.5f || poseValue > loopTo + 0.5f)
                {
                    poseValue = Mathf.MoveTowards(posing ? poseValue : 0f, loopFrom, poseFps * TimeStop.Boss.deltaTime);
                    loopClock = 0f;
                }
                else
                {
                    loopClock += loopFps * TimeStop.Boss.deltaTime;
                    int span = Mathf.Max(1, loopTo - loopFrom), step = Mathf.FloorToInt(loopClock) % (span * 2);
                    poseValue = loopFrom + (step <= span ? step : span * 2 - step);
                }
            }
            else
            {
                poseValue = Mathf.MoveTowards(posing ? poseValue : 0f, poseTarget, poseFps * TimeStop.Boss.deltaTime);
            }
            posing = true;
        }
        else if (posing)
        {
            // 패턴이 끝남: 애니메이터가 서기·걷기 그림이면 서 있는 그림까지 되돌아가고,
            // 아직 준비 동작 그림이면(돌진 출발 직전: 달리는 그림으로 넘어가기 전 잠깐) 마지막 자세를 그대로 둠 (귀가 내려갔다 다시 서며 깜빡이지 않게),
            // 그 밖의 동작(달리기 등)으로 넘어갔으면 바로 넘김
            string now = spriter.sprite.name;
            bool standing = false;
            if (stillFramePrefixes != null)
                foreach (string prefix in stillFramePrefixes) if (!string.IsNullOrEmpty(prefix) && now.StartsWith(prefix)) standing = true;
            string first = f[0] != null ? f[0].name : "";
            bool readyClip = first.Length > 2 && now.StartsWith(first.Substring(0, first.Length - 2));
            if (standing) poseValue = Mathf.MoveTowards(poseValue, 0f, poseFps * TimeStop.Boss.deltaTime);
            if ((!standing && !readyClip) || (standing && poseValue <= 0.01f)) { posing = false; loopClock = 0f; }
        }
        if (!posing) return;
        Sprite s = f[Mathf.Clamp(Mathf.RoundToInt(poseValue), 0, f.Length - 1)];
        if (s == null) return;
        // 귀를 다 세운 뒤에는 포효한 채 천천히 발을 옮기는 그림으로 이어감 (입은 계속 벌린 채라 여닫지 않음)
        if (Time.frameCount - roarWalkStamp <= 1 && poseValue >= 4.99f && fxArt.roarWalkFrames != null && fxArt.roarWalkFrames.Length > 0)
        {
            roarWalkClock += roarWalkFps * TimeStop.Boss.deltaTime;
            Sprite w = fxArt.roarWalkFrames[Mathf.FloorToInt(roarWalkClock) % fxArt.roarWalkFrames.Length];
            if (w != null) s = w;
        }
        else roarWalkClock = 0f;
        spriter.sprite = s;
        DashReadyShown = s.name;
    }

    // ---------------------------------------------------------------
    // 몸 전체 동작. 그림을 늘이거나 겹치지 않고, 원래 있는 그림과 위치 이동만 씀 (이동은 셰이더 값이라 판정·충돌체는 그대로)
    // ---------------------------------------------------------------
    private int roarWalkStamp = -10, leanStamp = -10;
    private float roarWalkFps, roarWalkClock;
    private float slamClock = -1f, slamHeight;      // slamClock: 땅을 찍는 순간까지 남은 시간 (찍은 뒤에는 음수로 slamHoldTime까지)
    private bool slamming;
    private System.Action slamLand;
    private Vector2 lean, leanTarget;
    private SpriteRenderer slamShadow;
    public bool Slamming => slamming;               // 확인용
    public int SlamCount { get; private set; }      // 확인용: 땅을 찍은 횟수
    public Vector2 BodyOffset { get; private set; } // 확인용: 이번 프레임 그림 이동 (월드)

    // 귀를 세우고 포효한 채 제자리에서 천천히 발을 옮김. 매 프레임 알려 줌
    public void RoarWalk(float fps)
    {
        ShowPose(5f);
        roarWalkFps = fps;
        roarWalkStamp = Time.frameCount;
    }

    // delay초 뒤에 땅을 찍도록 뛰어오름 (웅크림 → 떠오름 → 빠르게 떨어짐 → 웅크린 채 버팀). onLand: 찍는 순간 1번
    public void SlamAt(float delay, float height, System.Action onLand)
    {
        slamClock = Mathf.Max(0.01f, delay);
        slamHeight = height;
        slamLand = onLand;
        slamming = true;
    }

    // 몸을 offset(월드)만큼 옮긴 자세로 부드럽게 이동. 매 프레임 알려 줌 (멈추면 제자리로)
    public void LeanTo(Vector2 offset)
    {
        leanTarget = offset;
        leanStamp = Time.frameCount;
    }

    private void ApplyBodyMotion()
    {
        BossReposition repo = reposition != null ? reposition : reposition = GetComponent<BossReposition>();
        bool off = !isBossLive || breathing || IsBossDashing || (repo != null && repo.IsBossFalling);
        lean = off ? Vector2.zero : Vector2.Lerp(lean, Time.frameCount - leanStamp <= 1 ? leanTarget : Vector2.zero, 1f - Mathf.Exp(-leanSpeed * TimeStop.Boss.deltaTime));
        if (lean.sqrMagnitude < 0.00001f) lean = Vector2.zero;
        if (off) { slamming = false; slamLand = null; }

        Vector2 offset = lean;
        bool shadowOn = false;
        if (Airborne && fxArt != null && fxArt.slamFrame != null)
        {
            // 도약·낙하: 뛰는 그림으로 고정하고 그림자는 뛰어오른 자리에 남음 (착지 자리에는 따로 그림자가 있음)
            spriter.sprite = fxArt.slamFrame;
            posing = true; poseValue = 0f;                   // 착지 뒤에는 머리를 낮춘 그림부터 이어감
            if (airShadow > 0f)
            {
                float px = transform.lossyScale.y / fxArt.slamFrame.pixelsPerUnit;
                shadowOn = true;
                PlaceSlamShadow(px, airShadow);
                slamShadow.transform.position = airGround + new Vector3(slamShadowOffset.x * px, slamShadowOffset.y * px, 0f);
                slamShadow.color = new Color(1f, 1f, 1f, airShadow);
            }
        }
        Sprite first = fxArt != null && fxArt.dashReadyFrames != null && fxArt.dashReadyFrames.Length > 0 ? fxArt.dashReadyFrames[0] : null;
        if (slamming && fxArt != null && fxArt.slamFrame != null && first != null)
        {
            slamClock -= TimeStop.Boss.deltaTime;
            if (slamClock <= 0f && slamLand != null)
            {
                System.Action land = slamLand; slamLand = null; SlamCount++;
                land();
            }
            if (slamClock <= -slamHoldTime) slamming = false;
            else if (slamClock <= slamAirTime)
            {
                float k = Mathf.Clamp01(1f - slamClock / Mathf.Max(0.01f, slamAirTime)), up = 0f;
                if (k < slamRiseRatio) up = Mathf.Sin(k / slamRiseRatio * Mathf.PI * 0.5f);
                else if (k < 1f) { float d = (k - slamRiseRatio) / (1f - slamRiseRatio); up = 1f - d * d; }
                float px = transform.lossyScale.y / first.pixelsPerUnit;
                spriter.sprite = fxArt.slamFrame;
                posing = true; poseValue = 0f;               // 찍은 뒤에는 머리를 낮춘 그림부터 이어감
                offset.y += slamHeight * up - slamFrameDrop * px;
                shadowOn = true;
                PlaceSlamShadow(px, Mathf.Lerp(1f, slamShadowShrink, up));
            }
        }
        else if (first != null && fxArt.roarWalkFrames != null && System.Array.IndexOf(fxArt.roarWalkFrames, spriter.sprite) >= 0 && posing)
        {
            // 달리는 그림은 중심이 다른 자세 그림과 달라, 발 높이를 맞춤
            offset.y += (spriter.sprite.pivot.y - fxArt.dashReadyFrames[fxArt.dashReadyFrames.Length - 1].pivot.y) * transform.lossyScale.y / spriter.sprite.pixelsPerUnit;
        }
        if (slamShadow != null && slamShadow.enabled != shadowOn) slamShadow.enabled = shadowOn;
        BodyOffset = offset;
        HitFeedback.SetOffset(spriter, offset);
    }

    private int airStamp = -10;
    private Vector3 airGround;
    private float airShadow;
    public bool Airborne => Time.frameCount - airStamp <= 1;

    // 도약·낙하 중 자세. 매 프레임 알려 줌. ground: 뛰어오른 자리, shadow: 그 자리에 남는 그림자 크기 (0이면 없음)
    public void AirPose(Vector3 ground, float shadow)
    {
        airStamp = Time.frameCount;
        airGround = ground;
        airShadow = shadow;
    }

    private BossReposition reposition;
    private bool SlamCrouching => slamming && slamClock <= slamAirTime + slamCrouchTime && slamClock > slamAirTime;

    // 떠 있는 동안 바닥에 남는 그림자 (내려찍는 그림에는 그림자가 없음)
    private void PlaceSlamShadow(float px, float scale)
    {
        if (fxArt.shadowSprite == null) return;
        if (slamShadow == null)
        {
            slamShadow = new GameObject("Boss Slam Shadow").AddComponent<SpriteRenderer>();
            slamShadow.transform.SetParent(transform, false);
            slamShadow.sharedMaterial = spriter.sharedMaterial;
        }
        slamShadow.sprite = fxArt.shadowSprite;
        slamShadow.color = Color.white;
        slamShadow.sortingLayerID = spriter.sortingLayerID;
        slamShadow.sortingOrder = spriter.sortingOrder - 1;
        slamShadow.transform.position = transform.position + new Vector3(slamShadowOffset.x * px, slamShadowOffset.y * px, 0f);
        slamShadow.transform.localScale = Vector3.one * scale;
    }

    // 제자리 발 구르기 (연속 발자국 찍기): 걷는 애니를 멈추지 않고, 한 걸음이 발자국 간격과 맞게 빠르기를 올림. 패턴이 매 프레임 알려 줌
    private int stepStamp = -10;
    private float stepAnimSpeed = 1f;
    private bool stepApplied;
    public bool Stepping => Time.frameCount - stepStamp <= 1;
    public void StepInPlace(float stepsPerSecond)
    {
        stepStamp = Time.frameCount;
        stepAnimSpeed = Mathf.Clamp(stepsPerSecond / Mathf.Max(0.1f, walkStepsPerSecond), 0.5f, 5f);
    }

    private void ApplyStepSpeed()
    {
        if (Stepping) { SetAnimSpeed(stepAnimSpeed); stepApplied = true; }
        else if (stepApplied) { SetAnimSpeed(1f); stepApplied = false; }
    }

    // 시간 정지로 느려진 배율(TimeStop.Boss)을 곱한 애니메이션·돌진 속도
    private float animSpeed = 1f;
    private Vector2 dashVelocity;                            // 원래 돌진 속도 (돌진 중이 아니면 0)

    private void SetAnimSpeed(float value)
    {
        animSpeed = value;
        anim.speed = value * TimeStop.Boss.scale;
    }

    // 느려지기 시작하거나 제 속도로 돌아온 순간 (TimeStop)
    public void RefreshStop()
    {
        SetAnimSpeed(animSpeed);
        if (IsBossDashing && dashVelocity != Vector2.zero) BossRigid.linearVelocity = dashVelocity * TimeStop.Boss.scale;
    }

    private void HoldStillFrame()
    {
        StillFrameShown = false;
        Sprite cur = spriter.sprite;
        if (cur == null) return;
        if (bodyTexture == null) bodyTexture = cur.texture;
        if (cur.texture == bodyTexture) seenFrames[cur.name] = cur;   // 애니메이터가 고른 원본 그림만 기억 (눈 감은 그림은 이름이 같아 제외)
        Vector2 pos = transform.position;
        if ((pos - lastSeenPos).sqrMagnitude > 0.000001f) { lastSeenPos = pos; lastMoveTime = TimeStop.Boss.time; }
        if (!isBossLive || Stepping || TimeStop.Boss.time - lastMoveTime < stillFrameDelay || stillFramePrefixes == null) return;
        foreach (string prefix in stillFramePrefixes)
        {
            if (string.IsNullOrEmpty(prefix) || !cur.name.StartsWith(prefix)) continue;
            if (seenFrames.TryGetValue(prefix + "00", out Sprite first) && first != null) { spriter.sprite = first; StillFrameShown = true; }
            return;
        }
    }

    private bool eyesClosed;   // 숨고르기 중 눈 감은 그림으로 바꿈
    private DizzyStars breatherStun;   // 숨고르기 머리 위 기절 별
    private int breatherFrame = -10;         // 숨고르기 루프가 마지막으로 돈 프레임 (코루틴이 중간에 끊겨도 눈·별이 남지 않게)
    public bool BreatherStunShown => breatherStun != null;   // 확인용
    private System.Collections.Generic.Dictionary<string, Sprite> eyesClosedMap;
    public bool EyesClosedShown { get; private set; }   // 확인용: 이번 프레임에 눈 감은 그림을 썼는지

    // 애니메이터가 고른 프레임을 같은 이름의 눈 감은 프레임으로 바꿈 (Boss_Anjanath_EyesClosed, 서기·지침 20장)
    private void LateUpdate()
    {
        EyesClosedShown = false;
        if ((eyesClosed || breatherStun != null) && Time.frameCount - breatherFrame > 2)
        {
            eyesClosed = false; DizzyStars.Stop(breatherStun); breatherStun = null;   // 숨고르기가 공격 중단·사망 등으로 끊김
        }
        ApplyStepSpeed();
        HoldStillFrame();
        ApplyPose();
        bool blink = !eyesClosed && Blinking();
        if ((eyesClosed || blink) && isBossLive && spriter.sprite != null)
        {
            if (eyesClosedMap == null)
            {
                eyesClosedMap = new System.Collections.Generic.Dictionary<string, Sprite>();
                BossFxArt art = GetComponent<BossFxArt>();
                if (art != null && art.eyesClosedFrames != null)
                    foreach (Sprite s in art.eyesClosedFrames) if (s != null) eyesClosedMap[s.name] = s;
            }
            if (eyesClosedMap.TryGetValue(spriter.sprite.name, out Sprite closed)) { spriter.sprite = closed; EyesClosedShown = true; }
        }
        ApplyBodyMotion();
        BreatheWhenStill();   // 이번 프레임 그림(눈 감은 시트일 수도 있음)이 정해진 뒤에 셰이더 값을 넣음
    }

    private sealed class BuiltinPattern : IBossPattern
    {
        public string PatternName { get; private set; }
        public BossPatternTier Tier { get; private set; }
        private System.Func<BossPattern, IEnumerator> run;
        public BuiltinPattern(string name, BossPatternTier tier, System.Func<BossPattern, IEnumerator> method) { PatternName = name; Tier = tier; run = method; }
        public IEnumerator Run(BossPattern boss) { IEnumerator routine = run(boss); if (routine != null) yield return boss.StartCoroutine(routine); }
    }

    // 칼날이 나가는 자리(발밑)에서 플레이어를 향하는 방향. 몸 가운데에서 재면 칼날이 플레이어보다 2.5칸 아래로 나란히 지나감
    private static readonly Vector3 BladeMuzzle = new Vector3(0f, -2.5f, 0f);
    private Vector2 BladeAim => (TargetPosition - (BossRigid.position + (Vector2)BladeMuzzle)).normalized;

    public IEnumerator BladePattern()
    {
        int count = phase == 2 ? Random.Range(enrageBladeCountMin, enrageBladeCountMax + 1) : Random.Range(bladeCountMin, bladeCountMax + 1);
        float interval = phase == 2 ? enrageBladeInterval : bladeInterval;
        Vector2 aim = BladeAim;
        // 준비: 입 앞으로 빛이 모이고 발밑 먼지가 일어난 뒤 쏘기 시작
        if (bladeWindup > 0f)
        {
            anim.SetTrigger("BossFire");
            using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossBladeCharge(transform, BladeMuzzle + (Vector3)(aim * 1.2f), Feet, bladeWindup);
            float w = 0f;
            while (w < bladeWindup && isBossLive) { w += TimeStop.Boss.deltaTime; yield return null; }
            aim = BladeAim;
        }
        float previousShot = TimeStop.Boss.time;
        for (int i = 0; i < count && isBossLive; i++)
        {
            yield return TimeStop.Boss.Wait(interval);
            float elapsed = TimeStop.Boss.time - previousShot;
            Vector2 targetDirection = BladeAim;
            float turn = Mathf.Clamp(Vector2.SignedAngle(aim, targetDirection), -bladeTurnSpeedMax * elapsed, bladeTurnSpeedMax * elapsed);
            aim = (Quaternion.AngleAxis(turn, Vector3.forward) * aim).normalized;
            Fires(aim);
            previousShot = TimeStop.Boss.time;
        }
    }
    public IEnumerator DashPattern()
    {
        gameObject.GetComponent<CapsuleCollider2D>().size = new Vector2(2f, 4f); BossRigid.linearVelocity = Vector2.zero; dashVelocity = Vector2.zero; BossRigid.constraints = RigidbodyConstraints2D.FreezeAll;
        IsBossDashing = true; isBossAttacking = true; anim.SetBool("isBossDashReady", true); AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_DashYelling); using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossWarning(transform, BossDashDelay);
        // 예고: 케스킹 돌진과 같은 화살표 줄이 예고 동안 플레이어 쪽을 따라감 (돌진 방향은 예고가 끝날 때 정함)
        BossWarnLine warn = BossWarnLine.Create(BossRigid.position, Vector2.right, DashSpeed * dashTime, dashWarnWidth, BossDashDelay, spriter);
        warn.AvoidBody(transform, warnBodyHalf, warnBodyGap);
        float t = 0f, dust = dashReadyDustInterval * 0.5f;
        int foot = 0;
        while (t < BossDashDelay && isBossLive)
        {
            if (warn != null) warn.Set(BossRigid.position, (TargetPosition - BossRigid.position), DashSpeed * dashTime);
            ShowDashReady(t, BossDashDelay);                    // 땅을 긁다가 출발 직전 귀를 세움
            dust += TimeStop.Boss.deltaTime;
            if (dashReadyDustInterval > 0f && dust >= dashReadyDustInterval)
            {
                dust = 0f;
                using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(Foot(foot % 2 == 1), 1.3f, foot % 2 == 1);   // 발밑에서 번갈아 이는 먼지
                foot++;
            }
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }
        if (warn != null) warn.Stop();
        if (!isBossLive) yield break;
        BossDash(); yield return TimeStop.Boss.Wait(dashTime); if (IsBossDashing) BossStop();
        BossReposition repo = GetComponent<BossReposition>();
        if (repo != null) repo.HoldAfterDash();   // 돌진으로 멀어져도 바로 도약하지 않게
    }

    // 2페이즈 진입: 광폭화 연출(BossEnrageFx) → 확정 포효 (BossRoarPattern이 없으면 연출 뒤 바로 다음 패턴)
    public IEnumerator OnEnragePhase()
    {
        BossRoarPattern roar = GetComponent<BossRoarPattern>();
        BossEnrageFx rage = GetComponent<BossEnrageFx>();
        if (rage == null) return roar != null ? roar.Run(this) : null;
        return EnrageThenRoar(rage, roar);
    }

    private IEnumerator EnrageThenRoar(BossEnrageFx rage, BossRoarPattern roar)
    {
        yield return StartCoroutine(rage.Enter());
        if (roar == null || !isBossLive) yield break;
        roar.skipYell = true;                                // 폭발하는 순간 이미 외쳤으므로 같은 소리를 겹치지 않음
        yield return StartCoroutine(roar.Run(this));
    }
    public void StartBreatherForTest() { breathing = true; breatherDamage = 0f; }
    public void RunPatternOnce(int index)
    {
        if (index < 0 || index >= patterns.Count) return;
        manualIndex = index;   // 사이클이 다음 틈(간격 대기 중이면 즉시)에 실행. 사이클과 동시에 돌지 않음
    }

    // 보스 장판·투사체 제거. bullets: 날아가는 보스 투사체도 끔 (포효 시작)
    public static void ClearHazards(bool bullets)
    {
        BossFireTrailPattern.ClearAll();
        BossLaserPattern.ClearAll();
        BossFlameRowPattern.ClearAll();
        BossRushPattern.ClearAll();
        BossStompPattern.ClearAll();
        BossSpinFlamePattern.ClearAll();
        BossWarnLine.ClearAll();
        BossFlameLine.ClearAll();
        if (!bullets) return;
        foreach (BossBullet b in FindObjectsOfType<BossBullet>()) b.gameObject.SetActive(false);
    }

    // 보스 장판·레이저 공용 피해 경로 (보스 투사체와 같음: 쓰러짐·회피 무적·랜스 패링 확인 후 피해). 실제로 맞았으면 true
    // repeat: 밟고 있는 동안 피해가 다시 들어오는 간격(보스 시간, 초). 0 = 한 번 맞는 공격 / dot: 불길 지속 피해 (피격 흔들림 없음)
    public static bool HitPlayer(float damage, float repeat = 0f, bool dot = false)
    {
        GameManager gm = GameManager.instance;
        Player player = gm != null ? gm.player : null;
        if (player == null || gm.health <= 0f || player.IsInvincible || player.TryBlockHit(true)) return false;
        gm.health -= damage * MainWeaponController.DamageTakenScale;
        PlayerHitFeedback.Play(PlayerHitGrade.Fatal, dot ? PlayerHitKind.Dot : PlayerHitKind.Single, repeat / Mathf.Max(0.1f, TimeStop.Boss.scale));   // 시간 정지로 보스가 느려진 동안은 간격도 길어짐
        player.PlayHitSound();
        player.GetComponent<Animator>().SetTrigger("Damage");
        return true;
    }
    // 패턴 1개 실행 (공격 중 표시 + 동시 실행 수 기록)
    // 패턴 실행 + 광폭화 예외: 2페이즈에서 화염의 벽 2·중앙 회전 불길·추적 불폭발이면 확률로 연속 발자국 찍기를 함께 발동
    private IEnumerator RunPattern(IBossPattern p)
    {
        BossStompPattern stomp = GetComponent<BossStompPattern>();
        if (phase == 2 && stomp != null && (p is BossFlameRowPattern || p is BossSpinFlamePattern || p is BossFireTrailPattern) && Random.value < stomp.stompComboChance)
            stomp.StartCombo(this);
        yield return RunTracked(p.Run(this));
    }

    private IEnumerator RunTracked(IEnumerator run)
    {
        isBossAttacking = true; RunningCount++; MaxRunningCount = Mathf.Max(MaxRunningCount, RunningCount);
        try { yield return StartCoroutine(run); }
        finally { RunningCount = Mathf.Max(0, RunningCount - 1); isBossAttacking = false; }
    }
    public bool AttackRunning => repeatActionCoroutine != null;   // 패턴 사이클이 돌고 있는지
    public void StartAttack()
    {
        if (repeatActionCoroutine == null) // 이미 실행 중인 경우 중복 실행 방지
        {
            repeatActionCoroutine = StartCoroutine(RepeatAction());
        }
    }

    public void StopAttack()
    {
        if (repeatActionCoroutine != null) // 실행 중인 코루틴이 있는 경우에만 종료
        {
            StopCoroutine(repeatActionCoroutine);
            repeatActionCoroutine = null;
        }
    }

    // 보스 사망 모션 후 n초동안 대기, 이후 보스 오브젝트 비활성화
    private IEnumerator BossDeadsec(float time)
    {
        yield return TimeStop.Boss.Wait(time);
        Dead();
    }

    // 발사체 생성 함수
    public void Fire()
    {
        // 피격판정 복구
        gameObject.GetComponent<CapsuleCollider2D>().size = new Vector2(6.5f, 10.0f);

        // 보스 돌 사운드 재생
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Rock);
        using (new TimeStop.FxScope(TimeStop.Boss)) { SpriteFx.RockBurst(Foot(false), 2.4f); SpriteFx.RockBurst(Foot(true), 2.4f); }   // 양발 옆 돌 파편
        CameraShake.Play(0.08f, 0.12f);                                        // 화염 발사: 약하게

        anim.SetTrigger("BossFire");

        // 사방으로 발사하는 패턴
        float angleStep = 360f / MBulletCount;  // 각 발사체 사이의 각도 차이

        for (int i = 0; i < MBulletCount; i++)
        {
            float angle = i * angleStep;        // 각 발사체의 각도
            float rad = angle * Mathf.Deg2Rad;  // 각도를 라디안으로 변환

            // 방향 벡터 계산
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0).normalized;

            // 발사체 생성 및 초기화          
            SpawnFireActor(MBossBulletDamage, 1, new Vector3(0, -2.5f, 0), dir, MFireSpeed, true);
        }
    }

    public void Fires()
    {
        Fires(BladeAim);
    }

    public void Fires(Vector2 dir)
    {
        // 보스 칼날 사운드 재생
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Blade);

        anim.SetTrigger("BossFire");

        // 발사체 발사 방향 계산
        dir.Normalize();
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossSlash(transform.position + BladeMuzzle, dir, bladeSlashSize, bladeWindSize, bladeWindSpeed, bladeWindFps, bladeWindColor);   // 칼날 바람

        // 발사체 생성 및 초기화
        Transform blade = SpawnFireActor(OBossBulletDamage, 2, BladeMuzzle, dir, OFireSpeed, false);
        if (blade != null && bladeTrailTime > 0f) StartCoroutine(BladeTrail(blade));
    }

    // 칼날 잔상: 날아가는 동안 옅은 잔상을 남겨 빠르게 베고 지나가는 느낌을 줌 (그림만, 판정 없음)
    private IEnumerator BladeTrail(Transform bullet)
    {
        SpriteRenderer r = bullet.GetComponentInChildren<SpriteRenderer>();
        float end = TimeStop.Boss.time + bladeTrailTime;
        yield return null;                                   // 애니메이터가 칼날 그림으로 바꾼 뒤부터
        while (r != null && bullet.gameObject.activeInHierarchy && TimeStop.Boss.time < end)
        {
            GameObject ghost = new GameObject("Blade Ghost");
            ghost.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            ghost.transform.localScale = r.transform.lossyScale;
            SpriteRenderer copy = ghost.AddComponent<SpriteRenderer>();
            copy.sprite = r.sprite;
            copy.flipX = r.flipX;
            copy.flipY = r.flipY;
            copy.sharedMaterial = r.sharedMaterial;
            copy.sortingLayerID = r.sortingLayerID;
            copy.sortingOrder = r.sortingOrder - 1;
            copy.color = bladeGhostColor;
            ghost.AddComponent<FadeAndDestroy>().life = bladeGhostLife;
            yield return TimeStop.Boss.Wait(bladeGhostInterval);
        }
    }

    public Transform SpawnFireActor(
        float bulletDamage, int index, Vector3 spawnPosition, Vector3 dir, float addspeed, bool isFlip)
    {
        /* 
         * 매개변수 설명
         * bulletDamage : 탄환 데미지
         * spawnmPosition : 탄환 스폰 위치 조절값
         * dir : 탄환의 발사 방향
         * addSpeed : 탄환 속도 조절값
         * isFlip: 탄환 회전(0도 or 180도) 조절값
         */
        // 발사체 생성 및 초기화          
        Transform bullet = GameManager.instance.pool.GetEnemy(2).transform;
        bullet.position = transform.position + spawnPosition;  // 총알의 시작 위치
        if (!isFlip)
        {
            bullet.rotation = Quaternion.FromToRotation(Vector3.up, dir); // 회전 설정
        }
        else
        {
            bullet.rotation = Quaternion.FromToRotation(Vector3.up, -dir); // 회전 설정
        }
        bullet.GetComponent<BossBullet>().Init(bulletDamage, dir * addspeed, index);   // 총알 초기화
        return bullet;
    }

    private void BossDash()
    {
        // 대쉬중에는 판정 살짝 줄이기
        gameObject.GetComponent<CapsuleCollider2D>().size = new Vector2(4.5f, 8.0f);

        // 보스 대쉬중 사운드 재생
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Dash);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.GroundBurst(Feet, 7f, true);   // 출발 지점 땅 튀김 (크게)
        CameraShake.Play(0.15f, 0.25f);                                              // 돌진 출발: 중간
        // 돌진 시작시 플레이어 외 다른 오브젝트와의 충돌을 막기위해 isTrigger 활성화
        gameObject.GetComponent<CapsuleCollider2D>().isTrigger = true;

        // 보스 돌진 애니메이션 재생
        anim.SetBool("isBossDashReady", false);
        anim.SetBool("isBossDash", true);

        // 보스 돌진 패턴
        IsBossDashing = true;

        // 발사체 발사 방향 계산
        Vector2 dirVec = TargetPosition - BossRigid.position;
        Vector2 nextVec = dirVec.normalized;

        // 돌진
        BossRigid.constraints = defaultConstraints;
        dashVelocity = nextVec * DashSpeed;
        BossRigid.linearVelocity = dashVelocity * TimeStop.Boss.scale;
    }

    public void BossStop()
    {
        // Player 충돌 부분에서 선언하기위해 public으로 설정
        if (IsBossDashing)
        {
            // 돌진이 종료되었을 때 isTrigger 비활성화
            gameObject.GetComponent<CapsuleCollider2D>().isTrigger = false;

            BossRigid.linearVelocity = Vector3.zero;
            dashVelocity = Vector2.zero;
            isBossAttacking = false;
            IsBossDashing = false;
            anim.SetBool("isBossDash", false);
            anim.SetTrigger("isBossDashDone");
            BossReposition repo = GetComponent<BossReposition>();
            if (repo != null) repo.HoldAfterDash();   // 플레이어와 부딪혀 멈춰도 바로 도약하지 않게
        }
    }

    private void Dead()
    {
        ClearHazards(false);
        // 보스 사망 시 비활성화
        //gameObject.SetActive(false);

        // 승리 이벤트 시작
        GameManager.instance.GameVictory();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 접촉한 오브젝트가 bullet일 경우
        if (collision.CompareTag("Bullet") && !collision.GetComponent<Bullet>().IsHarmless)
        {
            Bullet bullet = collision.GetComponent<Bullet>();
            if (!bullet.TryHitTarget(gameObject))
                return;                                      // 같은 적 재타격 간격 안
            float damage = GimmickCards.ModifyHit(bullet.HitDamage * bullet.VolleyScale(gameObject), !bullet.SubWeapon, GimmickCards.TargetKind.Boss, bullet);   // 전투 기믹 (1회 상한은 TakeDamage에서 그대로)
            TakeDamage(damage);
            GimmickCards.AfterHit(transform.position, damage, false, 0f);
            bullet.RegisterHit(gameObject);                  // 관통 횟수 소모 (발사체 쪽 이벤트와 중복되지 않음)
            bullet.NotifyHit(gameObject);
        }
    }

    // 피해 처리 (발사체 충돌, 화살비처럼 범위 안에 있는 동안 반복해서 주는 피해 공용)
    // ignoreCap: 1회 피해 상한(MaxDamage)을 무시 (폭탄 통)
    public void TakeDamage(float damage, bool ignoreCap = false)
    {
        if (!isBossLive)
            return;
        if (Invincible)
        {
            TimeStop.NotStored();
            DamageNumber.Notice(spriter, "무적");
            return;
        }
        TimeStop.NotStored();                                // 시간 정지 중에도 움직이므로 바로 입음

        {
            // 플레이어의 무기 데미지가 최대 데미지보다 높을경우 최대 데미지까지만 피해를 입음
            if (!ignoreCap && damage >= MaxDamage)
            {
                damage = MaxDamage;
            }

            if (breathing) breatherDamage += damage;

            currentHp -= damage;
            DamageNumber.Add(spriter, damage);
            SpriteFx.HitSpark(transform.position + (Vector3)(Random.insideUnitCircle * 2f), hitSparkScale);
            HitFeedback.Play(HitGrade.Weak, transform.position, spriter);   // 흰 플래시·찌그러짐

            if (currentHp > 0)
            {
                if (!isBossTired && currentHp <= maxHp / 2)
                {
                    // 보스 지침상태로 전환
                    isBossTired = true;
                    anim.SetBool("isBossTired", true);

                    // 이동속도 감소 (지친 걸음)
                    BossSpeed *= enrageMoveMul;

                    // 광폭화
                    gameObject.GetComponent<BossBerserkMode>().Init();
                }
                if (phase == 1 && currentHp <= maxHp * enragePhaseRatio)
                {
                    phase = 2;
                    phaseRoarPending = true;
                }
            }
            else
            {
                StopAttack();
                isBossLive = false;
                HitFeedback.Kill(transform.position, true);   // 메인 보스 처치: 극타
                ClearHazards(false);   // 남은 불폭발·레이저·불길 즉시 제거

                // 클리어가 확정되었으므로 이후 데미지 숫자는 표시하지 않음
                DamageNumber.HideAll();
                DamageNumber.Suppressed = true;
                coll.enabled = false;
                BossRigid.simulated = false;
                spriter.sortingOrder = 1;
                isBossTired = false;
                AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Dead);
                anim.SetBool("isBossDashReady", false);
                anim.SetBool("isBossDash", false);
                anim.SetBool("Dead", true);
                StartCoroutine(BossDeadsec(2.0f));
            }
        }
    }
}
