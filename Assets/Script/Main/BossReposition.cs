using System.Collections;
using UnityEngine;

public class BossReposition : MonoBehaviour
{
    [Header("#BossReposion")]
    public float fallingWaitTime;       // 낙하하기 전 대기 시간
    public float fallingDistance;       // 이 이상 플레이어와 멀어지면 낙하 시작
    public float fallingSpeed;          // 사용 안 함 (landFallTime으로 정함)
    public Transform targetTransform;   // 플레이어 트랜스폼
    public bool isBossMove;             // 보스 이동 관련 bool 변수
    public bool IsBossFalling;          // 보스 순간이동 관련 bool 변수 
    public float WaitReposition;        // 보스 Reposition 쿨타임
    [Min(0f)] public float afterDashGrace = 5f;   // 돌진(돌진·광폭 연속 돌진·중앙 이동)이 끝난 뒤 이 시간 동안은 멀어져도 도약하지 않음
    [Min(0f)] public float landingWarnSize = 7f;  // 사용 안 함 (옛 고리 예고 크기)
    [Min(0.1f)] public float landingMarkDiameter = 5f;   // 착지 예고 원 가로 지름 (월드, 보스 몸 폭 정도)
    [Range(0.2f, 1f)] public float landingMarkFlatten = 0.6f; // 착지 예고 원 세로 비율 (바닥에 깔린 것처럼 납작하게)
    public Color landingMarkColor = new Color(1f, 0.28f, 0.2f, 0.9f); // 착지 예고 색
    [Min(0.1f)] public float landingMarkPulse = 0.7f;    // 바깥 고리가 한 번 조여드는 시간 (초)
    [Min(0f)] public float landingFeetDrop = 2.5f;       // 몸 가운데에서 발까지 거리 (월드). 그림자·예고 원에 발이 놓이도록 몸은 이만큼 위에 착지
    public BossPattern bossPattern;
    private float time;
    Transform bossTransform;            // 자신(보스) 트랜스폼
    Rigidbody2D bossRigid;              // 자신(보스) Rigidbody2D
    Vector2 landingPos;                 // 낙하 목표 위치
    bool isDescending;                  // 그림자를 향해 낙하 중인지 여부
    GameObject bossShadow;              // 그림자를 저장할 오브젝트
    Animator anim;                      // 보스 애니메이터 
    Coroutine test;
    private bool patternLanding;
    private bool landingComplete;
    private GameObject landingWarn;     // 착지 예고 타원 (그림자를 따라다님)

    // 돌진 직후 바로 도약하지 않게: 쿨타임 계산을 afterDashGrace만큼 남겨 둠 (이미 더 남았으면 그대로)
    public void HoldAfterDash()
    {
        time = Mathf.Min(time, WaitReposition - afterDashGrace);
    }

    [Header("도약·착지 동작 (그림을 늘이지 않고 자세와 높이만 바꿈)")]
    [Min(0f)] public float jumpCrouchTime = 0.4f;   // 뛰기 전 머리를 낮추고 웅크리는 시간
    [Min(0f)] public float jumpCrouchDrop = 0.35f;   // 웅크릴 때 몸이 내려가는 거리 (그림만)
    [Min(0.05f)] public float jumpRiseTime = 0.24f;  // 솟구쳐 화면 밖으로 나가기까지
    [Range(0.5f, 3f)] public float jumpRiseCurve = 1f; // 솟구치는 모양 (1 = 땅을 박차고 곧바로 최고 속도, 클수록 천천히 떠올라 둥실 뜨는 느낌)
    [Min(1f)] public float jumpHeight = 18f;         // 최소 높이 (화면 위쪽 끝이 더 멀면 거기까지)
    [Min(0.05f)] public float landFallTime = 0.6f;   // 내려오는 시간 (떨어질수록 빨라짐)
    [Range(0f, 1f)] public float jumpShadowShrink = 0.35f; // 가장 높이 떴을 때 뛰어오른 자리의 그림자 크기
    [Min(0f)] public float landHoldTime = 0.35f;     // 착지한 뒤 웅크린 채 버티는 시간 (착지 뒤 정지 0.5초 안)

    [Header("# Landing Firing")]        // 착지 전방향 발사 관련 변수
    public int LBulletCount;            // 발사 갯수 20
    public float LBossBulletDamage;     // 발사 데미지
    public float LFireSpeed;            // 발사 속도 0.5

