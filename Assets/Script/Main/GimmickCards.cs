using System.Collections.Generic;
using UnityEngine;

// 레벨업 전투 기믹 카드 효과 (회피 반격 ~ 생명의 일격)
// 카드 레벨은 ExtraCards가 만든 카드(Item.level)에서 읽고, 수치는 GimmickCatalog
// 피해 쪽 효과는 발사체·범위 피해가 적에게 들어가기 직전에 ModifyHit, 들어간 뒤 AfterHit로 처리한다.
// 보스에게 들어가는 피해도 기존 TakeDamage(1회 상한 적용)를 그대로 거친다.
public static class GimmickCards
{
    public enum TargetKind { Mob, Elite, MiniBoss, Boss }

    private static GimmickCatalog Cat => GimmickCatalog.Instance;

    public static int Level(ItemData.ItemType type) => ExtraCards.Level(type);

    private static float Table(float[] table, int level) =>
        level <= 0 || table == null || table.Length == 0 ? 0f : table[Mathf.Min(level, table.Length) - 1];

    private static int Table(int[] table, int level) =>
        level <= 0 || table == null || table.Length == 0 ? 0 : table[Mathf.Min(level, table.Length) - 1];

    // 기믹 카드의 최대 단계
    public static int MaxLevel(ItemData.ItemType type)
    {
        GimmickCatalog c = Cat;
        switch (type)
        {
            case ItemData.ItemType.DodgeCounter: return c.dodgeCounterBonus.Length;
            case ItemData.ItemType.CounterInstinct: return c.counterInstinctSpeed.Length;
            case ItemData.ItemType.Focus: return c.focusPerStack.Length;
            case ItemData.ItemType.ChainLightning: return Mathf.Min(c.chainHitsPer.Length, c.chainTargets.Length);
            case ItemData.ItemType.KillExplosion: return c.explodeChance.Length;
            case ItemData.ItemType.HuntInstinct: return c.huntBonus.Length;
            case ItemData.ItemType.TwinWeapon: return Mathf.Min(c.twinProjectiles.Length, c.twinBlades.Length);
            case ItemData.ItemType.Shield: return c.shieldInterval.Length;
            case ItemData.ItemType.FrostStep: return c.frostSlow.Length;
            case ItemData.ItemType.Escape: return Mathf.Max(1, c.escapeMaxLevel);
            case ItemData.ItemType.LifeStrike: return Mathf.Min(c.lifeKillsPer.Length, c.lifeStrikeRatio.Length);
            case ItemData.ItemType.Launch: return Mathf.Min(c.launchDistance.Length, c.launchHits.Length);
            case ItemData.ItemType.TimeStop: return Mathf.Max(1, c.timeStopDuration.Length);
            default: return 1;
        }
    }

    public static bool IsGimmick(ItemData.ItemType type) => System.Array.IndexOf(GimmickCatalog.Order, type) >= 0;
    public static bool IsNewGimmick(ItemData.ItemType type) => type >= ItemData.ItemType.DodgeCounter;

    // 완성형 카드: 마지막 단계에서 규칙이 바뀌는 카드
    public static readonly ItemData.ItemType[] CompletionCards = { ItemData.ItemType.ChainLightning, ItemData.ItemType.KillExplosion, ItemData.ItemType.TimeStop };
    public static bool IsCompletionCard(ItemData.ItemType type) => System.Array.IndexOf(CompletionCards, type) >= 0;

    // 완성 효과가 지금 켜져 있는지 (마지막 단계 = 단계 배열 길이. 세탁 중!이면 Level이 0이라 꺼짐)
    public static bool CompletionActive(ItemData.ItemType type) => IsCompletionCard(type) && Level(type) >= MaxLevel(type);

    public static string CompletionName(ItemData.ItemType type)
    {
        switch (type)
        {
            case ItemData.ItemType.ChainLightning: return "벼락";
            case ItemData.ItemType.TimeStop: return Cat.timeStopCompleteName;
            default: return "연쇄 폭발";
        }
    }

    public static string CompletionText(ItemData.ItemType type)
    {
        switch (type)
        {
            case ItemData.ItemType.ChainLightning:
                return "연쇄 번개 " + Mathf.Max(1, Cat.thunderEvery) + "번마다\n체력이 가장 높은 적에게 벼락";
            case ItemData.ItemType.TimeStop:
                return "[" + RunConfig.Instance.useItemKey + "] 키로 직접 시간을 멈춥니다\n정지 " + Table(Cat.timeStopDuration, MaxLevel(type)).ToString("0.#") + "초, 쿨타임 " + Cat.timeStopCooldown.ToString("0.#") + "초\n대신 보관 소모품을 못 씁니다";
            default:
                return "처치하면 반드시 폭발,\n폭발로 죽은 적도 연달아 폭발";
        }
    }

