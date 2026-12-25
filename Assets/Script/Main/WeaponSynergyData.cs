using System;
using UnityEngine;

// 무기 시너지 데이터 (짝 구성, 이름, 설명 문구, 수치를 한 곳에 모음)
// Resources/WeaponSynergyData 에셋을 읽고, 없으면 아래 기본값을 사용한다.
// 짝: 메인 무기 ← 시너지 무기 (메인 확정 + 짝 무기 Lv3 이상 = 공명, Lv5 = 각성)
[CreateAssetMenu(fileName = "WeaponSynergyData", menuName = "MonNyang/Weapon Synergy Data")]
public class WeaponSynergyData : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public ItemData.ItemType main;                       // 메인 무기
        public ItemData.ItemType partner;                    // 짝(시너지) 무기
        public string resonanceName;
        [TextArea] public string resonanceDesc;
        public string awakeningName;
        [TextArea] public string awakeningDesc;
    }

    [Header("# 단계 판정")]
    [Min(1)] public int resonanceLevel = 3;                  // 공명: 짝 무기 레벨
    [Min(1)] public int awakeningLevel = 5;                  // 각성: 짝 무기 레벨

    [Header("# 달성 팝업")]
    [Min(0.01f)] public float popupScaleTime = 0.3f;         // 확대 연출 시간 (unscaled)
    public AudioClip popupSound;                             // 비우면 레벨업 효과음
    public Sprite popupPanelSprite;                          // 비우면 상점 양피지 판넬
    [Min(0f)] public float popupTextGap = 20f;               // 팝업 이름과 설명 사이 간격
    public Vector2 popupGlowOffset = new Vector2(0f, -150f); // 카드 뒤 금빛 고리 위치 (카드 가운데 기준, 아래쪽 가장자리와 맞물리게)
    public Color resonanceColor = new Color(0.35f, 0.75f, 1f, 1f);   // 공명: 스킬 버튼 테두리, 팝업 강조색
    public Color awakeningColor = new Color(1f, 0.78f, 0.25f, 1f);   // 각성

    [Header("# 공명 효과 수치")]
    [Range(0f, 1f)] public float chargeMoveSpeedRate = 0.5f;         // 대검+랜스: 기 모으는 동안 이동속도 배율 (0.5 = 50% 감소)
    [Min(1)] public int guardBladeCount = 2;                         // 헤비보우건+쌍검: 호위 칼날 수
    [Min(0.1f)] public float guardBladeDistance = 1.5f;              // 호위 칼날 거리 (보조 쌍검과 같음)
    [Min(1f)] public float guardBladeSpeed = 300f;                   // 호위 칼날 회전 속도 (도/초)
    [Min(0.05f)] public float arrowInterval = 0.3f;                  // 쌍검+활: 회전 중 검풍 간격
    [Min(0.1f)] public float swordWindSize = 1.5f;                   // 쌍검+활: 검풍 폭 (월드, 기본 베기 초승달과 비슷하게)
    [Range(0.1f, 1f)] public float swordWindHitRate = 0.8f;          // 쌍검+활: 검풍 그림 대비 판정 크기
    [Min(0.1f)] public float arrowRange = 6f;                        // 쌍검+활: 검풍 사거리
    [Min(0f)] public float arrowDamageRate = 0.5f;                   // 쌍검+활: 베기 피해 대비 검풍 피해
    [Min(0.1f)] public float arrowSpeed = 15f;                       // 쌍검+활: 검풍 속도

    [Header("# 각성 효과 수치 (보스 1회 피해는 160 이하로 잘림)")]
    [Min(0f)] public float freezeTime = 0.4f;                        // 대검: 천지 가르기 정지 시간
    [Min(0f)] public float cleaveBossDamage = 100f;                  // 대검: 피해 기준 (일반·중간보스·보스 모두 이 값 x2를 한 대)
    [Min(0f)] public float cleaveSecondHitDelay = 0.15f;             // 대검: 2타 간격
    [Min(0.1f)] public float sliceKillDuration = 0.9f;               // 대검: 즉사한 몬스터가 두 동강 나 사라지는 시간
    [Min(1)] public int beamHitCount = 5;                            // 활: 보스 다단히트 횟수
    [Min(0f)] public float beamHitDamage = 35f;                      // 활: 1회 피해 (잡몹은 1회)
    [Min(1f)] public float beamSpeed = 28f;                          // 활: 거대 화살 속도
    [Min(0.5f)] public float beamLength = 4f;                        // 활: 거대 화살 길이 (월드)
    [Min(1)] public int stormBladeCount = 6;                         // 헤비보우건: 칼날 수
    [Min(0f)] public float stormBladeDamage = 35f;                   // 헤비보우건: 칼날 1자루 피해
    [Min(0)] public int stormPierce = 2;                             // 헤비보우건: 관통 횟수 (유도 대상 포함 최대 pierce+1마리)
    [Min(0f)] public float stormTurnSpeed = 540f;                    // 헤비보우건: 유도 회전 속도 (도/초)
    [Min(1f)] public float stormBladeSpeed = 14f;                    // 헤비보우건: 칼날 속도
    [Min(1f)] public float dashRangeMul = 1.5f;                      // 쌍검: 돌진 거리 배율
    [Min(0.1f)] public float dashSpeedMul = 2f;                      // 쌍검: 돌진 속도 배율
    [Min(0f)] public float dashDamageMul = 1.5f;                     // 쌍검: 돌진 피해 배율
    [Min(0f)] public float slashDelay = 0.2f;                        // 쌍검: 경로 폭발까지
    [Min(0f)] public float dashExplodeDamage = 100f;                 // 쌍검: 경로 폭발 피해
    [Min(0.1f)] public float dashExplodeWidth = 0.9f;                // 쌍검: 경로 폭발 폭
    [Min(1)] public int dualDashCharge = 2;                          // 쌍검: 각성 시 돌진 최대 충전 수
    [Min(0f)] public float dashPostInvincible = 0.25f;               // 쌍검: 돌진 종료 후 추가 무적 (각성 무관)
    [Min(0)] public int lightningCount = 3;                          // 쌍검: 각성 돌진 번개 줄기 수
    [Min(0f)] public float lightningFlashTime = 0.08f;               // 쌍검: 화면 흰 번쩍임 시간
    [Min(0f)] public float beamChargeTime = 0.3f;                    // 활: 발사 전 빛 모으기 시간
    [Min(0f)] public float beamAfterTime = 0.5f;                     // 활: 지나간 자리 빛줄기 잔상 시간
    [Min(0f)] public float awakenFlashTime = 0.1f;                   // 대검·랜스: 화면 흰 번쩍임 시간

    [Header("# 무기 이펙트")]
    [Min(0.1f)] public float awakenSpinScale = 1.3f;                 // 쌍검 각성: 3타 회전베기 이펙트 크기 배율
    [Min(0.02f)] public float awakenSpinInterval = 0.06f;            // 쌍검 각성: 회전 중 칼바람이 나오는 간격
    [Min(0)] public int awakenSpinBurst = 8;                         // 쌍검 각성: 회전이 끝날 때 사방으로 퍼지는 칼바람 수 (그림만)
    [Min(0)] public int awakenGlintCount = 5;                        // 쌍검 각성: 회전이 끝날 때 칼바람을 따라 흩어지는 작은 반짝임 수
    [Min(0.05f)] public float awakenGlintSize = 0.55f;               // 반짝임 하나 크기 (월드)
    [Min(0f)] public float awakenGlintDrift = 0.6f;                  // 바깥으로 흘러가는 속도 (이펙트 반지름 배율/초)
    [Range(0f, 1f)] public float awakenGlintAlpha = 0.85f;           // 진하기
    [Header("# 각성 R 스킬 연출 (그림만, 피해·판정과 무관)")]
    [Min(0)] public int dashBoltCount = 6;                           // 쌍검 경로 폭발: 경로를 따라 차례로 내리꽂히는 번개 수 (도착 지점 큰 번개 별도)
    [Min(0f)] public float dashBoltTime = 0.2f;                      // 첫 번개부터 도착 지점 큰 번개까지 걸리는 시간
    [Min(0.05f)] public float dashBoltWidth = 0.6f;                  // 번개 굵기 (바깥 푸른 빛 기준, 월드)
    [Min(0.05f)] public float dashBoltLife = 0.38f;                  // 번개 하나가 보이는 시간
    [Min(0f)] public float dashBoltJag = 0.6f;                       // 꺾이는 폭 (월드)
    [Min(0)] public int dashBoltBranches = 4;                        // 번개 하나의 곁가지 수
    [Min(0.1f)] public float dashBoltImpact = 2.6f;                  // 번개가 떨어진 자리 섬광 크기
    [Min(1f)] public float dashBoltFinish = 1.9f;                    // 도착 지점 큰 번개의 굵기·섬광 배율
    [Min(0.05f)] public float skyBoltWidth = 0.34f;                  // 돌진하는 순간 화면 곳곳에 치는 번개 굵기 (수 = lightningCount)
    [Min(0.01f)] public float dashArcInterval = 0.04f;               // 돌진 중 몸 주위에 튀는 전기 간격 (초)
    [Min(0.1f)] public float dashArcSize = 1.7f;                     // 튀는 전기 크기
    [Min(0.1f)] public float beamAimSize = 2.4f;                     // 활 빛 모으기: 활 끝 조준 고리 크기
    [Min(0)] public int beamChargeRays = 7;                          // 활 빛 모으기: 활 끝으로 빨려 드는 빛줄기 수
    [Range(0f, 1f)] public float beamDim = 0.25f;                    // 활 빛 모으기: 화면이 어두워지는 정도 (0 = 없음)
    [Min(0.1f)] public float beamMuzzleSize = 4.6f;                  // 활 발사 순간 섬광 크기
    [Min(0.1f)] public float beamAuraSize = 7f;                      // 거대 화살을 감싸는 빛 길이
    [Min(0.2f)] public float beamRingGap = 2.4f;                     // 지나간 자리에 고리가 생기는 간격 (월드)
    [Min(0.1f)] public float beamRingSize = 2.8f;                    // 고리 크기
    [Min(0.05f)] public float beamWakeWidth = 2.2f;                  // 빛줄기 바깥 금빛 두께
    [Min(0.05f)] public float beamWakeCore = 0.8f;                  // 빛줄기 가운데 흰빛 두께
    [Min(0)] public int beamWakeGlints = 12;                         // 빛줄기가 사라질 때 남는 반짝임 수

    [Header("# 무기 이펙트 (헤비보우건·대검·랜스)")]
    [Min(0.1f)] public float heavyShockSize = 3.2f;                  // 헤비보우건 각성: 중량탄 발밑 충격파 폭
    [Min(0.1f)] public float heavyShockRapidSize = 2.3f;             // 헤비보우건 각성: 연사 발밑 충격파 폭
    [Min(0f)] public float heavyShockRapidInterval = 0.18f;          // 헤비보우건 각성: 연사 충격파 최소 간격
    [Min(0)] public int heavySmokeCount = 3;                         // 헤비보우건 각성: 연사 1회마다 나오는 연기 수
    [Min(0.1f)] public float heavySmokeSize = 1f;                    // 헤비보우건 각성: 연기 크기
    [Min(0.1f)] public float heavyFlameSize = 1.5f;                  // 헤비보우건 각성: 총구 불꽃 크기
    [Min(0f)] public float heavyBlastInterval = 0.05f;               // 헤비보우건 각성: 연기·불꽃 최소 간격
    [Min(0)] public int greatDustCount = 7;                          // 대검: 공격 때 캐릭터 주위로 퍼지는 먼지 수
    [Min(0.1f)] public float greatDustSize = 1.1f;                   // 대검: 먼지 크기
    [Range(0f, 1f)] public float greatDustAlpha = 0.7f;             // 대검: 먼지 진하기
    [Min(0.1f)] public float lanceBackDustSize = 2f;                 // 랜스 각성: 찌를 때 발 뒤로 뻗는 먼지·풍압 길이

    [Header("# 화면 흔들림 (게이지 방식: 실제 흔들림 = 게이지 제곱 x 최대 거리)")]
    [Min(0f)] public float shakeWeakPower = 0.07f;                   // 약: 스킬·저스트·패링 등 강타, 필살기 발동 (월드 거리)
    [Min(0f)] public float shakeWeakTime = 0.15f;                    // 0보다 크면 됨 (길이는 shakeDecay가 정함)
    [Min(0f)] public float shakeStrongPower = 0.25f;                 // 강: 극타, 정밀 저격
    [Min(0f)] public float shakeStrongTime = 0.3f;
    [Min(0f)] public float shakeElitePower = 0.04f;                  // 엘리트·대장 처치
    [Min(0f)] public float shakeBossKillPower = 0.15f;               // 중간보스·메인 보스 처치
    [Min(0.1f)] public float shakeDecay = 3f;                        // 게이지가 1초에 줄어드는 양 (클수록 짧게 흔들림)
    [Min(0.01f)] public float shakeMaxOffset = 0.35f;                // 흔들림이 겹쳐도 넘지 않는 최대 거리 (월드)

    [Header("# 타격감: 피격 플래시·찌그러짐")]
    public Material hitMaterial;                                     // 흰색 섞기·찌그러짐 재질 (HitSprite.mat, 군락 둥지에 사용)
    [Range(0f, 1f)] public float flashStrength = 0.4f;               // 맞은 순간 하얀 정도 (1 = 완전히 하얗게), 이후 서서히 원래 색으로
    [Min(0f)] public float flashTime = 0.12f;                        // 원래 색으로 돌아오는 시간
    [Min(0f)] public float flashMinInterval = 0.3f;                  // 같은 대상의 플래시·찌그러짐 시작 간격
    public Vector2 squashScale = new Vector2(1.2f, 0.8f);            // 찌그러짐 배율 (가로, 세로). 그림만 변형
    [Min(0f)] public float squashTime = 0.1f;                        // 원래 모양으로 돌아오는 시간
    [Range(0f, 1f)] public float bossFlashRate = 0.5f;               // 메인 보스: 플래시 세기 배율 (큰 몸 전체가 번쩍이면 과함)
    [Range(0f, 1f)] public float bossSquashRate = 0f;                // 메인 보스: 찌그러짐 배율 (0 = 찌그러지지 않음)

    [Header("# 타격감: 히트스톱 (실제 시간)")]
    [Min(0f)] public float hitStopStrong = 0.04f;                    // 강타
    [Min(0f)] public float hitStopMax = 0.08f;                       // 극타
    [Min(0f)] public float hitStopCooldown = 0.3f;                   // 끝난 뒤 새 히트스톱을 무시하는 시간
    [Range(0.001f, 0.5f)] public float hitStopTimeScale = 0.02f;     // 히트스톱 중 게임 속도 (0이면 일시정지와 구분할 수 없어 쓰지 않음)

    [Header("# 타격감: 플레이어 피격")]
    [Min(0f)] public float playerFlashTime = 0.12f;                  // 맞은 캐릭터가 붉게 보이는 시간
    [Min(0f)] public float playerHitInterval = 0.3f;                 // 플래시·테두리 최소 간격 (접촉 피해는 매 물리 프레임 들어옴)
    [Min(0f)] public float playerShakeCooldown = 1f;                 // 피격 흔들림 최소 간격 (세기 = 중상 shakeWeakPower, 치명 shakeStrongPower)
    [Min(0f)] public float contactBreakTime = 0.5f;                  // 이만큼 떨어졌다가 다시 닿으면 새 접촉 (접촉 흔들림은 새 접촉마다 1번)
    [Range(0f, 1f)] public float vignetteMid = 0.25f;                // 화면 가장자리 붉은 테두리 진하기: 중상 (중간보스)
    [Range(0f, 1f)] public float vignetteMax = 0.45f;                // 치명 (메인 보스)
    [Min(0.01f)] public float vignetteTime = 0.3f;                   // 테두리가 사라지는 시간
    [Range(0f, 1f)] public float vignetteLowHp = 0.12f;              // 체력이 낮을 때 계속 유지하는 진하기
    [Range(0f, 1f)] public float lowHpRatio = 0.3f;                  // 낮은 체력 기준 (최대 체력 대비, 이하)
    [Range(0f, 1f)] public float vignetteLight = 0.1f;               // 경상 (일반 몬스터): 닿아 있는 동안 옅게
    [Range(0f, 1f)] public float vignetteScopeMul = 0.15f;           // 정밀 저격 조준 중 테두리 진하기 배율 (조준을 가리지 않게)
    [Min(0f)] public float playerSparkSize = 1.2f;                   // 경상: 맞은 자리 불꽃 크기 배율 (0이면 없음)
    public bool playerLightPunch = true;                             // 경상: 몬스터 피격과 같은 흰 번쩍임·찌그러짐
    public Color playerFlashColor = new Color(1f, 0.3f, 0.3f);       // 플래시 색 (캐릭터 색에 곱함)
    public Color vignetteColor = new Color(0.85f, 0.05f, 0.05f);     // 테두리 색 (투명도는 위 진하기 사용)

    [Header("# 타격감: 처치")]
    [Min(0f)] public float killFadeTime = 0.45f;                     // 일반 몬스터가 쓰러지며 투명해지는 시간 (0이면 없음)
    [Min(0f)] public float killShardSize = 0.8f;                     // 일반 처치 파편 크기
    [Min(0f)] public float killShardBigSize = 2.2f;                  // 엘리트·대장·중간보스 처치 파편 크기
    [Min(1)] public int killShardLimit = 6;                          // 0.25초 동안 나오는 파편 최대 개수

    [Header("# 화면 전체 번쩍임")]
    [Range(0f, 1f)] public float flashMaxAlpha = 0.6f;               // 최대 밝기
    [Min(0f)] public float flashCooldown = 0.5f;                     // 끝난 뒤 새 번쩍임을 무시하는 시간
    [Range(0f, 1f)] public float flashReduceMul = 0.3f;              // 설정 「화면 번쩍임 줄이기」를 켰을 때 밝기 배율

    [Header("# 각성 효과음 (비우면 기존 효과음)")]
    public AudioClip cleaveSound;
    public AudioClip beamSound;
    public AudioClip bladeStormSound;
    public AudioClip flashDashSound;

    [Header("# 짝 구성")]
    public Entry[] entries =
    {
        new Entry { main = ItemData.ItemType.GreatSword, partner = ItemData.ItemType.Lance,
            resonanceName = "차지 이동", resonanceDesc = "기를 모으는 동안\n{차지감속} 느린 속도로 이동 가능",
            awakeningName = "천지 가르기", awakeningDesc = "최대로 모아 베면\n화면 안의 모든 적에게 큰 피해" },
        new Entry { main = ItemData.ItemType.HuntingBow, partner = ItemData.ItemType.SniperHBG,
            resonanceName = "꿰뚫는 화살", resonanceDesc = "화살이 적을 끝없이 관통",
            awakeningName = "관통 섬광", awakeningDesc = "화살비가 끝나면 조준 방향으로\n거대 관통 화살 발사" },
        new Entry { main = ItemData.ItemType.Lance, partner = ItemData.ItemType.GreatSword,
            resonanceName = "대검 공명", resonanceDesc = "패링에 성공하면\n보조 대검이 한 바퀴 회전",
            awakeningName = "대검 해방", awakeningDesc = "창을 던진 뒤 영역이 끝날 때까지\n대검으로 전투" },
        new Entry { main = ItemData.ItemType.SniperHBG, partner = ItemData.ItemType.DualBlades,
            resonanceName = "칼날 연사", resonanceDesc = "경량탄 {칼날발수}발마다 칼날 {칼날수}개가 적을 추격",
            awakeningName = "칼날 중량탄", awakeningDesc = "중량탄이 화면 끝에서\n{튕김}번까지 튕기며 적을 관통" },
        new Entry { main = ItemData.ItemType.DualBlades, partner = ItemData.ItemType.HuntingBow,
            resonanceName = "추격의 깃털", resonanceDesc = "베기마다 날카로운 검풍 발사",
            awakeningName = "섬광 돌격", awakeningDesc = "더 멀리·빠르게·강하게 돌진,\n{돌진수}번 연속 가능\n지나간 길에 번개가 내리침" },
    };

    // 설명 문구의 {이름}을 실제 게임 수치로 바꿈 (수치를 조정해도 문구가 어긋나지 않게)
    public string Describe(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        GameManager gm = GameManager.instance;
        HeavyBowgunMainSettings hbg = gm != null ? gm.mainWeapon.heavyBowgun : new HeavyBowgunMainSettings();
        return text
            .Replace("{차지감속}", Mathf.RoundToInt((1f - chargeMoveSpeedRate) * 100f) + "%")
            .Replace("{칼날발수}", hbg.bladeEveryRapidShots.ToString())
            .Replace("{칼날수}", stormBladeCount.ToString())
            .Replace("{튕김}", hbg.awakenBounces.ToString())
            .Replace("{돌진수}", dualDashCharge.ToString());
    }

    public Entry Find(ItemData.ItemType main)
    {
        foreach (Entry entry in entries)
        {
            if (entry.main == main)
                return entry;
        }
        return null;
    }
}