    private void Awake()
    {
        bossTransform = transform;
        bossRigid = GetComponent<Rigidbody2D>();
        isBossMove = true;
        IsBossFalling = false;
        targetTransform = GameManager.instance.player.transform;
        bossPattern = gameObject.GetComponent<BossPattern>();
        anim = GetComponent<Animator>();
        time = WaitReposition;
    }

    private void OnDisable()
    {
        if (landingWarn != null) Destroy(landingWarn);
    }

    private void FixedUpdate()
    {
        // 낙하가 시작되면 쿨타임이나 공격 상태와 관계없이 선정된 위치까지 반드시 내려감
        if (isDescending)
        {
            // 떨어질수록 빨라지게
            fallClock += TimeStop.Boss.fixedDeltaTime;
            float k = Mathf.Clamp01(fallClock / landFallTime);
            bossRigid.MovePosition(landingPos + Vector2.up * (fallHeight * (1f - k * k)));

            if (k >= 1f)
            {
                Land();
            }
            return;
        }

        // 공격 시작: 예전에는 거리 재배치로 착지한 뒤에만 시작해, 보스가 플레이어 가까이(fallingDistance 안)에 나오면
        // 멀어질 때까지 패턴도 숨고르기도 돌지 않았음. 멀리 나왔으면 아래에서 먼저 도약하고 착지한 뒤 시작
        if (!bossPattern.AttackRunning && bossPattern.isBossLive && isBossMove && !IsBossFalling
            && (time < WaitReposition || Vector2.Distance(bossPattern.TargetPosition, bossTransform.position) <= fallingDistance))
            bossPattern.StartAttack();

        // Reposition 쿨타임 계산
        time += TimeStop.Boss.deltaTime;
        if (time < WaitReposition)
        {
            //Debug.Log("time: " + time);
            return;
        }

        // 보스가 공격중일때는 Reposition을 막음
        if (bossPattern.isBossAttacking || !bossPattern.isBossLive)
        {
            return;
        }

        // 플레이어와 보스 사이의 거리 측정
        float distance = Vector2.Distance(bossPattern.TargetPosition, bossTransform.position);

        // 거리가 지정한 값보다 멀어졌을 경우 & BossReposion이 진행중이지 않을 경우
        // & 보스의 공격이 진행중이지 않을 경우
        if (distance > fallingDistance &&
            !IsBossFalling &&
            isBossMove &&                       // 착지 애니메이션 중에는 다음 낙하를 시작하지 않음
            !bossPattern.isBossAttacking)
        {
            // Reposition 시작
            StartCoroutine(StartBossReposition());
        }
    }

    private float fallClock, fallHeight;

    // 내려오는 동안 매 프레임 뛰는 그림 유지
    private void Update()
    {
        if (isDescending) bossPattern.AirPose(landingPos, 0f);
    }

    // 화면 위쪽 끝을 완전히 벗어나는 높이
    private float SkyHeight(Vector2 ground)
    {
        return Mathf.Max(jumpHeight, SynergyAwakening.ScreenRect().yMax - ground.y + 5f);
    }

    private bool skipLandingRocks;   // 이번 착지에 돌 사방 발사를 생략 (중앙 회전 불길 점프)

    private IEnumerator StartBossReposition(bool fromPattern = false, Vector2? fixedTarget = null)
    {
        // 보스 공격 패턴 중지
        if (!fromPattern) bossPattern.StopAttack();

        // 보스 이동 제한
        isBossMove = false;

        // 1) 웅크림: 머리를 낮추고 몸을 내리며 힘을 모음 (이동안은 평소처럼 맞음)
        float t = 0f;
        bool dusted = false;
        while (t < jumpCrouchTime && bossPattern.isBossLive)
        {
            float k = t / jumpCrouchTime;
            bossPattern.ShowPose(0f);
            bossPattern.LeanTo(Vector2.down * jumpCrouchDrop * Mathf.SmoothStep(0f, 1f, k * 1.5f));
            if (!dusted && k > 0.45f)
            {
                dusted = true;
                using (new TimeStop.FxScope(TimeStop.Boss)) { SpriteFx.BossStepDust(bossPattern.Foot(false), 1.5f, false); SpriteFx.BossStepDust(bossPattern.Foot(true), 1.5f, true); }
            }
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }
        if (!bossPattern.isBossLive) { isBossMove = true; landingComplete = true; yield break; }

        // 2) 솟구침: 땅을 박차고 화면 위로. 뛰어오른 자리에 남은 그림자가 작아짐
        IsBossFalling = true;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Jump);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.GroundBurst(bossPattern.Feet, 8f, true);   // 뛰어오르는 자리 땅 튀김 (크게)
        CameraShake.Play(0.12f, 0.2f);
        CapsuleCollider2D capsule = gameObject.GetComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(1.2f, 1.2f);              // 하강중에는 충돌 판정을 줄임
        capsule.enabled = false;                             // 땅을 떠난 뒤에는 닿지 않음 (예전에는 이 순간 바로 하늘로 옮겨져 있었음)
        Vector3 takeoff = bossTransform.position;
        float sky = SkyHeight(takeoff);
        t = 0f;
        while (t < jumpRiseTime && bossPattern.isBossLive)
        {
            t += TimeStop.Boss.deltaTime;
            float k = Mathf.Clamp01(t / jumpRiseTime);
            bossTransform.position = takeoff + Vector3.up * (sky * Mathf.Pow(k, jumpRiseCurve));
            bossPattern.AirPose(takeoff, Mathf.Lerp(1f, jumpShadowShrink, k));
            yield return null;
        }
        bossTransform.position = takeoff;
        if (!bossPattern.isBossLive) { IsBossFalling = false; landingComplete = true; yield break; }   // 뛰는 중에 쓰러짐: 뛰어오른 자리에 남음
        capsule.enabled = true;

