using System.Collections.Generic;
using UnityEngine;

// 보스 패턴 그림 모음 (보스 프리팹에 붙임, 메뉴 MonNyang > 보스 이펙트 에셋 설정으로 연결)
public class BossFxArt : MonoBehaviour
{
    [Header("직선 불길 (FireWall_1·2 시트)")]
    public Sprite[] firewallRise;
    public Sprite[] firewallLoop;
    public Sprite[] firewallEnd;
    [Min(1f)] public float firewallFps = 14f;            // 불길 프레임 속도
    [Min(0.1f)] public float firewallSizeMul = 1.05f;    // 불길 그림 가로 = 판정 폭 x 배율, 조각이 과하게 겹치지 않게
    [Min(0.1f)] public float firewallSpacingMul = 1f;    // 불길 그림 간격 = 판정 폭 x 배율
    [Min(0.1f)] public float firewallThickness = 1.7f;   // 불길 그림 크기 추가 배율 (두껍고 높게. 간격은 그대로라 서로 겹쳐 빽빽해짐, 판정 폭은 그대로)
    [Min(0f)] public float firewallGlowWidth = 1.6f;     // 바닥 불빛 띠 폭 = 판정 폭 x 배율 (가장자리는 흐려짐, 0이면 없음)
    public Color firewallGlowColor = new Color(1f, 0.42f, 0.08f, 0.3f);   // 바닥 불빛 띠 색

    [Header("조준 레이저 불덩이 (Boss1_effect_0 둘째 줄)")]
    public Sprite[] fireballFrames;
    [Min(1f)] public float fireballFps = 16f;

    [Header("발자국 (boss1_footprint_clean: 터짐 / 금 / 흙먼지)")]
    public Sprite[] footprintBurst;
    public Sprite[] footprintCrack;
    public Sprite[] footprintDust;
    [Min(1f)] public float footprintFps = 16f;

    [Header("땅 불길 (Boss1_groundFire)")]
    public Sprite[] groundFireFrames;
    [Min(1f)] public float groundFireFps = 14f;
    [Min(0f)] public float groundFireFadeOut = 0.45f; // 상승·사그라듦 프레임 뒤에 마지막 불빛을 서서히 지울 시간

    [Header("기절 표시: 머리 위를 도는 반짝임 (게임 이펙트와 같은 그림체)")]
    [Min(1)] public int stunStarCount = 3;               // 도는 반짝임 수
    [Range(0.05f, 1f)] public float stunStarSize = 0.3f; // 반짝임 하나 크기 (가로 크기 대비)
    [Range(0.05f, 1f)] public float stunOrbitFlatten = 0.3f; // 도는 길 세로 비율 (납작한 원)
    public float stunOrbitSpeed = 200f;                  // 도는 빠르기 (도/초)
    public Color stunStarColor = new Color(1f, 0.97f, 0.85f, 0.92f); // 반짝임 색 (그림 색에 곱함)
    [Header("기절 표시 크기·위치 (stunFrames·stunFps는 옛 노란 만화 별 그림으로, 쓰지 않음)")]
    public Sprite[] stunFrames;
    [Min(1f)] public float stunFps = 8f;
    [Min(0.1f)] public float stunSizePlayer = 1.8f;      // 플레이어 머리 위 가로 크기 (월드)
    public float stunOffsetPlayer = 0.15f;               // 플레이어 머리 위 간격 (월드)
    [Min(0.1f)] public float stunSizeBoss = 3f;          // 보스 머리 위 가로 크기 (월드)
    [Range(0f, 1f)] public float stunBossHeadDrop = 0.3f; // 보스: 그림 위 끝에서 그림 높이의 이 비율만큼 내려온 곳 (정면 그림이라 머리가 그림 가운데쯤에 있음)

    [Header("돌진 준비 (Anjanath_dash_ready_00~05: 몸을 낮추고 → 코가 빛나고 → 귀를 세움)")]
    public Sprite[] dashReadyFrames;                     // 돌진 예고 동안 순서대로 한 번만 넘김 (애니메이터의 3장 반복은 깜빡거려 보임)

