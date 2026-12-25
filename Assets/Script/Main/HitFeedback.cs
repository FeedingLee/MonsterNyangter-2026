using System.Collections.Generic;
using UnityEngine;

// 타격 등급. 약타: 흔들림·히트스톱 없음 / 강타: 약 흔들림 + 짧은 히트스톱 / 극타: 강 흔들림 + 긴 히트스톱
public enum HitGrade { Weak, Strong, Max }

// 타격 등급 연출 (수치는 WeaponSynergyData '타격감' 인스펙터)
// - 맞은 대상의 흰색 플래시·찌그러짐: 몬스터·중간보스·보스·둥지의 TakeDamage에서 Play(약타, 위치, 대상)
// - 히트스톱·화면 흔들림: 공격 1회당 첫 적중 때 1번 Play(강타·극타, 위치)
[DefaultExecutionOrder(9000)]   // 다른 스크립트가 이번 프레임 그림을 정한 뒤에 셰이더 값을 넣음 (화면 흔들림 10000보다는 먼저)
public class HitFeedback : MonoBehaviour
{
    private static HitFeedback instance;
    private static readonly int FlashId = Shader.PropertyToID("_FlashAmount");
    private static readonly int SquashId = Shader.PropertyToID("_Squash");

    private static WeaponSynergyData Data => WeaponSynergy.Data;

    private static HitFeedback Instance
    {
        get
        {
            if (instance == null)
            {
                instance = new GameObject("Hit Feedback").AddComponent<HitFeedback>();
            }
            return instance;
        }
    }

    // 확인용: 흔들림이 있는 등급 연출이 실제로 나간 횟수
    public static int StrongCount { get; private set; }
    public static int MaxCount { get; private set; }

    // 켜져 있는 동안 등급 흔들림·히트스톱 없음 (「천지 가르기」 피해 순간: 정지 해제 때 이미 1번 흔듦)
    public static bool Muted { get; set; }

    // 등급 연출. target이 있으면 그 그림을 하얗게 번쩍이고 찌그러뜨림
    // shake: 자주 나가는 기본 공격과, 흔들림을 따로 처리하는 것(정밀 저격, 처치)은 끔
    public static void Play(HitGrade grade, Vector3 position, SpriteRenderer target = null, bool shake = true)
    {
        if (target != null)
        {
            Instance.FlashBody(target);
        }
        if (grade == HitGrade.Weak || Muted)
            return;

        GameManager gm = GameManager.instance;
        if (gm == null || !gm.isLive)                        // 결과 화면으로 넘어가는 중 (클리어 뒤 몬스터 정리 등)
            return;

        bool max = grade == HitGrade.Max;
        if (max) MaxCount++;
        else StrongCount++;
        if (shake)
        {
            Shake(max ? Data.shakeStrongPower : Data.shakeWeakPower);
        }
        Instance.StartHitStop(max ? Data.hitStopMax : Data.hitStopStrong);
    }

    // 엘리트·대장·중간보스·메인 보스 처치: 극타(히트스톱), 흔들림은 대상별로 따로 약하게. 화면 밖 처치(포탑 등)는 연출 없음
    public static void Kill(Vector3 position, bool boss)
    {
        if (!SynergyAwakening.OnScreen(position, 0.5f))
            return;
        GameManager gm = GameManager.instance;
        if (gm != null && gm.isLive && !Muted)
        {
            // 연달아 처치해도 더해지지 않게, 지금 흔들림에서 모자란 만큼만
            float now = CameraShake.Gauge * CameraShake.Gauge * Data.shakeMaxOffset;
            Shake(Mathf.Max(0f, (boss ? Data.shakeBossKillPower : Data.shakeElitePower) - now));
        }
        Play(HitGrade.Max, position, null, false);
    }

    // 공격 흔들림: 같은 프레임에 여러 번 불려도 가장 센 것 1번만 (LateUpdate에서 실행)
    public static void Shake(float power)
    {
        Instance.pendingShake = Mathf.Max(Instance.pendingShake, power);
    }

    private float pendingShake;

    // ---------------------------------------------------------------
    // 피격 플래시·찌그러짐 (셰이더 값만 바꿈: 몸 색·투명도·transform·충돌체는 그대로)
    // ---------------------------------------------------------------
    private class Body
    {
        public SpriteRenderer renderer;
        public float start;
    }

    private readonly Dictionary<SpriteRenderer, Body> bodies = new Dictionary<SpriteRenderer, Body>();
    private readonly List<SpriteRenderer> finished = new List<SpriteRenderer>();
    private MaterialPropertyBlock block;

