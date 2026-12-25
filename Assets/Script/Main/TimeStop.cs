using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 시간 정지 카드의 대상 종류별 시계. Unity Time과 같은 이름으로 읽음 (time, deltaTime, fixedDeltaTime, Wait)
// - 느려진 동안 잃은 시간만큼 뒤처진 시각을 돌려주므로, 시각 비교·시간 누적·기다리기가 모두 같은 비율로 느려짐
// - 느려지는 구간의 시작·끝을 시각으로 계산해 프레임 간격과 상관없이 정확함
// - 이번 판에 정지를 한 번도 안 썼으면 Unity Time 값을 그대로 돌려줌 (원래 속도와 완전히 같음)
public class StopClock
{
    private double start = double.MaxValue;                  // 마지막으로 느려지기 시작한 시각 (MaxValue = 한 번도 없음)
    private double slowEnd;                                  // 제 속도로 돌아오는 시각
    private float slow = 1f;                                 // 그 구간의 속도 배율
    private double lostBefore;                               // 앞선 정지들로 잃은 시간의 합

    private bool Untouched => lostBefore == 0.0 && start == double.MaxValue;

    // t 시각까지 잃은 시간
    private double Lost(double t)
    {
        return t <= start ? lostBefore : lostBefore + (System.Math.Min(t, slowEnd) - start) * (1.0 - slow);
    }

    // 지금 속도 배율 (0 = 멈춤, 1 = 제 속도)
    public float scale
    {
        get
        {
            double now = Time.timeAsDouble;
            return now >= start && now < slowEnd ? slow : 1f;
        }
    }

    public double timeAsDouble => Time.timeAsDouble - Lost(Time.timeAsDouble);
    public float time => Untouched ? Time.time : (float)timeAsDouble;
    public float deltaTime => Step(Time.deltaTime);
    public float fixedDeltaTime => Step(Time.fixedDeltaTime);

    // 이번 프레임(물리 프레임)에 흐른 시간. 프레임 중간에 정지가 풀렸으면 풀린 뒤 만큼만
    private float Step(float dt)
    {
        if (Untouched)
            return dt;
        double now = Time.timeAsDouble;
        float passed = dt - (float)(Lost(now) - Lost(now - dt));
        return passed > 0.000001f ? passed : 0f;
    }

    // WaitForSeconds 대신: 이 시계로 seconds초가 지날 때까지.
    // 평소에는 WaitForSeconds 그대로(끝나는 프레임과 순서가 같음), 기다리는 사이 느려졌으면 모자란 만큼 더 기다림
    public IEnumerator Wait(float seconds)
    {
        double lost = Lost(Time.timeAsDouble), until = timeAsDouble + seconds;
        yield return new WaitForSeconds(seconds);
        if (Lost(Time.timeAsDouble) == lost)
            yield break;
        while (timeAsDouble < until) yield return null;
    }

    internal void Begin(double now, double seconds, float speed)
    {
        lostBefore = Lost(now);
        start = now;
        slowEnd = now + seconds;
        slow = Mathf.Clamp01(speed);
    }

    // 느려짐을 끝냄. 구간은 남겨 두어 시각이 뒤로 튀지 않고, 풀린 프레임에도 풀린 뒤의 시간만 흐름
    internal void End(double now)
    {
        slowEnd = System.Math.Min(slowEnd, now);
    }

    internal void Reset()
    {
        lostBefore = 0.0;
        start = double.MaxValue;
    }
}

