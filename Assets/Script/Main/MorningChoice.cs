using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 아침 선택지: 성장/도전/지옥에서 1장씩 뽑아 3장 중 1장을 고른다.
// 가치 기준: 레벨업 1회 = 1점. 성장 약 1점, 도전 2~3점, 지옥 4~6점.
// 도전 리스크는 다음 아침까지 (보스 등장 시 즉시 해제), 지옥 리스크는 대부분 게임 끝까지.
// 같은 지옥 선택지는 한 판에 한 번만 나온다. 조건을 만족하지 못하는 선택지는 후보에서 뺀다.
public static class MorningChoice
{
    public enum Tier { Growth, Challenge, Hell }

    private class Choice
    {
        public string id;
        public Tier tier;
        public string name;
        public string reward;
        public string risk;
        public System.Func<bool> available;
        public System.Action apply;
        public bool retired;                                 // 풀에서 제외 (데이터는 남김)
        public bool lastDayBan;                              // 5일 차(마지막 날) 아침에는 나오지 않음
        // 의뢰(도전) 판정: 목표 / 성공 보상 / 실패 손해 (목표 없는 카드는 비워 둠)
        public string goal;
        public string success;
        public string fail;
        public System.Func<MorningQuest.Quest> quest;        // 고를 때 만들 의뢰 (null이면 '오늘' 표시만)
        public List<Row> rows;                               // 카드에 보일 줄 (비면 예전 보상/위험 두 칸)
    }

    // 카드 줄 종류: 성장 = 효과 / 도전 = 조건 → 목표 → 성공 → 실패 (목표 없으면 조건 → 보상) / 지옥 = 대가 → 보상
    public enum RowKind { Effect, Condition, Goal, Success, Reward, Cost, Fail }

    private class Row
    {
        public RowKind kind;
        public string text;
    }

    private static readonly string[] RowLabels = { "효과", "조건", "목표", "성공", "보상", "대가", "실패" };

    public static bool IsOpen { get; private set; }

    private static List<Choice> choices;
    private static readonly HashSet<string> usedHell = new HashSet<string>();
    public static int UsedHellCount => usedHell.Count;      // 이 판에서 고른 지옥 카드 수 (클리어 보상 기준)
    public static bool UsedHell(string id) => usedHell.Contains(id);
    public static bool OpenCampShop => usedHell.Contains("open_camp");   // 무방비 캠프: 이 판 상점 확률 덮어씀
    public static bool LightArmor => usedHell.Contains("light_armor");   // 가벼운 무장: 보조무기·시너지 비활성, 회피 변경
    // 맹수의 분노 클리어 보상 (지옥 누적 보상과 별도로 더함)
    public static int BeastClearGems => usedHell.Contains("beast_rage") ? RunConfig.Instance.morningCards.beastClearSpecialGem : 0;

    // 아침 전환 때 (DayNightCycle): 양동 작전을 골랐으면 리롤 지급
    public static void OnMorning()
    {
        if (usedHell.Contains("feint") && LevelUpReroll.Instance != null)
            LevelUpReroll.Instance.AddUses(RunConfig.Instance.morningCards.feintRerolls);
    }

    private static Canvas canvas;
    private static RectTransform content;                    // 제목·카드·다시 뽑기 묶음 (화면 높이에 맞춰 축소)
    private static Text title;
    private static Button rerollButton;
    private static readonly List<GameObject> cards = new List<GameObject>();
    private static int picksLeft;

    public static void ResetRun()
    {
        usedHell.Clear();
        NightDefense.FixedBaseMaxHp = 0;                     // 배수진 고정값 해제
        FeintNight.ResetStats();
        MorningQuest.Reset();
        IsOpen = false;
    }

    // ---------------------------------------------------------------
    // 선택지 목록
    // ---------------------------------------------------------------
    private static List<Choice> All
    {
        get
        {
            if (choices == null)
            {
                choices = BuildChoices();
            }
            return choices;
        }
    }

    private static List<Choice> BuildChoices()
    {
        const ModifierLife UntilMorning = ModifierLife.UntilMorning;
        int questGoal = RunConfig.Instance.questKillGoal;

        List<Choice> list = new List<Choice>
        {
            // 성장: 리스크 없음, 작은 보상
            G("stretch", "기지개 켜기", "즉시 레벨 +1", () => Levels(1)),
            G("claws", "발톱 다듬기", "공격력 +8%\n(영구)", () => RunStats.Multiply(RunStat.Damage, 1.08f)),
            G("grooming", "그루밍", "체력 전부 회복\n최대 체력 +10%\n(영구)", () =>
            {
                RunStats.Multiply(RunStat.MaxHealth, 1.1f);
                GameManager.instance.Heal(GameManager.instance.maxHealth * 2f);
            }),
            G("light_step", "사뿐한 발걸음", "회피 쿨타임 -10%\n(영구)", () => RunStats.Multiply(RunStat.DodgeCooldown, 0.9f)),
            G("weapon_care", "무기 손질", "가장 높은 무기\n레벨 즉시 +1\n(5레벨 시 메인무기 해금)",
                () => LevelUpBestWeapon(), () => LevelableWeapons().Count > 0),
            G("pocket_money", "쌈짓돈", "즉시 코인 +30", () => CoinWallet.Add(30)),
            G("sniff", "코끝 킁킁", "경험치 획득 범위 +25%\n(영구)", () => RunStats.Multiply(RunStat.ExpRange, 1.25f)),
            G("cat_sense", "고양이 직감", "레벨업 리롤 +2\n(이번 판 동안)", () => LevelUpReroll.Instance.AddUses(2),
                () => LevelUpReroll.Instance != null),

            // 도전: 다음 아침까지 리스크, 중간 보상
            C("drive_hunt", "몰이사냥", "경험치 획득량 1.5배\n(다음 아침까지)", "몬스터 스폰 속도 2배\n(다음 아침까지)", () =>
            {
                RunStats.Multiply(RunStat.ExpGain, 1.5f, UntilMorning);
                RunStats.Multiply(RunStat.SpawnRate, 2f, UntilMorning);
            }),
            C("elite_hunt", "엘리트 토벌", "엘리트 처치 시 코인 +3\n(다음 아침까지)", "엘리트 등장 3배\n엘리트 체력 2배\n(다음 아침까지)", () =>
            {
                RunStats.Add(RunStat.EliteBonusCoins, 3f, UntilMorning);
                RunStats.Multiply(RunStat.EliteChance, 3f, UntilMorning);
                RunStats.Multiply(RunStat.EliteHealth, 2f, UntilMorning);
            }),
            C("heavy_bag", "무거운 배낭", "즉시 코인 +80", "이동속도 -15%\n(다음 아침까지)", () =>
            {
                CoinWallet.Add(80);
                RunStats.Multiply(RunStat.MoveSpeed, 0.85f, UntilMorning);
            }),
            C("dream_training", "꿈속 수련", "즉시 레벨 +2", "회피 쿨타임 +50%\n(다음 아침까지)", () =>
            {
                Levels(2);
                RunStats.Multiply(RunStat.DodgeCooldown, 1.5f, UntilMorning);
            }),
            C("dark_hunt", "어둠 사냥", "다음 밤 코인 드롭 2배\n(다음 밤 동안)", "다음 밤 시야가\n칠흑같이 어두워짐\n(다음 밤 동안)", () =>
            {
                RunStats.Multiply(RunStat.NightCoinDrop, 2f, UntilMorning);
                RunStats.Multiply(RunStat.NightVision, 0.6f, UntilMorning);   // 시야가 좁아지고
                RunStats.Add(RunStat.NightDarkness, 0.6f, UntilMorning);      // 시야 밖은 완전히, 시야 안도 꽤 어둡게
            }),
            C("kill_quest", "토벌 의뢰", "다음 아침 성공 시\n레벨 +2, 무기 레벨 +1",
                "다음 아침까지 " + questGoal + "마리 처치\n실패 시 코인 -30",
                () => DayNightCycle.Instance.StartKillQuest(),
                () => DayNightCycle.Instance != null && !DayNightCycle.Instance.QuestActive),
            C("fasting", "단식 수행", "공격 속도 +15%\n(영구)", "최대 체력 -20%\n(다음 아침까지)", () =>
            {
                RunStats.Multiply(RunStat.AttackSpeed, 1.15f);
                RunStats.Multiply(RunStat.MaxHealth, 0.8f, UntilMorning);
            }),
            C("seal_ultimate", "필살기 봉인", "필살기 쿨타임 -20% (영구)\n횟수형 필살기는 사용 횟수 +1", "모든 적 체력 2배\n필살기 사용 불가\n(다음 아침까지)", () =>
            {
                RunStats.Multiply(RunStat.UltCooldown, 0.8f);
                RunStats.Multiply(RunStat.EnemyHealth, 2f, UntilMorning);
                RunStats.Multiply(RunStat.UltEnabled, 0f, UntilMorning);
                UltimateManager.Instance.AddUses(1);
            }, () => UltimateManager.Instance != null),

            // 지옥: 큰 리스크, 큰 보상 (한 판에 한 번)
            H("blood_pact", "피의 계약", "즉시 레벨 +3\n코인 +100", "매 밤 몬스터 강화량 +50%\n(영구, 보스 제외)", () =>
            {
                Levels(3);
                CoinWallet.Add(100);
                RunStats.Multiply(RunStat.NightMonsterBuff, 1.5f);
            }),
            H("glass_claws", "유리 발톱", "공격력 +35%\n(영구)", "최대 체력 -35%\n(영구, 보스전 포함)", () =>
            {
                RunStats.Multiply(RunStat.Damage, 1.35f);
                RunStats.Multiply(RunStat.MaxHealth, 0.65f);
            }),
            H("frenzy", "폭주", "이동속도 +20%\n공격 속도 +20%\n(영구)", "회피 쿨타임 2배\n(영구, 보스전 포함)", () =>
            {
                RunStats.Multiply(RunStat.MoveSpeed, 1.2f);
                RunStats.Multiply(RunStat.AttackSpeed, 1.2f);
                RunStats.Multiply(RunStat.DodgeCooldown, 2f);
            }),
            H("endless_night", "끝없는 밤", "이어지는 밤 코인 드롭 3배\n다음 아침 선택지 2장 선택", "다음 낮이 사라지고 밤이 이어짐\n그 밤 몬스터 강화 2배\n(이어지는 밤 동안)", () =>
            {
                RunStats.Multiply(RunStat.NightCoinDrop, 3f, UntilMorning);
                RunStats.Multiply(RunStat.NightMonsterBuff, 2f, UntilMorning);
                DayNightCycle.Instance.SetNextMorningPicks(2);
                DayNightCycle.Instance.StartEndlessNight();
            }, () => DayNightCycle.Instance != null &&
                     GameManager.instance.maxGameTime - GameManager.instance.gameTime > RunConfig.Instance.nightDuration),
            H("elite_march", "엘리트의 행진", "보유 무기 전부\n레벨 즉시 +1", "엘리트 등장 2배\n엘리트 공격·체력 2배\n(영구, 보스 제외)", () =>
            {
                foreach (Item item in LevelableWeapons())
                {
                    item.OnClick();
                }
                RunStats.Multiply(RunStat.EliteChance, 2f);
                RunStats.Multiply(RunStat.EliteHealth, 2f);
                RunStats.Multiply(RunStat.EliteDamage, 2f);
            }, () => LevelableWeapons().Count > 0),
            H("cursed_gold", "저주받은 금화", "코인 +180", "레벨업 선택지 3장 → 2장\n(영구, 리롤 가능)", () =>
            {
                CoinWallet.Add(180);
                RunStats.LevelUpChoices = 2;
            }, () => RunStats.LevelUpChoices > 2),
            H("beast_rage", "맹수의 분노", "즉시 레벨 +4", "보스 체력 +25%\n보스 패턴 간격 -20%\n(보스전)", () =>
            {
                Levels(4);
                RunStats.Multiply(RunStat.BossHp, 1.25f);
                RunStats.Multiply(RunStat.BossInterval, 0.8f);
            }),
            H("last_stand", "배수진", "경험치 획득량 2배\n(영구)", "모든 회복 효과 -50%\n(영구, 필살기 회복 포함)", () =>
            {
                RunStats.Multiply(RunStat.ExpGain, 2f);
                RunStats.Multiply(RunStat.HealScale, 0.5f);
            }),
        };
        Rework(list);
        return list;
    }