        // Player와 Boss 의 방향벡터 계산
        Vector3 targetPosition = fixedTarget.HasValue ? (Vector3)fixedTarget.Value : (Vector3)bossPattern.TargetPosition;
        Vector3 direction = (targetPosition - bossTransform.position).normalized;

        // BossReposion (고정 목표면 그 자리에 그대로 착지)
        bossTransform.position = fixedTarget.HasValue ? targetPosition : targetPosition + direction * 2.0f;

        // 위치에 그림자 생성
        bossShadow = GameManager.instance.pool.GetEnemy(3);
        // 그림자 = 발이 닿을 자리. 고정 목표는 몸 가운데가 목표에 오도록 발 거리만큼 아래, 추적은 플레이어 근처에서 시작
        bossShadow.transform.position = bossTransform.position - new Vector3(0f, fixedTarget.HasValue ? landingFeetDrop : 1f, 0f);

        // 그림자 추적 허용
        bossShadow.GetComponent<BossShadow>().IsTraceTarget = !fixedTarget.HasValue;   // 고정 목표 점프는 그림자가 플레이어를 따라가지 않음

        // 착지 예고: 그림자에 붙은 붉은 범위 원 + 조여드는 고리 (그림자의 자식이라 따로 따라가며 어긋나지 않음)
        if (landingWarn != null) Destroy(landingWarn);
        landingWarn = BossLandingMark.Create(bossShadow.transform, landingMarkDiameter, landingMarkFlatten, landingMarkColor, landingMarkPulse);

        // Boss 위치 하늘로 설정
        bossTransform.position += new Vector3(0, 5000, 0);

        // 하늘에서 떨어지는 시간 대기
        yield return TimeStop.Boss.Wait(fallingWaitTime - 0.5f);

        // 그림자 추적 종료
        bossShadow.GetComponent<BossShadow>().IsTraceTarget = false;
        // 울타리 회피로 실제 착지 위치가 바뀌면 그림자와 바닥 예고도 같은 지점으로 옮김
        // 몸 가운데는 발보다 landingFeetDrop 위. 맵 위쪽 끝에서 몸이 밖으로 나가지 않게 맞춘 뒤 발 자리를 다시 구함
        Vector2 feetDrop = Vector2.down * landingFeetDrop;
        landingPos = CampZone.PushOut((Vector2)bossShadow.transform.position - feetDrop, 1.2f);
        if (OffscreenSpawn.TryGetMapRect(out Rect map))
            landingPos = new Vector2(Mathf.Clamp(landingPos.x, map.xMin, map.xMax), Mathf.Clamp(landingPos.y, map.yMin, map.yMax));
        Vector2 feetPos = landingPos + feetDrop;
        Rigidbody2D shadowRigid = bossShadow.GetComponent<Rigidbody2D>();
        if (shadowRigid != null) shadowRigid.position = feetPos;
        else bossShadow.transform.position = feetPos;

        // 그림자 추적 종료 후 0.5초 뒤 하강 시작
        yield return TimeStop.Boss.Wait(0.5f);

