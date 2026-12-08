using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 중간급 패턴 '화염의 벽 1 : 조준 레이저'
// 보스 정지 → 플레이어를 따라 도는 붉은 조준선 → 흰색 깜빡임과 함께 각도 고정 → 고정 직선으로 레이저 발사
public class BossLaserPattern : MonoBehaviour, IBossPattern
{
    [Min(0f)] public float laserAimTime = 1.5f;     // 조준 시간 (붉은 조준선이 플레이어를 따라감)
    [Min(0f)] public float laserLockTime = 0.3f;    // 각도 고정 후 발사까지 (흰색 깜빡임)
    [Min(0f)] public float laserBeamTime = 0.3f;    // 레이저 유지 시간 (이 동안 닿으면 1회 피해)
    [Min(1f)] public float laserLength = 40f;       // 레이저 길이 (맵 끝까지)
    [Min(0.05f)] public float laserWidth = 0.8f;    // 레이저 판정 폭 = 빔 그림 폭
    [Min(0.01f)] public float aimLineWidth = 0.08f; // 조준선 그림 폭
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

    public IEnumerator Run(BossPattern boss)
    {
        boss.holdStill = true;
        LastHitCount = 0; MaxAngleChangeAfterLock = 0f;
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Anj_FireShoot);
        LineRenderer aim = NewLine("BossLaser_Aim", aimColor, aimLineWidth, boss);
        Vector2 dir = Vector2.right;

        float t = 0f;
        while (t < laserAimTime && boss.isBossLive && aim != null)
        {
            dir = ((Vector2)BossFireTrailPattern.PlayerPoint() - Origin(boss)).normalized;
            SetLine(aim, Origin(boss), dir, laserLength);
            t += Time.deltaTime;
            yield return null;
        }

        // 각도 고정 + 흰색 깜빡임 (이후 방향은 바뀌지 않음)
        LockedAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 origin = Origin(boss);
        t = 0f;
        while (t < laserLockTime && boss.isBossLive && aim != null)
        {
            SetLine(aim, origin, dir, laserLength);
            bool white = Mathf.FloorToInt(t * lockBlinkRate * 2f) % 2 == 0;
            aim.startColor = aim.endColor = white ? lockColor : aimColor;
            MaxAngleChangeAfterLock = Mathf.Max(MaxAngleChangeAfterLock, Mathf.Abs(Mathf.DeltaAngle(LockedAngle, LineAngle(aim))));
            t += Time.deltaTime;
            yield return null;
        }
        bool cleared = aim == null;   // 포효 등으로 지워졌으면 발사하지 않음
        Remove(aim);
        if (!boss.isBossLive || cleared) { boss.holdStill = false; yield break; }

        // 발사: 고정 직선 레이저, 유지 시간 동안 닿으면 1회 피해 (전용 그림 없음: 선 그림 임시)
        boss.GetComponent<Animator>().SetTrigger("BossFire");
        CameraShake.Play(0.12f, 0.2f);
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
            t += Time.deltaTime;
            yield return null;
        }
        Remove(beam);
        boss.holdStill = false;
    }

    private Vector2 Origin(BossPattern boss) => (Vector2)boss.transform.position + laserOriginOffset;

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