    // ---------------------------------------------------------------
    // 1119 아침 선택지 재구성: 18장 (성장 6 / 도전 6 / 지옥 6), 수치는 RunConfig.morningCards
    // 제거 13장은 데이터를 남기고 풀에서만 제외
    // ---------------------------------------------------------------
    private static readonly string[] RetiredIds =
    {
        "claws", "light_step", "sniff", "cat_sense", "drive_hunt", "fasting", "seal_ultimate",
        "dark_hunt", "kill_quest", "dream_training", "glass_claws", "frenzy", "endless_night",
        "heavy_bag",                                          // 1206: 욕심쟁이의 가방으로 대체
    };

    private static void Rework(List<Choice> list)
    {
        MorningCardValues v = RunConfig.Instance.morningCards;
        const ModifierLife Today = ModifierLife.UntilMorning;

        void Put(Choice c, bool lastDayBan = false)
        {
            c.lastDayBan = lastDayBan;
            int i = list.FindIndex(x => x.id == c.id);
            if (i >= 0) list[i] = c;
            else list.Add(c);
        }

        // 성장: 즉시 또는 오늘 하루
        Put(G("stretch", "기지개 켜기", "즉시 레벨업 " + v.stretchLevels + "회", () => Levels(v.stretchLevels)));
        Put(G("pocket_money", "쌈짓돈", "냥냥코인 +" + v.pocketMoneyCoins, () => CoinWallet.Add(v.pocketMoneyCoins)));
        Put(G("grooming", "그루밍", "체력 전부 회복", () => GameManager.instance.Heal(GameManager.instance.maxHealth * 2f)));
        Put(G("base_repair", "기지 수리", "기지 체력 +" + v.baseRepair + "\n(최대치까지)", () => NightDefense.Instance.Repair(v.baseRepair),
            () => NightDefense.Instance != null && NightDefense.Instance.BaseHp < NightDefense.Instance.BaseMaxHp), true);
        Put(G("engineer_cat", "공병 고양이", "오늘 밤 포탑 건설 비용\n-" + Mathf.RoundToInt((1f - v.engineerCostMul) * 100f) + "%",
            () => RunStats.Multiply(RunStat.TurretCost, v.engineerCostMul, Today),
            () => TurretSystem.Instance != null && TurretSystem.Instance.HasUnbuiltPad), true);

        // 도전: 다음 아침 또는 보스 등장 시 해제
        Put(WithQuest(C("capture_quest", "생포 의뢰", "경험치 획득량 +" + Mathf.RoundToInt((v.captureExpMul - 1f) * 100f) + "%\n(오늘)",
            "플레이어 공격력 -" + Mathf.RoundToInt((1f - v.captureDamageMul) * 100f) + "%\n(오늘, 포탑 제외)", () =>
            {
                RunStats.Multiply(RunStat.ExpGain, v.captureExpMul, Today);
                RunStats.Multiply(RunStat.Damage, v.captureDamageMul, Today);   // 손해: 따로 곱
            }), () => new MorningQuest.Quest { name = "생포", period = "아침까지" }));
        Put(WithQuest(C("elite_hunt", "엘리트 토벌", "오늘 낮 엘리트 처치 시\n냥냥코인 +" + v.eliteHuntCoins,
            "오늘 낮 엘리트 " + v.eliteHuntChanceMul + "배 등장\n체력 " + v.eliteHuntHealthMul + "배\n(밤이 되면 해제)", () =>
            {
                RunStats.Add(RunStat.EliteBonusCoins, v.eliteHuntCoins, Today, "elite_hunt");
                RunStats.Multiply(RunStat.EliteChance, v.eliteHuntChanceMul, Today, "elite_hunt");
                RunStats.Multiply(RunStat.EliteHealth, v.eliteHuntHealthMul, Today, "elite_hunt");
            }), () => new MorningQuest.Quest
            {
                name = "엘리트 토벌",                                   // 목표 없음: 기간만
                period = "낮 동안",
                onNightStart = () => RunStats.RemoveTag("elite_hunt"),  // 조건·보상은 밤 시작 때 해제
            }));
        Put(C("heavy_bag", "무거운 배낭", "즉시 냥냥코인 +" + v.heavyBagCoins,
            "이동속도 -" + Mathf.RoundToInt((1f - v.heavyBagMoveMul) * 100f) + "%\n(오늘)", () =>
            {
                CoinWallet.Add(v.heavyBagCoins);
                RunStats.Multiply(RunStat.MoveSpeed, v.heavyBagMoveMul, Today);
            }));
        Put(Q("nest_raid", "둥지 습격", "둥지 " + v.nestCount + "곳 파괴", "냥냥코인 +" + v.raidBothBonusCoin,
            "오늘 군락 " + v.nestCount + "곳,\n둥지 체력 x" + v.raidNestHpMul, "못 깬 곳마다\n밤 체력 +" + Mathf.RoundToInt(RunConfig.Instance.colonyPenaltyRate * 100f) + "%",
            () => RunStats.Add(RunStat.ColonyRaid, 1f, Today),   // 오늘 군락 nestCount곳, 둥지 체력 x raidNestHpMul
            () => new MorningQuest.Quest
            {
                name = "둥지 습격",
                judge = MorningQuest.Judge.DayEnd,
                progress = () => "둥지 " + Mathf.Min(ColonySystem.BrokenToday, v.nestCount) + "/" + v.nestCount,
                check = () => ColonySystem.BrokenToday >= v.nestCount,
                onSuccess = () => CoinWallet.Add(v.raidBothBonusCoin),   // 실패 손해(밤 체력 +30%)는 ColonySystem 낮 종료에서 기존대로
            },
            () => ColonySystem.Instance != null && DayNightCycle.Instance != null
                  && DayNightCycle.Instance.DayCount >= RunConfig.Instance.colonyFirstDay && DayNightCycle.Instance.DayCount <= RunConfig.Instance.colonyLastDay), true);   // 군락이 생기는 2~4일 차 아침
        Put(Q("boss_bounty", "우두머리 현상금", "새 중간보스 무리 전멸", "상자 코인 x" + v.bountyBoxCoinMul + ", 레벨업 " + v.bountyLevels,
            "오늘 새 중간보스 무리\n체력 x" + v.bountyHpMul + ", 공격 x" + v.bountyAtkMul, "강화된 채\n다음 날 재등장",
            () =>
            {
                RunStats.Multiply(RunStat.MiniBossBounty, v.bountyBoxCoinMul, Today);       // 오늘 새로 나오는 무리에 현상금 표시·강화
                RunStats.Multiply(RunStat.MiniBossHealthToday, v.bountyHpMul, Today);
            },
            () =>
            {
                MiniBossDirector.ResetBounty();
                MorningQuest.Quest q = new MorningQuest.Quest { name = "우두머리 현상금", judge = MorningQuest.Judge.DayEnd };
                q.progress = () => MiniBossDirector.BountyTotal == 0 ? "등장 전" : "무리 " + MiniBossDirector.BountyCleared + "/" + MiniBossDirector.BountyTotal;
                q.check = () =>
                {
                    if (MiniBossDirector.BountyTotal == 0) q.failText = "대상 없음";   // 오늘 새 무리가 안 나옴: 보상·손해 없음
                    return MiniBossDirector.BountyTotal > 0 && MiniBossDirector.BountyCleared >= MiniBossDirector.BountyTotal;
                };
                q.onSuccess = MiniBossDirector.EndBounty;
                q.onFail = MiniBossDirector.EndBounty;          // 남은 무리는 강화 유지, 표식·현상금만 제거
                return q;
            }), true);
        Put(Q("rush_night", "질주하는 밤", "오늘 밤 기지 피해 0", "아침에 냥냥코인 " + v.rushSuccessCoin,
            "밤 몬스터 이동속도 +" + Mathf.RoundToInt((v.rushSpeedMul - 1f) * 100f) + "%\n(대장 포함)", "",
            () => RunStats.Multiply(RunStat.NightTravelTime, 1f / Mathf.Max(0.01f, v.rushSpeedMul), Today),   // 이동 시간 = nightTravelTime / 배율
            () =>
            {
                int startHits = NightDefense.Instance != null ? NightDefense.Instance.DamageHits : 0;
                return new MorningQuest.Quest
                {
                    name = "질주하는 밤",
                    judge = MorningQuest.Judge.NightEnd,
                    progress = () => "기지 피해 " + ((NightDefense.Instance != null ? NightDefense.Instance.DamageHits : 0) - startHits) + "회",
                    check = () => NightDefense.Instance != null && NightDefense.Instance.DamageHits == startHits,
                    onSuccess = () => { if (NightDefense.Instance != null) NightDefense.Instance.ScatterCoins(v.rushSuccessCoin); },   // 기지 주변 흩뿌림
                };
            }), true);

        // 지옥: 영구, 한 판 1회
        Put(H("blood_pact", "피의 계약", "레벨업 " + v.bloodLevels + "회,\n냥냥코인 +" + v.bloodCoins,
            "밤 몬스터 체력 +" + Mathf.RoundToInt(v.bloodPactHpAdd * 100f) + "%,\n밤마다 대장 몬스터 +" + v.bloodPactExtraUnit + "\n(영구)", () =>
            {
                Levels(v.bloodLevels);
                CoinWallet.Add(v.bloodCoins);
                RunStats.Add(RunStat.NightHpAdd, v.bloodPactHpAdd);              // 밤 웨이브 체력 증가 합
                RunStats.Add(RunStat.NightBossExtra, v.bloodPactExtraUnit);      // 밤마다 대장 +1
            }, () => DayNightCycle.Instance != null && DayNightCycle.Instance.DayCount >= 2 && DayNightCycle.Instance.DayCount <= 3), true);   // 2~3일 차 아침에만
        Put(H("elite_march", "엘리트의 행진", "보유 무기 전부\n레벨 +1",
            "낮 엘리트 " + v.marchEliteChanceMul + "배 등장,\n공격·체력 " + v.marchEliteHealthMul + "배,\n크기 " + v.elitesMarchScale + "배 (영구)", () =>
            {
                RunStats.Multiply(RunStat.EliteScale, v.elitesMarchScale);       // 낮 엘리트 크기
                foreach (Item item in LevelableWeapons()) item.OnClick();
                RunStats.Multiply(RunStat.EliteChance, v.marchEliteChanceMul);
                RunStats.Multiply(RunStat.EliteHealth, v.marchEliteHealthMul);
                RunStats.Multiply(RunStat.EliteDamage, v.marchEliteDamageMul);
            }, () => LevelableWeapons().Count > 0));
        Put(H("beast_rage", "맹수의 분노", "클리어 시\n특수 젬 +" + v.beastClearSpecialGem, "보스 체력 x" + v.rageBossHpMul + "\n(영구)", () =>
            {
                RunStats.Multiply(RunStat.BossHp, v.rageBossHpMul);     // 보상은 결과 화면에서 (BeastClearGems)
            }));
        Put(H("cursed_gold", "저주받은 금화", "냥냥코인 +" + v.cursedCoins, "레벨업 카드 " + Mathf.Max(0, LevelUp.CardSlots - v.cursedChoices) + "장 잠김\n(영구, 보너스 선택 포함)", () =>
            {
                CoinWallet.Add(v.cursedCoins);
                RunStats.LevelUpChoices = v.cursedChoices;
            }, () => RunStats.LevelUpChoices > v.cursedChoices));
        Put(H("last_stand", "배수진", "공격력 +" + Pct(v.lastStandAtkAdd) + "%\n스태미나 +" + Pct(v.lastStandStaminaAdd) + "%\n(영구)",
            "기지 최대 체력\n" + v.lastStandBaseHp + "으로 고정\n(영구)", () =>
            {
                NightDefense.FixedBaseMaxHp = v.lastStandBaseHp;                         // 기지 최대 체력 고정값
                if (NightDefense.Instance != null) NightDefense.Instance.ClampBaseHp();   // 현재 체력도 그 값 이하로
                RunStats.AddValue(RunStat.Damage, v.lastStandAtkAdd, StatSource.Morning);
                RunStats.AddValue(RunStat.AttackSpeed, v.lastStandStaminaAdd, StatSource.Morning);
            }), true);
        Put(H("open_camp", "무방비 캠프", "이 판 상점 등급 확률\n" + v.openCampTierRate.x + " / " + v.openCampTierRate.y + " / " + v.openCampTierRate.z + "%\n특수 선택지 " + Pct(v.openCampSpecialRate) + "%",
            "포탑 발판 영구 봉인\n지은 포탑 철거\n(영구)", () =>
            {
                if (TurretSystem.Instance != null) TurretSystem.Instance.Seal();        // 상점 확률은 UpgradeShop이 OpenCampShop으로 덮어씀
            }, () => TurretSystem.Instance != null && !TurretSystem.Instance.Sealed), true);

        // 1206 신규 도전 (카드 목록 끝)
        Put(Q("greed_bag", "욕심쟁이의 가방", "오늘 낮 피격 0회", "냥냥코인 " + v.greedSuccessCoin,
            "오늘 낮 이동속도 -" + Mathf.RoundToInt((1f - v.greedMoveSpeedMul) * 100f) + "%,\n회피 쿨타임 +" + Mathf.RoundToInt((v.greedDodgeCdMul - 1f) * 100f) + "%",
            "첫 피격 시 가방 터짐\n(조건 해제, 보상 없음)",
            () =>
            {
                RunStats.Multiply(RunStat.MoveSpeed, v.greedMoveSpeedMul, Today, "greed_bag");      // 손해: 따로 곱
                RunStats.Multiply(RunStat.DodgeCooldown, v.greedDodgeCdMul, Today, "greed_bag");
            },
            () => GreedQuest(v)));
        Put(WithQuest(C("wash", "세탁 중!",
            "귀환 준비 때 영구 증가\n공격력 +" + Pct(v.washAtkAdd) + "%, 스태미나 +" + Pct(v.washStaminaAdd) + "%\n쿨타임 -" + Pct(v.washCdrAdd) + "%, 이동속도 +" + Pct(v.washMoveAdd) + "%",
            "오늘 낮 상점·젬·아침 선택지\n능력치 이득과\n전투 기믹 효과 봉인", () => RunStats.SealGains = true,
            () => MainWeaponController.Current != null),          // 메인무기가 있을 때만
            () => new MorningQuest.Quest
            {
                name = "세탁 중!",
                judge = MorningQuest.Judge.DayEnd,
                progress = () => "봉인 중",
                successText = "완료",
                check = () => true,                                 // 낮이 끝나면 완료
                onSuccess = () =>
                {
                    RunStats.SealGains = false;
                    RunStats.AddValue(RunStat.Damage, v.washAtkAdd, StatSource.Morning);
                    RunStats.AddValue(RunStat.AttackSpeed, v.washStaminaAdd, StatSource.Morning);
                    RunStats.AddValue(RunStat.Cooldown, -v.washCdrAdd, StatSource.Morning);
                    RunStats.AddValue(RunStat.MoveSpeed, v.washMoveAdd, StatSource.Morning);
                },
                onCancel = () => RunStats.SealGains = false,       // 보스 등장·새 판: 봉인만 풀고 보상 없음
            }));

        // 1206 신규 지옥 (카드 목록 끝)
        Put(H("feint", "양동 작전", "리롤 +" + v.feintRerolls + "\n(즉시, 이후 아침마다)\n추격 몬스터 처치 경험치",
            "매일 밤 추격 몬스터\n추가로 등장\n(코인 없음, 영구)", () =>
            {
                if (LevelUpReroll.Instance != null) LevelUpReroll.Instance.AddUses(v.feintRerolls);   // 즉시 (이후는 OnMorning)
            }));                                                 // 추격 몬스터는 FeintNight가 UsedHell("feint")로 판단
        Put(H("light_armor", "가벼운 무장", "회피 쿨타임 " + v.lightDodgeCooldown + "초 고정\n회피 거리 x" + v.lightDodgeDistanceMul + ", 무적 " + v.lightDodgeInvincible + "초\n(영구)",
            "보조무기 비활성·획득 불가\n공명·각성 시너지 꺼짐\n(영구)", DisableSubWeapons,
            () => MainWeaponController.Current != null));      // 메인무기가 있을 때만

        // 제거 카드 표시는 Put으로 다시 만든 카드까지 포함되게 마지막에
        foreach (Choice c in list)
            if (System.Array.IndexOf(RetiredIds, c.id) >= 0) c.retired = true;

        AssignRows(list, v);
    }