    private void FlashBody(SpriteRenderer target)
    {
        // 시작한 지 flashMinInterval이 안 지난 피격은 무시 (연사에 계속 하얗게 보이지 않게)
        if (bodies.TryGetValue(target, out Body body))
        {
            if (Time.time - body.start < Data.flashMinInterval)
                return;
            body.start = Time.time;
        }
        else
        {
            bodies.Add(target, new Body { renderer = target, start = Time.time });
        }
    }

    // 진행 중인 플래시·찌그러짐을 바로 끝냄 (플레이어 되감기·사망)
    public static void StopBody(SpriteRenderer target)
    {
        if (instance == null || target == null || !instance.bodies.Remove(target)) return;
        instance.Restore(target);
    }

    private static readonly int BreathRectId = Shader.PropertyToID("_BreathRect");
    private static readonly int BreathId = Shader.PropertyToID("_Breath");
    private static readonly int OffsetId = Shader.PropertyToID("_Offset");
    private static readonly int GlowId = Shader.PropertyToID("_Glow");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    // 메인 보스 몸: 플래시·찌그러짐을 배율만큼 줄임 (bossFlashRate, bossSquashRate)
    private static SpriteRenderer bossBody;
    public static void RegisterBoss(SpriteRenderer body) { bossBody = body; }

    // 숨쉬기 (보스가 서 있을 때): 같은 셰이더로 몸통만 조금 넓어지고 올라감. 피격 연출과 함께 써도 서로 지우지 않게 여기서 한데 모아 넣음
    private class Idle { public Vector4 rect = new Vector4(0f, 0f, 1f, 1f); public Vector2 amount, offset; public Color glow; }
    private readonly Dictionary<SpriteRenderer, Idle> idles = new Dictionary<SpriteRenderer, Idle>();

    public static bool Animating(SpriteRenderer target)
    {
        return instance != null && target != null && instance.bodies.TryGetValue(target, out Body body)
            && Time.time - body.start < Mathf.Max(Data.flashTime, Data.squashTime);
    }

    // uvRect: 그림의 UV 영역 (u최소, v최소, u최대, v최대), amount: 몸통 넓어짐·올라감 (그림 크기 대비)
    public static void SetBreath(SpriteRenderer target, Vector4 uvRect, Vector2 amount)
    {
        if (target == null) return;
        HitFeedback fb = Instance;
        if (!fb.idles.TryGetValue(target, out Idle idle)) fb.idles[target] = idle = new Idle();
        idle.rect = uvRect;
        idle.amount = amount;
        if (!Animating(target)) fb.Write(target, 0f, Vector4.zero);
    }

    public static void ClearBreath(SpriteRenderer target)
    {
        if (target == null || instance == null || !instance.idles.TryGetValue(target, out Idle idle)) return;
        idle.amount = Vector2.zero;
        idle.rect = new Vector4(0f, 0f, 1f, 1f);          // 영역도 되돌림: 몸빛·위치 이동 때문에 값이 남아 있으면, 다음 그림이 옛 영역 밖이라 몸 전체가 잘려 안 보임
        instance.Release(target, idle);
    }

    // 그림 위치 이동 (보스 내려찍기·몸 당기기): 그림만 옮기고 transform·충돌체는 그대로. 0이면 해제
    public static void SetOffset(SpriteRenderer target, Vector2 offset)
    {
        if (target == null) return;
        if (instance == null && offset == Vector2.zero) return;   // 씬이 닫히며 보스가 꺼질 때: 지울 값이 없으므로 새로 만들지 않음 (정리되지 않은 오브젝트 오류)
        HitFeedback fb = Instance;
        if (!fb.idles.TryGetValue(target, out Idle idle))
        {
            if (offset == Vector2.zero) return;
            fb.idles[target] = idle = new Idle();
        }
        idle.offset = offset;
        fb.Release(target, idle);
    }

    // 몸에서 나는 빛 (보스 광폭화): 색, a = 세기. 0이면 해제
    public static void SetGlow(SpriteRenderer target, Color glow)
    {
        if (target == null || (instance == null && glow.a <= 0f)) return;
        HitFeedback fb = Instance;
        if (!fb.idles.TryGetValue(target, out Idle idle))
        {
            if (glow.a <= 0f) return;
            fb.idles[target] = idle = new Idle();
        }
        idle.glow = glow;
        fb.Release(target, idle);
    }

    // 남은 값이 있으면 다시 넣고, 없으면 지움
    private void Release(SpriteRenderer target, Idle idle)
    {
        bool empty = idle.amount == Vector2.zero && idle.offset == Vector2.zero && idle.glow.a <= 0f;
        if (empty) idles.Remove(target);
        if (Animating(target)) return;
        if (!empty) Write(target, 0f, Vector4.zero);
        else if (target.HasPropertyBlock()) target.SetPropertyBlock(null);
    }

