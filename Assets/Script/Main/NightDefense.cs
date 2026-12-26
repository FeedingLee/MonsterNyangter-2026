using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 밤 디펜스 (DayNightCycle이 붙임)
// - 밤 동안 숲 스폰 지점(웨이브 경로 시작)에서 그날의 몬스터를 계속 소환, 경로를 따라 입구로만 이동
// - 입구에 닿으면 기지 체력 -1 (보상 없이 사라짐), 기지 체력 0이면 게임 오버
// - 밤이 끝나면 길 위 밤 몬스터는 보상 없이 사라짐
// - 귀환 준비 중: 화면 위 경고 문구, 기지가 화면 밖이면 가장자리 방향 표시, 기지 쪽으로 움직이면 이동속도 증가
public class NightDefense : MonoBehaviour
{
    public static NightDefense Instance { get; private set; }

    public int BaseHp { get; private set; }
    public int DamageHits { get; private set; }               // 이번 판 기지 피해 횟수 (질주하는 밤 의뢰: 오늘 밤 피해 0 판정)
    // 기지 최대 체력 (아침 선택지 배수진: 영구 x0.5)
    public int BaseMaxHp => FixedBaseMaxHp > 0 ? FixedBaseMaxHp : Mathf.Max(1, Mathf.RoundToInt(RunConfig.Instance.baseMaxHp * RunStats.Get(RunStat.BaseMaxHp)));
    public static int FixedBaseMaxHp { get; set; }           // 아침 선택지 배수진: 기지 최대 체력 고정값 (0 = 없음, 새 판에 MorningChoice.ResetRun이 0으로)

    // 아침 선택지 기지 수리: 최대치를 넘지 않게 회복
    public void Repair(int amount)
    {
        BaseHp = Mathf.Min(BaseMaxHp, BaseHp + Mathf.Max(0, amount));
    }

    // 최대 체력이 줄면 현재 체력을 새 최대치로 맞춤
    public void ClampBaseHp()
    {
        BaseHp = Mathf.Min(BaseHp, BaseMaxHp);
    }
    public static int NightCount => Instance != null ? Instance.alive.Count : 0;
    // 지금 길 위의 밤 웨이브 몬스터 (포탑 조준용, 읽기만)
    public static IEnumerable<Enemy> NightEnemies => Instance != null ? (IEnumerable<Enemy>)Instance.alive : System.Array.Empty<Enemy>();

    private readonly HashSet<Enemy> alive = new HashSet<Enemy>();
    private RunConfig config;
    private GameManager gm;
    private float spawnTimer;
    private bool warnedNoPath;

    // UI
    private GameObject barRoot;
    private Image panelHitFlash;
    private float panelHitAt = -10f;
    private bool lowWarned;                                  // 이번 판에 기지 체력 경고음을 냈는지
    private Image barFill;
    private RectTransform barTrail, barShine, barShade;      // 방금 깎인 자국, 채움 윗줄 빛·아랫줄 그늘
    private float barTrailK;                                 // 자국 끝 비율
    private float barWidth;                                  // 기지 체력 게이지 안쪽 너비 (판 너비에서 계산)
    private Text barLabel;
    private Text prepText;
    private EdgeMarker baseMarker;           // 기지 방향 표시 (군락·중간보스와 같은 모양)
    private RectTransform canvasRect;

