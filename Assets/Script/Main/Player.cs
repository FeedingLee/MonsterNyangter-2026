using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    public Vector2 inputVec;
    public float speed;
    public float memoryspeed; 
    public Scanner scanner;
    public RuntimeAnimatorController[] animCon;
    public bool ismove;                       // 플레이어 이동불가상태(ex: 넉백)을 위한 변수

    private float hitSoundCooldown = 0.3f;    // 0.3초 소리 쿨타임
    private float lastHitSoundTime;           // 마지막 재생 시간 기억

    public JoystickController joystick;       // JoystickController를 연결합니다.

    [Header("# Dodge")]
    [Min(0f)] public float dodgeDistance = 3f;          // 회피 이동 거리
    [Min(0.01f)] public float dodgeMoveTime = 0.15f;    // 회피 이동에 걸리는 시간(초)
    [Min(0f)] public float dodgeInvincibleTime = 0.3f;  // 회피 무적 시간(초)
    [Min(0f)] public float dodgeCooldown = 3f;          // 회피 쿨타임(초)

    private bool isDodging;                   // 회피 이동 중인지 여부
    private bool rolling;                     // 그중 구르기 (메인무기 강제 이동 제외): 잔상을 남김
    private float nextGhost;
    private float dodgeSpeed;                 // 이번 회피의 이동 속도
    private float dodgeRemaining;             // 이번 회피의 남은 이동 거리
    private Vector2 dodgeDir;                 // 이번 회피의 이동 방향
    private Vector2 lastMoveDir = Vector2.left; // 마지막 이동 방향 (첫 입력 전에는 스프라이트 기본 방향)
    private float invincibleEndTime;          // 무적이 끝나는 시각
    private float dodgeReadyTime;             // 다음 회피가 가능한 시각
    private float appliedCooldown;            // 진행 중인 쿨타임의 전체 길이
    private CollisionDetectionMode2D defaultCollisionMode; // 회피 전 충돌 감지 모드
    private bool isRooted;                    // 저격모드 등으로 제자리에 고정된 상태인지 여부
    private bool ultimateRooted;              // 필살기(저격모드)로 고정 요청
    private bool weaponRooted;                // 메인무기(대검 모아 베기)로 고정 요청
    private RigidbodyConstraints2D defaultConstraints;     // 고정 전 Rigidbody 제약

    // 회피 무적 상태 여부 (테스트 모드의 피격 판정 OFF 포함)
    public bool IsInvincible => Time.time < invincibleEndTime || TestMode.NoHit || RewindCard.Invincible || GimmickCards.ShieldInvincible;   // 되감기·보호막 깨진 직후 무적 포함 (구르기 무적 시간과 따로 셈)

    // 조작 정지: 보스 포효 중(QTE 입력만), 되감는 중
    public static bool ControlLocked => BossRoarPattern.PlayerLocked || RewindCard.Playing;

    // 회피나 메인무기 돌진처럼 조작 없이 강제로 이동 중인지 여부
    public bool IsForcedMoving => isDodging;

    // 플레이어가 마지막으로 이동한 방향
    public Vector2 LastMoveDir => lastMoveDir;

    // 쿨타임 진행도 (0: 방금 사용, 1: 사용 가능)
    public float DodgeCooldownProgress
    {
        get
        {
            if (appliedCooldown <= 0f)
                return 1f;

            return 1f - Mathf.Clamp01((dodgeReadyTime - Time.time) / appliedCooldown);
        }
    }

    Rigidbody2D rigid;
    SpriteRenderer spriter;
    Animator anim;

    private void Awake()
    {
        rigid = GetComponent<Rigidbody2D>();
        spriter = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        scanner = GetComponent<Scanner>();
        ismove = true;
        PlayerHitFeedback.Create(this);
    }

    private void OnEnable()
    {
        speed *= Character.Speed;
        memoryspeed = speed;
        anim.runtimeAnimatorController = animCon[GameManager.instance.playerId];
    }

    private float nextMoveDustTime;

    private void Update()
    {
        // 사망로직
        if (GameManager.instance.health <= 0)
        {
            Die();
        }

        if (isDead || !GameManager.instance.isLive)
            return;               
        if (ControlLocked)   // 보스 포효 중(QTE 입력만)·되감는 중: 이동·회피 입력 무시
        {
            inputVec = Vector2.zero;
            return;
        }
        inputVec = joystick.GetInputVector(); // JoystickController에서 inputVec을 가져옵니다.

        if (inputVec != Vector2.zero)
        {
            lastMoveDir = inputVec.normalized;

            // 걸을 때 발밑 작은 흙먼지
            if (!isDodging && Time.time >= nextMoveDustTime)
            {
                nextMoveDustTime = Time.time + 0.22f;
                SpriteFx.MoveDust(transform.position, inputVec);
            }
        }

        // 클릭으로 선택된 UI 버튼이 스페이스바 입력에 눌리지 않도록 게임 진행 중에는 선택을 해제
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.Space))
        {
            TryDodge();
        }
    }

    [Header("# 벽 밖으로 밀려남 방지 (보스에게 밀릴 때)")]
    [Min(0f)] public float wallEscapeSlack = 0.08f;      // 벽 안쪽 면을 이만큼 넘게 파고들면 되돌림 (월드)
    [Min(0f)] public float wallEscapeMax = 4f;           // 이보다 멀리 벗어난 것은 밀려난 게 아니라 다른 이동으로 보고 건드리지 않음
    public static int WallPushBackCount;                 // 확인용: 벽 안으로 되돌린 횟수
    private Collider2D bodyCollider;

    // 무거운 보스(질량 100000)가 몸으로 밀면 두께 1짜리 바깥 벽을 뚫고 나갈 수 있어, 보스전 동안 벽 안쪽 면 밖으로 나가면 안쪽으로 되돌림
    private void KeepInsideWalls()
    {
        if (BossPattern.Current == null || RewindCard.Playing || !OffscreenSpawn.TryGetWallInner(out Rect inner))
            return;
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        if (bodyCollider == null)
            return;
        Bounds b = bodyCollider.bounds;
        float dx = b.min.x < inner.xMin ? inner.xMin - b.min.x : b.max.x > inner.xMax ? inner.xMax - b.max.x : 0f;
        float dy = b.min.y < inner.yMin ? inner.yMin - b.min.y : b.max.y > inner.yMax ? inner.yMax - b.max.y : 0f;
        if (Mathf.Abs(dx) <= wallEscapeSlack) dx = 0f;
        if (Mathf.Abs(dy) <= wallEscapeSlack) dy = 0f;
        if ((dx == 0f && dy == 0f) || Mathf.Abs(dx) > wallEscapeMax || Mathf.Abs(dy) > wallEscapeMax)
            return;
        rigid.position += new Vector2(dx, dy);
        WallPushBackCount++;
    }

    private void FixedUpdate()
    {
        if (GameManager.instance.isLive) KeepInsideWalls();
        if (!GameManager.instance.isLive || !ismove || ControlLocked)
            return;

        if (isDodging)
        {
            float step = Mathf.Min(dodgeSpeed * Time.fixedDeltaTime, dodgeRemaining);
            rigid.MovePosition(rigid.position + dodgeDir * step);   // 일반 이동과 같은 방식이라 벽 등의 충돌 판정은 유지됨
            dodgeRemaining -= step;
            if (rolling && Time.time >= nextGhost)
            {
                nextGhost = Time.time + RunConfig.Instance.dodgeGhostInterval;
                SynergyAwakening.Afterimage(spriter, RunConfig.Instance.dodgeGhostLife);
            }

            if (dodgeRemaining <= 0f)
            {
                EndDodge();
            }
            return;
        }

        if (isRooted)
            return;

        Vector2 nextVec = inputVec * speed * PlayerBuff.MoveSpeed * MainWeaponController.MoveSpeedScale
            * NightDefense.ReturnSpeedScale(inputVec, rigid.position) * Time.fixedDeltaTime;   // 귀환 준비 중 기지 쪽 이동 버프
        rigid.MovePosition(rigid.position + nextVec);
    }

    private void LateUpdate()
    {
        if (!GameManager.instance.isLive || !ismove)
            return;

        Vector2 animVec = isDodging ? dodgeDir : inputVec;   // 회피 중에는 회피 방향 기준으로 애니메이션 표시
        anim.SetFloat("Speed", isRooted ? 0f : animVec.magnitude);
        if (animVec.x != 0 && !(isDodging && keepFacing))   // 방향에 따른 스프라이트 뒤집기 (백대쉬는 보던 방향 유지)
        {
            spriter.flipX = animVec.x > 0;
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        ContactHit(collision.gameObject);
    }

    // 몬스터 접촉 피해 (충돌 중 매 물리 프레임). 밤 웨이브 몬스터는 밀지 않도록 충돌을 끄고 Enemy가 겹침으로 직접 호출
    public void ContactHit(GameObject source)
    {
        Collision2DSource collision = new Collision2DSource(source);
        if (collision.gameObject.CompareTag("Enemy") || collision.gameObject.CompareTag("Boss"))
        {
            if (!GameManager.instance.isLive)
                return;

            if (collision.gameObject.TryGetComponent(out Enemy enemy) && enemy.Stopped)   // 시간 정지로 멈춘 몬스터는 닿아도 피해 없음
                return;

            // 피격 등급: 메인 보스 = 치명, 중간보스 = 중상, 그 밖(엘리트·대장 포함) = 경상
            bool isMiniBoss = collision.gameObject.TryGetComponent(out MiniBoss miniBoss);
            PlayerHitGrade grade = collision.gameObject.CompareTag("Boss") ? PlayerHitGrade.Fatal : isMiniBoss ? PlayerHitGrade.Medium : PlayerHitGrade.Light;
            PlayerHitFeedback.KeepContact(grade);

            if (IsInvincible)                 // 회피 무적 중에는 피해, 피격음, 피격 애니메이션 없음
                return;

            if (TryBlockHit(collision.gameObject.CompareTag("Boss")))   // 랜스 방어 중이면 패링 (피해 무효, 보스 접촉은 스택 더 많이)
                return;

            // 밤에 강화된 몬스터는 더 아프게 (보스는 강화 없음)
            float contactScale = enemy != null ? enemy.ContactDamageScale : 1f;
            if (isMiniBoss)
            {
                contactScale = miniBoss.ContactDamageScale;
                if (contactScale <= 0f)
                    return;                       // 말벌: 접촉 간격마다 따로 피해 (MiniBoss)
            }
            GameManager.instance.health -= Time.deltaTime * 50 * MainWeaponController.DamageTakenScale * contactScale;
            PlayerHitFeedback.Play(grade, PlayerHitKind.Contact);

            PlayHitSound();

            if (GameManager.instance.health <= 0) // 사망 로직
            {
                Die();
            }
            else
            {
                anim.SetTrigger("Damage");
            }
        }
    }


    // ContactHit 본문이 collision.gameObject를 그대로 쓰도록 감싼 것
    private struct Collision2DSource
    {
        public readonly GameObject gameObject;
        public Collision2DSource(GameObject go) { gameObject = go; }
    }

    // 사망 처리 (한 번만). 매 프레임 사망 트리거를 다시 걸면 쓰러졌다 일어나는 모션이 반복되므로 막음
    private bool isDead;

    private void Die()
    {
        if (isDead)
            return;
        if (RewindCard.TryIntercept(this))                   // 되감기: 사망 대신 3초 전으로
            return;

        isDead = true;
        TimeStop.Cancel();                                   // 시간 정지 중 쓰러짐: 쌓인 피해를 버리고 바로 풀기
        RewindCard.Stop();                                   // 되감는 중 기지 함락·포기: 되감기를 끝내고 쓰러짐
        gameObject.GetComponent<CapsuleCollider2D>().enabled = false;
        anim.ResetTrigger("Damage");
        anim.SetTrigger("Dead");
        GameManager.instance.GameOver();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Boss") && !isDead)
        {
            if (collision.gameObject.GetComponent<BossPattern>().IsBossDashing)
            {
                if (IsInvincible || TryBlockHit(true)) // 회피 무적, 패링 중에는 돌진 충돌만 처리하고 피해와 넉백은 없음
                {
                    collision.gameObject.GetComponent<BossPattern>().BossStop();
                    return;
                }

                EndDodge();                   // 무적이 끝난 뒤 맞으면 남은 회피 이동을 취소하고 넉백
                ismove = false;
                knockRoutine = StartCoroutine(PlayerKnockBack(collision));
                collision.gameObject.GetComponent<BossPattern>().BossStop();
            }
        }
    }

    // 제자리 고정 설정 (필살기용). 고정 중에는 몬스터에게 밀리지 않음
    public void SetRooted(bool rooted)
    {
        ultimateRooted = rooted;
        ApplyRooted();
    }

    // 제자리 고정 설정 (메인무기용). 필살기 고정과 따로 관리해 서로 풀어 버리지 않도록 함
    public void SetWeaponRooted(bool rooted)
    {
        weaponRooted = rooted;
        ApplyRooted();
    }

    private void ApplyRooted()
    {
        bool rooted = ultimateRooted || weaponRooted;
        if (isRooted == rooted)
            return;

        isRooted = rooted;

        if (rooted)
        {
            EndDodge();
            defaultConstraints = rigid.constraints;
            rigid.linearVelocity = Vector2.zero;
            rigid.constraints = RigidbodyConstraints2D.FreezeAll;
        }
        else
        {
            rigid.constraints = defaultConstraints;
        }
    }

    // 피격음 재생 (여러 공격에 동시에 맞아도 쿨타임마다 한 번만 재생)
    public void PlayHitSound()
    {
        if (Time.time - lastHitSoundTime < hitSoundCooldown)
            return;

        AudioManager.instance.PlaySfxPriority(AudioManager.Sfx.Player_hit);
        lastHitSoundTime = Time.time;
    }

    // 지금 회피 쿨타임 (상점 강화·아침 선택지 반영, 가벼운 무장이면 고정값 x 리스크 증가만)
    public float DodgeCooldownNow => MorningChoice.LightArmor
        ? RunConfig.Instance.morningCards.lightDodgeCooldown * RunStats.PenaltyScale(RunStat.DodgeCooldown)
        : dodgeCooldown * RunStats.Get(RunStat.DodgeCooldown);

    // 회피 시작 (게임 정지, 넉백 중, 회피 중, 고정 중, 쿨타임 중에는 무시)
    public void TryDodge()
    {
        if (!GameManager.instance.isLive || !ismove || isDodging || isRooted || Time.time < dodgeReadyTime || MainWeaponController.Scoping || MainWeaponController.SubWeaponsPaused || ControlLocked)   // 대검 모으는 중에는 이동만 (회피는 전과 같이 불가)
            return;

        isDodging = true;
        rolling = true;
        nextGhost = 0f;
        dodgeDir = lastMoveDir;               // 입력이 있으면 현재 방향, 없으면 마지막 이동 방향
        // 지옥 '가벼운 무장': 쿨타임 고정값(감소 효과 무시, 리스크 증가만 곱함)·거리 배율·무적 시간 변경
        bool light = MorningChoice.LightArmor;
        MorningCardValues lv = RunConfig.Instance.morningCards;
        float distance = dodgeDistance * (light ? lv.lightDodgeDistanceMul : 1f);
        dodgeRemaining = distance;
        dodgeSpeed = distance / dodgeMoveTime;
        invincibleEndTime = Time.time + (light ? lv.lightDodgeInvincible : dodgeInvincibleTime);
        GimmickCards.OnDodge();                              // 회피 반격
        float cooldown = DodgeCooldownNow;
        dodgeReadyTime = Time.time + cooldown;
        appliedCooldown = cooldown;

        // 빠른 이동 중 얇은 벽을 통과하지 않도록 회피 동안만 연속 충돌 감지 사용
        defaultCollisionMode = rigid.collisionDetectionMode;
        rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        // 회피 연출: 출발 지점 흙먼지 + 휙 소리
        SpriteFx.DodgeDust(transform.position, dodgeDir);
        AudioClip dodgeSound = RunConfig.Instance.dodgeSound;
        if (dodgeSound != null)
        {
            AudioManager.instance.PlayClip(dodgeSound);
        }
    }

    // 메인무기 스킬용 강제 이동 (회피 쿨타임은 쓰지 않음). 이동 중에는 조작할 수 없음
    // faceKeep: 이동하는 동안 캐릭터가 보던 방향을 그대로 유지 (쌍검 백대쉬)
    private bool keepFacing;

    public bool ForceMove(Vector2 direction, float distance, float moveTime, float invincibleTime, bool faceKeep = false)
    {
        if (!GameManager.instance.isLive || !ismove || isDodging || isRooted || direction == Vector2.zero || ControlLocked)
            return false;

        keepFacing = faceKeep;
        isDodging = true;
        dodgeDir = direction.normalized;
        dodgeRemaining = distance;
        dodgeSpeed = distance / Mathf.Max(0.01f, moveTime);
        GrantInvincibility(invincibleTime);

        defaultCollisionMode = rigid.collisionDetectionMode;
        rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        return true;
    }

    // 지금부터 duration초 동안 무적 (이미 더 긴 무적이 있으면 유지)
    public void GrantInvincibility(float duration)
    {
        invincibleEndTime = Mathf.Max(invincibleEndTime, Time.time + duration);
    }

    // 랜스 방어 중 공격을 받으면 패링하고 true를 돌려줌 (fromBoss: 보스 접촉·패턴)
    public bool TryBlockHit(bool fromBoss = false)
    {
        if (MainWeaponController.Current != null && MainWeaponController.Current.TryParry(fromBoss))
            return true;
        return GimmickCards.TryShield();                     // 보호막: 피해 1회를 막음
    }

    // 회피 이동 종료
    private void EndDodge()
    {
        if (!isDodging)
            return;

        isDodging = false;
        rolling = false;
        dodgeRemaining = 0f;
        rigid.collisionDetectionMode = defaultCollisionMode;
    }

    // 보스 포효 시작: 회피·강제 이동과 넉백 미끄러짐을 그 자리에서 멈춤
    public void StopForRoar()
    {
        EndDodge();
        rigid.linearVelocity = Vector2.zero;
    }

    // 보스 포효 실패 충격파: from 반대쪽으로 speed로 밀려나고 time초 이동 불가 (돌진 넉백과 같은 방식)
    public void KnockBackFrom(Vector2 from, float speed, float time)
    {
        if (isDead || RewindCard.Playing) return;
        EndDodge();
        knockRoutine = StartCoroutine(KnockBackRoutine(from, speed, time));
    }

    private Coroutine knockRoutine;                          // 진행 중인 넉백 (되감기 때 취소)

    // 되감기 시작: 회피·넉백을 취소하고, 몬스터·지형에 걸리지 않게 몸 충돌만 끔 (물리는 유지: 끄면 'Area' 이탈로 몬스터가 옮겨짐)
    public void BeginRewind()
    {
        EndDodge();
        if (knockRoutine != null)
        {
            StopCoroutine(knockRoutine);
            knockRoutine = null;
            ismove = true;
        }
        rigid.linearVelocity = Vector2.zero;
        anim.ResetTrigger("Damage");
        GetComponent<CapsuleCollider2D>().enabled = false;
    }

    public void RewindTo(Vector2 position)
    {
        rigid.linearVelocity = Vector2.zero;
        rigid.position = position;
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }

    public void EndRewind()
    {
        GetComponent<CapsuleCollider2D>().enabled = true;
    }

    private IEnumerator KnockBackRoutine(Vector2 from, float speed, float time)
    {
        ismove = false;
        Vector2 dir = rigid.position - from;
        rigid.linearVelocity = (dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.down) * speed;
        yield return new WaitForSeconds(time);
        rigid.linearVelocity = Vector2.zero;
        ismove = true;
    }

    private IEnumerator PlayerKnockBack(Collider2D collision)
    {
        // 보스 돌진 피격음 재생
        PlayHitSound();

        // 피격 애니메이션 재생
        anim.SetTrigger("Damage");

        // 보스가 플레이어와 충돌 시 데미지를 받음
        GameManager.instance.health -= collision.gameObject.GetComponent<BossPattern>().BossDashDamage;
        PlayerHitFeedback.Play(PlayerHitGrade.Fatal);
        
        // 보스 위치 계산
        Rigidbody2D target = collision.gameObject.GetComponent<Rigidbody2D>();
        
        // 플레이어 반동 방향 계산
        Vector2 dirVec = rigid.position - target.position;
        Vector2 nextVec = dirVec.normalized;
        
        // 보스와 충돌 시 플레이어가 일정한 힘으로 밀려남
        rigid.linearVelocity = Vector2.zero;
        rigid.linearVelocity = nextVec * 15.0f;
        //rigid.AddForce(nextVec * 5f, ForceMode2D.Impulse);
        
        // 보스 돌진패턴에 피격당할 시 0.8초간 이동불가        
        yield return new WaitForSeconds(0.8f);
        rigid.linearVelocity = Vector2.zero;
        ismove = true;
    }
}