    [Header("몸 전체 동작 (내려찍기·포효하며 발 옮기기)")]
    public Sprite slamFrame;                             // 뛰어올랐다 내려찍는 그림 (Anjanath_dash_ready_06, 그림자 없음)
    public Sprite shadowSprite;                          // 뛰는 동안 바닥에 남는 그림자 (Anjanath_shadow)
    public Sprite[] roarWalkFrames;                      // 귀를 세우고 포효한 채 발을 옮기는 그림 (Anjanath_dash_00~09)

    [Header("숨고르기 눈 감기 (Boss_Anjanath_EyesClosed, 원본과 같은 이름)")]
    public Sprite[] eyesClosedFrames;

    // 머리 위 기절 표시 (DizzyStars.Stop 할 때까지 돎)
    public DizzyStars StunOn(Transform target, bool boss)
    {
        if (target == null) return null;
        SpriteRenderer body = target.GetComponent<SpriteRenderer>();
        float top = body != null ? body.bounds.max.y - target.position.y : 1f;
        float size = boss ? stunSizeBoss : stunSizePlayer;
        float height = boss && body != null ? top - body.bounds.size.y * stunBossHeadDrop : top + stunOffsetPlayer;
        using (new TimeStop.FxScope(boss ? TimeStop.Boss : TimeStop.Normal))
            return DizzyStars.Create(target, new Vector3(0f, height, 0f), size, stunStarCount, size * stunStarSize, stunOrbitFlatten, stunOrbitSpeed, stunStarColor);
    }
}

// 머리 위를 도는 반짝임 (기절 표시). 납작한 원을 따라 돌며, 앞쪽(아래)에 올 때 크고 진하고 뒤쪽에 갈 때 작고 옅음
public class DizzyStars : MonoBehaviour
{
    private readonly List<SpriteFxAnimator> stars = new List<SpriteFxAnimator>();
    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    private float radius, flatten, speed, angle;
    private StopClock clock = TimeStop.Normal;             // 보스 머리 위 별은 보스와 함께 느려짐
    private Color color;

    public static DizzyStars Create(Transform target, Vector3 offset, float width, int count, float starSize, float flatten, float speed, Color color)
    {
        Sprite sprite = SpriteFx.SparkleSprite(3);
        if (sprite == null) return null;
        GameObject root = new GameObject("Dizzy Stars");
        root.transform.SetParent(target, false);
        root.transform.position = target.position + offset;
        DizzyStars d = root.AddComponent<DizzyStars>();
        d.clock = TimeStop.FxClock;
        d.radius = width * 0.5f;
        d.flatten = flatten;
        d.speed = speed;
        d.color = color;
        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            SpriteFxAnimator a = SpriteFx.Loop(new[] { sprite }, root.transform, Vector3.zero, starSize, 1f, -1f, 9, color);
            if (a == null) continue;
            a.steady = true;
            d.stars.Add(a);
            d.renderers.Add(a.GetComponent<SpriteRenderer>());
        }
        d.LateUpdate();
        return d;
    }

    public static void Stop(DizzyStars d)
    {
        if (d == null) return;
        foreach (SpriteFxAnimator a in d.stars) SpriteFx.Stop(a);   // 서서히 사라짐
        d.enabled = false;
        Destroy(d.gameObject, 0.5f);
    }

    // SpriteFxAnimator(Update)가 크기·색을 정한 뒤에 자리·크기·진하기를 덮어씀
    private void LateUpdate()
    {
        angle += speed * clock.deltaTime;
        for (int i = 0; i < stars.Count; i++)
        {
            if (stars[i] == null) continue;
            float a = (angle + 360f * i / stars.Count) * Mathf.Deg2Rad;
            float near = 0.5f - 0.5f * Mathf.Sin(a);              // 1 = 앞쪽(아래), 0 = 뒤쪽(위)
            stars[i].transform.position = transform.position + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * flatten, 0f);
            stars[i].transform.localScale *= Mathf.Lerp(0.65f, 1.05f, near);
            Color c = renderers[i].color;
            renderers[i].color = new Color(c.r, c.g, c.b, c.a * Mathf.Lerp(0.5f, 1f, near));
        }
    }
}