    // 이번 판에 완성 팝업을 아직 안 띄운 완성 카드 하나 (없으면 false)
    private static readonly HashSet<ItemData.ItemType> announced = new HashSet<ItemData.ItemType>();
    public static bool TakeCompletion(out ItemData.ItemType type)
    {
        foreach (ItemData.ItemType t in CompletionCards)
        {
            type = t;
            if (ExtraCards.CardLevel(t) >= MaxLevel(t) && announced.Add(t)) return true;
        }
        type = default;
        return false;
    }

    public static Sprite Icon(ItemData.ItemType type)
    {
        int i = System.Array.IndexOf(GimmickCatalog.Order, type);
        Sprite[] icons = Cat.icons;
        return i >= 0 && icons != null && i < icons.Length ? icons[i] : null;
    }

    // ---------------------------------------------------------------
    // 상태 (한 판 동안). ExtraCards.CreateCards에서 초기화
    // ---------------------------------------------------------------
    private static float dodgeTime = -99f;
    private static readonly NextStrike lifeStrike = new NextStrike();    // 생명의 일격을 쓴 판정

    // 생명의 일격 판정: 준비된 뒤 처음 적중한 판정 1개
    // - 관통 투사체면 그 1발(같은 ShotId)이 맞힌 적 모두, 근접 무기·범위 공격이면 같은 순간 맞은 적 모두
    // - 한 번에 여러 발을 쏘면 처음 맞은 1발만
    private class NextStrike
    {
        private object source;
        private int shotId;
        private int frame = -1;

        public void Reset() { source = null; shotId = 0; frame = -1; }

        // 준비된 상태에서 첫 적중: 이 판정을 기억
        public void Take(object hitSource)
        {
            source = hitSource;
            shotId = hitSource is Bullet b ? b.ShotId : 0;
            frame = Time.frameCount;
        }

        // 이미 쓴 그 판정이 아직 이어지는지
        public bool Continues(object hitSource)
        {
            if (frame < 0)
                return false;
            if (hitSource != null && ReferenceEquals(hitSource, source) && hitSource is Bullet b)
            {
                bool melee = b.GetComponentInParent<Weapon>() != null || b.GetComponentInParent<MainWeaponController>() != null;
                if (melee) return frame == Time.frameCount;
                return b.ShotId == shotId && b.gameObject.activeInHierarchy;
            }
            return frame == Time.frameCount && (hitSource == null || ReferenceEquals(hitSource, source));
        }
    }
    private static float counterInstinctEnd;
    private static float lastHitTakenTime;
    private static int chainHits;
    private static float thunderReadyTime;        // 벼락 내부 쿨타임이 끝나는 때 (게임 시간)
    private static int thunderCount;              // 벼락까지 센 연쇄 번개 발동 수
    private static bool inGimmickDamage;          // 번개·폭발 피해 중 (다시 번개·폭발을 부르지 않게)
    private static bool lifeReady;
    private static float lifeNextReady;
    private static int lifeKills;
    private static float shieldReadyTime;
    private static bool shieldUp;
    private static float shieldInvincibleEnd;
    private static readonly HashSet<Enemy> slowed = new HashSet<Enemy>();

    // 테스트 모드 「전투 기믹 카드 초기화」: 얻은 기믹 카드를 모두 0단계로 되돌리고 진행 중이던 효과·횟수도 지움
    public static int ResetOwned()
    {
        int count = 0;
        if (LevelUp.instance != null)
        {
            foreach (Item item in LevelUp.instance.Items)
            {
                if (item == null || item.data == null || !IsGimmick(item.data.itemType) || item.level <= 0) continue;
                item.level = 0;
                count++;
            }
        }
        ResetRun();
        return count;
    }

    public static void ResetRun()
    {
        dodgeTime = -99f;
        lifeStrike.Reset();
        counterInstinctEnd = 0f;
        lastHitTakenTime = Time.time;
        chainHits = 0;
        thunderCount = 0;
        thunderReadyTime = 0f;
        blasts.Clear();
        blastFxEnds.Clear();
        announced.Clear();
        BlastCount = 0;
        ThunderCount = 0;
        BlastFxCount = 0;
        ThunderTarget = null;
        lastBlastSound = -99f;
        inGimmickDamage = false;
        lifeReady = false;
        lifeNextReady = 0f;
        lifeKills = 0;
        shieldReadyTime = 0f;
        shieldUp = false;
        shieldInvincibleEnd = 0f;
        slowed.Clear();
        LaunchedEnemy.ClearAll();
        RewindCard.ResetRun();
        TimeStop.ResetRun();
        GimmickRunner.Ensure();
    }