    private void Awake()
    {
        Instance = this;
        config = RunConfig.Instance;
        gm = GetComponent<GameManager>();
        BaseHp = config.baseMaxHp;
        BuildUi();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 새 판 시작 (DayNightCycle.StartRun)
    public void ResetRun()
    {
        BaseHp = BaseMaxHp;                                  // 배수진 고정값이 이미 있으면 그 값으로
        DamageHits = 0;
        lowWarned = false;
        spawnTimer = 0f;
        ClearNight();
    }

    private void LateUpdate()
    {
        UpdateReturnBuffIcon();
    }

    // ---------------------------------------------------------------
    // 귀환 버프 표시: 귀환 준비 중 기지 쪽으로 달려 이동속도 버프가 붙는 동안 체력바(탄창 게이지 있으면 그 아래)에 달리기 아이콘
    // ---------------------------------------------------------------
    private RectTransform hpBarRect;
    private Image returnBuffIcon;

    private void UpdateReturnBuffIcon()
    {
        Player p = gm != null ? gm.player : null;
        DayNightCycle dn = DayNightCycle.Instance;
        if (hpBarRect == null && p != null)
        {
            foreach (Slider slider in FindObjectsOfType<Slider>())
                if (slider.name == "Health Slider") { hpBarRect = (RectTransform)slider.transform; break; }
        }
        if (hpBarRect == null || hpBarRect.parent == null)
            return;
        if (returnBuffIcon == null)
        {
            returnBuffIcon = RunUI.Icon("Return Buff Icon", hpBarRect.parent, config.returnBuffIcon, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * config.returnBuffIconSize);
            returnBuffIcon.preserveAspect = true;
            returnBuffIcon.raycastTarget = false;
        }
        bool on = config.returnBuffIcon != null && p != null && dn != null && dn.InReturnPrep && gm.isLive && hpBarRect.gameObject.activeInHierarchy
            && ReturnSpeedScale(p.inputVec, p.transform.position) > 1f;
        if (returnBuffIcon.gameObject.activeSelf != on) returnBuffIcon.gameObject.SetActive(on);
        if (!on) return;

        // 체력바는 플레이어 자식 월드 캔버스(Follow)에 있음 → 체력바 아래 끝과 탄창 게이지 아래 끝(월드) 중 더 아래, 부모(Health) 좌표로
        Transform holder = hpBarRect.parent;
        float bottom = hpBarRect.localPosition.y + hpBarRect.rect.yMin;
        Transform gauge = p.transform.Find("Main Weapon Gauge");
        if (gauge != null && gauge.gameObject.activeInHierarchy)
        {
            float minY = float.MaxValue;
            foreach (SpriteRenderer r in gauge.GetComponentsInChildren<SpriteRenderer>())
                if (r.enabled && r.sprite != null) minY = Mathf.Min(minY, r.bounds.min.y);
            if (minY < float.MaxValue)
                bottom = Mathf.Min(bottom, holder.InverseTransformPoint(new Vector3(holder.position.x, minY, holder.position.z)).y);
        }
        // 크기·간격은 1080p 화면 픽셀 기준 → 월드 → 부모 좌표
        Camera cam = Camera.main;
        float worldPerPx = cam != null && cam.orthographic ? 2f * cam.orthographicSize / 1080f : 0.02f;
        float k = worldPerPx / Mathf.Max(0.0001f, holder.lossyScale.y);
        float size = config.returnBuffIconSize * k;
        returnBuffIcon.rectTransform.sizeDelta = new Vector2(size, size);
        returnBuffIcon.rectTransform.localPosition = new Vector3(0f, bottom - config.returnBuffIconGap * k - size * 0.5f, 0f);
    }

    private void Update()
    {
        UpdateUi();
        UpdateGateShake();
        // 밤 시작 판정은 낮/밤 전환만 봄 (예전에는 '게임 진행 중'도 함께 봐서 레벨업 등 일시정지가 끝날 때마다 밤이 새로 시작된 것으로 처리
        // → 대장 일정이 처음부터 다시 잡혀 추가로 나오고 늦게 나와 새벽까지 못 오던 원인)
        bool nightPhase = DayNightCycle.IsNight;
        if (nightPhase && !wasNight) BeginNightWaves();
        wasNight = nightPhase;
        if (!nightPhase || gm == null || !gm.isLive)
            return;

        int day = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1;
        UpdateBossUnits(day);
        UpdateSpawnPhase(day);
        if (!TimeStop.Active) FeintNight.Tick(Time.deltaTime);                     // 지옥 양동 작전: 시야 밖 추격 몬스터
    }

    // ---------------------------------------------------------------
    // 스폰 단계 변주 (잔잔·보통·러시): 간격 = 밤별 기존 간격 x 배율, 밤별 총 수·스폰 시간 범위는 예전과 같게
    // ---------------------------------------------------------------
    public enum SpawnPhase { Calm, Normal, Rush }
    public SpawnPhase Phase { get; private set; }
    private float phaseLeft, noRushUntil;
    private int spawnTotal, spawnedCount;
    public int SpawnTotal => spawnTotal;
    public int SpawnedCount => spawnedCount;

    private void BeginNightWaves()
    {
        PlanBossUnits();
        int day = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1;
        float interval = Mathf.Max(0.05f, Pick(config.nightSpawnInterval, day, 1f));
        spawnTotal = Mathf.FloorToInt(config.nightDuration / interval + 0.0001f);   // 예전과 같은 총 수 (밤 내내 interval마다)
        spawnedCount = 0;
        spawnTimer = 0f;
        noRushUntil = 0f;
        SetPhase(SpawnPhase.Normal);                          // 첫 단계는 보통
        FeintNight.BeginNight();
    }

    private void SetPhase(SpawnPhase p)
    {
        Phase = p;
        Vector2 range = p == SpawnPhase.Calm ? config.phaseCalmTime : p == SpawnPhase.Rush ? config.phaseRushTime : config.phaseNormalTime;
        phaseLeft = Random.Range(range.x, Mathf.Max(range.x, range.y));
    }

    private float PhaseMul(SpawnPhase p) => p == SpawnPhase.Calm ? config.phaseIntervalMul.x : p == SpawnPhase.Rush ? config.phaseIntervalMul.z : config.phaseIntervalMul.y;

    private void UpdateSpawnPhase(int day)
    {
        if (spawnedCount >= spawnTotal)
            return;                                          // 총 수를 다 내보냄
        float interval = Mathf.Max(0.05f, Pick(config.nightSpawnInterval, day, 1f));
        int remaining = spawnTotal - spawnedCount;
        float timeLeft = Mathf.Max(0f, config.nightDuration - nightElapsed);
        bool mustRush = remaining > timeLeft / Mathf.Max(0.01f, interval * config.phaseIntervalMul.z);   // 남은 수를 러시로만 겨우 낼 수 있음 → 러시 고정

        phaseLeft -= TimeStop.Mob.deltaTime;
        if (mustRush && Phase != SpawnPhase.Rush) SetPhase(SpawnPhase.Rush);
        else if (!mustRush && phaseLeft <= 0f) SetPhase(NextPhase(interval));

        spawnTimer += TimeStop.Mob.deltaTime;
        if (spawnTimer >= interval * PhaseMul(Phase))
        {
            spawnTimer = 0f;
            spawnedCount++;
            SpawnNightMonster(day);
            for (int i = 1; i < Mathf.RoundToInt(TestMode.SpawnScale); i++) SpawnNightMonster(day);   // 테스트 모드 스폰 배율 (밤 총 수 계산에는 넣지 않음)
        }
    }

    private SpawnPhase NextPhase(float interval)
    {
        bool rushOk = Phase != SpawnPhase.Rush && nightElapsed >= noRushUntil;   // 러시 연속 금지, 대장 직후 금지
        float expected = nightElapsed / interval;             // 예전 방식이라면 지금까지 낸 수
        if (spawnedCount - expected > config.phasePaceSlack) return SpawnPhase.Calm;   // 많이 앞섬 → 잔잔 (밤 끝까지 이어지게)
        float wc = config.phaseWeight.x, wn = config.phaseWeight.y, wr = rushOk ? config.phaseWeight.z : 0f;
        float r = Random.value * Mathf.Max(0.0001f, wc + wn + wr);
        if (r < wc) return SpawnPhase.Calm;
        if (r < wc + wn) return SpawnPhase.Normal;
        return SpawnPhase.Rush;
    }

    // 기본 속도: 세 종류 비율로 가중 평균한 이동 시간이 travel이 되도록
    // 일반 L/(b(1+u)) 평균, 돌격 L/(w b) - 돌진시간 x (돌진배율/w - 1), 굼벵이 L/(s b)
    private float BaseNightSpeed(float pathLength, float travel)
    {
        Vector3 r = config.speedTypeRate;
        float sum = Mathf.Max(0.0001f, r.x + r.y + r.z);
        float pn = r.x / sum, pc = r.y / sum, ps = r.z / sum;
        float j = Mathf.Clamp(config.normalSpeedJitter, 0f, 0.9f);
        float jitterAvg = j > 0.0001f ? Mathf.Log((1f + j) / (1f - j)) / (2f * j) : 1f;
        float w = Mathf.Max(0.05f, config.chargerWalkMul);
        float a = pn * jitterAvg + pc / w + ps / Mathf.Max(0.05f, config.slowpokeMul);
        float dashGain = pc * config.chargerDashTime * (config.chargerDashMul / w - 1f);
        return pathLength * a / Mathf.Max(0.1f, travel + dashGain);
    }

    private static float Pick(float[] values, int day, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        return values[Mathf.Clamp(day - 1, 0, values.Length - 1)];
    }

    // ---------------------------------------------------------------
    // 대장 몬스터: 밤마다 정해진 수를 구간 안 무작위 시점에 (밤 시작부터, 타이머 정지 구간 제외)
    // ---------------------------------------------------------------
    private bool wasNight;
    private float nightElapsed;
    private readonly List<float> bossTimes = new List<float>();
    private float bossNoticeUntil;
    private Text bossNotice;
    private RectTransform bossNoticeRoot;
    private Image bossNoticeIcon;

    public string BossScheduleText
    {
        get
        {
            if (!DayNightCycle.IsNight) return "대장: 밤 아님";
            string s = "단계 " + (Phase == SpawnPhase.Calm ? "잔잔" : Phase == SpawnPhase.Rush ? "러시" : "보통") + " 스폰 " + spawnedCount + "/" + spawnTotal
                + " | 대장 남은 " + bossTimes.Count + " (" + nightElapsed.ToString("0") + "초, 마감 " + BossDeadline.ToString("0") + ")";
            foreach (float t in bossTimes) s += " " + t.ToString("0.0");
            return s;
        }
    }

    // 대장 스폰 마감 = 밤 길이 - 대장 이동 시간 x bossArrivalMargin (질주하는 밤 등 이동 시간이 바뀌면 그때 값으로 다시 계산)
    public float BossDeadline => Mathf.Max(0f, config.nightDuration
        - config.nightTravelTime * RunStats.Get(RunStat.NightTravelTime) * config.bossUnitTravelMul * config.bossArrivalMargin);

    private float BossTime(Vector2 w)
    {
        float deadline = BossDeadline;
        float end = Mathf.Min(Mathf.Max(w.x, w.y), deadline);   // 구간 끝은 마감을 넘지 않음
        float start = Mathf.Min(w.x, end);
        return Random.Range(start, end);
    }

    private void PlanBossUnits()
    {
        bossTimes.Clear();
        nightElapsed = 0f;
        int day = DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1;
        NightBossPlan[] plans = config.bossUnitPlans;
        if (plans != null && plans.Length > 0)
        {
            NightBossPlan plan = plans[Mathf.Clamp(day - 1, 0, plans.Length - 1)];
            if (plan != null && plan.windows != null)
                foreach (Vector2 w in plan.windows) bossTimes.Add(BossTime(w));
        }
        int extra = Mathf.RoundToInt(RunStats.Get(RunStat.NightBossExtra));   // 피의 계약: 밤마다 +1
        for (int i = 0; i < extra; i++) bossTimes.Add(BossTime(config.bossUnitExtraWindow));
        bossTimes.Sort();
    }

    private void UpdateBossUnits(int day)
    {
        nightElapsed += TimeStop.Mob.deltaTime;
        float deadline = BossDeadline;
        while (bossTimes.Count > 0 && (nightElapsed >= bossTimes[0] || nightElapsed >= deadline))   // 마감이 지나면 남은 대장 즉시
        {
            bossTimes.RemoveAt(0);
            SpawnBossUnit(day);
        }
    }

    // 테스트 모드 '대장 몬스터 즉시 소환'
    public void SpawnBossUnitNow()
    {
        if (!DayNightCycle.IsNight) return;
        SpawnBossUnit(DayNightCycle.Instance != null ? DayNightCycle.Instance.DayCount : 1);
    }

    private void SpawnBossUnit(int day)
    {
        Enemy e = SpawnNightMonster(day, true);
        if (e == null) return;
        if (config.bossUnitSound != null && AudioManager.instance != null) AudioManager.instance.PlayClip(config.bossUnitSound);
        bossNoticeUntil = Time.unscaledTime + config.bossUnitTextTime;
        noRushUntil = nightElapsed + config.noRushAfterBoss;  // 대장 직후 러시 금지, 러시 중이면 보통으로
        if (Phase == SpawnPhase.Rush) SetPhase(SpawnPhase.Normal);
    }

    // 밤 웨이브 일반 몬스터 최종 체력 = nightHp x (1 + 증가 합: 피의 계약, 군락 미처치 페널티)
    public float NightMonsterHealth(int day)
    {
        float hp = config.nightHp != null && config.nightHp.Length > 0 ? config.nightHp[Mathf.Clamp(day - 1, 0, config.nightHp.Length - 1)] : 10f;
        return hp * (1f + RunStats.Get(RunStat.NightHpAdd));
    }

    // 그날의 몬스터 하나를 경로 시작점에 소환 (boss = 대장 몬스터)
    private Enemy SpawnNightMonster(int day, bool boss = false)
    {
        WavePath path = WavePath.Instance;
        if (path == null || path.Length <= 0.01f)
        {
            if (!warnedNoPath) Debug.LogWarning("[밤 디펜스] 씬에 Wave Path가 없어 밤 웨이브를 소환하지 않습니다");
            warnedNoPath = true;
            return null;
        }
        Spawner spawner = gm.player.GetComponentInChildren<Spawner>(true);
        if (spawner == null || spawner.spawnData == null || spawner.spawnData.Length == 0)
            return null;

        int index = Mathf.Clamp(day - 1, 0, spawner.spawnData.Length - 1);
        SpawnData table = spawner.spawnData[index];
        int species = config.nightSpecies != null && config.nightSpecies.Length > 0
            ? config.nightSpecies[Mathf.Clamp(day - 1, 0, config.nightSpecies.Length - 1)] : table.spriteType;
        SpawnData data = new SpawnData
        {
            spriteType = species,
            health = table.health,
            speed = table.speed,
            spawnTime = table.spawnTime,
            chance = 0,
            stronger = 1f,
            expIndex = 1,
        };

        Enemy enemy = gm.pool.Get(0).GetComponent<Enemy>();
        enemy.Init(data, 1);                                   // 경험치 구슬 1개, 엘리트 판정 없음
        float lane = Random.Range(-config.nightLaneWidth, config.nightLaneWidth);
        float travel = config.nightTravelTime * RunStats.Get(RunStat.NightTravelTime);   // 아침 선택지 질주하는 밤: 오늘 밤 도착 시간 단축
        float hp = NightMonsterHealth(day);
        if (boss)
        {
            travel *= config.bossUnitTravelMul;                // 대장: 이동 시간 x2 (질주하는 밤 반영)
            hp *= config.bossUnitHpMul;                        // 대장: 체력 x20
        }
        enemy.BeginNightWave(path, path.Length / Mathf.Max(0.1f, travel), hp, lane);
        if (boss) enemy.MakeBossUnit(config.bossUnitScale, config.bossUnitTint, config.bossUnitAuraColor);
        else
        {
            // 이동 속도 3종: 일반 / 돌격(걷다가 경로 중간에서 돌진) / 굼벵이. 기본 속도는 가중 평균 이동 시간이 travel이 되게
            float b = BaseNightSpeed(path.Length, travel);
            Vector3 r = config.speedTypeRate;
            float roll = Random.value * Mathf.Max(0.0001f, r.x + r.y + r.z);
            if (roll < r.x)
                enemy.SetNightSpeedType(0, b * (1f + Random.Range(-config.normalSpeedJitter, config.normalSpeedJitter)), 0f, 0f, 0f);
            else if (roll < r.x + r.y)
                enemy.SetNightSpeedType(1, b * config.chargerWalkMul, path.Length * Random.Range(config.chargerDashRange.x, Mathf.Max(config.chargerDashRange.x, config.chargerDashRange.y)),
                    b * config.chargerDashMul, config.chargerDashTime);
            else
                enemy.SetNightSpeedType(2, b * config.slowpokeMul, 0f, 0f, 0f);
        }
        alive.Add(enemy);
        return enemy;
    }

    public static void Remove(Enemy enemy)
    {
        if (Instance != null) Instance.alive.Remove(enemy);
    }

    // 밤 몬스터가 입구에 닿음: 기지 체력 -1, 보상 없이 사라짐
    public static void ReachGate(Enemy enemy)
    {
        RunConfig c = RunConfig.Instance;
        Vector3 at = enemy.transform.position;
        int damage = enemy.BossUnit ? c.bossUnitGateDamage : 1;   // 대장: 기지 체력 -10
        enemy.FadeVanish(c.gateFadeTime);                    // 스르르 사라짐 (그동안 움직임·피격·조준 없음, 보상 없음)
        if (Instance == null) return;
        Instance.GateHit(at);
        Instance.Damage(damage);
    }

    // 문에 부딪힘: 문 자리에 '쿵' 효과 + 흙먼지, 기지 문 흔들림
    private readonly List<Transform> gates = new List<Transform>();
    private readonly List<Vector3> gateHome = new List<Vector3>();
    private float gateShakeUntil;

    private void GateHit(Vector3 at)
    {
        RunConfig c = RunConfig.Instance;
        SpriteFx.StarBurst(at, c.gateHitFxSize);
        SpriteFx.BossDeathDust(at, c.gateHitFxSize);
        if (gates.Count == 0) FindGates();
        gateShakeUntil = Time.time + c.gateShakeTime;
    }

    private void FindGates()
    {
        foreach (string n in RunConfig.Instance.gateObjectNames)
        {
            GameObject g = GameObject.Find(n);
            if (g == null) continue;
            gates.Add(g.transform);
            gateHome.Add(g.transform.position);
        }
    }

    private void UpdateGateShake()
    {
        if (gates.Count == 0) return;
        RunConfig c = RunConfig.Instance;
        float left = gateShakeUntil - Time.time;
        for (int i = 0; i < gates.Count; i++)
        {
            if (gates[i] == null) continue;
            if (left <= 0f) { gates[i].position = gateHome[i]; continue; }
            float k = left / Mathf.Max(0.01f, c.gateShakeTime);              // 점점 약해짐
            gates[i].position = gateHome[i] + new Vector3(Mathf.Sin(Time.time * 70f) * c.gateShakeAmount * k, 0f, 0f);
        }
    }

    // 기지 입구 주변에 냥냥코인 흩뿌림 (질주하는 밤 성공, 둥지 파괴와 같은 방식)
    public void ScatterCoins(int coins)
    {
        if (coins <= 0) return;
        if (gates.Count == 0) FindGates();
        Vector3 pos = Vector3.zero;
        if (gateHome.Count > 0)
        {
            foreach (Vector3 g in gateHome) pos += g;
            pos /= gateHome.Count;
        }
        else if (CampZone.Instance != null)
        {
            pos = CampZone.Area.center;
        }
        StartCoroutine(ColonyNest.Scatter(pos, 0, coins));
    }

    public void Damage(int amount)
    {
        if (gm == null || !gm.isLive || BaseHp <= 0)
            return;
        BaseHp = Mathf.Max(0, BaseHp - amount);
        if (amount > 0)
        {
            DamageHits++;
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Base_Hit);
            if (!lowWarned && BaseHp > 0 && BaseHp <= BaseMaxHp * config.baseLowHpRatio)
            {
                lowWarned = true;                            // 수리해도 한 판에 한 번만
                AudioManager.instance.PlaySfx(AudioManager.Sfx.Base_LowHp);
            }
        }
        panelHitAt = Time.unscaledTime;                      // 기지 체력 판: 붉게 번쩍 + 좌우 흔들림
        CameraShake.Play(config.baseHitShakePower, config.baseHitShakeTime);   // 기지 피해: 화면 살짝 흔들림
        if (BaseHp <= 0)
        {
            AudioManager.instance.PlaySfxPriority(AudioManager.Sfx.Base_Fall);
            // 기지 함락: 플레이어 사망과 같은 실패 처리 (Player가 체력 0을 보고 쓰러짐 → 게임 오버, 결과 보상 계산)
            if (DayNightCycle.Instance != null) DayNightCycle.Instance.ShowBanner("기지가 무너졌다냥...");
            RewindCard.BlockRescue();                        // 기지 함락은 되감기로 막지 않음
            gm.health = 0f;
        }
    }