// 보스 바닥 이펙트 앞뒤 정렬
// 이펙트는 플레이어·무기 층에 그려져 보스 몸 위에 떴음. 보스 그림과 겹치는 동안만 보스와 같은 층으로 옮겨,
// 보스 발 선보다 위(화면 뒤)에 있으면 보스 뒤에, 아래(앞)에 있으면 보스 앞에 그린다. 겹치지 않으면 원래 층 그대로 (나무·캠프에 가리지 않게)
public class BossDepthSort : MonoBehaviour
{
    public bool flat;                 // 바닥에 깔린 그림(예고 원·땅 금): 겹치면 항상 보스 아래
    public float baseOffset;          // 이펙트가 땅에 닿는 높이 (위치 기준, 월드)

    private SpriteRenderer target;
    private int homeLayer, homeOrder;
    private bool moved;

    public static BossDepthSort Attach(GameObject go, bool flat, float baseOffset = 0f)
    {
        if (go == null) return null;
        BossDepthSort s = go.GetComponent<BossDepthSort>();
        if (s == null) s = go.AddComponent<BossDepthSort>();
        s.flat = flat;
        s.baseOffset = baseOffset;
        s.Apply();
        return s;
    }

    private void LateUpdate() { Apply(); }

    private void Apply()
    {
        if (target == null)
        {
            target = GetComponent<SpriteRenderer>();
            if (target == null) return;
            homeLayer = target.sortingLayerID;
            homeOrder = target.sortingOrder;
        }
        BossPattern boss = BossPattern.Current;
        SpriteRenderer body = boss != null ? boss.Body : null;
        bool overlap = body != null && body.enabled && target.sprite != null && target.bounds.Intersects(body.bounds);
        if (!overlap)
        {
            if (moved) { target.sortingLayerID = homeLayer; target.sortingOrder = homeOrder; moved = false; }
            return;
        }
        bool behind = flat || transform.position.y + baseOffset > boss.FeetY;
        int order = body.sortingOrder + (behind ? -1 : 2);   // 앞쪽은 보스 자세 겹침 그림(+1)보다도 위
        if (target.sortingLayerID != body.sortingLayerID) target.sortingLayerID = body.sortingLayerID;
        if (target.sortingOrder != order) target.sortingOrder = order;
        moved = true;
    }
}

// 보스 착지 예고: 그림자 아래 붉은 범위 원 + 바깥에서 안으로 조여드는 고리 (그림자의 자식이라 그림자와 똑같이 움직임)
public class BossLandingMark : MonoBehaviour
{
    private SpriteRenderer ring;
    private float period;
    private Color color;

    public static GameObject Create(Transform shadow, float diameter, float flatten, Color color, float period)
    {
        Sprite sprite = UiCircleSprite.Range;
        SpriteFxAnimator disc = SpriteFx.Loop(new[] { sprite }, shadow, Vector3.zero, diameter, 1f, -1f, SpriteFx.Ground, color);
        if (disc == null) return null;
        TimeStop.Follow(disc.gameObject, TimeStop.Boss);
        disc.steady = true;
        disc.stretchY = flatten;
        disc.gameObject.name = "BossLanding_Warning";
        SpriteFxAnimator closing = SpriteFx.Loop(new[] { sprite }, disc.transform, Vector3.zero, diameter, 1f, -1f, SpriteFx.Ground, color);
        if (closing != null)
        {
            closing.steady = true;
            TimeStop.Follow(closing.gameObject, TimeStop.Boss);
            BossLandingMark mark = closing.gameObject.AddComponent<BossLandingMark>();
            mark.ring = closing.GetComponent<SpriteRenderer>();
            mark.period = Mathf.Max(0.1f, period);
            mark.color = color;
        }
        return disc.gameObject;
    }

    // SpriteFxAnimator(Update)가 크기·색을 정한 뒤에 덮어씀
    private void LateUpdate()
    {
        float k = Mathf.Repeat(TimeStop.Boss.time, period) / period;
        transform.localScale *= Mathf.Lerp(1.9f, 1f, k * k);
        ring.color = new Color(color.r, color.g, color.b, color.a * Mathf.Lerp(0.05f, 1f, k));
    }
}