    // ---------------------------------------------------------------
    // 플레이어 쪽 배율 (PlayerBuff, DayNightCycle에서 읽음)
    // ---------------------------------------------------------------
    // 반격 본능: 우클릭 기술 후 공격속도
    public static float AttackSpeedScale =>
        Time.time < counterInstinctEnd ? 1f + Table(Cat.counterInstinctSpeed, Level(ItemData.ItemType.CounterInstinct)) : 1f;

    // 집중: 피격 없이 버틴 시간만큼 중첩
    public static int FocusStacks
    {
        get
        {
            if (Level(ItemData.ItemType.Focus) <= 0) return 0;
            return Mathf.Min(Cat.focusMaxStacks, Mathf.FloorToInt((Time.time - lastHitTakenTime) / Mathf.Max(0.1f, Cat.focusInterval)));
        }
    }

    public static float FocusBonus => FocusStacks * Table(Cat.focusPerStack, Level(ItemData.ItemType.Focus));

    // 항상 붙는 피해 증가의 합 (공격력 능력치 + 한계 돌파 + 음식 + 집중). 최종 = 기본 x (1 + 합)
    public static float IncreaseSum =>
        (RunStats.Get(RunStat.Damage) - 1f) +
        (ExtraCards.LastStandActive ? ExtraCards.LastStandBonus : 0f) +
        (ExtraCards.FoodActive ? RunConfig.Instance.foodDamage : 0f) +
        FocusBonus;

    // 이미 (1 + 합)이 곱해진 피해에 증가분을 더 합산 (곱하지 않고 더함): 기본 x (1 + 합 + extra)
    public static float AddIncrease(float damage, float extra)
    {
        if (extra == 0f) return damage;
        float sum = 1f + IncreaseSum;
        return sum <= 0.0001f ? damage : damage * (sum + extra) / sum;
    }

    private static float HuntBonus(TargetKind kind) =>
        kind == TargetKind.Elite || kind == TargetKind.MiniBoss ? Table(Cat.huntBonus, Level(ItemData.ItemType.HuntInstinct)) : 0f;

    // 각성 시너지 피해: 피해 증가만 (회피 반격·생명의 일격 소모 없음, 번개·폭발 없음)
    public static float SynergyDamage(float damage, TargetKind kind) => damage * (1f + IncreaseSum + HuntBonus(kind));

    // 처치 폭발 기준에서 뺄 생명의 일격 추가분 (바로 직전 ModifyHit에서 더한 값)
    private static float lastLifeBonus;

    // 생명의 일격: 처치 수로 오른 최대 체력 배율 (다른 체력 효과 적용 후 곱함)
    public static float MaxHealthScale
    {
        get
        {
            int per = Table(Cat.lifeKillsPer, Level(ItemData.ItemType.LifeStrike));
            if (per <= 0) return 1f;
            return 1f + Mathf.Min(Cat.lifeMaxHpCap, (lifeKills / per) * Cat.lifeMaxHpStep);
        }
    }

    public static bool LifeStrikeReady => lifeReady && Level(ItemData.ItemType.LifeStrike) > 0;
    public static bool CounterInstinctActive => Time.time < counterInstinctEnd;
    public static bool ShieldUp => shieldUp && Level(ItemData.ItemType.Shield) > 0;
    public static bool ShieldInvincible => Time.time < shieldInvincibleEnd;   // 보호막이 깨진 직후 (Player.IsInvincible)

    // ---------------------------------------------------------------
    // 알림 (Player, MainWeaponController에서 호출)
    // ---------------------------------------------------------------
    public static void OnDodge()
    {
        dodgeTime = Time.time;                           // 지속 중에 다시 구르면 남은 시간을 새로 채움
    }

    // 회피 반격 남은 시간 (구르기 시작부터 dodgeCounterWindow초, 카드가 없으면 0)
    public static float DodgeCounterRemaining =>
        Level(ItemData.ItemType.DodgeCounter) > 0 ? Mathf.Max(0f, dodgeTime + Cat.dodgeCounterWindow - Time.time) : 0f;
    public static bool DodgeCounterActive => DodgeCounterRemaining > 0f;
    // 지금 붙어 있는 회피 반격 피해 증가 (능력치 판 표시용)
    public static float DodgeCounterBonusNow => DodgeCounterActive ? Table(Cat.dodgeCounterBonus, Level(ItemData.ItemType.DodgeCounter)) : 0f;

