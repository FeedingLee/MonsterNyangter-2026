using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 견제 패턴 '추적 불폭발': 땅 구르기 후 플레이어 발밑에 타원 예고 장판을 깔고, 지연 뒤 폭발
public class BossFireTrailPattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float fireTrailWindup = 0.5f;      // 시작 전 땅 구르기 동작 시간
    [Min(0f)] public float fireTrailDuration = 3.5f;    // 장판 생성 지속시간
    [Min(0.01f)] public float fireTrailInterval = 0.4f; // 장판 생성 간격
    [Min(0f)] public float fireTrailDelay = 0.5f;       // 장판 생성 → 폭발 지연
    [Min(0f)] public float fireTrailRadius = 1f;        // 판정 가로 반경 = 예고 타원 가로 반경
    [Range(0.1f, 1f)] public float fireTrailHeightRatio = 0.5f; // 판정 세로 반경 비율 (예고 그림이 가로2:세로1 타원)
    [Min(0f)] public float fireTrailDamage = 8f;        // 폭발 피해 (임시 값)
    [Range(0.1f, 1f)] public float warningRingFill = 0.95f; // 예고 그림 칸 가로폭 중 타원이 차지하는 비율 (r3_c0 146/154px)
    [Min(0f)] public float explosionSizeMul = 1.4f;     // 폭발 그림 가로폭 = 판정 지름 x 배율
    public AudioManager.Sfx startSfx = AudioManager.Sfx.Anj_FireShoot; // 시작 효과음 (땅 구르기와 함께)
    public Sprite[] warningFrames;   // 예고 타원 (Boss1_effect_1 r3)
    public Sprite[] explosionFrames; // 폭발 (Boss1_effect_3 r0)
    public Sprite[] stompWarningFrames; // 연속 발자국 예고 (Range_effect_3)

    // 필드에 남아 있는 장판 (포효 등에서 ClearAll로 한 번에 제거)
    private static readonly List<GameObject> plates = new List<GameObject>();
    private static readonly List<BossFireTrailPattern> owners = new List<BossFireTrailPattern>();
    public static int ActiveCount { get { plates.RemoveAll(p => p == null || !p.activeSelf); return plates.Count; } }
    public static int LastHitCount { get; private set; } // 확인용: 최근 패턴 1회에서 플레이어가 맞은 장판 수

    public string PatternName => "추적 불폭발";
    public BossPatternTier Tier => BossPatternTier.Side;

    private void OnEnable() { owners.RemoveAll(o => o == null); if (!owners.Contains(this)) owners.Add(this); }
    private void OnDisable() { owners.Remove(this); }

    // 남은 장판 전부 제거 (예고·폭발 대기 중인 판정도 취소)
    public static void ClearAll()
    {
        owners.RemoveAll(o => o == null);
        foreach (BossFireTrailPattern o in owners) o.StopAllCoroutines();
        foreach (GameObject p in plates) if (p != null) Destroy(p);
        plates.Clear();
    }

    public IEnumerator Run(BossPattern boss)
    {
        LastHitCount = 0;
        // 땅 구르기 (전용 그림 없음: 기존 발사 애니 + 발밑 먼지 + 약한 흔들림 임시 사용)
        boss.GetComponent<Animator>().SetTrigger("BossFire");
        AudioManager.instance.PlaySfxPriority(startSfx);   // 공격음으로 채널이 차 있어도 빠지지 않게
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(BossFeet(boss), 1.4f, false);
        CameraShake.Play(0.05f, 0.12f);
        yield return Wait(fireTrailWindup, boss);

        int count = Mathf.Max(1, Mathf.CeilToInt(fireTrailDuration / fireTrailInterval - 0.001f));
        for (int i = 0; i < count && boss.isBossLive; i++)
        {
            StartCoroutine(Plate(PlayerPoint(), boss));
            yield return Wait(fireTrailInterval, boss);
        }
    }

    private IEnumerator Plate(Vector3 at, BossPattern boss)
    {
        float width = 2f * fireTrailRadius;
        GameObject warning = SpriteFx.Play(SpriteFx.Recut(warningFrames), at, width / warningRingFill,
            warningFrames != null && warningFrames.Length > 0 ? warningFrames.Length / Mathf.Max(0.05f, fireTrailDelay) : 12f,
            null, false, 0f, SpriteFx.Ground);
        TimeStop.Follow(warning, TimeStop.Boss);
        if (warning != null) { warning.name = "BossFireTrail_Warning"; plates.Add(warning); BossDepthSort.Attach(warning, true); }
        yield return Wait(fireTrailDelay, boss);
        if (warning != null) { plates.Remove(warning); Destroy(warning); }
        if (!boss.isBossLive) yield break;

        BossFxArt art = boss.GetComponent<BossFxArt>();
        Sprite[] fireFrames = art != null && art.groundFireFrames != null && art.groundFireFrames.Length > 0 ? art.groundFireFrames : explosionFrames;
        float fireFps = art != null ? art.groundFireFps : 14f;
        float fireFadeOut = art != null ? art.groundFireFadeOut : 0.45f;
        GameObject explosion = SpriteFx.Play(SpriteFx.Soften(fireFrames), at, width * explosionSizeMul, fireFps, null, false, fireFadeOut, 4);
        TimeStop.Follow(explosion, TimeStop.Boss);
        if (explosion != null) { explosion.name = "BossFireTrail_Explosion"; plates.Add(explosion); BossDepthSort.Attach(explosion, false); }   // 보스 뒤쪽에서 터지면 보스에 가려짐
        if (InEllipse(PlayerPoint(), at)) HitPlayer();
    }

    // 장판 중심 기준 타원(가로 반경 r, 세로 반경 r x 비율) 안인지
    public bool InEllipse(Vector3 point, Vector3 center)
    {
        float rx = Mathf.Max(0.0001f, fireTrailRadius);
        float ry = Mathf.Max(0.0001f, fireTrailRadius * fireTrailHeightRatio);
        float dx = (point.x - center.x) / rx, dy = (point.y - center.y) / ry;
        return dx * dx + dy * dy <= 1f;
    }

    // 보스 투사체(BossBullet)와 같은 피해 경로: 쓰러짐·회피 무적·랜스 패링 확인 후 피해
    private void HitPlayer()
    {
        GameManager gm = GameManager.instance;
        Player player = gm != null ? gm.player : null;
        if (player == null || gm.health <= 0f || player.IsInvincible || player.TryBlockHit(true)) return;
        gm.health -= fireTrailDamage * MainWeaponController.DamageTakenScale;
        PlayerHitFeedback.Play(PlayerHitGrade.Fatal);
        LastHitCount++;
        player.PlayHitSound();
        player.GetComponent<Animator>().SetTrigger("Damage");
    }

    // 게임 시간 기준 대기 (일시정지 중 멈춤, 보스 사망 시 중단)
    private static IEnumerator Wait(float time, BossPattern boss)
    {
        float t = 0f;
        while (t < time && boss.isBossLive) { t += TimeStop.Boss.deltaTime; yield return null; }
    }

    // 플레이어 발밑 (충돌체 아래 가운데) — 장판 위치와 판정에 같은 점을 씀
    public static Vector3 PlayerPoint()
    {
        Player player = GameManager.instance.player;
        Collider2D c = player.GetComponent<Collider2D>();
        return c != null ? new Vector3(c.bounds.center.x, c.bounds.min.y, 0f) : player.transform.position;
    }

    private static Vector3 BossFeet(BossPattern boss) => boss.transform.position + new Vector3(0f, -2.5f, 0f);
}
