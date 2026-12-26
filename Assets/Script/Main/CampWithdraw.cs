using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 등장 때 캠프 철수 연출: 캠프 영역 안 오브젝트(울타리·텐트·모닥불·상점·NPC·장식)가 바깥부터 안쪽 순서로 작아지며 투명해져 사라짐
// - 사라질 때 작은 먼지 (SpriteFx 재사용), 바닥 타일(Tilemap)은 그대로 둠
// - 사라진 뒤 충돌체를 꺼서 플레이어가 지나갈 수 있게 함 (씬 파일은 건드리지 않고 실행 중에만 처리)
// 수치는 RunConfig의 "캠프 철수" 항목
public class CampWithdraw : MonoBehaviour
{
    // 판마다 한 번 (철수하면 CampZone.Instance가 비워지고, 새 판은 씬을 다시 불러 새 캠프가 생김)
    public static void Run()
    {
        CampZone zone = CampZone.Instance;
        if (zone == null || zone.GetComponent<CampWithdraw>() != null) return;
        zone.gameObject.AddComponent<CampWithdraw>().StartCoroutine(Routine(zone));
        AudioManager.instance.PlaySfx(AudioManager.Sfx.Camp_Withdraw);
    }

    // 캠프 구조물 그림 전체 (그림자용): 캠프 묶음 아래, 영역 안. 캐릭터·투사체·코드가 만든 오브젝트 제외
    public static List<SpriteRenderer> Structures()
    {
        RunConfig rc = RunConfig.Instance;
        Rect area = CampZone.Area;
        float margin = rc.campWithdrawMargin;
        Rect zoneRect = Rect.MinMaxRect(area.xMin - margin, area.yMin - margin, area.xMax + margin, area.yMax + margin);
        List<SpriteRenderer> list = new List<SpriteRenderer>();
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (r.enabled && r.sprite != null && zoneRect.Contains((Vector2)r.transform.position) && UnderRoots(r.transform, rc.campWithdrawRoots) && !Excluded(r.transform)) list.Add(r);
        }
        return list;
    }

    private static IEnumerator Routine(CampZone zone)
    {
        RunConfig rc = RunConfig.Instance;
        float spread = rc != null ? rc.campWithdrawSpread : 1.2f;
        float fade = rc != null ? rc.campWithdrawFadeTime : 0.5f;
        float endScale = rc != null ? rc.campWithdrawEndScale : 0.6f;
        float margin = rc != null ? rc.campWithdrawMargin : 1f;
        float dust = rc != null ? rc.campWithdrawDustSize : 0.8f;

        Rect area = CampZone.Area;
        Rect zoneRect = Rect.MinMaxRect(area.xMin - margin, area.yMin - margin, area.xMax + margin, area.yMax + margin);
        Vector2 center = area.center;

        // 대상: 캠프 묶음(campWithdrawRoots) 아래, 영역 안 스프라이트 오브젝트 (바닥 타일·캐릭터·UI 제외, 부모가 이미 대상이면 부모만)
        // 맵 외곽 울타리·나뭇잎·구름 그림자·투사체 등은 묶음 밖이거나 영역 밖이라 남음
        string[] roots = rc != null ? rc.campWithdrawRoots : null;
        HashSet<Transform> set = new HashSet<Transform>();
        foreach (SpriteRenderer r in FindObjectsOfType<SpriteRenderer>())
        {
            if (!zoneRect.Contains((Vector2)r.transform.position)) continue;
            if (!UnderRoots(r.transform, roots)) continue;
            if (Excluded(r.transform)) continue;
            set.Add(Root(r.transform, zoneRect));
        }
        if (ShopKeeper.Instance != null) set.Add(ShopKeeper.Instance.transform);   // 상점 NPC는 울타리 아래쪽 밖에 서 있어도 함께 철수
        List<Transform> list = new List<Transform>();
        foreach (Transform t in set)
        {
            bool child = false;
            for (Transform p = t.parent; p != null; p = p.parent) if (set.Contains(p)) { child = true; break; }
            if (!child) list.Add(t);
        }

        float maxDist = 0.01f;
        foreach (Transform t in list) maxDist = Mathf.Max(maxDist, Norm(t.position, center, area));

        // 출입 금지 벽은 바로 해제 (몬스터 길찾기·밀어내기도 함께 꺼짐)
        zone.Withdraw();

        float last = 0f;
        foreach (Transform t in list)
        {
            float delay = (1f - Norm(t.position, center, area) / maxDist) * spread;   // 바깥(울타리)부터 안쪽 순서
            last = Mathf.Max(last, delay);
            zone.StartCoroutine(Vanish(t, delay, fade, endScale, dust));
        }
        yield return new WaitForSeconds(last + fade + 0.1f);
        Destroy(zone.GetComponent<CampWithdraw>());
    }

    // 영역 가장자리를 1로 보는 거리 (가로로 긴 캠프에서도 울타리가 먼저 사라지게)
    private static float Norm(Vector3 p, Vector2 c, Rect a)
    {
        float hx = Mathf.Max(0.01f, a.width * 0.5f), hy = Mathf.Max(0.01f, a.height * 0.5f);
        return Mathf.Max(Mathf.Abs(p.x - c.x) / hx, Mathf.Abs(p.y - c.y) / hy);
    }

    // 부모 중 하나의 이름이 캠프 묶음 목록에 있는지 (목록이 비어 있으면 모두 허용)
    private static bool UnderRoots(Transform t, string[] roots)
    {
        if (roots == null || roots.Length == 0) return true;
        for (Transform p = t; p != null; p = p.parent)
            foreach (string n in roots) if (n == p.name) return true;
        return false;
    }

    private static bool Excluded(Transform t)
    {
        if (t.GetComponentInParent<Player>() != null) return true;
        if (t.GetComponentInParent<Enemy>() != null) return true;
        if (t.GetComponentInParent<MiniBoss>() != null) return true;
        if (t.GetComponentInParent<Canvas>() != null) return true;
        if (t.GetComponentInParent<CampZoneGenerated>() != null) return true;
        Rigidbody2D rb = t.GetComponentInParent<Rigidbody2D>();
        if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic && t.GetComponentInParent<ShopKeeper>() == null) return true;   // 움직이는 물체(투사체·아이템 등), 고정 물체(텐트 등)는 포함
        return false;
    }

    // 같은 캠프 영역 안에 있는 가장 위 부모 (Camp Zone 자체는 남김)
    private static Transform Root(Transform t, Rect zoneRect)
    {
        while (t.parent != null && t.parent.GetComponent<CampZone>() == null
               && zoneRect.Contains((Vector2)t.parent.position) && t.parent.GetComponent<SpriteRenderer>() != null)
            t = t.parent;
        return t;
    }

    private static IEnumerator Vanish(Transform t, float delay, float fade, float endScale, float dust)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (t == null) yield break;
        foreach (Collider2D c in t.GetComponentsInChildren<Collider2D>()) c.enabled = false;
        SpriteRenderer main = t.GetComponentInChildren<SpriteRenderer>();
        Vector3 feet = main != null ? new Vector3(main.bounds.center.x, main.bounds.min.y, 0f) : t.position;
        SpriteFx.BossStepDust(feet, dust, false);

        SpriteRenderer[] rs = t.GetComponentsInChildren<SpriteRenderer>();
        float[] a0 = new float[rs.Length];
        for (int i = 0; i < rs.Length; i++) a0[i] = rs[i].color.a;
        Vector3 s0 = t.localScale;
        float e = 0f;
        while (e < fade && t != null)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / fade);
            t.localScale = s0 * Mathf.Lerp(1f, endScale, k);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                Color col = rs[i].color; col.a = a0[i] * (1f - k); rs[i].color = col;
            }
            yield return null;
        }
        if (t != null) t.gameObject.SetActive(false);
    }
}