    // 밤 종료: 길 위 밤 몬스터 즉시 소멸 (기지 피해·보상 없음)
    public void ClearNight()
    {
        foreach (Enemy e in new List<Enemy>(alive))
        {
            if (e != null && e.IsAlive && e.NightWave) e.Vanish();
        }
        alive.Clear();
        FeintNight.ClearAll();                               // 양동 작전 추격 몬스터도 보상 없이 소멸
    }

    // 밤 몬스터 처치 보상: 냥냥코인 100% (코인 획득량 배율만큼 추가)
    public static void DropCoins(Vector3 position)
    {
        float chance = RunStats.Get(RunStat.CoinDrop) * RunStats.Get(RunStat.NightCoinDrop);   // 질주하는 밤: 오늘 밤 코인 배율
        int count = Mathf.Max(1, Mathf.FloorToInt(chance));
        if (Random.value < chance - Mathf.FloorToInt(chance)) count++;
        Coin.Drop(position, count);
    }

    // 귀환 준비 중 기지 쪽으로 움직이면 이동속도 배율 (Player 이동에 곱함)
    public static float ReturnSpeedScale(Vector2 moveDir, Vector2 playerPos)
    {
        DayNightCycle dn = DayNightCycle.Instance;
        if (dn == null || !dn.InReturnPrep || moveDir.sqrMagnitude < 0.0001f)
            return 1f;
        Vector2 toBase = (Vector2)dn.MapCenter - playerPos;
        if (toBase.sqrMagnitude < 0.25f)
            return 1f;
        RunConfig c = RunConfig.Instance;
        return Vector2.Angle(moveDir, toBase) <= c.returnAngle ? 1f + c.returnSpeedBonus : 1f;
    }

