using UnityEngine;
using UnityEngine.UI;

// 화면 밖 대상의 방향 표시 (군락 둥지·중간보스·기지 공용)
// 둥근 양피지 판 + 종류마다 다른 색 테두리 + 가운데 그림(또는 글자) + 바깥에서 대상 쪽을 가리키는 세모 화살표 (판 위 무늬 그림은 markerRing을 넣었을 때만)
// 모양 값은 RunConfig '화면 밖 방향 표시' 칸. 쓰는 쪽은 Create → SetIcon/SetLabel → 매 프레임 Place
public class EdgeMarker : MonoBehaviour
{
    private RectTransform root, arrow;
    private Image icon;
    private Text label;
    private float size;

    // 겹침 풀기: 같은 쪽에 대상이 여럿이면 표시가 한자리에 포개짐. 매 프레임 자리를 잡은 뒤 서로 밀어내 나란히 놓음
    private static readonly System.Collections.Generic.List<EdgeMarker> shown = new System.Collections.Generic.List<EdgeMarker>();
    private static int resolvedFrame = -1;
    private Vector2 limit;                   // 가운데에서 갈 수 있는 최대 거리 (가로, 세로)
    private float scaleNow = 1f;
    private int placedFrame = -1;
    public static int LastOverlapCount { get; private set; }   // 확인용: 이번 프레임에 밀어낸 뒤에도 겹친 쌍 수

    private void OnEnable() { if (!shown.Contains(this)) shown.Add(this); }
    private void OnDisable() { shown.Remove(this); }