    // 카드 줄 문구 (1207 카드 개편). 기간 표기: (낮 동안) = 낮이 끝나는 귀환 준비 시작까지, 지옥은 안내 띠의 '게임 끝까지'
    private static void AssignRows(List<Choice> list, MorningCardValues v)
    {
        void Set(string id, params object[] kindText)
        {
            Choice c = list.Find(x => x.id == id);
            if (c == null)
                return;
            c.rows = new List<Row>();
            for (int i = 0; i + 1 < kindText.Length; i += 2)
                c.rows.Add(new Row { kind = (RowKind)kindText[i], text = (string)kindText[i + 1] });
        }
        const RowKind E = RowKind.Effect, Cd = RowKind.Condition, Go = RowKind.Goal, Su = RowKind.Success,
            Rw = RowKind.Reward, Co = RowKind.Cost, Fa = RowKind.Fail;

        // 성장 (1207 사용자 문구 통일: \n은 문장·구절 단위로만, 구절 안에서는 끊지 않음)
        Set("stretch", E, "즉시 레벨업 " + v.stretchLevels + "회");
        Set("weapon_care", E, "가장 레벨이 높은\n무기 레벨업\n(메인무기 제외)");
        Set("pocket_money", E, "냥냥코인 +" + v.pocketMoneyCoins + " 획득");
        Set("grooming", E, "체력 전부 회복");
        Set("base_repair", E, "기지 체력 +" + v.baseRepair + " 회복\n(최대치까지)");
        Set("engineer_cat", E, "포탑 건설 비용 -" + Mathf.RoundToInt((1f - v.engineerCostMul) * 100f) + "%\n(오늘 밤)");

        // 도전
        Set("capture_quest",
            Cd, "캐릭터의 공격력 -" + Mathf.RoundToInt((1f - v.captureDamageMul) * 100f) + "%\n(다음 날 아침까지)",
            Rw, "경험치 획득량 +" + Mathf.RoundToInt((v.captureExpMul - 1f) * 100f) + "%\n(다음 날 아침까지)");
        Set("elite_hunt",
            Cd, "엘리트 스폰율 " + v.eliteHuntChanceMul + "배,\n엘리트 체력 " + v.eliteHuntHealthMul + "배\n(낮 동안)",
            Rw, "엘리트 처치 시\n냥냥코인 +" + v.eliteHuntCoins + " 획득");
        Set("nest_raid",
            Cd, "오늘 군락 " + v.nestCount + "곳 스폰,\n둥지 체력 x" + v.raidNestHpMul,
            Go, "둥지 " + v.nestCount + "곳 파괴\n(낮 동안)",
            Su, "냥냥코인 +" + v.raidBothBonusCoin + " 획득",
            Fa, "파괴하지 못한 둥지마다\n오늘 밤 몬스터 체력 +" + Mathf.RoundToInt(RunConfig.Instance.colonyPenaltyRate * 100f) + "%");
        Set("boss_bounty",
            Cd, "오늘의 중간보스\n체력 x" + v.bountyHpMul + ", 공격력 x" + v.bountyAtkMul,
            Go, "오늘의 중간보스 전부 처치\n(낮 동안)",
            Su, "상자 냥냥코인 x" + v.bountyBoxCoinMul + ",\n레벨업 " + v.bountyLevels + "회",
            Fa, "강화된 채로\n다음 날 다시 등장");
        Set("rush_night",
            Cd, "오늘 밤 모든 몬스터\n이동속도 +" + Mathf.RoundToInt((v.rushSpeedMul - 1f) * 100f) + "%",
            Go, "밤 동안 기지 피해 0",
            Su, "아침에 기지 입구에\n냥냥코인 " + v.rushSuccessCoin + "개 떨어짐");
        Set("greed_bag",
            Cd, "이동속도 -" + Mathf.RoundToInt((1f - v.greedMoveSpeedMul) * 100f) + "%,\n회피 쿨타임 +" + Mathf.RoundToInt((v.greedDodgeCdMul - 1f) * 100f) + "%\n(낮 동안)",
            Go, "피격 0회\n(낮 동안)",
            Su, "냥냥코인 +" + v.greedSuccessCoin + " 획득",
            Fa, "피격 시 보상 소멸");
        Set("wash",
            Cd, "무기 레벨을 제외한\n모든 능력치 이득과\n기믹 효과 봉인 (낮 동안)",
            Rw, "낮이 끝나면 영구적으로\n공격력 +" + Pct(v.washAtkAdd) + "%,\n공격속도 +" + Pct(v.washStaminaAdd) + "%,\n공격 쿨타임 -" + Pct(v.washCdrAdd) + "%,\n이동속도 +" + Pct(v.washMoveAdd) + "%");

        // 지옥 (영구)
        Set("blood_pact",
            Co, "매일 밤\n몬스터 체력 +" + Mathf.RoundToInt(v.bloodPactHpAdd * 100f) + "%,\n대장 몬스터 " + Count(v.bloodPactExtraUnit) + " 마리 추가",
            Rw, "레벨업 " + v.bloodLevels + "회,\n냥냥코인 +" + v.bloodCoins + " 획득");
        Set("elite_march",
            Co, Mathf.Approximately(v.marchEliteChanceMul, v.marchEliteHealthMul)
                ? "매일 낮 엘리트\n공격력·체력·스폰율 " + v.marchEliteHealthMul + "배,\n크기 " + v.elitesMarchScale + "배"
                : "매일 낮 엘리트\n공격력·체력 " + v.marchEliteHealthMul + "배,\n스폰율 " + v.marchEliteChanceMul + "배, 크기 " + v.elitesMarchScale + "배",
            Rw, "보유한 무기 모두 레벨업\n(메인무기 제외)");
        Set("beast_rage",
            Co, "보스 체력 x" + v.rageBossHpMul,
            Rw, "클리어 시\n특수 젬 +" + v.beastClearSpecialGem + " 획득");
        Set("cursed_gold",
            Co, "레벨업 선택지\n" + Count(Mathf.Max(0, LevelUp.CardSlots - v.cursedChoices)) + " 장 봉인 (영구)",
            Rw, "냥냥코인 +" + v.cursedCoins + " 획득");
        Set("last_stand",
            Co, "기지 최대 체력이\n" + v.lastStandBaseHp + "으로 고정 (영구)",
            Rw, "공격력 +" + Pct(v.lastStandAtkAdd) + "%,\n공격속도 +" + Pct(v.lastStandStaminaAdd) + "%\n(영구)");
        Set("open_camp",
            Co, "포탑 발판 봉인,\n지은 포탑 철거 (영구)",
            Rw, "능력치 상점에서\n더 좋은 능력치가\n나올 확률 증가!");
        Set("feint",
            Co, "매일 밤\n추격 몬스터 추가 등장",
            Rw, "리롤 횟수 +" + v.feintRerolls + ",\n이후 아침마다\n리롤 횟수 +" + v.feintRerolls);
        Set("light_armor",
            Co, "보조무기 비활성화,\n획득 불가, 시너지 제거,\n회피 거리 x" + v.lightDodgeDistanceMul + ",\n회피 무적 " + v.lightDodgeInvincible + "초로 감소\n(영구)",
            Rw, "회피 쿨타임\n" + v.lightDodgeCooldown + "초로 고정");
    }

