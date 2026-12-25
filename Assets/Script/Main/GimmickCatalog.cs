using UnityEngine;

// 레벨업 전투 기믹 카드의 단계별 수치, 레벨업 선택 규칙 수치, 레벨업 화면 그림·배치
// Assets/Resources/GimmickCatalog 에셋을 실행 중에 불러와 사용한다. (메뉴 MonNyang > 레벨업 UI 에셋 설정 으로 생성·스프라이트 연결)
// 관통 화살촉·한계 돌파 수치는 기존대로 RunConfig의 표를 쓴다.
[CreateAssetMenu(fileName = "GimmickCatalog", menuName = "Scriptble Object/GimmickCatalog")]
public class GimmickCatalog : ScriptableObject
{
    private static GimmickCatalog instance;

    public static GimmickCatalog Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<GimmickCatalog>("GimmickCatalog");
                if (instance == null)
                {
                    Debug.LogWarning("Resources/GimmickCatalog 에셋이 없어 기본값으로 실행합니다. (메뉴 MonNyang > 레벨업 UI 에셋 설정)");
                    instance = CreateInstance<GimmickCatalog>();
                }
            }
            return instance;
        }
    }

    // 기믹 순서 (C 항목 번호 = 아이콘 순서). Knockback(밀어내기)·Escape(위기 탈출)는 미사용: 자리만 남기고 카드는 만들지 않음
    public static readonly ItemData.ItemType[] Order =
    {
        ItemData.ItemType.Knockback, ItemData.ItemType.Pierce, ItemData.ItemType.LastStand,
        ItemData.ItemType.DodgeCounter, ItemData.ItemType.CounterInstinct, ItemData.ItemType.Focus,
        ItemData.ItemType.ChainLightning, ItemData.ItemType.KillExplosion, ItemData.ItemType.HuntInstinct,
        ItemData.ItemType.TwinWeapon, ItemData.ItemType.Shield, ItemData.ItemType.FrostStep,
        ItemData.ItemType.Escape, ItemData.ItemType.LifeStrike,
        ItemData.ItemType.Launch, ItemData.ItemType.Rewind, ItemData.ItemType.TimeStop,
    };

    [Header("# 레벨업 선택 규칙")]
    [Range(0f, 1f)] public float consumableSlotRate = 0.15f;      // 무작위 칸이 소모품이 될 확률
    [Min(1)] public int consumableOnlyEvery = 17;                 // 이 배수 레벨은 소모품만
    [Min(1)] public int weaponOnlyEvery = 5;                      // 이 배수 레벨은 무기만
    [Min(0f)] public float netRangeAdd = 0.3f;                    // 포획용 그물: 경험치 흡수 범위 증가
    [Min(1)] public int gimmickSlotLimit = 4;                     // 한 판에 가질 수 있는 기믹 카드 종류 수

    [Header("# 기믹 아이콘 (C 항목 번호 순서, Ingame_Levelup_icon)")]
    public Sprite[] icons = new Sprite[17];                       // 15 날려 보내기 = 밀어내기 그림, 16 되감기 = 위기 탈출 그림, 17 시간 정지 = 되감기 시계판 (임시)

    [Header("# 4. 회피 반격: 구르기 시작부터 일정 시간 동안 모든 적중 피해 증가")]
    public float[] dodgeCounterBonus = { 0.3f, 0.4f, 0.5f };
    [Min(0f)] public float dodgeCounterWindow = 2f;               // 지속 시간 (다시 구르면 새로 채움)

    [Header("# 5. 반격 본능: 우클릭 기술 후 공격속도")]
    public float[] counterInstinctSpeed = { 0.1f, 0.15f, 0.2f };
    [Min(0f)] public float counterInstinctDuration = 2f;

    [Header("# 6. 집중: 피격 없이 일정 시간마다 피해 증가 (중첩)")]
    public float[] focusPerStack = { 0.03f, 0.04f, 0.05f };
    [Min(0.1f)] public float focusInterval = 10f;
    [Min(1)] public int focusMaxStacks = 3;

    [Header("# 7. 연쇄 번개: 적중 N번마다 주변 적 M명에게")]
    public int[] chainHitsPer = { 20, 18, 16, 14, 12 };
    public int[] chainTargets = { 3, 3, 4, 4, 5 };
    [Min(0f)] public float lightningDamageMul = 0.5f;            // 메인무기 기준 피해 x 이 값
    [Min(0.1f)] public float chainRadius = 4f;                   // 번개가 옮겨 가는 거리
    public Color lightningColor = new Color(0.55f, 0.85f, 1f, 1f);
    [Min(0.05f)] public float lightningLifetime = 0.3f;          // 번개 이펙트가 화면에 남는 시간 (지나면 삭제)
    [Min(0.05f)] public float lightningWidth = 1.8f;             // 번개 줄기 두께 (월드)
    [Header("# 7-1. 연쇄 번개 완성 (마지막 단계): 벼락")]
    [Min(1)] public int thunderEvery = 3;                        // 연쇄 번개가 이만큼 발동할 때마다 벼락 1개
    [Min(0f)] public float thunderCooldown = 0.5f;                 // 벼락 내부 쿨타임 (초). 이 동안 번개는 그대로, 채운 횟수는 벼락 1번만 보관
    [Min(0f)] public float thunderDamageMul = 3f;                // 메인무기 기준 피해 x 이 값
    [Min(0.1f)] public float thunderRadius = 1.5f;               // 떨어진 자리 피해 반경
    [Min(0.1f)] public float thunderWidthMul = 2.5f;             // 푸른 번개 줄기 두께 배율 (lightningWidth x 이 값)
    [Min(0.1f)] public float thunderBoltWidth = 6f;              // 가운데 큰 번개 기둥 폭 (월드)
    [Min(0.1f)] public float thunderImpactSize = 5.5f;           // 떨어진 자리 폭발 그림 크기 (월드, 피해 반경과 별개)
    [Min(0f)] public float thunderShake = 0.22f;                 // 화면 흔들림 세기 (강타 0.07, 극타 0.25와 같은 단위)
    [Range(0f, 1f)] public float thunderFlash = 0.3f;            // 화면 번쩍임 밝기 (설정 「화면 번쩍임 줄이기」 적용, 연달아 떨어지면 한 번만)
    [Min(0f)] public float thunderFlashTime = 0.18f;             // 번쩍임이 사라지는 시간
    public AudioClip thunderSound;                               // 떨어지는 소리 (비우면 폭탄 통 폭발음)
    [Range(0f, 1f)] public float thunderSoundVolume = 0.7f;

    [Header("# 8. 처치 폭발")]
    public float[] explodeChance = { 0.1f, 0.2f, 0.3f, 0.4f, 1f };   // 마지막 단계 = 완성 (연쇄 폭발)
    [Min(0.1f)] public float explodeRadius = 1.5f;
    [Min(0f)] public float explodeDamageMul = 0.5f;              // 완성 전: 처치한 공격 피해 x 이 값
    [Min(0f)] public float explodeHpRatio = 0.5f;                // 완성: 죽은 적 최대 체력 x 이 값 (피해 증가 미적용)
    [Min(0f)] public float explodeDamageCap = 150f;              // 완성: 폭발 1회 피해 상한
    [Min(0)] public int explodeMaxChain = 5;                     // 완성: 처음 폭발 뒤 이어지는 최대 횟수
    [Min(0f)] public float explodeChainDelay = 0.06f;            // 완성: 연쇄 사이 간격 (초)
    [Min(1)] public int explodePerFrameMax = 8;                  // 한 프레임에 처리하는 폭발 수 (넘치면 다음 프레임)
    [Min(0)] public int explodeFxMax = 12;                       // 연기·돌까지 나오는 큰 폭발 그림 수 (넘치면 불꽃만 있는 가벼운 그림. 그림이 빠지는 자리는 없음)
    [Min(0f)] public float explodeSoundInterval = 0.05f;         // 폭발 효과음 최소 간격 (초)
    [Range(0f, 1f)] public float explodeSoundVolume = 0.4f;      // 폭발 효과음 크기 (폭탄 통 폭발음 x 이 값)

    [Header("# 9. 사냥 본능: 엘리트·중간보스 피해 (메인 보스 제외)")]
    public float[] huntBonus = { 0.1f, 0.2f, 0.3f };

    [Header("# 10. 쌍둥이 무기 (보조 활·헤비보우건 투사체, 보조 쌍검 칼, 레벨별 고정값)")]
    public int[] twinProjectiles = { 1, 2 };
    public int[] twinBlades = { 1, 1 };
    [Min(0f)] public float twinSpreadAngle = 10f;                // 추가 투사체 사이 각도
    [Range(0f, 1f)] public float twinSameTargetMul = 0.5f;       // 같은 발사의 투사체가 같은 적을 또 맞히면 2번째부터 피해 배율
    [Min(1f)] public float twinBladeSizeMul = 1.3f;              // 쌍둥이 무기 Lv2: 보조 쌍검 칼 판정·그림 크기
    [Min(1f)] public float rerollFxSize = 51f;                   // 리롤 반짝임 크기 (px)
    [Range(0f, 1f)] public float rerollFxAlpha = 0.5f;

    [Header("# 11. 보호막: 일정 시간마다 피해 1회 막음")]
    public float[] shieldInterval = { 15f, 12f, 10f };
    [Min(0f)] public float shieldBreakInvincible = 1f;           // 깨진 직후 무적 시간 (초)
    public Color shieldColor = new Color(0.45f, 0.8f, 1f, 0.35f);
    [Min(0.1f)] public float shieldSize = 1.6f;

    [Header("# 12. 냉기 발자국: 주변 일반 몬스터 이동속도 감소 (보스·중간보스 제외)")]
    public float[] frostSlow = { 0.1f, 0.15f, 0.2f };
    [Min(0.1f)] public float frostRadius = 2f;
    public Color frostColor = new Color(0.6f, 0.9f, 1f, 0.55f);

    [Header("# 13. 위기 탈출: 미사용 (되감기로 바뀜). escapeBlinkSpeed만 되감기 무적 깜빡임에 씀")]
    public int escapeMaxLevel = 1;                              // 미사용
    [Range(0.01f, 1f)] public float escapeHealthRatio = 0.25f;       // 미사용
    [Min(0f)] public float escapeInvincibleTime = 2f;              // 미사용
    [Min(0.1f)] public float escapePushRadius = 3f;                // 미사용
    [Min(0f)] public float escapePushForce = 8f;                   // 미사용
    [Min(1f)] public float escapeBlinkSpeed = 14f;                 // 되감기 뒤 무적 동안 캐릭터가 깜빡이는 속도
    [Min(0f)] public float crisisPushRangeMul = 1.5f;            // 미사용
    [Min(0f)] public float crisisPushForceMul = 2.25f;            // 미사용

    [Header("# 14. 생명의 일격")]
    public int[] lifeKillsPer = { 100, 80, 60 };                // 처치 N마리마다 최대 체력 +lifeMaxHpStep
    [Min(0f)] public float lifeMaxHpStep = 0.01f;
    [Min(0f)] public float lifeMaxHpCap = 0.2f;                 // 이 카드로 오르는 분량 최대
    public float[] lifeStrikeRatio = { 0.15f, 0.25f, 0.35f };   // 최종 최대 체력 대비 추가 피해
    [Min(0.1f)] public float lifeStrikeInterval = 5f;
    public Color lifeStrikeGlow = new Color(1f, 0.35f, 0.3f, 1f);

    [Header("# 15. 날려 보내기: 플레이어 공격으로 죽은 일반·엘리트 몬스터가 날아가 다른 적을 맞힘")]
    public float[] launchDistance = { 3f, 4f, 5f };             // 날아가는 거리
    public int[] launchHits = { 1, 2, 3 };                      // 맞히는 적 수 (다 맞히면 그 자리에서 끝)
    [Min(0.1f)] public float launchSpeed = 18f;                 // 날아가는 속도 (초당)
    [Min(0.05f)] public float launchHitRadius = 0.6f;           // 부딪히는 반경
    [Min(0f)] public float launchDamageMul = 1f;                // 메인무기 기준 피해 x 이 값
    [Min(1)] public int launchMaxActive = 10;                   // 동시에 날아가는 수 (넘으면 날아가지 않고 평소처럼 쓰러짐)
    [Min(0f)] public float launchSpin = 900f;                   // 날아가며 도는 속도 (도/초)
    [Min(0.1f)] public float launchEndFxSize = 1.4f;            // 끝나는 자리 먼지·충격 이펙트 크기

    [Header("# 16. 되감기: 쓰러지는 순간 몇 초 전 위치·체력으로 (한 판에 1회, 쓰면 카드가 사라짐)")]
    [Min(0.02f)] public float rewindSampleInterval = 0.1f;      // 위치·체력을 기록하는 간격
    [Min(0.1f)] public float rewindSeconds = 3f;                // 되돌아가는 시간 (기록이 짧으면 가장 오래된 기록)
    [Range(0.01f, 1f)] public float rewindMinHealthRatio = 0.3f;   // 되돌아간 체력의 최솟값 (최대 체력 대비)
    [Min(0f)] public float rewindInvincibleTime = 1f;           // 되돌아간 뒤 무적
    [Min(0f)] public float rewindFreezeTime = 0.15f;            // 되짚어 가기 전에 멈칫하는 시간 (시계가 나타나고 화면이 회색으로, 조작 불가·무적)
    [Min(0.05f)] public float rewindPlayTime = 0.65f;           // 기록을 거꾸로 되짚어 가는 시간 (이동 중 조작 불가·무적)
    [Min(0.1f)] public float rewindBreakDistance = 8f;          // 기록 한 번 사이에 이보다 멀리 움직였으면 순간이동으로 보고 기록을 비움 (가장 긴 돌진 5보다 크게)
    [Range(-100f, 0f)] public float rewindSaturation = -85f;    // 되짚어 가는 동안 화면 채도 (-100 = 완전 회색)
    [Min(0f)] public float rewindGrayFade = 0.35f;              // 끝난 뒤 원래 색으로 돌아오는 시간
    [Min(0.01f)] public float rewindGhostInterval = 0.04f;      // 잔상 간격
    [Min(0.05f)] public float rewindGhostLife = 0.35f;          // 잔상이 사라지는 시간
    public Color rewindTint = new Color(0.8f, 0.92f, 1f, 1f);   // 되짚어 가는 동안 화면에 곱하는 푸른 기운
    [Range(0f, 1f)] public float rewindWarp = 0.3f;             // 화면이 휘는 정도
    [Range(0f, 1f)] public float rewindAberration = 0.8f;       // 화면 가장자리 색 번짐
    [Range(0f, 1f)] public float rewindVignette = 0.4f;         // 화면 가장자리 어두움
    public Color rewindClockColor = new Color(0.55f, 0.88f, 1f, 0.9f);   // 시계 진하기(알파), 도착 고리·화면 빛 색
    [Min(0.5f)] public float rewindClockSize = 5.5f;            // 시계 지름 (월드)
    [Min(0f)] public float rewindClockTurns = 2.5f;             // 긴바늘이 거꾸로 도는 바퀴 수
    [Min(0.05f)] public float rewindClockOutTime = 0.4f;        // 도착한 뒤 시계가 퍼지며 사라지는 시간
    public Sprite rewindClock;                                  // 시계판 (128x128, 고리 반지름 50픽셀)
    public Sprite rewindMinuteHand;                             // 긴바늘·짧은바늘 (위를 향함, 축은 아래에서 12픽셀)
    public Sprite rewindHourHand;
    public Sprite rewindPaw;                                    // 되짚어 갈 길에 찍히는 발자국 (위를 향함)
    [Min(0.05f)] public float rewindPawSize = 0.8f;             // 발자국 크기 (월드, 도트가 고르게 보이는 크기로 맞춰짐)
    [Min(0.1f)] public float rewindPawSpacing = 0.85f;          // 발자국 간격 (월드)
    [Min(0f)] public float rewindPawSide = 0.22f;               // 왼발·오른발이 벌어진 정도 (월드)
    [Min(0f)] public float rewindArriveSize = 3.2f;             // 도착할 때 퍼지는 고리 크기
    [Range(0f, 1f)] public float rewindFlash = 0.22f;           // 도착할 때 화면이 옅게 밝아지는 정도
    [Min(0f)] public float rewindShake = 0.07f;                 // 도착할 때 화면 흔들림
    public AudioClip rewindSfx;                                 // 되감는 소리
    [Range(0f, 1f)] public float rewindSfxVolume = 0.7f;
    public AudioClip rewindEndSfx;                              // 도착 소리
    [Range(0f, 1f)] public float rewindEndSfxVolume = 0.7f;
    [Min(0f)] public float rewindBgmStopTime = 0.12f;           // 배경음이 늘어지며 멈추는 시간
    [Min(0f)] public float rewindBgmResumeTime = 0.45f;         // 도착한 뒤 배경음이 제 빠르기로 돌아오는 시간
    public string rewindText = "되감기!";
    [Min(1)] public int rewindTextSize = 46;                    // 글자 크기 (100 = 월드 1)
    public Color rewindTextColor = new Color(0.75f, 0.92f, 1f, 1f);
    [Min(0.1f)] public float rewindTextTime = 1f;               // 글자가 떠 있는 시간
    public float rewindTextHeight = 1.5f;                       // 캐릭터 위 높이

    [Header("# 17. 시간 정지: 적의 시간을 멈추고 멈춘 적에게 준 피해는 풀릴 때 한꺼번에 (마지막 단계 = 완성, 보관 슬롯을 차지하고 직접 사용)")]
    public string timeStopName = "시간 정지";                    // 카드 이름
    public string timeStopCompleteName = "시간의 주인";          // 완성 팝업·카드에 나오는 완성 효과 이름
    [Min(1f)] public float timeStopInterval = 30f;              // 완성 전: 저절로 발동하는 간격 (풀린 순간부터 셈, 쿨타임 감소 영향 없음)
    public float[] timeStopDuration = { 1f, 1.5f, 2f, 2.5f, 4f };   // 단계별 정지 시간
    [Min(0f)] public float timeStopCooldown = 30f;              // 완성: 다시 쓰기까지 (풀린 순간부터 셈, 쿨타임 감소 영향 없음)
    [Min(0f)] public float timeStopWarnTime = 3f;               // 저절로 발동하기 전 머리 위 예고 시간
    [Range(0f, 1f)] public float timeStopBossSpeed = 0.5f;      // 중간보스·밤 대장·최종 보스가 느려지는 배율
    [Range(0f, 1f)] public float timeStopFinalSlowRatio = 0.4f;   // 최종 보스가 느린 구간 (정지 시간의 앞부분, 그 뒤는 제 속도)
    public Vector2 timeStopShotDistance = new Vector2(1.6f, 3f);   // 정지 중 쏜 투사체가 나아가다 멈추는 거리 (최소, 최대. 이미 날던 것은 그 자리에서 멈춤)
    [Min(0.1f)] public float timeStopShotEase = 14f;            // 그 거리에서 멈추는 빠르기 (클수록 급하게 섬)
    [Min(0.01f)] public float timeStopBgmStopTime = 0.3f;       // 배경음이 늘어지며 멈추는 시간
    [Min(0.01f)] public float timeStopBgmResumeTime = 0.35f;    // 멈춘 자리부터 다시 제 속도가 되는 시간
    [Header("  시간 정지 화면 (TimeStopScreen)")]
    public Shader timeStopShader;                               // 화면 전체 효과 (Time_Stop_Screen)
    [Min(0.05f)] public float timeStopWaveTime = 0.45f;         // 파동이 플레이어에서 화면 끝까지 퍼지는 시간
    [Min(0f)] public float timeStopWaveGap = 0.16f;             // 파동이 지나간 뒤 색이 뒤집힌 채로 있는 시간 (그 뒤 회색)
    [Min(0.05f)] public float timeStopWaveOutTime = 0.35f;      // 풀릴 때: 파동이 퍼지며 원래 색으로 돌아오는 시간
    [Min(0.05f)] public float timeStopWaveWidth = 1.1f;         // 파동 고리의 두께 (월드)
    [Min(0f)] public float timeStopWaveBend = 0.8f;             // 고리에서 화면이 휘는 정도 (월드)
    [Min(0f)] public float timeStopWaveFringe = 0.5f;           // 고리에서 색이 갈라지는 정도
    public Color timeStopWaveColor = new Color(0.75f, 0.7f, 1f, 0.6f);     // 고리의 빛 (투명도 = 세기)
    public Color timeStopBandColor = new Color(0.62f, 0.5f, 1f, 0.55f);    // 색이 뒤집힌 띠에 섞는 색 (투명도 = 섞는 정도)
    public Color timeStopLightColor = new Color(0.92f, 0.95f, 1f, 1f);     // 멈춘 세상의 밝은 곳
    public Color timeStopShadowColor = new Color(0.05f, 0.05f, 0.11f, 1f); // 멈춘 세상의 어두운 곳
    [Min(0f)] public float timeStopContrast = 1.15f;            // 멈춘 세상의 명암
    [Range(0f, 1f)] public float timeStopVignette = 0.45f;      // 화면 가장자리 어두움
    [Min(0f)] public float timeStopDialRadius = 2.6f;           // 플레이어 둘레 시계 눈금의 반지름 (월드). 남은 시간만큼 켜져 있음
    [Range(0f, 1f)] public float timeStopDialAlpha = 0.6f;      // 눈금 진하기 (0 = 끔)
    [Min(0.01f)] public float timeStopBossColorTime = 0.3f;     // 최종 보스가 제 속도로 돌아올 때 몸 색이 돌아오는 시간
    public bool timeStopPlayerColor = false;                    // 켜면 플레이어도 정지 중 원래 색
    [Min(0f)] public float timeStopShake = 0.07f;               // 시작할 때 화면 흔들림
    [Min(1f)] public float timeStopNumberScale = 1.8f;          // 풀릴 때 나오는 합계 피해 숫자 크기 배율
    [Min(0f)] public float timeStopWarnBlink = 9f;              // 예고 아이콘이 깜빡이는 빠르기
    public AudioClip timeStopSfx;                               // 시작 소리
    [Range(0f, 1f)] public float timeStopSfxVolume = 0.7f;
    public AudioClip timeStopEndSfx;                            // 풀리는 소리
    [Range(0f, 1f)] public float timeStopEndSfxVolume = 0.7f;

    [Header("# 넉백 (적중 시 확률로 발동, 거리 = knockbackBaseDist)")]
    [Min(0f)] public float knockbackBaseDist = 1f;
    [Min(0.01f)] public float knockbackPushTime = 0.15f;          // 밀려나는 시간
    [Min(0f)] public float knockbackCooldown = 0.5f;             // 같은 몬스터가 다시 밀리기까지
    [Min(0f)] public float subKnockbackMul = 0.5f;               // 보조무기 = 같은 무기 좌클릭 확률 x 이 값
    [Min(0f)] public float miniBossKnockbackMul = 0.5f;          // 중간보스 확률 배율 (보스는 면역)
    [Range(0f, 1f)] public float knockDualLeft = 0.05f, knockDualRight = 0.2f, knockDualSkill = 0.1f;
    [Range(0f, 1f)] public float knockBowLeft = 0.1f, knockBowRight = 0.2f, knockBowRain = 0.05f;
    [Range(0f, 1f)] public float knockHbgLight = 0.08f, knockHbgHeavy = 0.35f, knockHbgSniper = 1f;
    [Range(0f, 1f)] public float knockGsLeft = 0.3f, knockGsJust = 1f, knockGsSkill = 0.6f;
    [Range(0f, 1f)] public float knockLanceLeft = 0.2f, knockLanceParry = 1f, knockLanceZone = 0.1f;
    [Range(0f, 1f)] public float knockExplosion = 0.3f;

    // 무기 번호(0 쌍검, 1 활, 2 헤비보우건, 3 대검, 4 랜스)의 좌클릭 넉백 확률 (헤비보우건은 중량탄)
    public float KnockLeft(int weaponId)
    {
        switch (weaponId)
        {
            case 0: return knockDualLeft;
            case 1: return knockBowLeft;
            case 2: return knockHbgHeavy;
            case 3: return knockGsLeft;
            case 4: return knockLanceLeft;
            default: return 0f;
        }
    }

    [Header("# 기믹 이펙트 프레임 (Shield&ice_effact, lightning_effect)")]
    public Sprite[] shieldFrames;     // 보호막 (반복)
    public Sprite[] frostFrames;      // 냉기 발자국 (느려진 몬스터 발밑, 반복)
    public Sprite[] lightningFrames;  // 연쇄 번개
    [Min(1f)] public float shieldFps = 8f;
    [Min(1f)] public float frostFps = 8f;
    [Min(0.1f)] public float frostSize = 1.1f;
    public Color counterInstinctColor = new Color(1f, 0.75f, 0.35f, 0.9f);   // 반격 본능 발동 중 오라 색
    [Min(0.1f)] public float counterInstinctAuraSize = 1.4f;
    public Color frostBodyTint = new Color(0.7f, 0.88f, 1f, 1f);   // 냉기 발자국에 걸린 몬스터 몸 색 (곱함)
    [Range(0f, 1f)] public float shieldPulse = 0.2f;               // 보호막 숨쉬기 (투명도)

    [Header("# 활성 기믹 표시 (한계 돌파·위기 탈출·생명의 일격·집중)")]
    [Min(1f)] public float buffIconSize = 42f;                     // px (캔버스 1px = 0.01 월드)
    [Min(0f)] public float buffIconSpacing = 4f;
    [Range(0f, 1f)] public float buffAlphaMin = 0.22f;
    [Range(0f, 1f)] public float buffAlphaMax = 1f;
    [Min(0f)] public float buffHeadOffsetY = 1.2f;                 // 우클릭 쿨타임 표시가 없을 때 캐릭터 위치에서 위로 (월드)
    [Min(0f)] public float buffAboveChargeGap = 0.08f;
    [Range(0f, 1f)] public float buffInactiveGray = 0.6f;          // 비발동 아이콘 회색 정도 (0 = 원래 색)
    [Min(1f)] public float buffActiveScale = 1.12f;                // 발동 중 아이콘 크기
    [Min(1)] public int buffTimeFontSize = 22;                     // 회피 반격 남은 초 글자 크기
    public float frostOffsetY = -0.12f;                            // 냉기 발자국 오라 위치 (몬스터 기준, 월드)              // 우클릭 쿨타임 표시 위 간격 (월드)

    [Header("# 레벨업 화면 스프라이트 (메뉴 MonNyang > 레벨업 UI 에셋 설정 으로 채움)")]
    public Sprite frame;              // 갈색 목재 프레임 큰 판넬
    public Sprite header;             // 제목 띠 (잎 장식)
    public Sprite box;                // 양피지 칸 묶음 판
    public Sprite card;               // 카드 (위 이름판, 아래 단계판 포함)
    public Sprite slot;               // 무기·기믹 칸 (무늬 없는 네모)
    public Vector4 slotBorder = new Vector4(12f, 12f, 12f, 12f);   // 칸·칸 묶음 판 테두리 9분할 (그림에 경계가 없을 때)
    public Color boxTint = new Color(0.9f, 0.82f, 0.74f, 1f);      // 칸 묶음 판 색 (칸보다 조금 어둡게 해 칸과 장비가 돋보이게)
    public Sprite levelTag;           // 칸 아래 레벨 표시 (작은 갈색 판)
    public Sprite badgeWeapon;        // 무기 묶음 표시 (교차한 검)
    public Sprite badgeGimmick;       // 기믹 묶음 표시 (발바닥)
    public Sprite divider;
    public Sprite leaf;
    public Sprite buttonGreen;
    public Sprite buttonBrown;
    public Sprite buttonGrey;
    public Sprite rerollIcon;
    public Sprite superMagnetIcon;    // 슈퍼 그물망 전용 붉은 그물 (Object_Net 복사본, 포획용 그물은 원래 색)
    public Sprite selectIcon;

    [Header("# 레벨업 화면 배치 (1920x1080 기준, 가운데 0,0)")]
    public Vector2 panelSize = new Vector2(1060f, 1010f);
    public Vector2 panelPosition = new Vector2(0f, -4f);
    [Min(0.05f)] public float pixelScale = 1f;                   // 9-slice 테두리 굵기 배율 (작을수록 두껍게)
    public Vector2 headerSize = new Vector2(880f, 92f);
    [Min(1)] public int headerFontSize = 32;
    public Vector2 headerTextOffset = new Vector2(0f, 4f);         // 제목 글자 위치 보정 (띠 그림의 판이 위쪽에 있음)
    public Vector2 weaponBoxPosition = new Vector2(0f, 316.5f);
    public Vector2 weaponSlotSize = new Vector2(88f, 88f);
    public Vector2 weaponSlotGap = new Vector2(18f, 30f);
    public Vector2 gimmickBoxPosition = new Vector2(0f, 110.5f);
    [Min(1)] public int gimmickSlotCount = 4;
    [Min(1)] public int gimmickColumns = 4;
    public Vector2 gimmickSlotSize = new Vector2(76f, 76f);
    public Vector2 gimmickSlotGap = new Vector2(14f, 34f);
    [Min(1)] public int slotLevelFontSize = 24;
    [Min(10f)] public float slotLevelHeight = 34f;               // 칸 아래 레벨 판 높이
    public Color slotLevelTint = new Color(0.55f, 0.47f, 0.44f, 1f);   // 레벨 판을 어둡게 (밝은 글자가 또렷하게)
    public Color slotLevelColor = new Color(1f, 0.97f, 0.88f, 1f);     // 레벨 글자 색
    public Color slotLevelMaxColor = new Color(1f, 0.85f, 0.35f, 1f);  // 끝까지 올렸을 때(MAX·완성) 글자 색
    [Range(0.4f, 1f)] public float slotIconFill = 0.66f;         // 칸 안 장비 그림(투명한 둘레 제외)의 긴 쪽 / 칸 크기
    public Vector2 slotIconOffset = new Vector2(0f, 1f);         // 칸 안 그림 위치 (아래쪽 레벨 판이 덮는 만큼 살짝 위가 보이는 칸의 가운데)
    [Min(0f)] public float slotBoxPadTop = 18f;                  // 묶음 판 위쪽 여백
    [Min(0f)] public float slotBoxPadBottom = 14f;               // 묶음 판 아래쪽 여백 (레벨 판 아래부터)
    public Vector2 dividerSize = new Vector2(700f, 45f);         // 카드 위 구분선 크기 (그림 원래 크기라 눌리지 않음)
    public Vector2 cardSize = new Vector2(300f, 410f);
    public float cardY = -231f;
    public float cardSpacing = 322f;
    public float cardNameFromTop = 62f;                          // 카드 위 이름판 가운데 (카드 위쪽에서, 그림 픽셀)
    public float cardStepFromBottom = 66f;                       // 카드 아래 단계판 가운데 (카드 아래쪽에서, 그림 픽셀)
    [Min(1)] public int cardNameFontSize = 28;
    [Min(1)] public int cardDescFontSize = 20;
    [Min(1)] public int cardNoteFontSize = 17;                   // 설명 아래 괄호 안내 글자
    [Range(0.5f, 1f)] public float cardDescWidth = 0.84f;        // 설명 칸 폭 (카드 폭 대비)
    [Min(1)] public int cardStepFontSize = 22;
    public Vector2 confirmSize = new Vector2(270f, 60f);
    public float confirmY = -494f;
    [Min(1)] public int confirmFontSize = 30;
    public Vector2 rerollSize = new Vector2(190f, 60f);
    public float rerollX = 300f;
    [Min(1f)] public float cardHoverScale = 1.03f;
    [Min(1f)] public float cardSelectedScale = 1.06f;
    public Color cardDimColor = new Color(0.8f, 0.77f, 0.73f, 1f);
    public Color cardLockedColor = new Color(0.25f, 0.25f, 0.25f, 1f);   // 고를 수 없는 카드 (가벼운 무장: 보조무기 카드)
    public Color textDark = new Color(0.27f, 0.15f, 0.07f, 1f);
    public Color textLight = new Color(0.97f, 0.91f, 0.79f, 1f);
    public Color textAccent = new Color(0.2f, 0.5f, 0.12f, 1f);
    public Color emptySlotTint = new Color(1f, 1f, 1f, 0.55f);
    public Color tagColorWeapon = new Color(0.86f, 0.55f, 0.28f, 1f);       // 카드 이름표: 무기 (주황 갈색)
    public Color tagColorConsumable = new Color(0.45f, 0.72f, 0.38f, 1f);   // 소모품 (초록)
    public Color tagColorGimmick = new Color(0.42f, 0.58f, 0.92f, 1f);      // 기믹 (파랑)
    public Vector2 cardTagSize = new Vector2(214f, 66f);           // 카드 그림 속 이름판을 덮을 만큼
    [Min(0.1f)] public float goldBoxIconScale = 1.3f;            // 금화 상자 아이콘 표시 크기
    public float cardIconGap = 12f;                              // 이름표 ↔ 아이콘 간격
    [Min(0.1f)] public float cardIconSize = 84f;
    public float cardDescGap = 10f;                              // 설명 위아래 여백

    [Header("# 메인무기 획득 안내 창")]
    [Min(0.1f)] public float mainWeaponPanelScale = 0.8f;
    [Min(100f)] public float mainWeaponPanelWidth = 780f;        // 안내 창 폭 (줄이기 전 크기)
    [Min(0f)] public float mainWeaponPanelPaddingY = 34f;        // 글자와 위아래 테두리 사이
    [Range(0f, 1f)] public float mainWeaponBgAlpha = 0.5f;
}
