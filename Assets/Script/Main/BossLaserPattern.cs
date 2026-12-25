using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 중간급 패턴 '화염의 벽 1 : 조준 레이저'
// 보스 정지 → 플레이어를 따라 도는 붉은 조준선 → 흰색 깜빡임과 함께 각도 고정 → 고정 직선을 따라 불덩이를 빠르게 연사
public class BossLaserPattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float laserAimTime = 1.5f;     // 조준 시간 (붉은 조준선이 플레이어를 따라감)
    [Min(0f)] public float laserLockTime = 0.3f;    // 각도 고정 후 발사까지 (흰색 깜빡임)
    [Min(0f)] public float laserBeamTime = 0.3f;    // 불덩이 그림이 없을 때 선 레이저 유지 시간 (이 동안 닿으면 1회 피해)
    [Min(1)] public int laserShotCount = 6;          // 고정 직선을 따라 연사하는 불덩이 수 (Boss1_effect_0 둘째 줄)
    [Min(0f)] public float laserShotInterval = 0.1f; // 불덩이 연사 간격
    [Min(1f)] public float laserShotSpeed = 25f;     // 불덩이 속도 (월드/초)
    [Min(0.1f)] public float laserShotSize = 2.6f;   // 불덩이 그림 가로 크기 (월드)
    [Min(0f)] public float laserFireTurnSpeed = 40f; // 연사 중 플레이어 쪽으로 다시 조준하는 회전 속도 상한 (도/초, 0이면 고정 방향)
    public float laserShotArtAngle = 200f;           // 불덩이 그림이 날아가는 방향 (그림 기준 각도, 머리가 왼쪽 아래)
    public static float LastFireTurn { get; private set; }   // 확인용: 연사 동안 조준이 돈 총 각도
    [Min(1f)] public float laserLength = 40f;       // 레이저 길이 (맵 끝까지)
    [Min(0.05f)] public float laserWidth = 0.8f;    // 레이저 판정 폭 = 빔 그림 폭
    [Min(0.01f)] public float aimLineWidth = 0.08f; // 조준선 그림 폭 (화살표 예고를 못 만들 때만)
    [Min(0.3f)] public float laserWarnWidth = 2f;   // 조준 화살표 예고 크기 (월드, 케스킹 돌진 화살표)
    [Min(0f)] public float laserDamage = 15f;       // 레이저 피해 (임시 값)
    public Vector2 laserOriginOffset = new Vector2(0f, -1f);   // 발사 지점 (보스 중심 기준, 입 근처 임시)
    [Min(0.1f)] public float lockBlinkRate = 12f;   // 고정 중 깜빡임 (초당 횟수)
    public Color aimColor = new Color(1f, 0.15f, 0.1f, 0.85f);
    public Color lockColor = new Color(1f, 1f, 1f, 0.95f);
    public Color beamColor = new Color(1f, 0.55f, 0.15f, 0.9f);

    private static Material lineMaterial;
    private static readonly List<GameObject> lines = new List<GameObject>();
    public static int ActiveCount { get { lines.RemoveAll(l => l == null); return lines.Count; } }
    public static float LockedAngle { get; private set; }      // 확인용: 고정 순간 각도
    public static float MaxAngleChangeAfterLock { get; private set; } // 확인용: 고정 이후 조준선 각도 변화 최대
    public static int LastHitCount { get; private set; }

    public string PatternName => "화염의 벽 1 : 조준 레이저";
    public BossPatternTier Tier => BossPatternTier.Mid;

    public static void ClearAll()
    {
        foreach (GameObject l in lines) if (l != null) Destroy(l);
        lines.Clear();
    }

    public Vector2 laserMouthOffset = new Vector2(-0.3f, -1.6f);   // 발사 지점 = 조준 자세일 때 입 위치 (보스 중심 기준. 자세 그림은 머리가 왼쪽 아래로 내려와 있음). 옛 laserOriginOffset은 쓰지 않음
    [Range(0.05f, 1f)] public float laserShotStartScale = 0.3f;   // 불덩이가 입에서 나올 때 크기 (원래 크기 대비)
    [Min(0.01f)] public float laserShotGrowTime = 0.14f;   // 원래 크기가 되기까지
    [Range(0f, 5f)] public float laserAimPoseFrame = 2f;   // 조준하는 동안 자세 (준비 그림 번호: 2 = 몸을 낮춤)
    [Range(0f, 5f)] public float laserPoseFrame = 3f;   // 방향 고정부터 발사 끝까지 자세 (3 = 몸을 낮추고 코가 빛남)

    [Min(0f)] public float laserPawFps = 5f;   // 조준 앞부분: 자세를 고쳐 잡는 빠르기 (땅 긁기 그림, 초당 장수)
    [Min(0f)] public float laserDrawTime = 0.7f;   // 조준 끝에서 이 시간 동안 몸을 낮추고 뒤로 당김
    [Min(0f)] public float laserDrawBack = 0.45f;   // 쏘기 전 조준 반대쪽으로 몸을 당기는 거리 (월드)
    [Min(0f)] public float laserLunge = 0.4f;   // 쏘는 동안 조준 쪽으로 몸을 내미는 거리 (월드)

    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        LastHitCount = 0; MaxAngleChangeAfterLock = 0f;
        // 조준 예고 = 케스킹 돌진 화살표 (플레이어를 따라감)
        Vector2 dir = ((Vector2)BossFireTrailPattern.PlayerPoint() - Origin(boss)).normalized;
        BossWarnLine aim = BossWarnLine.Create(Origin(boss), dir, laserLength, laserWarnWidth, 0f, boss.GetComponent<SpriteRenderer>());

        // 조준하는 동안: 몸을 낮춘 자세 → 방향이 고정되면 코가 빛나는 자세 + 입 앞으로 빛이 모임 + 발밑 먼지 (가만히 서 있기만 하면 멍해 보임)
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BeamCharge(boss.transform, (Vector3)laserMouthOffset, laserAimTime + laserLockTime);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(boss.transform.position + new Vector3(-1.2f, -2.5f, 0f), 1.3f, false);
        using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(boss.transform.position + new Vector3(1.2f, -2.5f, 0f), 1.3f, true);
        float t = 0f;
        while (t < laserAimTime && boss.isBossLive && aim != null)
        {
            // 앞부분은 땅을 긁으며 자세를 고쳐 잡고, 끝에서는 몸을 낮추며 뒤로 당김 (가만히 서 있지 않게)
            if (t < laserAimTime - laserDrawTime) boss.LoopPose(boss.dashPawFrom, boss.dashPawTo, laserPawFps);
            else { boss.ShowPose(laserAimPoseFrame); boss.LeanTo(-dir * laserDrawBack * Mathf.Clamp01((t - laserAimTime + laserDrawTime) / Mathf.Max(0.01f, laserDrawTime))); }
            dir = ((Vector2)BossFireTrailPattern.PlayerPoint() - Origin(boss)).normalized;
            aim.Set(Origin(boss), dir, laserLength);
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }

        // 각도 고정 + 깜빡임 (이후 방향은 바뀌지 않음)
        LockedAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 origin = Origin(boss);
        t = 0f;
        while (t < laserLockTime && boss.isBossLive && aim != null)
        {
            boss.ShowPose(laserPoseFrame);
            boss.LeanTo(-dir * laserDrawBack);
            aim.Set(origin, dir, laserLength);
            aim.gameObject.SetActive(Mathf.FloorToInt(t * lockBlinkRate * 2f) % 2 == 0);
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }
        bool cleared = aim == null;   // 포효 등으로 지워졌으면 발사하지 않음
        if (aim != null) aim.Stop();
        if (!boss.isBossLive || cleared) { boss.holdStill = false; yield break; }

        boss.GetComponent<Animator>().SetTrigger("BossFire");
        CameraShake.Play(0.12f, 0.2f);
        BossFxArt art = boss.GetComponent<BossFxArt>();
        if (art != null && art.fireballFrames != null && art.fireballFrames.Length > 0 && art.fireballFrames[0] != null)
        {
            // 발사: 고정 직선을 따라 불덩이를 빠르게 연사, 불덩이 몸(폭 laserWidth)에 닿으면 패턴당 1회 피해
            AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_FireShoot);
            shotHit = false; shotsAlive = 0; LastFireTurn = 0f;
            for (int i = 0; i < laserShotCount && boss.isBossLive; i++)
            {
                StartCoroutine(Shot(art, origin, dir, boss));
                using (new TimeStop.FxScope(TimeStop.Boss)) SpriteFx.BossStepDust(boss.transform.position + new Vector3(i % 2 == 0 ? -1.3f : 1.3f, -2.5f, 0f), 1.1f, i % 2 == 1);   // 쏠 때마다 반동 먼지
                t = 0f;
                while (t < laserShotInterval && boss.isBossLive)
                {
                    boss.LeanTo(dir * laserLunge);          // 당겼던 몸을 쏘는 쪽으로 내밀고 버팀 (쏠 때마다 흔들면 쪼는 것처럼 보임)
                    boss.ShowPose(laserPoseFrame);          // 쏘는 동안 자세는 그대로 (쏠 때마다 그림을 바꾸면 머리를 쪼는 것처럼 보임)
                    // 연사 중에도 플레이어 쪽으로 회전 (초당 laserFireTurnSpeed 도까지)
                    Vector2 want = (Vector2)BossFireTrailPattern.PlayerPoint() - origin;
                    if (want.sqrMagnitude > 0.0001f && laserFireTurnSpeed > 0f)
                    {
                        float cur = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        float next = Mathf.MoveTowardsAngle(cur, Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg, laserFireTurnSpeed * TimeStop.Boss.deltaTime);
                        LastFireTurn += Mathf.Abs(Mathf.DeltaAngle(cur, next));
                        dir = new Vector2(Mathf.Cos(next * Mathf.Deg2Rad), Mathf.Sin(next * Mathf.Deg2Rad));
                    }
                    t += TimeStop.Boss.deltaTime; yield return null;
                }
            }
            while (shotsAlive > 0 && boss.isBossLive) yield return null;
            boss.holdStill = false;
            yield break;
        }

        // 발사 (불덩이 그림이 없을 때): 고정 직선 레이저, 유지 시간 동안 닿으면 1회 피해
        LineRenderer beam = NewLine("BossLaser_Beam", beamColor, laserWidth, boss);
        SetLine(beam, origin, dir, laserLength);
        bool hit = false;
        t = 0f;
        while (t < laserBeamTime && boss.isBossLive && beam != null)
        {
            if (!hit && InLine(BossFireTrailPattern.PlayerPoint(), origin, dir, laserLength, laserWidth * 0.5f) && BossPattern.HitPlayer(laserDamage))
            {
                hit = true; LastHitCount++;
            }
            MaxAngleChangeAfterLock = Mathf.Max(MaxAngleChangeAfterLock, Mathf.Abs(Mathf.DeltaAngle(LockedAngle, LineAngle(beam))));
            t += TimeStop.Boss.deltaTime;
            yield return null;
        }
        Remove(beam);
        boss.holdStill = false;
    }

    private bool shotHit;
    private int shotsAlive;

    // 불덩이 1발: origin에서 dir로 laserShotSpeed로 날아가 laserLength에서 사라짐 (그림은 왼쪽 아래로 나는 모양이라 laserShotArtAngle만큼 돌림)
    private IEnumerator Shot(BossFxArt art, Vector2 origin, Vector2 dir, BossPattern boss)
    {
        shotsAlive++;
        GameObject go = SpriteFx.Play(art.fireballFrames, origin, laserShotSize, art.fireballFps, null, false, 0f, 6);
        if (go != null)
        {
            go.name = "BossLaser_Fireball";
            lines.Add(go);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - laserShotArtAngle);   // 그림의 비행 방향을 dir에 맞춤
            SpriteFxAnimator anim = go.GetComponent<SpriteFxAnimator>();
            if (anim != null) Destroy(anim);   // 한 번 재생 후 사라지지 않게 직접 프레임을 돌림
        }
        SpriteRenderer r = go != null ? go.GetComponent<SpriteRenderer>() : null;
        float scale = r != null && r.sprite != null ? laserShotSize / Mathf.Max(0.01f, r.sprite.bounds.size.x) : 1f;
        float d = 0f, time = 0f;
        bool hadArt = go != null;
        while (d < laserLength && boss.isBossLive && (!hadArt || go != null))   // 포효 등으로 지워지면 멈춤
        {
            float step = laserShotSpeed * TimeStop.Boss.deltaTime;
            Vector2 a = origin + dir * d, b = origin + dir * Mathf.Min(laserLength, d + step);
            if (!shotHit && DistanceToSegment(BossFireTrailPattern.PlayerPoint(), a, b) <= laserWidth * 0.5f && BossPattern.HitPlayer(laserDamage))
            {
                shotHit = true; LastHitCount++;
            }
            d += step; time += TimeStop.Boss.deltaTime;
            if (go != null)
            {
                go.transform.position = b;
                if (r != null)
                {
                    r.sprite = art.fireballFrames[(int)Mathf.Repeat(Mathf.FloorToInt(time * art.fireballFps), art.fireballFrames.Length)];
                    // 입에서 작게 나와 금방 커짐 (처음부터 큰 그림이면 꼬리가 얼굴을 덮고, 입에서 나오는 것처럼 보이지 않음)
                    go.transform.localScale = Vector3.one * scale * Mathf.Lerp(laserShotStartScale, 1f, Mathf.Clamp01(time / Mathf.Max(0.01f, laserShotGrowTime)));
                }
            }
            yield return null;
        }
        if (go != null) { lines.Remove(go); Destroy(go); }
        shotsAlive--;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        return Vector2.Distance(p, a + Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max(0.0001f, (b - a).sqrMagnitude)) * (b - a));
    }

    private Vector2 Origin(BossPattern boss) => (Vector2)boss.transform.position + laserMouthOffset;   // 조준 자세의 입 위치

    private static float LineAngle(LineRenderer l)
    {
        Vector3 d = l.GetPosition(1) - l.GetPosition(0);
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    private static void Remove(LineRenderer l)
    {
        if (l == null) return;
        lines.Remove(l.gameObject);
        Destroy(l.gameObject);
    }

    // 점이 origin에서 dir 방향 length 길이 직선(반폭 halfWidth) 안인지
    public static bool InLine(Vector2 point, Vector2 origin, Vector2 dir, float length, float halfWidth)
    {
        Vector2 d = point - origin;
        float along = Vector2.Dot(d, dir);
        if (along < 0f || along > length) return false;
        return Mathf.Abs(dir.x * d.y - dir.y * d.x) <= halfWidth;
    }

    public static void SetLine(LineRenderer l, Vector2 origin, Vector2 dir, float length)
    {
        l.SetPosition(0, origin);
        l.SetPosition(1, origin + dir * length);
    }

    // 바닥 선 그림 (보스 그림 바로 뒤 층, ClearAll로 지울 수 있게 목록에 등록)
    public static LineRenderer NewLine(string name, Color color, float width, BossPattern boss)
    {
        GameObject go = new GameObject(name);
        LineRenderer l = go.AddComponent<LineRenderer>();
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        l.sharedMaterial = lineMaterial;
        l.positionCount = 2;
        l.useWorldSpace = true;
        l.startWidth = l.endWidth = width;
        l.startColor = l.endColor = color;
        SpriteRenderer body = boss.GetComponent<SpriteRenderer>();
        l.sortingLayerID = body.sortingLayerID;
        l.sortingOrder = body.sortingOrder - 1;
        lines.Add(go);
        return l;
    }
}