    // ---------------------------------------------------------------
    // 화면: 기지 체력 판 (오른쪽 위, 천막 아이콘 + 게이지), 귀환 준비 문구, 기지 방향 표시
    // ---------------------------------------------------------------
    private void BuildUi()
    {
        Canvas canvas = RunUI.CreateCanvas("Night Defense HUD", -4, false);   // 시계 HUD(-5) 바로 위, 레벨업 창 아래
        canvasRect = (RectTransform)canvas.transform;
        Vector2 top = new Vector2(0.5f, 1f);
        MiniBossConfig mb = MiniBossConfig.Instance;

        // 양피지 판 (능력치 판과 같은 그림·투명도), 화면 오른쪽 위
        Image panel = RunUI.AssetPanel("Base Hp", canvas.transform, config.cardSprite, config.cardBorder,
            new Color(0.1f, 0.08f, 0.06f, 0.8f), new Vector2(1f, 1f), config.baseHpPanelOffset, config.baseHpPanelSize);
        panel.rectTransform.pivot = new Vector2(1f, 1f);
        panel.rectTransform.anchoredPosition = config.baseHpPanelOffset;
        if (config.cardSprite != null) panel.color = new Color(1f, 1f, 1f, config.baseHpPanelAlpha);   // 배경 반투명
        panel.raycastTarget = false;
        barRoot = panel.gameObject;

        panel.rectTransform.localScale = Vector3.one * config.baseHpPanelScale;   // 화면을 덜 가리게 판 전체 축소
        // 피격 번쩍임: 판과 같은 양피지 그림을 붉게 (판 바탕 위, 아이콘·글자 아래)
        panelHitFlash = RunUI.Icon("Hit Flash", barRoot.transform, config.cardSprite, new Vector2(0.5f, 0.5f), Vector2.zero, config.baseHpPanelSize);
        panelHitFlash.type = panel.type;
        panelHitFlash.pixelsPerUnitMultiplier = panel.pixelsPerUnitMultiplier;
        panelHitFlash.raycastTarget = false;
        panelHitFlash.color = new Color(0f, 0f, 0f, 0f);
        panelHitFlash.rectTransform.SetSiblingIndex(0);

        // 레퍼런스 배치: 위쪽 [아이콘][제목 / 현재 체력], 아래쪽 판 너비 게이지
        float pad = 14f;
        Vector2 size = config.baseHpPanelSize;
        float barH = config.baseHpBarSize.y;
        barWidth = size.x - pad * 2f;
        float topH = size.y - pad * 2f - barH - 6f;              // 아이콘·글자 영역 높이
        Vector2 topLeft = new Vector2(0f, 1f);

        Image icon = RunUI.Icon("Tent", barRoot.transform, config.tentSprite, topLeft,
            new Vector2(pad + config.baseHpIconSize * 0.5f, -pad - topH * 0.5f), Vector2.one * config.baseHpIconSize);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.enabled = icon.sprite != null;

        float left = pad * 2f + config.baseHpIconSize;
        Text title = RunUI.Label("Title", barRoot.transform, "기지 체력", config.baseHpFontSize, config.parchmentTextColor, TextAnchor.UpperCenter,
            topLeft, Vector2.zero, new Vector2(size.x - left - pad, topH * 0.5f), 0f);
        title.rectTransform.pivot = topLeft;
        title.rectTransform.anchoredPosition = new Vector2(left, -pad);
        title.raycastTarget = false;
        RunUI.ApplyPanelFont(title);
        RunUI.PanelHalo(title);

        // 현재 체력 글자: 게이지 밖(제목 아래 오른쪽)에 외곽선 없이 → 게이지 위 외곽선 깨짐 없음
        barLabel = RunUI.Label("Label", barRoot.transform, "", config.baseHpFontSize, config.parchmentTextColor, TextAnchor.LowerRight,
            new Vector2(1f, 1f), Vector2.zero, new Vector2(size.x - left - pad, topH * 0.5f), 0f);
        barLabel.rectTransform.pivot = new Vector2(1f, 1f);
        barLabel.rectTransform.anchoredPosition = new Vector2(-pad, -pad - topH * 0.5f);
        barLabel.raycastTarget = false;
        RunUI.ApplyPanelFont(barLabel);
        RunUI.PanelHalo(barLabel);

        BuildBar(RunUI.Rect("Bar", barRoot.transform, new Vector2(0.5f, 0f), new Vector2(0f, pad + barH * 0.5f), new Vector2(barWidth, barH)), barH);

        prepText = RunUI.Label("Return Prep", canvas.transform, config.returnPrepText, 40, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter, top, new Vector2(0f, config.returnTextY), new Vector2(900f, 60f), 3f);
        prepText.gameObject.SetActive(false);
        // '대장 몬스터 출현!!' + 아이콘: 'N일차 밤이 찾아왔다냥!' 알림과 같은 자리 (문구만 깜빡임)
        Vector2 mid = new Vector2(0.5f, 0.5f);
        bossNoticeRoot = RunUI.Rect("Boss Unit Notice", canvas.transform, mid, new Vector2(0f, config.bossUnitTextY), new Vector2(900f, 80f));
        bossNotice = RunUI.Label("Text", bossNoticeRoot, config.bossUnitText, config.bossUnitFontSize, config.bossUnitTextColor, TextAnchor.MiddleCenter, mid, Vector2.zero, new Vector2(800f, 80f), 3f);
        bossNoticeIcon = RunUI.Icon("Icon", bossNoticeRoot, config.bossUnitIcon, mid, Vector2.zero, Vector2.one * config.bossUnitIconSize);
        bossNoticeIcon.preserveAspect = true;
        bossNoticeIcon.raycastTarget = false;
        bossNoticeIcon.enabled = config.bossUnitIcon != null;
        float iconW = bossNoticeIcon.enabled ? config.bossUnitIconSize + 10f : 0f;   // 문구와 아이콘을 한 줄 가운데로
        float textW = bossNotice.preferredWidth;
        bossNotice.rectTransform.anchoredPosition = new Vector2(-iconW * 0.5f, 0f);
        bossNoticeIcon.rectTransform.anchoredPosition = new Vector2(textW * 0.5f + 10f + config.bossUnitIconSize * 0.5f - iconW * 0.5f, 0f);
        bossNoticeRoot.gameObject.SetActive(false);

        // 기지 방향 표시: 군락·중간보스와 같은 모양 (EdgeMarker), 테두리 색만 초록, 가운데 글자 '기지'
        baseMarker = EdgeMarker.Create("Base Arrow", canvas.transform, 72f, RunConfig.Instance.markerBaseColor);
        baseMarker.SetLabel("기지");
        baseMarker.Show(false);
    }