    // 1~4는 한글 수 (한, 두, 세, 네), 그 밖은 숫자
    private static string Count(int n)
    {
        string[] words = { "한", "두", "세", "네" };
        return n >= 1 && n <= 4 ? words[n - 1] : n.ToString();
    }

    private static int Pct(float delta) => Mathf.RoundToInt(delta * 100f);

    private static Choice WithQuest(Choice c, System.Func<MorningQuest.Quest> quest)
    {
        c.quest = quest;
        return c;
    }

    // 욕심쟁이의 가방: 플레이어 체력이 실제로 줄면 즉시 실패 (보호막·패링·무적으로 막은 공격은 체력이 안 줄어 제외)
    private static MorningQuest.Quest GreedQuest(MorningCardValues v)
    {
        GameManager gm = GameManager.instance;
        float lastHp = gm.health, lastMax = gm.maxHealth;
        int lastRewind = RewindCard.UseCount;
        MorningQuest.Quest q = new MorningQuest.Quest
        {
            name = "욕심쟁이의 가방",
            judge = MorningQuest.Judge.DayEnd,
            progress = () => "피격 0",
            failText = "가방 터짐",
            check = () => true,                                     // 낮 끝까지 진행 중이면 성공
        };
        // 진행 중: 플레이어 뒤를 졸졸 따라오며 통통 튀는 가방 (기본 그림 1장, 크기 고정)
        Sprite[] f = v.greedBagFrames;
        bool hasArt = f != null && f.Length >= 12 && gm.player != null;
        SpriteRenderer body = gm.player != null ? gm.player.GetComponent<SpriteRenderer>() : null;
        // 처음 자리: 캐릭터 그림은 왼쪽을 보고(flipX면 오른쪽), 가방은 보는 방향 반대쪽
        System.Func<Vector3> backOffset = () =>
        {
            float facing = body != null && body.flipX ? 1f : -1f;
            return new Vector3(-facing * v.greedBagOffset.x, v.greedBagOffset.y, 0f);
        };
        // 따라오기 상태: ground = 가방이 서 있는 자리(튀기 전), hop = 깡총 주기 위상
        Vector3 ground = gm.player != null ? gm.player.transform.position + backOffset() : Vector3.zero;
        float hop = 0f;
        System.Func<Vector3> bagPos = () => ground + Vector3.up * (Mathf.Abs(Mathf.Sin(hop * Mathf.PI)) * v.greedBagHopHeight);
        SpriteFxAnimator bag = null;
        SpriteRenderer bagRenderer = null;
        if (hasArt)
        {
            bag = SpriteFx.Loop(new[] { f[0] }, null, ground, v.greedBagSize, 1f, -1f, v.greedBagSortingOffset, Color.white);
            if (bag != null)
            {
                bag.steady = true;                                  // 숨쉬듯 커졌다 작아지는 효과 끔 (꿀렁임 방지)
                bagRenderer = bag.GetComponent<SpriteRenderer>();
            }
        }
        q.onSuccess = () =>
        {
            RunStats.RemoveTag("greed_bag");                        // 조건은 오늘 낮까지
            bool flip = bagRenderer != null && bagRenderer.flipX;
            if (bag != null) Object.Destroy(bag.gameObject);        // 연출과 겹치지 않게 바로 지움 (서서히 사라지기 없음)
            if (gm.player == null)
                return;
            Vector3 p = bagPos();
            if (hasArt)
                SpriteFx.Play(new[] { f[0], f[1], f[2], f[1], f[2], f[1] }, p, v.greedBagSize, v.greedBagShineFps, null, flip, 0.1f);   // 빛나며 사라짐
            if (DayNightCycle.Instance != null)
                DayNightCycle.Instance.StartCoroutine(ColonyNest.Scatter(gm.player.transform.position, 0, v.greedSuccessCoin));
        };
        q.onFail = () =>
        {
            RunStats.RemoveTag("greed_bag");                        // 조건 즉시 해제, 보상 없음
            bool flip = bagRenderer != null && bagRenderer.flipX;
            if (bag != null) Object.Destroy(bag.gameObject);        // 터지는 연출 밑에 원래 가방이 남지 않게 바로 지움
            if (gm.player != null && hasArt)
            {
                // 흔들림 → 금 → 터짐 → 조각·코인 흩어짐 (Backpack Frames 3~11), 가방이 있던 자리·방향 그대로
                Sprite[] burst = new Sprite[9];
                System.Array.Copy(f, 3, burst, 0, 9);
                SpriteFx.Play(burst, bagPos(), v.greedBagSize * v.greedBagBurstSizeMul, v.greedBagBurstFps, null, flip, 0.05f);
            }
            if (DayNightCycle.Instance != null) DayNightCycle.Instance.ShowBanner("가방을 잃어버렸다냥...");
        };
        q.onCancel = () => SpriteFx.Stop(bag);                     // 보스 등장·새 판: 가방만 치움
        q.tick = () =>
        {
            // 가방이 줄에 끌리듯 일정 거리 뒤를 졸졸 따라오고, 움직이는 동안 통통 튐
            if (bag != null && gm.player != null)
            {
                float dt = Time.deltaTime;
                Vector3 anchor = gm.player.transform.position + Vector3.up * v.greedBagOffset.y;
                Vector3 toPlayer = anchor - ground;
                float dist = toPlayer.magnitude;
                Vector3 before = ground;
                if (dist > v.greedBagSnapDistance)
                    ground = anchor - toPlayer / dist * v.greedBagFollowDistance;          // 순간이동 등 너무 멀면 바로 옆으로
                else if (dist > v.greedBagFollowDistance)
                {
                    Vector3 target = anchor - toPlayer / dist * v.greedBagFollowDistance;
                    ground = Vector3.Lerp(ground, target, 1f - Mathf.Exp(-v.greedBagFollowSharpness * dt));
                }
                bool moving = dt > 0f && (ground - before).magnitude / dt > 0.2f;
                if (moving)
                    hop += v.greedBagHopRate * dt;                                        // 1 = 깡총 한 번
                else if (hop % 1f > 0.001f)
                    hop = Mathf.Min(Mathf.Ceil(hop), hop + v.greedBagHopRate * dt);        // 멈추면 하던 깡총만 마저 착지
                bag.transform.position = bagPos();
                if (bagRenderer != null)
                {
                    if (Mathf.Abs(toPlayer.x) > 0.05f) bagRenderer.flipX = toPlayer.x > 0f;   // 캐릭터 쪽을 바라봄
                    if (body != null)
                        bagRenderer.sortingOrder = body.sortingOrder + (ground.y < anchor.y - 0.05f ? 1 : v.greedBagSortingOffset);   // 앞쪽(아래)이면 캐릭터 앞에
                }
            }
            // 최대 체력 변화로 깎인 것은 피격이 아님
            // 되감기로 체력이 바로 되돌아와도 쓰러뜨린 공격은 피격
            if ((gm.health < lastHp - 0.001f && Mathf.Abs(gm.maxHealth - lastMax) < 0.001f) || RewindCard.UseCount != lastRewind)
                MorningQuest.FailNow(q);
            lastRewind = RewindCard.UseCount;
            lastHp = gm.health;
            lastMax = gm.maxHealth;
        };
        return q;
    }