// 시간 정지 카드: 세상의 시간을 멈추고, 멈춘 적에게 준 피해를 풀리는 순간 한꺼번에 넣음
// - 1~4단계: timeStopInterval초마다 저절로 발동 / 5단계(완성): 보관 슬롯을 차지하고 슬롯 키·클릭으로 사용
// - 적 쪽 스크립트는 자기 시계(Mob, MiniBoss, Boss)로 시간을 읽음. Time.timeScale은 바꾸지 않음
//   Mob = 일반·엘리트 몬스터, 둥지, 생성, 게임 시계·밤 일정, 포탑: 완전히 멈춤
//   World = 배경(나뭇잎, 모닥불, 구름, 상점 주인)과 플레이어 몸을 떠난 공격(투사체, 화살비, 던진 창, 폭탄 통, 미끼): Mob과 같은 시계
//   MiniBoss = 중간보스, 밤 대장: 정지 내내 timeStopBossSpeed배
//   Boss = 최종 보스와 그 투사체·장판: 앞부분(timeStopFinalSlowRatio)만 timeStopBossSpeed배, 뒤는 제 속도
// - 플레이어 몸에 붙은 것(베기, 찌르기, 돌진, 몸 주위를 도는 칼)은 그대로 움직이고, 몸을 떠난 것은 멈춤 (ShotHold)
// - 피해: 완전히 멈춘 적은 TakeDamage 입구에서 Store로 쌓고, 풀릴 때 같은 TakeDamage로 하나씩 넣음
//   정지 중에도 움직이는 중간보스·밤 대장·최종 보스는 평소처럼 바로 입음 (넉백만 없음)
// - 화면은 TimeStopScreen, 배경음은 AudioManager.HoldBgm
// - 수치는 GimmickCatalog '17. 시간 정지'
[DefaultExecutionOrder(-9000)]                               // 다른 스크립트가 움직이기 전에 정지·해제를 정함
public class TimeStop : MonoBehaviour
{
    public static readonly StopClock Normal = new StopClock();   // 느려지지 않는 시계 (이펙트 기본값)
    public static readonly StopClock Mob = new StopClock();
    public static readonly StopClock MiniBoss = new StopClock();
    public static readonly StopClock Boss = new StopClock();
    public static StopClock World => Mob;                       // 배경과 플레이어 몸을 떠난 공격

    // 이펙트가 따를 시계: using (new TimeStop.FxScope(시계)) 안에서 만든 SpriteFx 이펙트는 그 시계로 재생
    public static StopClock FxClock { get; private set; } = Normal;
    public readonly struct FxScope : System.IDisposable
    {
        private readonly StopClock before;
        public FxScope(StopClock clock) { before = FxClock; FxClock = clock; }
        public void Dispose() { FxClock = before; }
    }

    // 이미 만든 이펙트가 따를 시계를 바꿈
    public static void Follow(GameObject fx, StopClock clock)
    {
        if (fx != null && fx.TryGetComponent(out SpriteFxAnimator animator)) animator.clock = clock;
    }

    private static TimeStop instance;
    public static int StopId { get; private set; }           // 정지마다 다른 번호 (0 = 아직 없음)
    public static double BeganAt { get; private set; }       // 마지막으로 멈춘 시각
    private static double endTime;
    private static bool manualCast;                          // 완성 뒤 직접 쓴 정지인지 (풀리면 쿨타임)
    private static float autoLeft;                           // 다음 자동 발동까지 남은 시간
    private static float cooldownLeft;                       // 완성 뒤 남은 쿨타임
    private static int lastLevel;
    private static float bossScale = 1f;                     // 최종 보스에 마지막으로 적용한 배율

    public static bool Active { get; private set; }
    public static float Remaining => Active ? Mathf.Max(0f, (float)(endTime - Time.timeAsDouble)) : 0f;
    public static float CooldownLeft => Active && manualCast ? GimmickCatalog.Instance.timeStopCooldown : Mathf.Max(0f, cooldownLeft);
    public static float AutoLeft => autoLeft;                // 확인용
    public static int CastCount { get; private set; }        // 확인용: 이번 판에 발동한 수
    public static float LastReleaseMs { get; private set; }  // 확인용: 마지막 해제 때 피해를 넣는 데 걸린 시간

    private static int CardLevel => ExtraCards.CardLevel(ItemData.ItemType.TimeStop);
    private static int MaxLevel => GimmickCards.MaxLevel(ItemData.ItemType.TimeStop);
    private static bool Sealed => ExtraCards.Level(ItemData.ItemType.TimeStop) <= 0;   // 세탁 중!

    // 완성 (보관 슬롯을 판이 끝날 때까지 차지). 세탁 중!이어도 그대로
    public static bool Complete => CardLevel >= MaxLevel;
    public static bool Ready => Complete && !Active && !Sealed && cooldownLeft <= 0f;
    public static bool Blocked => Sealed;                    // 슬롯 표시용

    // 자동 발동 예고: 남은 시간 (예고 중이 아니면 -1)
    public static float WarnLeft
    {
        get
        {
            if (Active || Complete || Sealed || autoLeft > GimmickCatalog.Instance.timeStopWarnTime) return -1f;
            return Mathf.Max(0f, autoLeft);
        }
    }

