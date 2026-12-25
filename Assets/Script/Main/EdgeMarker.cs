using System.Collections.Generic;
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

    // 자리 잡기: 화면 테두리(위쪽·왼쪽·오른쪽 HUD를 비켜 가는 닫힌 선 = ring)를 한 줄로 펴고, 표시마다 그 위의 거리(raw)를 구한 뒤
    // 겹치면 순서를 지킨 채 서로 벌리고(resolve), 화면의 표시(at)는 그 자리까지 테두리를 따라 미끄러짐. 가로질러 가거나 HUD 위를 지나지 않음
    private static readonly List<EdgeMarker> shown = new List<EdgeMarker>();
    private static readonly List<EdgeMarker> row = new List<EdgeMarker>();
    private static int resolvedFrame = -1;
    private static readonly Vector2[] ring = new Vector2[8];
    private static readonly float[] ringAt = new float[9];   // 꼭짓점까지의 거리, 마지막 = 둘레
    private static float ringPad = -1f;                      // 표시 크기에 맞춘 여백 기준 (천천히 따라감)
    private static float Lap => ringAt[8];
    private float angle, raw, key, at, spot;
    private Vector2 areaSize;
    private bool settled;                                    // 자리를 한 번이라도 잡았는지 (새로 나타나면 바로 제자리)
    private float scaleNow = 1f;
    private int placedFrame = -10;
    public static int LastOverlapCount { get; private set; }   // 확인용: 이번 프레임에 겹쳐 보이는 쌍 수
    public static int LastHudCount { get; private set; }       // 확인용: 이번 프레임에 HUD 자리를 침범한 표시 수
    public int BornFrame { get; private set; }                 // 확인용: 이 대상을 가리키기 시작한 프레임
    private float Width => size * scaleNow;

    private void OnEnable() { if (!shown.Contains(this)) shown.Add(this); }
    private void OnDisable() { shown.Remove(this); settled = false; }

    private void LateUpdate()
    {
        if (resolvedFrame == Time.frameCount) return;
        resolvedFrame = Time.frameCount;
        row.Clear();
        float widest = 0f;
        foreach (EdgeMarker m in shown)
        {
            if (m.placedFrame < Time.frameCount - 1) continue;   // Place는 Update나 LateUpdate에서 불림
            row.Add(m);
            widest = Mathf.Max(widest, m.Width);
        }
        if (row.Count == 0) { LastOverlapCount = LastHudCount = 0; ringPad = -1f; return; }
        RunConfig rc = RunConfig.Instance;
        float ease = rc.markerSlideTime > 0f ? 1f - Mathf.Exp(-Time.unscaledDeltaTime / rc.markerSlideTime) : 1f;
        ringPad = ringPad < widest ? widest : Mathf.Lerp(ringPad, widest, ease);   // 커질 때는 바로 (HUD를 침범하지 않게)
        float most = rc.markerSlideSpeed > 0f ? rc.markerSlideSpeed * Time.unscaledDeltaTime : float.MaxValue;
        BuildRing(row[0].areaSize, ringPad, rc);
        foreach (EdgeMarker m in row)
        {
            m.raw = Direction(m.angle, rc.markerCornerBlend * Mathf.Deg2Rad);
            // 순서를 정하는 값: 지금 자리를 조금 섞어, 거의 같은 방향의 둘이 프레임마다 앞뒤를 바꾸지 않게 함
            m.key = Mathf.Repeat(m.raw + (m.settled ? Around(m.at - m.raw) * rc.markerOrderHold : 0f), Lap);
        }
        Spread(rc.markerSpacing);
        LastHudCount = 0;
        foreach (EdgeMarker m in row)
        {
            if (!m.settled) m.BornFrame = Time.frameCount;
            m.at = Mathf.Repeat(m.settled ? m.at + Mathf.Clamp(Around(m.spot - m.at) * ease, -most, most) : m.spot, Lap);
            m.settled = true;
            m.root.anchoredPosition = Point(m.at);
            if (m.OverHud(rc)) LastHudCount++;
        }
        int overlap = 0;
        for (int i = 0; i < row.Count; i++)
            for (int j = i + 1; j < row.Count; j++)
                if (Vector2.Distance(row[i].root.anchoredPosition, row[j].root.anchoredPosition) < (row[i].Width + row[j].Width) * 0.5f * 0.98f) overlap++;
        LastOverlapCount = overlap;
    }

    // 확인용: 표시 원이 왼쪽 위·오른쪽 위·위쪽 HUD 자리에 들어갔는지
    private bool OverHud(RunConfig rc)
    {
        Vector2 p = root.anchoredPosition;
        float half = Width * 0.5f - 1f;
        float left = p.x - half + areaSize.x * 0.5f, right = areaSize.x * 0.5f - p.x - half, top = areaSize.y * 0.5f - p.y - half;
        return (left < areaSize.x * rc.markerKeepLeft.x && top < areaSize.y * rc.markerKeepLeft.y)
            || (right < areaSize.x * rc.markerKeepRight.x && top < areaSize.y * rc.markerKeepRight.y) || top < areaSize.y * rc.markerTopKeep;
    }

    // 표시 가운데가 지나는 닫힌 선 (왼쪽 아래부터 시계 반대 방향). 오른쪽 위·왼쪽 위는 HUD만큼 안으로 들어감
    private static void BuildRing(Vector2 area, float width, RunConfig rc)
    {
        float half = width * 0.5f, pad = width * rc.markerEdgePad;
        float x = Mathf.Max(1f, area.x * 0.5f - pad), y = Mathf.Max(1f, area.y * 0.5f - pad);
        float top = Mathf.Clamp(area.y * (0.5f - rc.markerTopKeep) - half, 1f, y);
        float rx = Mathf.Clamp(area.x * (0.5f - rc.markerKeepRight.x) - half, 1f, x), ry = Mathf.Clamp(area.y * (0.5f - rc.markerKeepRight.y) - half, -y, top);
        float lx = Mathf.Clamp(area.x * (0.5f - rc.markerKeepLeft.x) - half, 1f, x), ly = Mathf.Clamp(area.y * (0.5f - rc.markerKeepLeft.y) - half, -y, top);
        ring[0] = new Vector2(-x, -y); ring[1] = new Vector2(x, -y);
        ring[2] = new Vector2(x, ry); ring[3] = new Vector2(rx, ry); ring[4] = new Vector2(rx, top);
        ring[5] = new Vector2(-lx, top); ring[6] = new Vector2(-lx, ly); ring[7] = new Vector2(-x, ly);
        ringAt[0] = 0f;
        for (int i = 0; i < 8; i++) ringAt[i + 1] = ringAt[i] + Vector2.Distance(ring[i], ring[(i + 1) % 8]);
    }

    private static float Around(float d) { return Mathf.Repeat(d + Lap * 0.5f, Lap) - Lap * 0.5f; }   // 가까운 쪽으로 도는 거리

    private static Vector2 Point(float s)
    {
        s = Mathf.Repeat(s, Lap);
        int i = 0;
        while (i < 7 && s > ringAt[i + 1]) i++;
        return Vector2.Lerp(ring[i], ring[(i + 1) % 8], Mathf.InverseLerp(ringAt[i], ringAt[i + 1], s));
    }

    // 가운데에서 그 방향으로 뻗은 선이 처음 만나는 곳
    private static float Hit(float angle)
    {
        Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        float best = float.MaxValue, s = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = ring[i], e = ring[(i + 1) % 8] - a;
            float cross = dir.x * e.y - dir.y * e.x;
            if (Mathf.Abs(cross) < 0.0001f) continue;
            float t = (a.x * e.y - a.y * e.x) / cross, u = (a.x * dir.y - a.y * dir.x) / cross;
            if (t <= 0f || u < -0.0001f || u > 1.0001f || t >= best) continue;
            best = t;
            s = ringAt[i] + Mathf.Clamp01(u) * e.magnitude;
        }
        return s;
    }

    // HUD 모서리에서는 방향이 조금만 바뀌어도 만나는 곳이 수백 픽셀 건너뜀 → 앞뒤 각도를 평균 내 이어지게 함
    private static float Direction(float angle, float blend)
    {
        float middle = Hit(angle), sum = 0f;
        if (blend <= 0f) return middle;
        const int half = 8;
        for (int i = -half; i <= half; i++) sum += Around(Hit(angle + blend * i / half) - middle);
        return Mathf.Repeat(middle + sum / (half * 2 + 1), Lap);
    }

    private static float[] want = new float[0], gapTo = new float[0], shift = new float[0], blockSum = new float[0];
    private static int[] blockCount = new int[0];

    // 테두리 위에서 순서를 지키며 최소 간격으로 벌림. 겹친 묶음은 원래 자리들의 가운데에 모이므로, 대상이 조금 움직이면 결과도 조금만 움직임
    private static void Spread(float spacing)
    {
        int n = row.Count;
        row.Sort((a, b) => a.key.CompareTo(b.key));
        if (want.Length < n) { want = new float[n]; gapTo = new float[n]; shift = new float[n]; blockSum = new float[n]; blockCount = new int[n]; }
        if (n == 1) { row[0].spot = row[0].raw; return; }
        // 가장 넓게 빈 곳을 처음과 끝으로
        int cut = 0;
        float widest = -1f;
        for (int i = 0; i < n; i++)
        {
            float gap = Mathf.Repeat(row[(i + 1) % n].key - row[i].key, Lap);
            if (gap > widest) { widest = gap; cut = (i + 1) % n; }
        }
        if (cut > 0) { row.AddRange(row.GetRange(0, cut)); row.RemoveRange(0, cut); }
        float start = row[0].key;
        for (int i = 0; i < n; i++)
        {
            want[i] = Mathf.Repeat(row[i].key - start, Lap) + Around(row[i].raw - row[i].key);
            gapTo[i] = (row[i].Width + row[(i + 1) % n].Width) * 0.5f * spacing;
        }
        float total = 0f;
        for (int i = 0; i < n; i++) total += gapTo[i];
        float squeeze = Mathf.Min(1f, Lap * 0.98f / total);          // 너무 많아 다 못 놓으면 간격을 줄임
        for (int i = 0; i < n; i++) gapTo[i] *= squeeze;
        for (int pass = 0; pass < 3; pass++)
        {
            Settle(n);
            // 모퉁이에서는 테두리를 따라 잰 거리보다 실제 거리가 짧아 그만큼 더 벌림
            for (int i = 0; i + 1 < n; i++)
            {
                float real = Vector2.Distance(Point(start + shift[i]), Point(start + shift[i + 1])), need = (row[i].Width + row[i + 1].Width) * 0.5f * spacing * squeeze;
                if (real < need) gapTo[i] *= Mathf.Min(1.5f, need / Mathf.Max(1f, real));
            }
        }
        Settle(n);
        // 끝과 처음이 닿을 만큼 많으면 한 바퀴 안에 들어오게 줄임
        float length = shift[n - 1] - shift[0], room = Lap - gapTo[n - 1];
        float fit = length > room ? room / length : 1f, center = (shift[0] + shift[n - 1]) * 0.5f;
        for (int i = 0; i < n; i++) row[i].spot = Mathf.Repeat(start + center + (shift[i] - center) * fit, Lap);
    }

    private static void Settle(int n)
    {
        int blocks = 0;
        float offset = 0f;
        for (int i = 0; i < n; i++)
        {
            blockSum[blocks] = want[i] - offset;
            blockCount[blocks++] = 1;
            while (blocks > 1 && blockSum[blocks - 2] / blockCount[blocks - 2] > blockSum[blocks - 1] / blockCount[blocks - 1])
            {
                blockSum[blocks - 2] += blockSum[blocks - 1];
                blockCount[blocks - 2] += blockCount[blocks - 1];
                blocks--;
            }
            offset += gapTo[i];
        }
        int k = 0;
        offset = 0f;
        for (int b = 0; b < blocks; b++)
            for (int c = 0; c < blockCount[b]; c++, k++) { shift[k] = blockSum[b] / blockCount[b] + offset; offset += gapTo[k]; }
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

    // shown: 이미 표시가 떠 있으면 화면 안쪽으로 조금 더 들어와야 끔 (화면 끝에 걸친 대상의 표시가 깜빡이지 않게)
    public static bool OffScreen(Camera cam, Vector3 world, bool shown = false)
    {
        Vector3 vp = cam.WorldToViewportPoint(world);
        float m = shown ? RunConfig.Instance.markerHideInset : 0f;
        return vp.x < m || vp.x > 1f - m || vp.y < m || vp.y > 1f - m;
    }

    // 화면 가운데에서 대상 쪽으로 뻗은 선이 화면 테두리와 만나는 곳에 두고, 화살표를 그쪽으로 돌림. 반환: 대상 방향 (화면 기준)
    public Vector2 Place(Camera cam, RectTransform area, Vector3 world, float scale)
    {
        RunConfig rc = RunConfig.Instance;
        Vector3 vp = cam.WorldToViewportPoint(world);
        Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
        Vector2 span = new Vector2(dir.x * area.rect.width, dir.y * area.rect.height);
        angle = Mathf.Atan2(span.y, span.x);                 // 실제 자리는 LateUpdate에서 모든 표시를 모아 함께 정함
        areaSize = area.rect.size;
        root.localScale = Vector3.one * scale;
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