    // 5일 차(마지막 날) 아침인지
    private static bool LastMorning => DayNightCycle.Instance != null && DayNightCycle.Instance.DayCount >= DayNightCycle.Instance.LastDay;

    // ---------------- 테스트 모드 ----------------
    public static string ForcedId { get; set; }              // 다음 제시에 이 카드를 그 등급 자리에 강제로

    public static List<KeyValuePair<string, string>> CardList()
    {
        List<KeyValuePair<string, string>> r = new List<KeyValuePair<string, string>>();
        foreach (Choice c in All)
            if (!c.retired) r.Add(new KeyValuePair<string, string>(c.id, (c.tier == Tier.Growth ? "[성장] " : c.tier == Tier.Challenge ? "[도전] " : "[지옥] ") + c.name));
        return r;
    }

    public static bool IsRetired(string id) => All.Exists(c => c.id == id && c.retired);

    private static Choice G(string id, string name, string reward, System.Action apply, System.Func<bool> available = null)
    {
        return new Choice { id = id, tier = Tier.Growth, name = name, reward = reward, risk = "", apply = apply, available = available };
    }

    private static Choice C(string id, string name, string reward, string risk, System.Action apply, System.Func<bool> available = null)
    {
        return new Choice { id = id, tier = Tier.Challenge, name = name, reward = reward, risk = risk, apply = apply, available = available };
    }

    // 판정 의뢰: 카드 ▲ 칸 = 목표·성공, ▼ 칸 = 조건·실패
    private static Choice Q(string id, string name, string goal, string success, string condition, string fail, System.Action apply,
        System.Func<MorningQuest.Quest> quest, System.Func<bool> available = null)
    {
        string reward = "목표: " + goal + "\n성공: " + success;
        string risk = condition + (string.IsNullOrEmpty(fail) ? "" : "\n실패: " + fail);
        return new Choice { id = id, tier = Tier.Challenge, name = name, reward = reward, risk = risk, apply = apply, available = available,
            goal = goal, success = success, fail = fail, quest = quest };
    }

    private static Choice H(string id, string name, string reward, string risk, System.Action apply, System.Func<bool> available = null)
    {
        return new Choice { id = id, tier = Tier.Hell, name = name, reward = reward, risk = risk, apply = apply, available = available };
    }

    private static void Levels(int count)
    {
        if (DayNightCycle.Instance != null)
        {
            DayNightCycle.Instance.QueueLevelUps(count);
        }
    }