    private void Awake()
    {
        instance = this;
    }

    // 씬이 닫힐 때(다시 시작 포함): 시계까지 처음 상태로
    private void OnDestroy()
    {
        if (instance != this)
            return;
        instance = null;
        if (Active && AudioManager.instance != null) AudioManager.instance.ReleaseBgm(GimmickCatalog.Instance.timeStopBgmResumeTime);
        Active = false;
        TimeStopScreen.Clear();
        stilled.Clear();
        ClearHits();
        afterRelease.Clear();
        Mob.Reset();
        MiniBoss.Reset();
        Boss.Reset();
    }

    // 새 판·테스트 모드 기믹 초기화
    public static void ResetRun()
    {
        Cancel();
        autoLeft = 0f;
        cooldownLeft = 0f;
        lastLevel = 0;
        CastCount = 0;
    }

    // ---------------------------------------------------------------
    // 발동과 해제
    // ---------------------------------------------------------------
    private void Update()
    {
        if (Active && Time.timeAsDouble >= endTime) End(true);
        if (Active && Boss.scale != bossScale) RefreshBoss();   // 최종 보스가 제 속도로 돌아옴
        TimeStopScreen.Tick(Time.deltaTime);                 // 게임이 끝나는 중에도 색은 돌아옴 (레벨업·상점·일시정지 중에는 deltaTime이 0)

        GameManager gm = GameManager.instance;
        if (gm != null && gm.isLive && gm.player != null) UpdateCard();
    }

    private static void UpdateCard()
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        int level = CardLevel;
        if (level != lastLevel)
        {
            if (lastLevel <= 0) autoLeft = c.timeStopInterval;   // 얻은 순간부터 셈 (단계가 올라도 세던 시간 유지)
            if (level >= MaxLevel)
            {
                cooldownLeft = 0f;                               // 완성한 순간에는 바로 쓸 수 있음
                ExtraCards.DropKept();                           // 들어 있던 소모품은 사라짐
            }
            lastLevel = level;
        }
        if (level <= 0 || Active)
            return;                                              // 간격·쿨타임은 풀린 순간부터 셈