    // 셰이더 값 넣기. 블록은 매번 새로 채우고 지금 그림의 텍스처를 꼭 함께 넣음
    // (텍스처 없이 넣으면 그림 전체가 흰 판으로 그려짐. 그림에서 읽어 온 블록을 다시 쓰면 텍스처가 빠져 있거나 옛 시트의 것일 때가 있음)
    private void Write(SpriteRenderer target, float flash, Vector4 squash)
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.Clear();
        if (target.sprite != null) block.SetTexture(MainTexId, target.sprite.texture);
        block.SetFloat(FlashId, flash);
        block.SetVector(SquashId, squash);
        if (idles.TryGetValue(target, out Idle idle))
        {
            block.SetVector(BreathRectId, idle.rect);
            block.SetVector(BreathId, idle.amount);
            block.SetVector(OffsetId, idle.offset);
            block.SetVector(GlowId, idle.glow);
        }
        target.SetPropertyBlock(block);
    }

    // 피격 연출이 끝났을 때: 숨쉬기 중이면 그 값만 남기고, 아니면 전부 지움
    private void Restore(SpriteRenderer target)
    {
        if (idles.ContainsKey(target)) Write(target, 0f, Vector4.zero);
        else if (target.HasPropertyBlock()) target.SetPropertyBlock(null);
    }

    private void UpdateBodies()
    {
        if (bodies.Count == 0)
            return;
        if (block == null) block = new MaterialPropertyBlock();

        WeaponSynergyData d = Data;
        GameManager gm = GameManager.instance;
        bool paused = Time.timeScale <= 0f && (gm == null || !gm.isLive);   // 창이 열리면 하얗게 멈춰 있지 않게 바로 원래대로
        float effect = Mathf.Max(d.flashTime, d.squashTime);
        finished.Clear();
        foreach (KeyValuePair<SpriteRenderer, Body> pair in bodies)
        {
            SpriteRenderer r = pair.Key;
            if (r == null)
            {
                finished.Add(r);
                continue;
            }
            float t = Time.time - pair.Value.start;
            if (paused || t >= effect)
            {
                Restore(r);
                if (paused || t >= d.flashMinInterval) finished.Add(r);
                continue;
            }

            float flash = t < d.flashTime ? d.flashStrength * (1f - t / d.flashTime) : 0f;   // 옅게 밝아졌다가 서서히 원래 색으로
            float k = d.squashTime > 0f ? 1f - Mathf.Clamp01(t / d.squashTime) : 0f;   // 바로 찌그러졌다가 서서히 복원
            if (r == bossBody) { flash *= d.bossFlashRate; k *= d.bossSquashRate; }   // 보스는 약하게
            Bounds b = r.bounds;
            Write(r, flash, new Vector4(b.center.x, b.min.y, (d.squashScale.x - 1f) * k, (d.squashScale.y - 1f) * k));   // 발밑 기준
        }
        foreach (SpriteRenderer r in finished)
        {
            bodies.Remove(r);
        }
    }

    // ---------------------------------------------------------------
    // 히트스톱 (실제 시간 기준)
    // 멈춤 값으로 0 대신 hitStopTimeScale을 써서, 레벨업 창·일시정지 등이 timeScale을 바꾸면 그쪽에 맡기고 물러남
    // ---------------------------------------------------------------
    private bool stopping;
    private float stopScale;
    private float stopEnd;
    private float stopReadyAt;

    public static bool IsStopping => instance != null && instance.stopping && Time.timeScale == instance.stopScale;

    private void StartHitStop(float seconds)
    {
        if (seconds <= 0f || stopping || Time.timeScale != 1f || Time.unscaledTime < stopReadyAt)
            return;
        stopping = true;
        stopScale = Data.hitStopTimeScale;
        stopEnd = Time.unscaledTime + seconds;
        Time.timeScale = stopScale;
    }

    // 히트스톱을 바로 끝냄 (「천지 가르기」 정지 직전)
    public static void EndHitStop()
    {
        if (instance != null) instance.FinishHitStop();
    }

    private void FinishHitStop()
    {
        if (!stopping)
            return;
        stopping = false;
        stopReadyAt = Time.unscaledTime + Data.hitStopCooldown;
        if (Time.timeScale == stopScale)                     // 다른 곳에서 바꿨으면 건드리지 않음
        {
            Time.timeScale = 1f;
        }
    }

    private void Update()
    {
        if (stopping && (Time.timeScale != stopScale || Time.unscaledTime >= stopEnd))
        {
            FinishHitStop();
        }
    }

    private void LateUpdate()
    {
        UpdateBodies();
        if (pendingShake > 0f)
        {
            CameraShake.Play(pendingShake, 1f);
            pendingShake = 0f;
        }
    }

    private void OnDestroy()
    {
        FinishHitStop();
        Muted = false;
        if (instance == this) instance = null;
    }
}