    // 레벨을 올릴 수 있는 보조무기 (보유 중, 최대 레벨 아님, 메인무기 아님)
    public static List<Item> LevelableWeapons()
    {
        List<Item> result = new List<Item>();
        if (LevelUp.instance == null || LightArmor)          // 가벼운 무장: 무기 손질·엘리트의 행진 강화 대상 없음
            return result;

        foreach (Item item in LevelUp.instance.Items)
        {
            if (item.data.itemType <= ItemData.ItemType.Lance && item.level > 0 &&
                item.level < item.data.damages.Length && (item.weapon == null || !item.weapon.IsMain))
            {
                result.Add(item);
            }
        }
        return result;
    }

    // 가벼운 무장: 메인무기가 아닌 무기를 전부 끔 (공격·표시 중지) + 공명·각성 시너지 끔
    private static void DisableSubWeapons()
    {
        foreach (Weapon w in Object.FindObjectsOfType<Weapon>())
        {
            if (w != null && !w.IsMain) w.gameObject.SetActive(false);
        }
        WeaponSynergy.DisableAll();
    }

    // 레벨이 가장 높은 무기 레벨 +1 (같으면 무작위)
    public static bool LevelUpBestWeapon()
    {
        List<Item> weapons = LevelableWeapons();
        if (weapons.Count == 0)
            return false;

        int best = 0;
        foreach (Item item in weapons)
        {
            best = Mathf.Max(best, item.level);
        }
        weapons.RemoveAll(item => item.level < best);
        weapons[Random.Range(0, weapons.Count)].OnClick();
        return true;
    }

    // ---------------------------------------------------------------
    // 화면
    // ---------------------------------------------------------------
    public static void Open(int picks)
    {
        if (IsOpen)
            return;

        IsOpen = true;
        picksLeft = Mathf.Max(1, picks);
        GameManager.instance.Stop();
        picking = false;

        BuildScreen();
        Roll();

        // 등장 연출: 위에서 금빛 빛줄기 + 카드 주변 반짝임
        RectTransform root = canvas != null ? (RectTransform)canvas.transform : null;
        // 카드 묶음 테두리 둘레에서 작은 별이 하나씩 은은하게 반짝임 (sub_effect_1, 글자는 가리지 않음)
        // (반짝임 이펙트 없음)
    }

    private static void Close()
    {
        IsOpen = false;
        if (canvas != null)
        {
            Object.Destroy(canvas.gameObject);
        }
        canvas = null;
        cards.Clear();
        GameManager.instance.Resume();
    }

    private static void BuildScreen()
    {
        canvas = RunUI.CreateCanvas("Morning Choice", 30, true);
        Transform root = canvas.transform;

        Image dim = UltimateManager.CreateRect("Dim", root).gameObject.AddComponent<Image>();
        UltimateManager.Stretch(dim.rectTransform);
        dim.color = new Color(0.05f, 0.04f, 0.02f, 0.7f);

        // 가로 화면에서는 캔버스 높이가 720 정도라 위아래가 잘림 → 내용 묶음을 화면 높이에 맞춰 축소
        content = RunUI.Rect("Content", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, RunConfig.Instance.morningContentHeight));
        content.gameObject.AddComponent<UiFitHeight>().needHeight = RunConfig.Instance.morningContentHeight;
        root = content;

        title = RunUI.Label("Title", root, "", 38, new Color(1f, 0.9f, 0.55f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(700f, 110f), 3f);

        // 다시 뽑기: 무늬 양피지 바 + 진한 갈색 글자 (없으면 기존 갈색 버튼)
        RunConfig rc = RunConfig.Instance;
        bool parchment = rc.rerollPanel != null;
        rerollButton = RunUI.AssetButton("Reroll", root, parchment ? rc.rerollPanel : rc.buttonBrown, "", 26,
            parchment ? rc.parchmentTextColor : new Color(0.3f, 0.35f, 0.5f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -330f), parchment ? new Vector2(380f, 74f) : new Vector2(320f, 68f), Reroll);
    }

    private static void Roll()
    {
        foreach (GameObject card in cards)
        {
            Object.Destroy(card);
        }
        cards.Clear();

        Tier[] tiers = { Tier.Growth, Tier.Challenge, Tier.Hell };
        List<Choice> picked = new List<Choice>();
        foreach (Tier tier in tiers)
        {
            List<Choice> pool = All.FindAll(c => c.tier == tier && !c.retired &&
                !(c.lastDayBan && LastMorning) &&                 // 5일 차 아침 제외 카드
                (c.tier != Tier.Hell || !usedHell.Contains(c.id)) &&
                (c.available == null || c.available()));
            Choice forced = ForcedId != null ? All.Find(c => c.id == ForcedId && c.tier == tier && !c.retired) : null;
            if (forced != null)
            {
                picked.Add(forced);                              // 테스트 모드 강제 제시
            }
            else if (pool.Count > 0)
            {
                picked.Add(pool[Random.Range(0, pool.Count)]);
            }
        }
        ForcedId = null;

        float spacing = RunConfig.Instance.morningCardSpacing;
        for (int i = 0; i < picked.Count; i++)
        {
            float x = (i - (picked.Count - 1) * 0.5f) * spacing;
            cards.Add(CreateCard(picked[i], new Vector2(x, 0f)));
        }

        RefreshHeader();
    }

    private static void RefreshHeader()
    {
        title.text = picksLeft > 1
            ? "아침이 밝았다냥!\n" + picksLeft + "장을 고르라냥"
            : "아침이 밝았다냥!\n하나를 고르라냥";

        LevelUpReroll reroll = LevelUpReroll.Instance;
        bool canReroll = RunConfig.Instance.allowMorningReroll && reroll != null && (reroll.Remaining > 0 || TestMode.InfiniteReroll);
        rerollButton.gameObject.SetActive(RunConfig.Instance.allowMorningReroll && reroll != null);
        rerollButton.interactable = canReroll;
        RunUI.SetButtonText(rerollButton, "다시 뽑기 (리롤 " + (TestMode.InfiniteReroll ? "∞" : reroll != null ? reroll.Remaining.ToString() : "0") + ")");
    }

    private static void Reroll()
    {
        LevelUpReroll reroll = LevelUpReroll.Instance;
        if (picking || reroll == null || !reroll.TryUse())
            return;

        RunUI.ClickSound();
        if (canvas != null)
        {
            // 다시 뽑기: 버튼과 카드 모서리에 작은 반짝임만 (카드를 가리지 않게)
            UiFx.Play(UiFx.Kind.Sparkle, (RectTransform)rerollButton.transform, new Vector2(-150f, 10f), 70f, null, 18f);
            UiFx.Play(UiFx.Kind.Sparkle, (RectTransform)rerollButton.transform, new Vector2(150f, -5f), 60f, null, 18f);
            UiFx.Play(UiFx.Kind.Stars, (RectTransform)canvas.transform, new Vector2(-250f, 230f), 80f, null, 14f);
            UiFx.Play(UiFx.Kind.Stars, (RectTransform)canvas.transform, new Vector2(255f, -170f), 80f, null, 14f);
        }
        Roll();
    }

    private static GameObject CreateCard(Choice choice, Vector2 position)
    {
        RunConfig config = RunConfig.Instance;
        Color tierColor;
        string tierName;
        Sprite tierIcon;
        Sprite tierBar;
        switch (choice.tier)
        {
            case Tier.Growth: tierColor = config.growthColor; tierName = "성장"; tierIcon = config.growthIcon; tierBar = config.morningBarGreen != null ? config.morningBarGreen : config.buttonGreen; break;
            case Tier.Challenge: tierColor = config.challengeColor; tierName = "도전"; tierIcon = config.challengeIcon; tierBar = config.morningBarYellow != null ? config.morningBarYellow : config.buttonYellow; break;
            default: tierColor = config.hellColor; tierName = "지옥"; tierIcon = config.hellIcon; tierBar = config.morningBarRed != null ? config.morningBarRed : config.buttonRed; break;
        }

        // 레벨업 카드와 같은 그림(lv_card 틀 + lv_button 이름표 + lv_divider)으로 통일
        GimmickCatalog cat = GimmickCatalog.Instance;
        Vector2 size = config.morningCardSize;
        RectTransform holder = RunUI.Rect("Card " + choice.id, content, new Vector2(0.5f, 0.5f), position, size);
        GameObject cardObject = holder.gameObject;

        Image back = CardImage("Frame", holder, cat != null ? cat.card : null, Vector2.zero, size, new Color(0.96f, 0.9f, 0.8f, 1f));
        back.raycastTarget = true;
        Transform card = back.transform;
        Color dark = cat != null ? cat.textDark : config.parchmentTextColor;
        float h = size.y, w = size.x;

        // 위 이름표: 등급 색 + 카드 이름 (레벨업 이름표와 같은 위치·글꼴)
        float nameY = h * 0.5f - (cat != null ? cat.cardNameFromTop : 62f);
        Vector2 tagSize = cat != null ? cat.cardTagSize : new Vector2(214f, 66f);
        Image tag = CardImage("Tag", card, cat != null ? cat.buttonGrey : null, new Vector2(0f, nameY), tagSize, tierColor);
        tag.color = tierColor;
        // 이름은 이름표 가운데 한 줄 (등급 아이콘 없음: 아래 등급 띠로 구분)
        Text nameLabel = RunUI.Label("Name", tag.transform, choice.name.Replace(' ', ' '), cat != null ? cat.cardNameFontSize : 26, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), Vector2.zero, tagSize - new Vector2(config.morningNamePadding, 6f), 2f);
        nameLabel.resizeTextForBestFit = true;
        nameLabel.resizeTextMinSize = 14;
        nameLabel.resizeTextMaxSize = cat != null ? cat.cardNameFontSize : 26;