        // Boss 위치 그림자 위로 설정 (화면 위쪽 바깥)
        fallHeight = SkyHeight(landingPos);
        fallClock = 0f;
        bossTransform.position = (Vector3)landingPos + new Vector3(0, fallHeight, 0);

        // 하강 중에는 플레이어나 벽에 막히지 않도록 충돌을 끄고 그림자 위치를 목표로 고정
        // landingPos는 그림자와 바닥 예고를 옮길 때 이미 안전한 착지 지점으로 고정함
        gameObject.GetComponent<CapsuleCollider2D>().isTrigger = true;
        isDescending = true;
    }

    // 패턴에서 정한 지점으로 점프해 착지할 때까지 기다림 (중앙 회전 불길). rocks: 착지 때 돌 사방 발사 여부
    public IEnumerator RunJumpTo(Vector2 target, bool rocks)
    {
        patternLanding = true;
        landingComplete = false;
        skipLandingRocks = !rocks;
        yield return StartCoroutine(StartBossReposition(true, target));
        while (!landingComplete) yield return null;
        patternLanding = false;
        skipLandingRocks = false;
        time = 0f;
    }

    // 사이클에서 호출하는 점프 착지 패턴은 공격 코루틴을 중단하거나 재시작하지 않음
    public IEnumerator RunLandingPattern()
    {
        patternLanding = true;
        landingComplete = false;
        yield return StartCoroutine(StartBossReposition(true));
        while (!landingComplete) yield return null;
        patternLanding = false;
        time = 0f;
    }

    private IEnumerator WaitAnim(float waitTime)
    {
        // 착지 애니메이션이 재생중인 동안 대기. 앞부분은 웅크린 채 충격을 버티다 일어섬
        float t = 0f;
        while (t < waitTime)
        {
            if (t < landHoldTime && bossPattern.isBossLive)
            {
                bossPattern.ShowPose(0f);
                bossPattern.LeanTo(Vector2.down * jumpCrouchDrop * (1f - t / landHoldTime));
            }
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }

        // 보스 이동 제한 해제
        isBossMove = true;

        // 거리 재배치 경로에서만 공격 코루틴을 다시 시작
        if (patternLanding) landingComplete = true;
        else bossPattern.StartAttack();

        time = 0;
    }

    private void Fire()
    {
        // 보스 착지 후 돌튀는 사운드 재생
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Rock);

        // 사방으로 발사하는 패턴
        float angleStep = 360f / LBulletCount;  // 각 발사체 사이의 각도 차이

        for (int i = 0; i < LBulletCount; i++)
        {
            float angle = i * angleStep;  // 각 발사체의 각도
            float rad = angle * Mathf.Deg2Rad;  // 각도를 라디안으로 변환

            // 방향 벡터 계산
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0).normalized;

            // 발사체 생성 및 초기화          
            bossPattern.SpawnFireActor(LBossBulletDamage, 0, new Vector3(0, -2.5f, 0), dir, LFireSpeed, false);
        }
    }

    // 착지 처리 (목표 위치에 닿으면 한 번만 실행)
    private void Land()
    {
        isDescending = false;

        // 보스 착지 사운드 재생
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_Landing);
        Vector3 feet = (Vector3)landingPos + Vector3.down * bossPattern.footDrop;   // 착지 위치는 몸 가운데라 발끝 높이로 내림
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.LandingRing(feet, 12f, bossPattern.footSpread);                                         // 착지 흙먼지 고리
        CameraShake.Play(0.35f, 0.45f);                                          // 착지: 강하게
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.RockBurst(feet + new Vector3(-3.4f, 0.1f, 0f), 3f);               // 튀는 파편
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.RockBurst(feet + new Vector3(3.4f, 0.1f, 0f), 3f);

        // 착지 애니메이션 재생
        anim.SetTrigger("isBossRanding");

        // 그림자와 충돌시 보스 하강 멈춤
        bossRigid.linearVelocity = Vector3.zero;

        // 하강 상태 비활성화
        IsBossFalling = false;

        // 충돌 판정 복구
        CapsuleCollider2D capsule = gameObject.GetComponent<CapsuleCollider2D>();
        capsule.isTrigger = false;
        capsule.size = new Vector2(6.5f, 10.0f);

        // 그림자·착지 예고 비활성화
        bossShadow.SetActive(false);
        if (landingWarn != null) Destroy(landingWarn);

        // 사방으로 돌맹이 발사 (중앙 회전 불길 점프는 생략)
        if (!skipLandingRocks) Fire();

        StartCoroutine(WaitAnim(0.5f));
    }
}