    // 게이지: [빈 칸 → 깎인 자국 → 채움(윗빛·아랫그늘) → 눈금 → 틀] 순서로 겹침. 채움은 길이에 맞춰 늘려 끝 테두리가 늘 남음
    private void BuildBar(RectTransform area, float height)
    {
        float e = config.baseHpBarEdge, inner = height - e * 2f;
        barWidth -= e * 2f;
        BarPiece("Back", area, config.baseHpBackSprite, 5f, config.baseHpBackColor, e, barWidth, inner);
        barTrail = BarPiece("Trail", area, null, 0f, config.baseHpTrailColor, e * 2f, barWidth, inner - e * 2f).rectTransform;   // 채움의 둥근 모서리 밖으로 비치지 않게 한 칸 안쪽
        barFill = BarPiece("Fill", area, config.baseHpFillSprite, 5f, config.baseHpFillTint, e, barWidth, inner);
        barShine = BarPiece("Shine", area, null, 0f, config.baseHpShineColor, e * 2f, barWidth, e).rectTransform;
        barShine.anchoredPosition += Vector2.up * (inner * 0.5f - e * 1.5f);
        barShade = BarPiece("Shade", area, null, 0f, config.baseHpShadeColor, e * 2f, barWidth, e).rectTransform;
        barShade.anchoredPosition -= Vector2.up * (inner * 0.5f - e * 1.5f);
        for (int i = 1; i < 4; i++) BarPiece("Tick " + i, area, null, 0f, config.baseHpTickColor, e + barWidth * i * 0.25f - e * 0.5f, e, inner - e * 2f);
        BarPiece("Frame", area, config.baseHpFrameSprite, 10f, Color.white, 0f, barWidth + e * 2f, height).enabled = config.baseHpFrameSprite != null;
    }

