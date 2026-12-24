using UnityEngine;

// 쌍검·활 각성 R 스킬 연출 (그림만, 피해·판정 없음). 수치는 WeaponSynergyData '각성 R 스킬 연출'
// 쌍검 「섬광 돌격」: 화면 곳곳에 번개 → 돌진하며 전기가 튐 → 경로를 따라 하늘에서 번개가 차례로 내리꽂힘 → 도착 지점에 굵은 번개
// 활 「관통 섬광」: 활 끝에 조준 고리·빛줄기가 모임 → 발사 섬광 → 빛에 싸인 거대 화살 + 지나간 자리 고리 → 반짝임
public static partial class SpriteFx
{
    private static readonly Color DashBlue = new Color(0.78f, 0.9f, 1f, 1f);
    private static readonly Color BeamGold = new Color(1f, 0.92f, 0.66f, 1f);

    // 활 끝 조준 고리 (Attack_vfx_5 맨 아랫줄, 같은 크기로 자름)
    private static readonly Rect[] AimLock = { R(53, 26, 132, 122), R(237, 26, 132, 122), R(442, 24, 132, 122), R(654, 24, 132, 122) };

    private static Vector2 Turn(Vector2 dir, float degrees) => Quaternion.Euler(0f, 0f, degrees) * dir;

    private static GameObject Tint(GameObject fx, Color color)
    {
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetColor(color);
        return fx;
    }

    private static void Drift(GameObject fx, Vector2 velocity)
    {
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetDrift(velocity);
    }

    // 진행 방향에 수직으로 선 고리 (납작한 고리 그림을 세워서 뚫고 지나간 것처럼 보이게)
    private static void PierceRing(Vector3 center, Vector2 dir, float size, Color color, int order)
    {
        Sprite[] ring = Crop(S(VShock), VShock);
        if (ring.Length < 4) return;
        GameObject fx = PlayTinted(ring, center, ArtFit(ring[3], size), 22f, color, null, 0.06f, order);
        if (fx != null) fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
    }

    // ---------------- 쌍검 「섬광 돌격」 ----------------