        if (level >= MaxLevel)
        {
            cooldownLeft = Mathf.Max(0f, cooldownLeft - Time.deltaTime);
            return;
        }
        autoLeft -= Time.deltaTime;
        if (autoLeft > 0f || RewindCard.Playing)
            return;
        if (Sealed) autoLeft += c.timeStopInterval;              // 세탁 중!: 이번 발동은 건너뛰고 계속 셈
        else Begin(Seconds(level), false);
    }

    private static float Seconds(int level)
    {
        float[] table = GimmickCatalog.Instance.timeStopDuration;
        return level <= 0 || table == null || table.Length == 0 ? 0f : table[Mathf.Min(level, table.Length) - 1];
    }

    // 완성 뒤 슬롯 키·클릭. 썼으면 true
    public static bool TryUse()
    {
        GameManager gm = GameManager.instance;
        if (!Ready || RewindCard.Playing || gm == null || !gm.isLive)
            return false;
        Begin(Seconds(CardLevel), true);
        return true;
    }

    // 테스트 모드 「시간 정지 즉시 발동」: 지금 단계의 시간만큼 (카드가 없으면 완성 시간)
    public static void CastForTest()
    {
        GameManager gm = GameManager.instance;
        if (Active || RewindCard.Playing || gm == null || !gm.isLive)
            return;
        GimmickRunner.Ensure();
        Begin(Seconds(CardLevel > 0 ? CardLevel : MaxLevel), Complete);
    }

    private static void Begin(float seconds, bool manual)
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        double now = Time.timeAsDouble;
        ClearHits();
        Active = true;
        StopId++;
        BeganAt = now;
        endTime = now + seconds;
        manualCast = manual;
        CastCount++;
        Mob.Begin(now, seconds, 0f);
        MiniBoss.Begin(now, seconds, c.timeStopBossSpeed);
        Boss.Begin(now, seconds * c.timeStopFinalSlowRatio, c.timeStopBossSpeed);
        RefreshBodies();
        StillWorld();

        TimeStopScreen.Begin(seconds);
        CameraShake.Play(c.timeStopShake, 0.2f);
        AudioManager.instance.HoldBgm(c.timeStopBgmStopTime);
        AudioManager.instance.PlayClip(c.timeStopSfx, c.timeStopSfxVolume);
    }

    // 되감기가 터짐: 쌓인 피해를 넣고 바로 풀기 (소리는 되감기 소리만)
    public static void ReleaseNow() { End(true, false); }

    // 플레이어 사망, 게임 종료, 다시 시작, 최종 보스 등장: 쌓인 피해를 버리고 바로 풀기
    public static void Cancel() { End(false); }

    private static void End(bool apply, bool sound = true)
    {
        if (!Active)
            return;
        double now = Time.timeAsDouble;
        Active = false;
        Mob.End(now);
        MiniBoss.End(now);
        Boss.End(now);
        if (manualCast) cooldownLeft = GimmickCatalog.Instance.timeStopCooldown;
        else autoLeft = GimmickCatalog.Instance.timeStopInterval;
        RefreshBodies();
        foreach ((Animator animator, float speed) in stilled)
        {
            if (animator != null) animator.speed = speed;
        }
        stilled.Clear();
        TimeStopScreen.End();
        if (AudioManager.instance != null) AudioManager.instance.ReleaseBgm(GimmickCatalog.Instance.timeStopBgmResumeTime);

        List<System.Action> after = new List<System.Action>(afterRelease);
        afterRelease.Clear();
        if (!apply)
        {
            ClearHits();
            return;
        }
        if (sound) AudioManager.instance.PlayClip(GimmickCatalog.Instance.timeStopEndSfx, GimmickCatalog.Instance.timeStopEndSfxVolume);
        foreach (System.Action action in after) action();
        ApplyHits();
    }

    // 몸의 애니메이션·물리 속도를 지금 배율로 (정지가 시작·해제될 때만)
    private static void RefreshBodies()
    {
        foreach (Enemy e in FindObjectsOfType<Enemy>()) e.RefreshStop();
        RefreshBoss();
    }

    // 배경 애니메이션(모닥불 등)과 이미 재생 중이던 이펙트를 멈춤. 플레이어 몸에 붙은 것과 화면 UI는 그대로
    private static readonly List<(Animator animator, float speed)> stilled = new List<(Animator, float)>();
    private static void StillWorld()
    {
        Transform player = GameManager.instance.player.transform;
        stilled.Clear();
        foreach (Animator a in FindObjectsOfType<Animator>())
        {
            if (a.transform.IsChildOf(player) || a.GetComponentInParent<Enemy>() != null || a.GetComponentInParent<MiniBoss>() != null
                || a.GetComponentInParent<BossPattern>() != null || a.GetComponentInParent<Canvas>() != null)
                continue;                                    // 적은 RefreshStop과 자기 시계로
            stilled.Add((a, a.speed));
            a.speed = 0f;
        }
        foreach (SpriteFxAnimator fx in FindObjectsOfType<SpriteFxAnimator>())
        {
            if (fx.clock == Normal && !fx.unscaled && !fx.transform.IsChildOf(player)) fx.clock = World;
        }
    }

    private static void RefreshBoss()
    {
        bossScale = Boss.scale;
        if (BossPattern.Current != null) BossPattern.Current.RefreshStop();
        foreach (BossBullet b in FindObjectsOfType<BossBullet>()) b.RefreshStop();
    }

    // 정지가 풀릴 때 할 일 (중간보스가 부른 몬스터 나오기, 멀어진 몬스터 옮기기). 피해를 버리는 해제에서는 하지 않음
    private static readonly List<System.Action> afterRelease = new List<System.Action>();
    public static void OnRelease(System.Action action) { afterRelease.Add(action); }

    // ---------------------------------------------------------------
    // 피해 쌓기
    // ---------------------------------------------------------------
    // 이 타격으로 쓰러졌을 때 할 처치 효과
    public enum After
    {
        None,
        Player,                                              // 날려 보내기 + 처치 폭발
        Launched,                                            // 날아온 적에 맞음: 처치 폭발만
        Lightning,                                           // 번개·벼락: 처치 폭발이 완성일 때만
        LaunchOnly,                                          // 칼날 중량탄: 날려 보내기만
    }

    private struct Hit
    {
        public float damage;
        public bool turret, slice;
        public After after;
        public float blastDamage;                            // 처치 폭발 기준 피해
        public System.Action<Vector3, float> onKill;
    }

    private class Target
    {
        public Component body;
        public int serial;                                   // 맞은 순간의 소환 번호 (풀에서 다시 나온 몬스터와 구분)
        public readonly List<Hit> hits = new List<Hit>();
    }

    private static List<Target> targets = new List<Target>();    // 처음 맞은 순서
    private static readonly Dictionary<Component, Target> byBody = new Dictionary<Component, Target>();
    private static Target last;                                  // 방금 쌓은 타격의 대상 (처치 효과를 이어서 적음)

    public static bool Applying { get; private set; }            // 풀리며 쌓인 피해를 넣는 중
    public static bool MuteHits { get; private set; }            // 그중 대상마다 두 번째 타격부터: 별·피격음 없음
    public static int StoredTargets => targets.Count;            // 확인용

    private static void ClearHits()
    {
        targets.Clear();
        byBody.Clear();
        last = null;
    }

    // 피해를 쌓지 않고 바로 입는 대상(중간보스·최종 보스)의 TakeDamage 입구에서 부름: 뒤이은 Tag가 앞 대상에 붙지 않게
    public static void NotStored() { last = null; }

    // 일반·엘리트 몬스터, 밤 대장, 둥지의 TakeDamage 입구에서 부름. 완전히 멈춘 대상이면 쌓고 true (지금은 피해를 넣지 않음)
    public static bool Store(Component body, int serial, float damage, bool turret = false)
    {
        last = null;
        if (!Active || body is Enemy { BossUnit: true })
            return false;                                    // 밤 대장은 느려질 뿐 움직이므로 바로 입음
        if (damage <= 0f)
            return true;
        if (!byBody.TryGetValue(body, out Target t))
        {
            t = new Target { body = body, serial = serial };
            byBody[body] = t;
            targets.Add(t);
        }
        else if (t.serial != serial)
        {
            t.serial = serial;                               // 풀에서 다시 나온 몬스터: 이전 몬스터의 피해는 버림
            t.hits.Clear();
        }
        t.hits.Add(new Hit { damage = damage, turret = turret, slice = Enemy.SliceKill });
        last = t;
        // 맞은 순간에는 작은 별과 피격음만 (몸은 멈춘 그대로)
        SpriteFx.HitSpark(body.transform.position);
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Enemy_Hit);
        return true;
    }

    // 방금 쌓은 타격에 처치 효과를 적음 (정지 중이 아니면 아무 일도 안 함)
    public static void Tag(After after, float blastDamage = 0f)
    {
        if (last == null)
            return;
        Hit h = last.hits[last.hits.Count - 1];
        h.after = after;
        h.blastDamage = blastDamage;
        last.hits[last.hits.Count - 1] = h;
        last = null;
    }

    // 이 타격으로 쓰러졌을 때 부를 것 (연쇄 폭발)
    public static void TagKill(System.Action<Vector3, float> onKill)
    {
        if (last == null || onKill == null)
            return;
        Hit h = last.hits[last.hits.Count - 1];
        h.onKill = onKill;
        last.hits[last.hits.Count - 1] = h;
    }

    // ---------------------------------------------------------------
    // 풀리는 순간: 쌓인 타격을 맞은 순서대로 하나씩
    // - 목록을 먼저 비우고 넣으므로 같은 타격이 두 번 들어가지 않음
    // ---------------------------------------------------------------
    private static void ApplyHits()
    {
        if (targets.Count == 0)
            return;
        List<Target> work = targets;
        targets = new List<Target>();
        ClearHits();

        float began = Time.realtimeSinceStartup;
        bool wasMuted = HitFeedback.Muted;
        bool struck = false;
        Applying = true;
        HitFeedback.Muted = true;                            // 흔들림은 아래에서 한 번만
        try
        {
            foreach (Target t in work)
            {
                if (GameManager.instance == null || !GameManager.instance.isLive)
                    break;                                   // 풀리는 도중 게임이 끝남
                struck |= ApplyTo(t);
            }
        }
        finally
        {
            Applying = false;
            MuteHits = false;
            Enemy.SliceKill = false;
            HitFeedback.Muted = wasMuted;
        }
        LastReleaseMs = (Time.realtimeSinceStartup - began) * 1000f;
        if (struck)
        {
            WeaponSynergyData d = WeaponSynergy.Data;
            HitFeedback.Shake(Mathf.Max(d.shakeStrongPower, d.shakeBossKillPower, d.shakeElitePower));
        }
    }

    private static bool ApplyTo(Target t)
    {
        if (!Alive(t))
            return false;                                    // 그사이 사라졌거나 풀에서 다시 나온 몬스터
        Enemy enemy = t.body as Enemy;
        ColonyNest nest = t.body as ColonyNest;
        Vector3 position = t.body.transform.position;
        for (int i = 0; i < t.hits.Count; i++)
        {
            Hit h = t.hits[i];
            MuteHits = i > 0;
            if (enemy != null)
            {
                Enemy.SliceKill = h.slice;
                if (h.turret) enemy.TakeTurretDamage(h.damage);
                else enemy.TakeDamage(h.damage);
                Enemy.SliceKill = false;
            }
            else if (nest != null) nest.TakeDamage(h.damage);
            if (Alive(t)) continue;

            // 이 타격으로 쓰러짐: 처치 효과 한 번, 남은 타격은 버림 (둥지는 처치 효과 없음)
            if (enemy != null)
            {
                GimmickCards.AfterStoredKill(h.after, position, h.blastDamage, enemy.maxHealth, enemy);
                if (h.onKill != null) h.onKill(position, enemy.maxHealth);
            }
            break;
        }
        return true;
    }

    private static bool Alive(Target t)
    {
        if (t.body == null || !t.body.gameObject.activeInHierarchy)
            return false;
        if (t.body is Enemy e) return e.IsAlive && !e.Hiding && e.LifeSerial == t.serial;
        return t.body is ColonyNest n && n.IsLive;
    }
}