    // 무기 5종의 우클릭 기술 (쌍검 백대시, 활 부채꼴, 헤비보우건 탄 변경, 대검 저스트 입력, 랜스 가드)
    public static void OnRightClickSkill()
    {
        if (Level(ItemData.ItemType.CounterInstinct) > 0)
        {
            counterInstinctEnd = Time.time + Cat.counterInstinctDuration;
            Transform p = GameManager.instance != null ? GameManager.instance.player.transform : null;
            if (p != null) SpriteFx.BoostSpark(p.position + Vector3.up * 0.4f, 1.6f);   // 발동 순간 금빛 반짝임 (지속 중에는 GimmickRunner가 오라 표시)
        }
    }

    // 보호막: 피해 1회를 막으면 true (Player.TryBlockHit, 말벌 접촉)
    public static bool TryShield()
    {
        if (!ShieldUp)
            return false;
        shieldUp = false;
        shieldInvincibleEnd = Time.time + Cat.shieldBreakInvincible;   // 닿아 있는 동안 매 프레임 들어오는 접촉 피해도 막히게
        shieldReadyTime = Time.time + Table(Cat.shieldInterval, Level(ItemData.ItemType.Shield));
        Transform p = GameManager.instance != null ? GameManager.instance.player.transform : null;
        if (p != null) SpriteFx.StarBurst(p.position, 1.2f);       // 막아 낸 순간 깨지는 빛
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Shield_Break);
        return true;
    }

    // ---------------------------------------------------------------
    // 피해 (Enemy, MiniBoss, BossPattern, CombatUtil에서 호출)
    // ---------------------------------------------------------------
    // 메인무기 확정 전 = 모든 공격, 확정 후 = 메인무기 공격(좌클릭·우클릭·무기 스킬)만
    private static bool Qualifies(bool mainAttack) => MainWeaponController.Current == null || mainAttack;

    // source: 이 피해를 낸 판정 (발사체 Bullet, 범위 공격 1회의 표식). 생명의 일격을 판정 1개에만 적용하는 데 씀
    public static float ModifyHit(float damage, bool mainAttack, TargetKind kind, object source = null)
    {
        if (inGimmickDamage || damage <= 0f)
            return damage;

        float extra = 0f;                                // 피해 증가 (합산)
        float bonus = 0f;                                // 생명의 일격 추가 피해 (증가 미적용)

        // 회피 반격: 구르기 시작부터 dodgeCounterWindow초 동안 모든 적중
        if (DodgeCounterActive && Qualifies(mainAttack))
        {
            extra += Table(Cat.dodgeCounterBonus, Level(ItemData.ItemType.DodgeCounter));
        }

        // 사냥 본능: 엘리트·중간보스 (메인 보스 제외)
        extra += HuntBonus(kind);

        // 생명의 일격: 준비된 뒤 처음 적중한 판정 1개
        // - 관통 투사체면 그 1발이 관통하며 맞힌 적 모두, 광역이면 그 1회에 맞은 적 모두
        // - 한 번에 여러 발을 쏘면 처음 맞은 1발만
        int ls = Level(ItemData.ItemType.LifeStrike);
        if (ls > 0 && Qualifies(mainAttack))
        {
            bool apply = false;
            if (lifeReady)
            {
                lifeReady = false;
                lifeStrike.Take(source);
                lifeNextReady = Time.time + Cat.lifeStrikeInterval;
                apply = true;
            }
            else
            {
                apply = lifeStrike.Continues(source);
            }
            if (apply)
            {
                bonus += GameManager.instance.maxHealth * Table(Cat.lifeStrikeRatio, ls);
            }
        }

        lastLifeBonus = bonus;
        return AddIncrease(damage, extra) + bonus;
    }

    // 연쇄 번개 적중 1회. 각성으로 탄이 바뀐 기본 공격(칼날 중량탄)도 직접 부름
    public static void CountChainHit(Vector3 position)
    {
        int cl = Level(ItemData.ItemType.ChainLightning);
        if (inGimmickDamage || cl <= 0)
            return;
        chainHits++;
        if (chainHits >= Mathf.Max(1, Table(Cat.chainHitsPer, cl)))
        {
            chainHits = 0;
            ChainLightning(position, Table(Cat.chainTargets, cl));
        }
    }

    // 피해가 들어간 뒤: 연쇄 번개 적중 수, 날려 보내기, 처치 폭발
    // maxHealth: 맞은 적의 최대 체력 (처치 폭발 완성 피해 기준. 처치 폭발이 없는 보스·둥지는 0)
    // mob: 맞은 일반·엘리트 몬스터 (죽었으면 날려 보내기). 중간보스·둥지·최종 보스는 넣지 않음
    public static void AfterHit(Vector3 position, float damage, bool killed, float maxHealth, Enemy mob = null)
    {
        float lifeBonus = lastLifeBonus;                 // 처치 폭발 기준에서 생명의 일격 추가분은 뺌
        lastLifeBonus = 0f;
        if (inGimmickDamage)
            return;

        TimeStop.Tag(TimeStop.After.Player, damage - lifeBonus);   // 시간 정지로 쌓은 타격이면, 풀릴 때 이 타격으로 쓰러진 경우의 처치 효과
        CountChainHit(position);

        if (!killed)
            return;
        LaunchedEnemy.TryLaunch(mob);
        KillBlast(position, damage - lifeBonus, maxHealth);
    }

    // 시간 정지가 풀리며 쌓인 타격으로 쓰러진 적의 처치 효과 (맞힌 순간에 정해 둔 종류대로 한 번)
    public static void AfterStoredKill(TimeStop.After after, Vector3 position, float damage, float maxHealth, Enemy mob)
    {
        switch (after)
        {
            case TimeStop.After.Player:
                LaunchedEnemy.TryLaunch(mob);
                KillBlast(position, damage, maxHealth);
                break;
            case TimeStop.After.Launched:
                KillBlast(position, damage, maxHealth);
                break;
            case TimeStop.After.Lightning:
                if (CompletionActive(ItemData.ItemType.KillExplosion)) AddChainBlast(position, maxHealth, 0);
                break;
            case TimeStop.After.LaunchOnly:
                LaunchedEnemy.TryLaunch(mob);
                break;
        }
    }

    // 처치 폭발 판정 1회 (플레이어 공격·날아온 적에 맞아 죽은 적)
    private static void KillBlast(Vector3 position, float damage, float maxHealth)
    {
        if (CompletionActive(ItemData.ItemType.KillExplosion))
        {
            AddChainBlast(position, maxHealth, 0);
            return;
        }
        int ke = Level(ItemData.ItemType.KillExplosion);
        if (ke > 0 && Random.value < Table(Cat.explodeChance, ke))
        {
            blasts.Add(new Blast { position = position, damage = Mathf.Max(0f, damage) * Cat.explodeDamageMul, time = Time.time });
        }
    }

    // ---------------------------------------------------------------
    // 처치 폭발 대기열
    // - 적이 아니라 위치·피해·연쇄 번호만 저장 (풀에서 다시 나온 적과 상관없음)
    // - 죽은 적은 피해를 받지 않아 한 마리에 한 번만 들어오고, 연쇄 번호가 explodeMaxChain을 넘으면 넣지 않아 반드시 끝남
    // ---------------------------------------------------------------
    private struct Blast
    {
        public Vector3 position;
        public float damage;
        public float time;                               // 터질 시각 (게임 시간)
        public int depth;                                // 0 = 처음 폭발, 1부터 연쇄
        public bool chain;                               // 완성: 이 폭발로 죽은 적도 폭발
    }

    private static readonly List<Blast> blasts = new List<Blast>();
    private static readonly List<float> blastFxEnds = new List<float>();   // 보이는 폭발 이펙트가 끝나는 시각
    private static float lastBlastSound = -99f;

    // 폭발로 죽은 적의 다음 폭발. 연쇄 번호마다 따로 (시간 정지로 쌓아 둔 폭발 피해도 자기 번호를 기억하게)
    private static readonly List<System.Action<Vector3, float>> blastKills = new List<System.Action<Vector3, float>>();
    private static System.Action<Vector3, float> OnBlastKill(int depth)
    {
        while (blastKills.Count <= depth)
        {
            int next = blastKills.Count + 1;
            blastKills.Add((position, maxHealth) => AddChainBlast(position, maxHealth, next));
        }
        return blastKills[depth];
    }

    // 확인용: 이번 판에 터진 폭발 수, 벼락 수
    public static int BlastCount { get; private set; }
    public static int ThunderCount { get; private set; }
    public static int BlastFxCount { get; private set; }        // 그중 그림이 나온 폭발 수
    public static Component ThunderTarget { get; private set; } // 마지막 벼락의 대상

    private static void AddChainBlast(Vector3 position, float maxHealth, int depth)
    {
        GimmickCatalog c = Cat;
        if (depth > c.explodeMaxChain)
            return;
        blasts.Add(new Blast
        {
            position = position,
            damage = Mathf.Min(maxHealth * c.explodeHpRatio, c.explodeDamageCap),
            time = Time.time + (depth > 0 ? c.explodeChainDelay : 0f),
            depth = depth,
            chain = true,
        });
    }

    private static void UpdateBlasts()
    {
        if (blasts.Count == 0)
            return;
        if (Level(ItemData.ItemType.KillExplosion) <= 0)
        {
            blasts.Clear();                              // 세탁 중!: 남은 폭발도 멈춤
            return;
        }
        int left = Mathf.Max(1, Cat.explodePerFrameMax);
        for (int i = 0; i < blasts.Count && left > 0;)
        {
            if (blasts[i].time > Time.time)
            {
                i++;
                continue;
            }
            Blast b = blasts[i];
            blasts.RemoveAt(i);
            left--;
            Explode(b);
        }
    }

    private static void Explode(Blast b)
    {
        GimmickCatalog c = Cat;
        BlastCount++;
        blastFxEnds.RemoveAll(end => end <= Time.time);
        // 모든 폭발 자리에 그림이 나옴. 한꺼번에 많이 터질 때만 넘치는 수를 불꽃만 있는 그림으로
        bool full = blastFxEnds.Count < c.explodeFxMax;
        if (full) blastFxEnds.Add(Time.time + SpriteFx.ExplosionTime);
        if (SpriteFx.Explosion(b.position, c.explodeRadius * 1.4f, full)) BlastFxCount++;
        if (Time.unscaledTime - lastBlastSound >= c.explodeSoundInterval && AudioManager.instance != null)
        {
            lastBlastSound = Time.unscaledTime;
            AudioManager.instance.PlayClip(RunConfig.Instance.bombSound, c.explodeSoundVolume);
        }
        inGimmickDamage = true;
        CombatUtil.DamageInCircle(b.position, c.explodeRadius, b.damage, false, false, c.knockExplosion, b.chain ? OnBlastKill(b.depth) : null, b.depth > 0);
        inGimmickDamage = false;
    }

    public static void OnEnemyKilled()
    {
        if (Level(ItemData.ItemType.LifeStrike) > 0)
        {
            lifeKills++;
        }
    }

    // 메인무기 기준 피해 (메인무기가 없으면 가장 강한 보유 무기)
    private static float MainBaseDamage()
    {
        MainWeaponController main = MainWeaponController.Current;
        if (main != null && main.MainWeapon != null)
            return main.MainWeapon.BaseDamage;
        float best = 0f;
        foreach (Weapon w in GameManager.instance.player.GetComponentsInChildren<Weapon>())
        {
            best = Mathf.Max(best, w.BaseDamage);
        }
        return best;
    }

    private static void ChainLightning(Vector3 from, int targets)
    {
        float damage = MainBaseDamage() * Cat.lightningDamageMul * PlayerBuff.Damage;
        if (damage <= 0f || targets <= 0)
            return;

        HashSet<Object> done = new HashSet<Object>();
        Vector3 current = from;
        inGimmickDamage = true;
        for (int i = 0; i < targets; i++)
        {
            Component next = Nearest(current, Cat.chainRadius, done);
            if (next == null)
                break;
            done.Add(next);
            Vector3 to = next.transform.position;
            LightningFx(current, to, Cat.lightningWidth);
            LightningHit(next, damage);
            current = to;
        }
        inGimmickDamage = false;
        if (done.Count > 0) AudioManager.instance.PlaySfx(AudioManager.Sfx.Chain_Lightning);

        // 완성: thunderEvery번 발동할 때마다 벼락 (화면에 적이 없으면 횟수를 유지하고 다음 번개 때 다시 찾음)
        // 내부 쿨타임 중에는 떨어지지 않고 1번만 보관했다가, 끝난 뒤 첫 번개 때 떨어짐
        if (CompletionActive(ItemData.ItemType.ChainLightning))
        {
            int every = Mathf.Max(1, Cat.thunderEvery);
            thunderCount = Mathf.Min(thunderCount + 1, every);
            if (thunderCount >= every && Time.time >= thunderReadyTime && Thunder())
            {
                thunderReadyTime = Time.time + Cat.thunderCooldown;
                thunderCount = 0;
            }
        }
    }

    // 번개·벼락 피해 1회. 사냥 본능은 합산, 처치 폭발이 완성이면 죽은 적도 폭발 (둥지·최종 보스 제외)
    private static void LightningHit(Component target, float damage)
    {
        Vector3 position = target.transform.position;
        if (target is Enemy e)
        {
            e.TakeDamage(AddIncrease(damage, HuntBonus(e.HuntKind)));
            TimeStop.Tag(TimeStop.After.Lightning);
            if (!e.IsAlive && CompletionActive(ItemData.ItemType.KillExplosion)) AddChainBlast(position, e.maxHealth, 0);
        }
        else if (target is MiniBoss m)
        {
            m.TakeDamage(AddIncrease(damage, HuntBonus(TargetKind.MiniBoss)));
            TimeStop.Tag(TimeStop.After.Lightning);
            if (!m.IsLive && CompletionActive(ItemData.ItemType.KillExplosion)) AddChainBlast(position, m.MaxHealth, 0);
        }
        else if (target is ColonyNest n) n.TakeDamage(damage);
        else if (target is BossPattern b) b.TakeDamage(damage);
    }

    // 날려 보내기: 날아온 적(LaunchedEnemy)에 부딪힌 적 1명의 피해. 사냥 본능만 합산 (회피 반격·생명의 일격·연쇄 번개 적중 수 없음)
    // 일반·엘리트는 날아가던 방향으로 넉백 1회, 중간보스·대장·둥지·최종 보스는 피해만. 흔들림·히트스톱 없음
    internal static void LaunchHit(Component target, Vector2 direction)
    {
        float damage = MainBaseDamage() * Cat.launchDamageMul * PlayerBuff.Damage;
        if (damage <= 0f)
            return;
        Vector3 position = target.transform.position;
        bool wasMuted = HitFeedback.Muted;
        HitFeedback.Muted = true;
        if (target is Enemy e)
        {
            damage = AddIncrease(damage, HuntBonus(e.HuntKind));
            e.TakeDamage(damage, 1f, direction);
            TimeStop.Tag(TimeStop.After.Launched, damage);
            if (!e.IsAlive) KillBlast(position, damage, e.maxHealth);
        }
        else if (target is MiniBoss m)
        {
            damage = AddIncrease(damage, HuntBonus(TargetKind.MiniBoss));
            m.TakeDamage(damage);
            TimeStop.Tag(TimeStop.After.Launched, damage);
            if (!m.IsLive) KillBlast(position, damage, m.MaxHealth);
        }
        else if (target is ColonyNest n) n.TakeDamage(damage);
        else if (target is BossPattern b) b.TakeDamage(damage);
        HitFeedback.Muted = wasMuted;
    }

    private static float CurrentHealth(Component target)
    {
        if (target is Enemy e) return e.health;
        if (target is MiniBoss m) return m.Health;
        if (target is ColonyNest n) return n.Health;
        return target is BossPattern b ? b.currentHp : 0f;
    }

    // 벼락: 화면 안에서 현재 체력이 가장 높은 적의 자리에 떨어져 thunderRadius 안 모두에게 피해. 떨어졌으면 true
    private static bool Thunder()
    {
        GimmickCatalog c = Cat;
        Rect screen = SynergyAwakening.ScreenRect();
        Component target = null;
        float best = 0f;
        foreach (Collider2D col in Physics2D.OverlapAreaAll(screen.min, screen.max))
        {
            Component found = LiveTarget(col);
            if (found == null) continue;
            float health = CurrentHealth(found);
            if (health > best)
            {
                best = health;
                target = found;
            }
        }
        if (target == null)
            return false;

        Vector3 position = target.transform.position;
        float damage = MainBaseDamage() * c.thunderDamageMul * PlayerBuff.Damage;
        ThunderCount++;
        ThunderTarget = target;
        float top = Mathf.Max(screen.yMax, position.y + 1f) + 0.5f;
        LightningFx(new Vector3(position.x, top, position.z), position, c.lightningWidth * c.thunderWidthMul);
        SpriteFx.ThunderStrike(position, top, c.thunderBoltWidth, c.thunderImpactSize);
        SynergyAwakening.ScreenFlash(c.thunderFlashTime, c.thunderFlash);
        HitFeedback.Shake(c.thunderShake);                      // 히트스톱 없음
        if (AudioManager.instance != null)
            AudioManager.instance.PlayClip(c.thunderSound != null ? c.thunderSound : RunConfig.Instance.bombSound, c.thunderSoundVolume);

        HashSet<Component> struck = new HashSet<Component> { target };
        foreach (Collider2D col in Physics2D.OverlapCircleAll(position, c.thunderRadius))
        {
            Component found = LiveTarget(col);
            if (found != null) struck.Add(found);
        }
        inGimmickDamage = true;
        foreach (Component hit in struck) LightningHit(hit, damage);
        inGimmickDamage = false;
        return true;
    }

    // 번개 줄기 (lightning_effect를 두 점 사이에 늘려 재생하고 lightningLifetime 뒤 삭제)
    private static void LightningFx(Vector3 from, Vector3 to, float width)
    {
        GimmickCatalog c = Cat;
        Sprite[] frames = c.lightningFrames;
        if (frames == null || frames.Length == 0)
            return;
        Vector3 d = to - from;
        float length = Mathf.Max(0.3f, d.magnitude);
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        float life = Mathf.Max(0.05f, c.lightningLifetime);
        GameObject fx = SpriteFx.Stretched(frames, (from + to) * 0.5f, length, width, angle, frames.Length / life, 0f, 6, false);
        if (fx != null)
        {
            Object.Destroy(fx.transform.parent != null ? fx.transform.parent.gameObject : fx, life);
        }
    }

    // 충돌체의 살아 있는 적 (몬스터, 중간보스, 군락 둥지, 최종 보스). 없으면 null
    internal static Component LiveTarget(Collider2D col)
    {
        Enemy e = col.GetComponentInParent<Enemy>();
        if (e != null && e.IsAlive) return e;
        MiniBoss m = col.GetComponentInParent<MiniBoss>();
        if (m != null && m.IsLive) return m;
        ColonyNest n = col.GetComponentInParent<ColonyNest>();   // 군락 둥지도 연쇄 번개 대상
        if (n != null && n.IsLive) return n;
        BossPattern b = col.GetComponentInParent<BossPattern>();
        return b != null && b.isBossLive ? b : null;
    }

    private static Component Nearest(Vector3 center, float radius, HashSet<Object> exclude)
    {
        Component best = null;
        float bestDist = float.MaxValue;
        foreach (Collider2D col in Physics2D.OverlapCircleAll(center, radius))
        {
            Component c = LiveTarget(col);
            if (c == null || exclude.Contains(c)) continue;
            float d = (c.transform.position - center).sqrMagnitude;
            if (d > 0.0001f && d < bestDist)
            {
                bestDist = d;
                best = c;
            }
        }
        return best;
    }

    // ---------------------------------------------------------------
    // 냉기 발자국 (Enemy 이동에서 읽음)
    // ---------------------------------------------------------------
    public static float EnemySpeedScale(Enemy enemy)
    {
        return slowed.Contains(enemy) ? 1f - Table(Cat.frostSlow, Level(ItemData.ItemType.FrostStep)) : 1f;
    }

    // ---------------------------------------------------------------
    // 매 프레임 (GimmickRunner)
    // ---------------------------------------------------------------
    private static float lastHealth = -1f;
    private static float lastMaxHealth = -1f;

    internal static void Tick(GimmickRunner runner)
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.player == null)
            return;
        GimmickCatalog c = Cat;
        if (gm.isLive) UpdateBlasts();                   // 일시정지·레벨업 중에는 멈춤

        // 피격 감지 (최대 체력 변화가 아닌 체력 감소) → 집중 초기화
        if (lastHealth >= 0f && gm.health < lastHealth - 0.0001f && Mathf.Approximately(gm.maxHealth, lastMaxHealth))
        {
            lastHitTakenTime = Time.time;
        }

        lastHealth = gm.health;
        lastMaxHealth = gm.maxHealth;

        // 보호막 충전
        int sh = Level(ItemData.ItemType.Shield);
        if (sh > 0 && !shieldUp && Time.time >= shieldReadyTime)
        {
            shieldUp = true;
        }

        // 생명의 일격 준비
        if (Level(ItemData.ItemType.LifeStrike) > 0 && !lifeReady && Time.time >= lifeNextReady)
        {
            lifeReady = true;
        }

        // 냉기 발자국 대상 (일반·엘리트 몬스터만)
        slowed.Clear();
        if (Level(ItemData.ItemType.FrostStep) > 0 && gm.isLive)
        {
            foreach (Collider2D col in Physics2D.OverlapCircleAll(gm.player.transform.position, c.frostRadius))
            {
                Enemy e = col.GetComponentInParent<Enemy>();
                if (e != null && e.IsAlive) slowed.Add(e);
            }
        }
        runner.UpdateVisuals(slowed);
    }

    // 되감기: 체력을 되돌려도 쓰러뜨린 공격은 피격으로 셈 (집중 중첩 초기화)
    internal static void OnRewind()
    {
        lastHitTakenTime = Time.time;
        lastHealth = -1f;
    }

    internal static void OnPlayerHealthReset()
    {
        lastHealth = -1f;
    }
}