    // 게이지 조각 (왼쪽 가운데 기준). border: 그림에서 늘리지 않을 테두리(px). 바 그림의 도트 한 칸은 5px
    private Image BarPiece(string name, Transform parent, Sprite sprite, float border, Color color, float x, float width, float height)
    {
        Image image = RunUI.AssetPanel(name, parent, sprite, Vector4.one * border, color, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, height));
        if (sprite == null) image.sprite = null;             // 둥근 기본 그림 대신 네모난 단색
        image.color = color;
        image.pixelsPerUnitMultiplier = 5f / config.baseHpBarEdge;
        image.rectTransform.pivot = new Vector2(0f, 0.5f);
        image.rectTransform.anchoredPosition = new Vector2(x, 0f);
        image.raycastTarget = false;
        return image;
    }

    private void UpdateBar(float k)
    {
        if (k >= barTrailK) barTrailK = k;
        else if (Time.unscaledTime - panelHitAt >= config.baseHpTrailDelay)
            barTrailK = Mathf.MoveTowards(barTrailK, k, config.baseHpTrailSpeed * Time.unscaledDeltaTime);

        float e = config.baseHpBarEdge;
        float width = k > 0f ? Mathf.Max(barWidth * k, e * 3f) : 0f;    // 조금 남아도 테두리가 보이는 너비
        Sprite sprite = k <= config.baseLowHpRatio ? config.baseHpLowSprite : k <= config.baseHpMidRatio ? config.baseHpMidSprite : config.baseHpFillSprite;
        if (sprite == null) sprite = config.baseHpFillSprite;
        barFill.sprite = RunUI.Sliced(sprite, Vector4.one * 5f);
        SetWidth(barFill.rectTransform, width);
        SetWidth(barShine, Mathf.Max(0f, width - e * 2f));
        SetWidth(barShade, Mathf.Max(0f, width - e * 2f));
        bool trail = barTrailK - k > 0.001f;                 // 다 줄어들면 끔 (채움 모서리에 색이 남지 않게)
        if (barTrail.gameObject.activeSelf != trail) barTrail.gameObject.SetActive(trail);
        SetWidth(barTrail, Mathf.Max(0f, barWidth * barTrailK - e * 2f));
    }

    private static void SetWidth(RectTransform rect, float width)
    {
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
    }

    private void UpdateUi()
    {
        DayNightCycle dn = DayNightCycle.Instance;
        bool show = dn != null && dn.HudVisible && gm != null && !gm.isBossSpawn;
        if (barRoot.activeSelf != show) barRoot.SetActive(show);
        if (show)
        {
            float k = BaseMaxHp > 0 ? BaseHp / (float)BaseMaxHp : 0f;
            UpdateBar(k);
            barLabel.text = BaseHp + " / " + BaseMaxHp;
            float ht = Time.unscaledTime - panelHitAt;
            float hk = ht < config.baseHitPanelTime ? 1f - ht / config.baseHitPanelTime : 0f;
            Color hc = config.baseHitPanelColor;
            panelHitFlash.color = new Color(hc.r, hc.g, hc.b, hc.a * hk);
            ((RectTransform)barRoot.transform).anchoredPosition = config.baseHpPanelOffset
                + new Vector2(Mathf.Sin(ht * config.baseHitPanelShakeSpeed) * config.baseHitPanelShake * hk, 0f);
        }

        bool prep = show && dn.InReturnPrep && gm.isLive;
        if (prepText.gameObject.activeSelf != prep) prepText.gameObject.SetActive(prep);
        bool notice = show && Time.unscaledTime < bossNoticeUntil;   // '대장 몬스터 출현!!' 알림
        if (bossNoticeRoot.gameObject.activeSelf != notice) bossNoticeRoot.gameObject.SetActive(notice);
        if (notice)
        {
            float fade = Mathf.Clamp01((bossNoticeUntil - Time.unscaledTime) / 0.4f);   // 끝날 때 함께 사라짐
            float blink = 0.25f + 0.75f * Mathf.Abs(Mathf.Cos((config.bossUnitTextTime - (bossNoticeUntil - Time.unscaledTime)) * config.bossUnitBlinkSpeed));
            Color tc = config.bossUnitTextColor;
            bossNotice.color = new Color(tc.r, tc.g, tc.b, tc.a * blink * fade);    // 문구만 깜빡임
            bossNoticeIcon.color = new Color(1f, 1f, 1f, fade);                     // 아이콘은 그대로
        }
        if (prep)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            prepText.color = new Color(1f, 0.85f, 0.4f, pulse);
        }
        UpdateBaseArrow(prep ? dn : null);
    }

    // 기지가 화면 밖이면 화면 가장자리에 방향 표시 (화살표는 기지 쪽을 가리킴)
    private void UpdateBaseArrow(DayNightCycle dn)
    {
        Camera cam = Camera.main;
        bool show = dn != null && cam != null && Time.timeScale > 0f && EdgeMarker.OffScreen(cam, dn.MapCenter, baseMarker.gameObject.activeSelf);
        if (show) baseMarker.Place(cam, canvasRect, dn.MapCenter, 1f);
        baseMarker.Show(show);
    }
}