    private void LateUpdate()
    {
        if (resolvedFrame == Time.frameCount) return;
        resolvedFrame = Time.frameCount;
        float spacing = RunConfig.Instance.markerSpacing;
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 0; i < shown.Count; i++)
            {
                for (int j = i + 1; j < shown.Count; j++)
                {
                    EdgeMarker a = shown[i], b = shown[j];
                    if (a.placedFrame != Time.frameCount || b.placedFrame != Time.frameCount) continue;
                    Vector2 pa = a.root.anchoredPosition, pb = b.root.anchoredPosition, d = pb - pa;
                    float need = (a.size * a.scaleNow + b.size * b.scaleNow) * 0.5f * spacing;
                    if (d.magnitude >= need) continue;
                    // 화면 테두리를 따라 벌림: 위아래 변에 있으면 좌우로, 양옆 변에 있으면 위아래로
                    bool onSide = Mathf.Abs(pa.x) / Mathf.Max(1f, a.limit.x) > Mathf.Abs(pa.y) / Mathf.Max(1f, a.limit.y);
                    Vector2 along = onSide ? Vector2.up : Vector2.right;
                    float sign = Vector2.Dot(d, along) >= 0f ? 1f : -1f;
                    float push = (need - Mathf.Abs(Vector2.Dot(d, along))) * 0.5f;
                    a.root.anchoredPosition = a.Clamp(pa - along * sign * push);
                    b.root.anchoredPosition = b.Clamp(pb + along * sign * push);
                }
            }
        }
        int overlap = 0;
        for (int i = 0; i < shown.Count; i++)
            for (int j = i + 1; j < shown.Count; j++)
                if (shown[i].placedFrame == Time.frameCount && shown[j].placedFrame == Time.frameCount
                    && Vector2.Distance(shown[i].root.anchoredPosition, shown[j].root.anchoredPosition) < (shown[i].size * shown[i].scaleNow + shown[j].size * shown[j].scaleNow) * 0.5f * 0.98f) overlap++;
        LastOverlapCount = overlap;
    }

    private Vector2 Clamp(Vector2 p)
    {
        return new Vector2(Mathf.Clamp(p.x, -limit.x, limit.x), Mathf.Clamp(p.y, -limit.y, limit.y));
    }

    public static EdgeMarker Create(string name, Transform canvas, float size, Color accent, float alpha = 1f)
    {
        RunConfig rc = RunConfig.Instance;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform root = RunUI.Rect(name, canvas, mid, Vector2.zero, Vector2.one * size);
        EdgeMarker m = root.gameObject.AddComponent<EdgeMarker>();
        m.root = root;
        m.size = size;

        // 아래에서 위로: 그림자 → 판(어두운 테두리·색 띠·양피지) → 나침반 고리 → 그림·글자 → 화살표
        Image shadow = RunUI.Icon("Shadow", root, Circle, mid, rc.markerShadowOffset, Vector2.one * size);
        shadow.color = rc.markerShadowColor;
        // 테두리·색 띠·판은 한 장으로 구워 그림 (따로 겹치면 반투명일 때 가운데만 진해짐)
        RunUI.Icon("Disc", root, Disc(accent, rc), mid, Vector2.zero, Vector2.one * size);
        if (rc.markerRing != null)
        {
            Image ring = RunUI.Icon("Ring", root, rc.markerRing, mid, Vector2.zero, Vector2.one * size * rc.markerPlateRate);
            ring.color = rc.markerRingColor;
        }
        m.icon = RunUI.Icon("Icon", root, null, mid, Vector2.zero, Vector2.one * size * rc.markerIconRate);
        m.label = RunUI.Label("Label", root, "", Mathf.RoundToInt(size * rc.markerLabelRate), rc.parchmentTextColor, TextAnchor.MiddleCenter, mid, Vector2.zero, Vector2.one * size, 0f);
        RunUI.ApplyPanelFont(m.label);
        m.label.raycastTarget = false;
        m.label.gameObject.SetActive(false);

        Image arrow = RunUI.Icon("Arrow", root, Arrow(rc.markerArrowOutline), mid, Vector2.zero, Vector2.one * size * rc.markerArrowRate);
        arrow.color = accent;
        m.arrow = arrow.rectTransform;

        root.gameObject.AddComponent<CanvasGroup>().alpha = alpha * rc.markerAlpha;
        return m;
    }

    // 가운데 그림 (scale: 표시 크기 대비 그림 칸 크기. 그림에 여백이 많으면 1보다 크게)
    public void SetIcon(Sprite sprite, Color color, float scale, bool mirror = false, bool spriteMesh = false)
    {
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        icon.color = color;
        icon.useSpriteMesh = spriteMesh;
        icon.rectTransform.sizeDelta = Vector2.one * size * scale;
        icon.rectTransform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
    }

    // 가운데 글자 (그림 대신)
    public void SetLabel(string text)
    {
        label.text = text;
        label.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    public void Show(bool on)
    {
        if (gameObject.activeSelf != on) gameObject.SetActive(on);
    }

    public static bool OffScreen(Camera cam, Vector3 world)
    {
        Vector3 vp = cam.WorldToViewportPoint(world);
        return vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f;
    }

    // 화면 가운데에서 대상 쪽으로 뻗은 선이 화면 테두리와 만나는 곳에 두고, 화살표를 그쪽으로 돌림. 반환: 대상 방향 (화면 기준)
    public Vector2 Place(Camera cam, RectTransform area, Vector3 world, float scale)
    {
        RunConfig rc = RunConfig.Instance;
        Vector3 vp = cam.WorldToViewportPoint(world);
        Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
        Vector2 span = new Vector2(dir.x * area.rect.width, dir.y * area.rect.height);
        Vector2 inner = area.rect.size * 0.5f - Vector2.one * (size * rc.markerEdgePad);
        float tx = Mathf.Abs(span.x) > 0.0001f ? inner.x / Mathf.Abs(span.x) : float.MaxValue;
        float ty = Mathf.Abs(span.y) > 0.0001f ? inner.y / Mathf.Abs(span.y) : float.MaxValue;
        root.anchoredPosition = span * Mathf.Min(tx, ty);
        root.localScale = Vector3.one * scale;
        limit = new Vector2(Mathf.Max(0f, inner.x), Mathf.Max(0f, inner.y));
        scaleNow = scale;
        placedFrame = Time.frameCount;

        Vector2 nd = span.normalized;
        float bob = 1f + rc.markerArrowBob * Mathf.Sin(Time.unscaledTime * 7f);   // 바깥에서 살짝 들썩임
        arrow.anchoredPosition = nd * size * rc.markerArrowGap * bob;
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(nd.y, nd.x) * Mathf.Rad2Deg - 90f);   // 그림은 위쪽 세모
        return dir;
    }

    // 여러 표시가 같이 쓰는 그림 (처음 쓸 때 만들고 지우지 않음)
    private static Sprite circle, arrowSprite;
    private static Sprite Circle
    {
        get
        {
            if (circle == null) circle = UiCircleSprite.Create();
            return circle;
        }
    }

    // 바깥부터 어두운 테두리 → 색 띠 → 가는 선 → 양피지 판을 한 장에 그린 둥근 그림 (표시 색마다 하나씩)
    private static readonly System.Collections.Generic.Dictionary<Color, Sprite> discs = new System.Collections.Generic.Dictionary<Color, Sprite>();
    private static Sprite Disc(Color accent, RunConfig rc)
    {
        if (discs.TryGetValue(accent, out Sprite made) && made != null) return made;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "Edge Marker Disc";
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = n * 0.5f;
        float band = half * rc.markerBandRate, edge = half * (rc.markerPlateRate + rc.markerPlateEdge), plate = half * rc.markerPlateRate;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                Color c = Color.Lerp(rc.markerRimColor, accent, Mathf.Clamp01(band - r + 0.5f));
                c = Color.Lerp(c, rc.markerPlateEdgeColor, Mathf.Clamp01(edge - r + 0.5f));
                c = Color.Lerp(c, rc.markerPlateColor, Mathf.Clamp01(plate - r + 0.5f));
                c.a *= Mathf.Clamp01(half - r);
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply(false, true);
        made = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        discs[accent] = made;
        return made;
    }

    // 테두리가 있는 또렷한 세모 (위를 향함). 바탕이 흰색이라 표시 색이 그대로 입혀지고 테두리는 어둡게 남음
    private static Sprite Arrow(Color outline)
    {
        if (arrowSprite != null) return arrowSprite;
        const int w = 15, h = 12;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float half = (h - 1 - y) * (w * 0.5f - 0.5f) / (h - 1) + 0.5f;   // 아래가 넓고 위가 뾰족함
                float d = Mathf.Abs(x - (w - 1) * 0.5f);
                bool inside = d <= half;
                bool edge = inside && (d > half - 1.2f || y == 0);
                tex.SetPixel(x, y, !inside ? new Color(0f, 0f, 0f, 0f) : edge ? outline : Color.white);
            }
        }
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 16f);
        return arrowSprite;
    }
}