// 플레이어 몸을 떠난 공격이 시간 정지 중에 나아가는 정도. 투사체마다 하나씩 가짐
// - 멈추는 순간 이미 날던 것은 그 자리에 서고, 정지 중에 쏜 것은 조금 나아가다 공중에 멈춤. 풀리면 원래 속도로 이어서 날아감
// - 멈춰 있는 동안에도 충돌은 켜져 있어, 움직이는 보스가 와서 닿으면 바로 맞음
public struct ShotHold
{
    private int stop;                                        // 어느 정지에서 정한 거리인지
    private float left;                                      // 이번 정지 동안 더 나아갈 거리

    // 이번 물리 프레임의 속도 배율 (정지 중이 아니면 1). firedAt: 쏜 시각 (Time.timeAsDouble)
    public float Rate(double firedAt, float speed, float dt)
    {
        if (!TimeStop.Active || speed <= 0f || dt <= 0f)
            return 1f;
        GimmickCatalog c = GimmickCatalog.Instance;
        if (stop != TimeStop.StopId)
        {
            stop = TimeStop.StopId;
            left = firedAt >= TimeStop.BeganAt ? Random.Range(c.timeStopShotDistance.x, c.timeStopShotDistance.y) : 0f;
        }
        if (left < 0.01f)
            return 0f;
        float step = Mathf.Min(speed * dt, left * (1f - Mathf.Exp(-c.timeStopShotEase * dt)));
        left -= step;
        return step / (speed * dt);
    }
}

// 시계를 따라 멈추거나 느려지는 파티클. life초(그 시계 기준) 뒤 사라짐
public class ClockParticles : MonoBehaviour
{
    private StopClock clock = TimeStop.Normal;
    private ParticleSystem[] systems;
    private float left, applied = 1f;

    public static void Attach(GameObject root, StopClock clock, float life)
    {
        ClockParticles p = root.AddComponent<ClockParticles>();
        p.clock = clock;
        p.left = life;
        p.systems = root.GetComponentsInChildren<ParticleSystem>(true);
        p.Apply();
    }

    private void Update()
    {
        left -= clock.deltaTime;
        if (left <= 0f) Destroy(gameObject);
        else if (clock.scale != applied) Apply();
    }

    private void Apply()
    {
        applied = clock.scale;
        foreach (ParticleSystem system in systems)
        {
            ParticleSystem.MainModule main = system.main;
            main.simulationSpeed = applied;
        }
    }
}