        // 큰 효과 아이콘 + 왼쪽 위 등급 표시
        bool hasRows = choice.rows != null && choice.rows.Count > 0;
        float iconSize = hasRows ? config.morningCardIconSize : cat != null ? cat.cardIconSize : 84f;
        float iconTop = nameY - tagSize.y * 0.5f - 10f;
        float iconY = iconTop - iconSize * 0.5f;
        Sprite cardIcon = CardIcon(choice.id);
        RunUI.Icon("Icon", card, cardIcon != null ? cardIcon : tierIcon, new Vector2(0.5f, 0.5f), new Vector2(0f, iconY), Vector2.one * iconSize);
        // 아이콘 아래 구분선 (설명과 아이콘 구역 나눔)
        float iconLineY = iconTop - iconSize - config.morningIconDividerGap;
        Image iconLine = CardImage("Icon Divider", card, cat != null ? cat.divider : null, new Vector2(0f, iconLineY), config.morningDividerSize,
            new Color(dark.r, dark.g, dark.b, config.morningDividerAlpha));
        if (iconLine.sprite != null)
            iconLine.color = new Color(1f, 1f, 1f, config.morningDividerAlpha);

        // 아래 단계판 자리: 등급 이름만
        float stepY = -h * 0.5f + (cat != null ? cat.cardStepFromBottom : 66f);
        float shade = config.morningTierShade;
        Text tierLabel = RunUI.Label("Tier", card, tierName, config.morningTierFont, new Color(tierColor.r * shade, tierColor.g * shade, tierColor.b * shade, 1f),
            TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, stepY + config.morningTierOffsetY), new Vector2(w * 0.6f, config.morningTierFont + 12f), 0f);
        RunUI.ApplyPanelFont(tierLabel);

        // 가운데: 보상(위) / 구분선 / 위험(아래), 각 구역 안에서 세로 가운데
        float areaTop = iconLineY - config.morningDividerSize.y * 0.5f - 8f;
        float areaBottom = stepY + 36f;                         // 아래 단계판과 겹치지 않게
        bool hasRisk = !string.IsNullOrEmpty(choice.risk);
        Color good = new Color(0.16f, 0.45f, 0.12f), bad = new Color(0.72f, 0.1f, 0.06f);
        if (hasRows)
        {
            DrawRows(card, choice.rows, areaTop, areaBottom, w, dark);   // 1207: 줄 이름표 + 내용 (브리핑형)
        }
        else if (hasRisk)
        {
            // 줄 수에 비례해 칸을 나눔 (긴 쪽이 반만 쓰다 글씨가 작아지는 것 방지)
            float rewardLines = choice.reward.Split('\n').Length + 0.6f;   // 머리글은 작아서 0.6줄
            float riskLines = choice.risk.Split('\n').Length + 0.6f;
            float share = Mathf.Clamp(rewardLines / (rewardLines + riskLines), config.morningSplitMin, 1f - config.morningSplitMin);
            float mid = areaTop - (areaTop - areaBottom) * share;
            EffectBlock(card, "Reward", "▲ 보상", choice.reward, good, areaTop, mid + 5f, w);
            Image line = CardImage("Divider", card, cat != null ? cat.divider : null, new Vector2(0f, mid), new Vector2(w * 0.7f, 8f), new Color(dark.r, dark.g, dark.b, 0.3f));
            line.raycastTarget = false;
            EffectBlock(card, "Risk", "▼ 위험", choice.risk, bad, mid - 5f, areaBottom, w);
        }
        else
        {
            EffectBlock(card, "Reward", "▲ 보상", choice.reward, good, areaTop, areaBottom, w);
        }

        Button button = back.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.82f, 1f);            // 마우스를 올리면 살짝 밝게
        colors.pressedColor = new Color(0.9f, 0.82f, 0.7f, 1f);
        button.colors = colors;
        UiHoverPop hover = back.gameObject.AddComponent<UiHoverPop>();
        if (cat != null) hover.hoverScale = cat.cardHoverScale;
        button.onClick.AddListener(() =>
        {
            if (!IsOpen || picking) return;
            picking = true;                                  // 빛나는 동안 다른 카드·리롤 막음
            hover.locked = true;
            UiGlow.Play(back);
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Card_Confirm);
            DayNightCycle.Instance.StartCoroutine(PickAfterGlow(choice, cardObject));
        });

        // 나타날 때 살짝 커지는 효과
        cardObject.AddComponent<CardPop>();
        return cardObject;
    }

    // 레벨업 카드와 같은 방식의 그림 (테두리 있으면 9-slice)
    private static Image CardImage(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color fallback)
    {
        Image image = RunUI.Rect(name, parent, new Vector2(0.5f, 0.5f), pos, size).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            if (GimmickCatalog.Instance != null && sprite == GimmickCatalog.Instance.divider) image.rectTransform.sizeDelta = new Vector2(size.x, size.x * sprite.rect.height / sprite.rect.width);   // 구분선은 눌리지 않게 그림 비율대로
            image.pixelsPerUnitMultiplier = GimmickCatalog.Instance != null ? GimmickCatalog.Instance.pixelScale : 1f;
        }
        else
        {
            image.color = fallback;
        }
        return image;
    }

    // 카드 줄 목록: 왼쪽 색 이름표(효과/조건/목표/성공/보상/대가/실패) + 오른쪽 내용.
    // 줄 높이는 내용이 최대 글자 크기로 차지하는 높이에 비례, 구역을 넘으면 같은 비율로 줄이고 글자는 최소 크기까지 축소
    private static void DrawRows(Transform card, List<Row> rows, float top, float bottom, float width, Color textColor)
    {
        RunConfig rc = RunConfig.Instance;
        GimmickCatalog cat = GimmickCatalog.Instance;
        float inner = width * rc.morningRowWidthRatio;
        float left = -inner * 0.5f;
        Vector2 chip = rc.morningRowLabelSize;
        float textW = inner - chip.x - rc.morningRowLabelGap;
        float gap = rc.morningRowGap;

        // 1) 문구의 \n(문장·구절 단위)으로만 줄을 나눔: 한 구절은 한 줄에 (중간에서 끊지 않음)
        float wrapW = textW * rc.morningRowTextFill;
        List<Text> texts = new List<Text>();
        for (int i = 0; i < rows.Count; i++)
        {
            Text t = RunUI.Label("Row " + i, card, rows[i].text.Replace(' ', ' '), rc.morningRowFontMax, textColor, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(wrapW, 40f), 0f);
            RunUI.ApplyPanelFont(t);
            t.lineSpacing = 1f;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            texts.Add(t);
        }

        // 2) 카드 안 모든 줄이 같은 글자 크기: 가장 긴 구절이 폭에 들고 전체 높이가 맞을 때까지 줄임
        float area = top - bottom;
        float[] need = new float[rows.Count];
        float total = 0f;
        bool fits = false;
        for (int size = rc.morningRowFontMax; size >= rc.morningRowFontMin && !fits; size--)
            fits = Measure(texts, size, chip.y, gap, wrapW, need, out total) && total <= area;

        // 최소 크기에서도 구절이 넘치면: 낱말 단위 자동 줄바꿈으로 (숫자·괄호는 붙여서)
        if (!fits)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                texts[i].text = KeepTogether(rows[i].text);
                texts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            for (int size = rc.morningRowFontMax; size >= rc.morningRowFontMin; size--)
            {
                Measure(texts, size, chip.y, gap, float.MaxValue, need, out total);
                if (total <= area)
                    break;
            }
        }

        // 3) 구역에 맞춤 (최소 크기에서도 넘치면 비율대로 줄임), 세로 가운데
        float k = total > area ? area / total : 1f;
        float y = (top + bottom) * 0.5f + Mathf.Min(total, area) * 0.5f;
        for (int i = 0; i < rows.Count; i++)
        {
            float rowH = need[i] * k;
            float cy = y - rowH * 0.5f;
            Color kindColor = RowColor(rows[i].kind);

            // 이름표: 레벨업 이름표 그림에 종류 색
            Image tag = CardImage("Row Tag " + i, card, cat != null ? cat.buttonGrey : null, new Vector2(left + chip.x * 0.5f, cy), chip, kindColor);
            tag.color = kindColor;
            Sprite icon = (int)rows[i].kind < rc.morningRowIcons.Length ? rc.morningRowIcons[(int)rows[i].kind] : null;
            float labelX = 0f;
            if (icon != null)
            {
                float s = chip.y * 0.75f;
                RunUI.Icon("Icon", tag.transform, icon, new Vector2(0f, 0.5f), new Vector2(4f + s * 0.5f, 0f), Vector2.one * s);
                labelX = s * 0.5f;                               // 아이콘이 있으면 글자를 오른쪽으로
            }
            Text label = RunUI.Label("Label", tag.transform, RowLabels[(int)rows[i].kind], rc.morningRowLabelFont, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(labelX, 0f), chip - new Vector2(labelX * 2f + 6f, 2f), 1.5f);
            RunUI.ApplyPanelFont(label);

            // 내용
            Text t = texts[i];
            RectTransform r = t.rectTransform;
            r.anchoredPosition = new Vector2(left + chip.x + rc.morningRowLabelGap + wrapW * 0.5f, cy);
            r.sizeDelta = new Vector2(wrapW, Mathf.Max(chip.y, rowH));
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (rows[i].kind == RowKind.Fail || rows[i].kind == RowKind.Cost)
                t.color = rc.morningRowBadTextColor;            // 손해 줄은 붉은 글자
            else if (rows[i].kind == RowKind.Reward || rows[i].kind == RowKind.Success)
                t.color = rc.morningRowRewardTextColor;         // 보상 줄은 진한 초록 글자

            // 줄 사이 구분선 (마지막 줄 아래는 없음, 진하기 0이면 끔)
            if (i < rows.Count - 1 && rc.morningRowDividerAlpha > 0f)
            {
                Image line = CardImage("Row Divider " + i, card, cat != null ? cat.divider : null, new Vector2(0f, y - rowH - gap * k * 0.5f),
                    new Vector2(inner, rc.morningDividerSize.y), new Color(textColor.r, textColor.g, textColor.b, rc.morningRowDividerAlpha));
                if (line.sprite != null)
                    line.color = new Color(1f, 1f, 1f, rc.morningRowDividerAlpha);
            }

            y -= rowH + gap * k;
        }
    }

    // 글자 크기 size로 줄마다 높이를 재고, 모든 줄 폭이 maxWidth 안인지 돌려줌
    private static bool Measure(List<Text> texts, int size, float minHeight, float gap, float maxWidth, float[] need, out float total)
    {
        bool widthOk = true;
        total = gap * (texts.Count - 1);
        for (int i = 0; i < texts.Count; i++)
        {
            texts[i].fontSize = size;
            if (texts[i].preferredWidth > maxWidth)
                widthOk = false;
            need[i] = Mathf.Max(minHeight, texts[i].preferredHeight);
            total += need[i];
        }
        return widthOk;
    }

    // 줄바꿈 방지: 괄호 안 공백, 부호 붙은 숫자(+3, -25%, x1.5) 앞 공백을 줄바꿈 없는 공백으로
    private static string KeepTogether(string text)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\([^)]*\)", m => m.Value.Replace(' ', ' '));
        return System.Text.RegularExpressions.Regex.Replace(text, @" (?=[+\-x]\d)", " ");
    }

    private static Color RowColor(RowKind kind)
    {
        RunConfig rc = RunConfig.Instance;
        switch (kind)
        {
            case RowKind.Condition: return rc.morningRowConditionColor;
            case RowKind.Goal: return rc.morningRowGoalColor;
            case RowKind.Cost: return rc.morningRowCostColor;
            case RowKind.Fail: return rc.morningRowFailColor;
            default: return rc.morningRowGoodColor;            // 효과·성공·보상
        }
    }

    private static void EffectBlock(Transform card, string name, string header, string body, Color color, float top, float bottom, float width)
    {
        Text t = RunUI.Label(name, card, "<size=15><b>" + header + "</b></size>\n" + body, 19, color, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, (top + bottom) * 0.5f), new Vector2(width * 0.8f, Mathf.Max(20f, top - bottom)), 0f);
        t.supportRichText = true;
        t.lineSpacing = 1.05f;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 12;
        t.resizeTextMaxSize = 19;
        RunUI.ApplyPanelFont(t);
    }

    // 테두리 양피지 상자 안에 글자 (보상/리스크 구분, 예전 카드)
    private static void CreateTextBox(Transform card, string name, string content, Color textColor, Color tint, float top, float height,
        string headerText = null, Sprite headerIcon = null)
    {
        RunConfig config = RunConfig.Instance;
        // Morning_card 보상(초록)·리스크(붉은) 상자, 없으면 기존 양피지 줄
        Sprite boxSprite = name == "Risk" ? config.morningBoxRed : config.morningBoxGreen;
        bool mc = boxSprite != null;
        Image box = RunUI.AssetPanel(name + " Box", card, mc ? boxSprite : config.rowSprite, mc ? boxSprite.border : config.rowBorder,
            new Color(tint.r, tint.g, tint.b, 0.25f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(196f, height));
        box.rectTransform.pivot = new Vector2(0.5f, 1f);
        box.rectTransform.anchoredPosition = new Vector2(0f, top);
        if (mc)
        {
            box.color = Color.white;
        }
        else if (config.rowSprite != null)
        {
            box.color = tint;
        }
        box.raycastTarget = false;

        // 머리표: 작은 아이콘 + "보상"/"위험" (상자 위 테두리에 걸침)
        float headerH = 0f;
        if (!string.IsNullOrEmpty(headerText))
        {
            headerH = 18f;
            // 진한 등급 색 바탕 + 흰 글자 (밝은 상자 위에서도 또렷하게)
            Image tag = RunUI.Panel(name + " Tag", box.transform, new Color(textColor.r, textColor.g, textColor.b, 0.95f), new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(96f, 28f));
            tag.raycastTarget = false;
            Outline tagLine = tag.gameObject.AddComponent<Outline>();
            tagLine.effectColor = new Color(1f, 0.95f, 0.85f, 0.9f);
            tagLine.effectDistance = new Vector2(1.5f, -1.5f);
            RunUI.Icon("Icon", tag.transform, headerIcon, new Vector2(0f, 0.5f), new Vector2(17f, 0f), new Vector2(20f, 20f));
            Text tagText = RunUI.Label("Text", tag.transform, headerText, 18, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(10f, 0f), new Vector2(64f, 26f), 0f);
            RunUI.ApplyPanelFont(tagText);
        }

        Text label = RunUI.Label(name, box.transform, content, 20, textColor, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -headerH * 0.5f), new Vector2(164f, height - 26f - headerH), 0f);   // 테두리 안쪽 여백 (글자가 꽉 차 터져 보이지 않게)
        label.raycastTarget = false;
        RunUI.ApplyPanelFont(label);                             // 작은 설명 글자는 또렷한 글꼴

        // 글이 길면 상자 안에 들어가도록 글자를 자동으로 줄임
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 11;
        label.resizeTextMaxSize = 19;
        label.lineSpacing = 0.95f;
    }

    // 카드 효과를 나타내는 아이콘 (상점 능력치 아이콘·게임 아이콘), 없으면 null → 등급 아이콘
    private static Sprite CardIcon(string id)
    {
        RunConfig rc = RunConfig.Instance;
        Sprite sheetIcon = rc.morningCards.CardIcon(id);       // Day Risk 카드 아이콘 우선
        if (sheetIcon != null) return sheetIcon;
        TurretConfig tc = TurretConfig.Instance;
        switch (id)
        {
            case "stretch":
            case "capture_quest": return StatIcon(RunStat.ExpGain);
            case "pocket_money":
            case "cursed_gold": return StatIcon(RunStat.CoinDrop);
            case "grooming": return StatIcon(RunStat.MaxHealthFlat);
            case "base_repair":
            case "last_stand": return rc.tentSprite;
            case "engineer_cat":
            case "open_camp": return tc != null && tc.crossbow.attack != null && tc.crossbow.attack.Length > 0 ? tc.crossbow.attack[0] : null;   // 석궁 포탑
            case "elite_hunt":
            case "beast_rage": return StatIcon(RunStat.Damage);
            case "heavy_bag":
            case "boss_bounty": return rc.coinPouchIcon;
            case "nest_raid": return rc.bombIcon;
            case "rush_night": return StatIcon(RunStat.MoveSpeed);
            case "blood_pact": return StatIcon(RunStat.SkillPower);
            case "elite_march": return StatIcon(RunStat.WeaponSize);
        }
        return null;
    }

    private static Sprite StatIcon(RunStat stat)
    {
        StatCatalog cat = StatCatalog.Instance;
        StatCatalog.StatDef def = cat != null ? cat.Def(stat) : null;
        return def != null ? def.icon : null;
    }

    private static bool picking;                             // 고른 카드가 빛나는 중

    private static System.Collections.IEnumerator PickAfterGlow(Choice choice, GameObject cardObject)
    {
        yield return new WaitForSecondsRealtime(RunConfig.Instance.morningPickDelay);
        picking = false;
        Pick(choice, cardObject);
    }

    private static void Pick(Choice choice, GameObject cardObject)
    {
        if (!IsOpen)
            return;

        if (choice.tier == Tier.Hell)
        {
            usedHell.Add(choice.id);
            RunStats.AddLabel(choice.name, ModifierLife.Permanent);       // 능력치 창: 지옥 효과 (끝까지)
        }
        else if (choice.tier == Tier.Challenge)
        {
            // 능력치 창: 의뢰 줄 (목표 없는 카드는 '오늘')
            MorningQuest.Start(choice.quest != null ? choice.quest() : new MorningQuest.Quest { name = choice.name });
        }
        choice.apply();

        picksLeft--;
        cards.Remove(cardObject);
        Object.Destroy(cardObject);

        if (picksLeft <= 0 || cards.Count == 0)
        {
            Close();
        }
        else
        {
            RefreshHeader();
        }
    }
}