    // 푸른 전기 한 줄기 (연쇄 번개 그림을 제 비율로, 늘이지 않음)
    private static void ElectricArc(Vector3 position, Vector2 direction, float size, int order)
    {
        Sprite[] f = GimmickCatalog.Instance.lightningFrames;
        if (f == null || f.Length == 0) return;
        GameObject fx = Play(f, position, size * Random.Range(0.8f, 1.2f), f.Length / 0.26f, null, false, 0.03f, order);
        if (fx != null) fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    // 하늘(화면 위)에서 한 지점으로 내리꽂히는 번개
    private static void SkyBolt(Vector3 ground, float width, float life, int branches, bool behindPlayer)
    {
        float top = Mathf.Max(SynergyAwakening.ScreenRect().yMax, ground.y + 1f) + 0.6f;
        Vector3 from = new Vector3(ground.x + Random.Range(-1.2f, 1.2f), top, ground.z);
        LightningBoltFx.Strike(from, ground, width, life, WeaponSynergy.Data.dashBoltJag, branches, behindPlayer);
    }

    // 출발: 발밑에 푸른 고리 + 화면 곳곳에 번개가 내리꽂힘
    public static void AwakenDashStart(Transform target, int count)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        RoundRing(VShock, target.position, 3.2f, 24f, DashBlue, -1);
        Rect screen = SynergyAwakening.ScreenRect();
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(screen.xMin + 1.5f, screen.xMax - 1.5f, (i + Random.Range(0.2f, 0.8f)) / count);
            Vector3 ground = new Vector3(x, Random.Range(screen.yMin + screen.height * 0.15f, screen.yMin + screen.height * 0.6f), 0f);
            SkyBolt(ground, d.skyBoltWidth, d.dashBoltLife, 3, false);
            BoltImpact(ground, d.dashBoltImpact * 0.6f, 2, 7);
        }
    }

    // 돌진하는 동안 계속 호출: 몸 주위에 튀는 전기
    public static void AwakenDashArc(Vector3 position, Vector2 direction)
    {
        Vector2 side = Turn(direction.normalized, Random.Range(-70f, 70f));
        ElectricArc(position + (Vector3)(Random.insideUnitCircle * 0.6f), side, WeaponSynergy.Data.dashArcSize, 6);
    }

    // 번개가 떨어진 자리: 푸른 섬광 + 땅 균열 + 사방으로 튀는 전기
    private static void BoltImpact(Vector3 ground, float size, int arcs, int order)
    {
        PlayTinted(Crop(S(StarBurstE3), StarBurstE3), ground, size, 18f, new Color(0.62f, 0.85f, 1f, 1f), null, 0.08f, order);
        PlayTinted(Crop(S(VCrack), VCrack), ground, size * 1.25f, 16f, new Color(0.6f, 0.82f, 1f, 1f), null, 0.15f, Ground);
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < arcs; i++)
        {
            Vector2 dir = Turn(Vector2.right, turn + 360f * i / arcs + Random.Range(-20f, 20f));
            ElectricArc(ground + new Vector3(dir.x, dir.y * 0.6f, 0f) * size * 0.42f, dir, size * 0.55f, order > 0 ? order + 1 : order);
        }
    }

    // 경로 위 한 지점에 번개 한 줄기
    public static void AwakenDashBolt(Vector3 ground)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        SkyBolt(ground, d.dashBoltWidth * Random.Range(0.85f, 1.1f), d.dashBoltLife, d.dashBoltBranches, false);
        BoltImpact(ground, d.dashBoltImpact, 3, 7);
    }

    // 도착 지점: 굵은 번개 + 큰 섬광 + 퍼지는 고리 (모두 캐릭터 뒤에 그려 캐릭터를 가리지 않음)
    public static void AwakenDashFinish(Vector3 center)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        float size = d.dashBoltImpact * d.dashBoltFinish;
        SkyBolt(center, d.dashBoltWidth * d.dashBoltFinish, d.dashBoltLife * 1.3f, d.dashBoltBranches + 3, true);
        RoundRing(VShock, center, size * 1.1f, 18f, new Color(0.62f, 0.85f, 1f, 1f), -2);
        BoltImpact(center, size, 7, -1);
    }

    // ---------------- 활 「관통 섬광」 ----------------

    // 빛 모으기: 활 끝에 조준 고리가 조여들고, 둘레의 빛줄기가 한 점으로 빨려 듦 + 발밑 바람
    public static void AwakenBeamCharge(Transform follow, Vector3 localTip, float time)
    {
        if (time <= 0f) return;
        WeaponSynergyData d = WeaponSynergy.Data;
        Vector3 tip = follow.position + localTip;
        Tint(Play(Crop(Config.fxVfx5, AimLock), tip, d.beamAimSize, AimLock.Length / time, follow, false, 0.08f, 8), BeamGold);
        Tint(Play(Crop(S(VWhirl), VWhirl), follow.position + FeetOffset(follow, 0.15f), 2.8f, VWhirl.Length / time, follow, false, 0.05f, -1), new Color(1f, 0.95f, 0.8f, 0.85f));
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < d.beamChargeRays; i++)
        {
            float a = (turn + 360f * (i + Random.Range(-0.25f, 0.25f)) / d.beamChargeRays) * Mathf.Deg2Rad;
            Vector2 from = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.9f, 2.7f);
            GameObject ray = PlayDir(S(ArrowStreakE2), ArrowStreakE2, tip + (Vector3)from, -from, 1.3f, 1f / time, follow, 0.03f, 7);
            Tint(ray, new Color(BeamGold.r, BeamGold.g, BeamGold.b, 0.8f));
            Drift(ray, -from * 0.8f / time);
        }
    }

    // 발사: 앞으로 뻗는 섬광 + 수직 고리 두 겹 + 뒤로 밀려나는 바람과 먼지
    public static void AwakenBeamMuzzle(Vector3 position, Vector2 direction)
    {
        Vector2 dir = direction.normalized;
        float size = WeaponSynergy.Data.beamMuzzleSize;
        Tint(PlayDir(S(VThrust), VThrust, position + (Vector3)(dir * size * 0.42f), dir, size, 20f, null, 0.08f, 8), new Color(1f, 0.97f, 0.86f, 1f));
        PierceRing(position + (Vector3)(dir * 0.3f), dir, size * 0.95f, BeamGold, 6);
        PierceRing(position + (Vector3)(dir * 1.3f), dir, size * 0.6f, Color.white, 7);
        Sprite[] wind = Crop(S(VBackWind), VBackWind);
        Drift(PlayDir(S(VBackWind), VBackWind, position - (Vector3)(dir * 2f), -dir, ArtFit(wind[2], size * 0.75f), 18f, null, 0.12f, -2), -dir * 1.6f);
        PlayDir(S(VSparks), VSparks, position + (Vector3)(dir * 0.6f), dir, size * 0.55f, 20f, null, 0.05f, 9);
    }

    // 날아가는 거대 화살을 감싸는 빛 (화살과 함께 사라짐): 금빛 화살 모양 + 겹바람
    public static void AwakenBeamAura(Transform arrow, Vector2 direction)
    {
        Vector2 dir = direction.normalized;
        float size = WeaponSynergy.Data.beamAuraSize;
        Tint(PlayDir(S(ArrowFlow), ArrowFlow, arrow.position - (Vector3)(dir * size * 0.12f), dir, size, 18f, arrow, 5f, 6), new Color(BeamGold.r, BeamGold.g, BeamGold.b, 0.85f));
        Tint(PlayDir(S(ChevronFlow), ChevronFlow, arrow.position + (Vector3)(dir * size * 0.12f), dir, size * 0.62f, 18f, arrow, 5f, 9), new Color(1f, 1f, 1f, 0.8f));
    }

    // 지나간 자리: 뚫고 간 고리 + 옆으로 튀는 불꽃
    public static void AwakenBeamRing(Vector3 position, Vector2 direction, int step)
    {
        Vector2 dir = direction.normalized;
        float size = WeaponSynergy.Data.beamRingSize;
        PierceRing(position, dir, size * (step % 2 == 0 ? 1f : 0.72f), step % 2 == 0 ? BeamGold : new Color(1f, 1f, 1f, 0.85f), 5);
        Vector2 side = Turn(dir, step % 2 == 0 ? 35f : -35f);
        Tint(PlayDir(S(VDiagSpark), VDiagSpark, position + (Vector3)(side * 0.5f), side, size * 0.5f, 22f, null, 0.05f, 6), new Color(1f, 0.96f, 0.82f, 0.9f));
    }

    // 적을 뚫는 순간의 불꽃
    public static void AwakenBeamHit(Vector3 position, Vector2 direction)
    {
        PlayDir(S(VSparks), VSparks, position, direction, 2.2f, 22f, null, 0.05f, 10);
    }

    // 빛줄기가 사라질 때 그 자리에 남는 반짝임 (화면 안에서만)
    public static void AwakenBeamGlints(Vector3 from, Vector3 to)
    {
        int count = WeaponSynergy.Data.beamWakeGlints;
        Vector2 dir = (to - from).normalized;
        Vector2 side = new Vector2(-dir.y, dir.x);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, (i + Random.Range(0.1f, 0.9f)) / count) + (Vector3)(side * Random.Range(-0.6f, 0.6f));
            if (!SynergyAwakening.OnScreen(p)) continue;
            Drift(PlayTinted(GlintFrames, p, Random.Range(0.4f, 0.75f), Random.Range(9f, 15f), BeamGold, null, 0.02f, 8), side * Random.Range(-0.5f, 0.5f) + Vector2.up * 0.3f);
        }
    }
}
