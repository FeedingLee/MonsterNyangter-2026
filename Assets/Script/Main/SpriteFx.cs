using System.Collections.Generic;
using UnityEngine;

// 이펙트 시트에서 프레임을 잘라 짧은 애니메이션 이펙트로 재생
// 시트 1 (effect_1): 흙먼지, 땅 터짐, 타격 별, 불꽃 폭발, 경고 원/기둥, 금빛 고리, 소용돌이, 물보라, "!!"
// 시트 2 (Weapon_effect_1): 무기별 이펙트 (쌍검 / 활 / 대검 / 헤비보우건 / 랜스 한 줄씩)
// 시트 3 (sub_effect_1): 반짝임, 금빛 궤적, 마법진(금/보라/파랑), 초승달 검기, 거품, 물결, 작은 불꽃, 빛줄기, 구름 등
// 시트는 한 장짜리 스프라이트라 실행 중에 영역을 잘라 쓰고, 잘라 둔 스프라이트는 다시 쓴다.
// 대부분의 이펙트는 오른쪽을 향해 그려져 있어 방향(각도)을 주면 그쪽으로 돌려서 재생한다.
//
// 그리는 순서 (sortingOffset)
//   0 이상  : 무기 레이어 위 (무기, 보스, 탄환보다 앞) - 공격 궤적, 폭발 등
//   음수    : 플레이어 레이어에서 캐릭터 바로 뒤 (몬스터보다는 앞) - 캐릭터에 붙는 오라, 발밑 이펙트
//   Ground  : 몬스터 레이어 맨 아래 (바닥 범위 표시)
// 캐릭터에 붙는 이펙트는 반드시 음수로 그려 캐릭터를 가리지 않게 한다.
public static partial class SpriteFx
{
    public const int Ground = -100;

    private static readonly Dictionary<(Texture2D, Rect), Sprite> cache = new Dictionary<(Texture2D, Rect), Sprite>();

    public static Sprite Crop(Sprite sheet, Rect rect)
    {
        if (sheet == null)
            return null;

        Texture2D texture = sheet.texture;
        Rect clamped = Rect.MinMaxRect(
            Mathf.Clamp(rect.xMin, 0f, texture.width - 1f), Mathf.Clamp(rect.yMin, 0f, texture.height - 1f),
            Mathf.Clamp(rect.xMax, 1f, texture.width), Mathf.Clamp(rect.yMax, 1f, texture.height));

        if (cache.TryGetValue((texture, clamped), out Sprite cached) && cached != null)
            return cached;

        Sprite sprite = SoftCrop(texture, clamped, sheet.pixelsPerUnit);
        if (sprite == null)
        {
            sprite = Sprite.Create(texture, clamped, new Vector2(0.5f, 0.5f), sheet.pixelsPerUnit);
        }
        sprite.name = "Fx " + clamped;
        cache[(texture, clamped)] = sprite;
        return sprite;
    }

    // 시트 픽셀 (텍스처당 한 번만 읽음)
    private static readonly Dictionary<Texture2D, Color32[]> sheetPixels = new Dictionary<Texture2D, Color32[]>();

    // 시트의 영역을 새 텍스처로 복사하면서 가장자리 알파를 서서히 0으로 만든다.
    // 시트의 반투명 배경·옆 프레임이 잘린 면에 걸려 네모 경계가 보이는 것을 막음
    private static Sprite SoftCrop(Texture2D texture, Rect rect, float ppu)
    {
        float feather = Config != null ? Config.effectEdgeFeather : 0f;
        if (feather <= 0f)
            return null;

        Color32[] src = ReadSheet(texture);
        if (src == null)
            return null;

        int x0 = Mathf.RoundToInt(rect.xMin), y0 = Mathf.RoundToInt(rect.yMin);
        int w = Mathf.Max(1, Mathf.RoundToInt(rect.width)), h = Mathf.Max(1, Mathf.RoundToInt(rect.height));
        w = Mathf.Min(w, texture.width - x0);
        h = Mathf.Min(h, texture.height - y0);
        float f = Mathf.Min(feather, w * 0.25f, h * 0.25f);
        LoadCuts();
        byte[] owner = null;
        bool hasMask = frameId.TryGetValue((texture, rect), out byte id) && TryOwner(texture, out owner);

        Color32[] dst = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float fy = Mathf.Min(y + 0.5f, h - y - 0.5f);
            int mode = SheetMode(texture, y0 + y);
            for (int x = 0; x < w; x++)
            {
                Color32 c = KeyPixel(src[(y0 + y) * texture.width + x0 + x], mode);
                if (hasMask && owner[(y0 + y) * texture.width + x0 + x] != id) c.a = 0;   // 옆 칸·위아래 줄 그림 지움
                float edge = Mathf.Min(fy, Mathf.Min(x + 0.5f, w - x - 0.5f));
                if (f > 0f && edge < f)
                {
                    float k = edge / f;
                    c.a = (byte)(c.a * k * k * (3f - 2f * k));
                }
                dst[y * w + x] = c;
            }
        }

        if (Config != null && Is(Config.fxObject1, texture) && rect.center.y > texture.height * 0.8f) EvenCircleFill(dst, w, h);   // 붉은 조준 원 줄

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "Fx " + texture.name;
        tex.filterMode = texture.filterMode;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(dst);
        tex.Apply(false, true);
        Vector2 pivot = framePivot.TryGetValue((texture, rect), out Vector2 pv) ? pv : new Vector2(0.5f, 0.5f);   // 바닥 기준 줄은 바닥 가운데
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
        // 실제 그림이 차지하는 영역 (범위 표시를 실제 범위 크기에 맞출 때 사용)
        int ax0 = w, ay0 = h, ax1 = -1, ay1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (dst[y * w + x].a > 60) { ax0 = Mathf.Min(ax0, x); ax1 = Mathf.Max(ax1, x); ay0 = Mathf.Min(ay0, y); ay1 = Mathf.Max(ay1, y); }
        if (ax1 >= 0) artBounds[sprite] = new RectInt(ax0, ay0, ax1 - ax0 + 1, ay1 - ay0 + 1);
        return sprite;
    }

    // 붉은 조준 원(Object_effect_1 첫 줄) 안쪽 채움을 고르게
    // 원본은 안쪽 투명도가 네모난 덩어리로 져 있어, 옅은 부분을 걷어 내면 원 한가운데가 네모나게 뚫려 보임.
    // 밝은 고리 선 안쪽의 어두운 채움만 가장자리 진하기에 맞춰 다시 칠한다 (고리·가시 그림은 그대로, 고리가 끊긴 프레임은 건드리지 않음)
    private static void EvenCircleFill(Color32[] px, int w, int h)
    {
        const int rays = 32;
        int x0 = w, x1 = -1, y0 = h, y1 = -1;
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (c.a <= 120 || Mathf.Max(c.r, Mathf.Max(c.g, c.b)) <= 200) continue;
            int x = i % w, y = i / w;
            if (x < x0) x0 = x; if (x > x1) x1 = x;
            if (y < y0) y0 = y; if (y > y1) y1 = y;
        }
        if (x1 - x0 < 20 || y1 - y0 < 20) return;
        float cx = (x0 + x1 + 1) * 0.5f, cy = (y0 + y1 + 1) * 0.5f, reach = Mathf.Max(x1 - x0, y1 - y0) * 0.5f;

        // 가운데에서 밖으로 나가며 처음 만나는 고리 선까지의 거리 (방향마다)
        float[] rad = new float[rays];
        List<float> found = new List<float>();
        for (int i = 0; i < rays; i++)
        {
            float th = Mathf.PI * 2f * i / rays, dx = Mathf.Cos(th), dy = Mathf.Sin(th);
            for (float r = reach * 0.3f; r < reach; r += 1f)
            {
                int x = (int)(cx + dx * r), y = (int)(cy + dy * r);
                if (x < 0 || y < 0 || x >= w || y >= h) break;
                Color32 c = px[y * w + x];
                if (c.a > 120 && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 200) { rad[i] = r; found.Add(r); break; }
            }
        }
        if (found.Count < rays * 2 / 3) return;
        found.Sort();
        float median = found[found.Count / 2];
        for (int i = 0; i < rays; i++) if (rad[i] <= 0f) rad[i] = median;

        // 픽셀마다 고리 선까지의 비율(0 = 가운데, 1 = 고리 선)과 가장자리 쪽 채움 진하기
        float[] ratio = new float[px.Length];
        double sum = 0;
        int count = 0;
        for (int i = 0; i < px.Length; i++)
        {
            float dx = i % w + 0.5f - cx, dy = i / w + 0.5f - cy;
            float a = Mathf.Repeat(Mathf.Atan2(dy, dx), Mathf.PI * 2f) / (Mathf.PI * 2f) * rays;
            int k = (int)a % rays;
            float limit = Mathf.Lerp(rad[k], rad[(k + 1) % rays], a - Mathf.Floor(a));
            float t = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Max(1f, limit);
            ratio[i] = t;
            Color32 c = px[i];
            if (t > 0.6f && t < 0.9f && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 150) { sum += c.a; count++; }
        }
        if (count == 0) return;
        float edge = (float)(sum / count), center = Config != null ? Config.fxCircleFillCenter : 0.8f;
        for (int i = 0; i < px.Length; i++)
        {
            float t = ratio[i];
            if (t >= 1f) continue;
            Color32 c = px[i];
            float dark = Mathf.Clamp01((190f - Mathf.Max(c.r, Mathf.Max(c.g, c.b))) / 50f);   // 어두운 채움만 (밝은 고리·가시는 제외)
            dark = dark * dark * (3f - 2f * dark) * Mathf.Clamp01((1f - t) / 0.08f);
            if (dark <= 0f) continue;
            float target = edge * Mathf.Lerp(center, 1f, t * t);
            c.a = (byte)Mathf.Clamp(Mathf.Lerp(c.a, target, dark), 0f, 255f);
            px[i] = c;
        }
    }

    // ---------------------------------------------------------------
    // 격자 칸 → 실제 그림 영역 맞춤
    // 시트의 그림은 칸을 조금씩 넘거나 칸 가운데에서 벗어나 있어, 네모로 자르면 옆 칸·위아래 줄 그림이 섞여 직선으로 잘려 보임.
    // 시트 전체에서 이어진 그림 덩어리를 찾아 덩어리마다 어느 프레임 것인지 정하고, 프레임은 자기 덩어리만 그린다.
    // ---------------------------------------------------------------
    private static readonly Dictionary<Rect[], Rect[]> refitCache = new Dictionary<Rect[], Rect[]>();
    private static readonly Dictionary<(Texture2D, Rect), byte> frameId = new Dictionary<(Texture2D, Rect), byte>();   // 자른 영역 → 프레임 번호

    private static readonly Dictionary<Sprite, RectInt> artBounds = new Dictionary<Sprite, RectInt>();

    // 그림 가로 폭이 size가 되도록 하는 재생 크기 (자른 칸의 빈 여백 제외)
    private static float ArtFit(Sprite s, float size)
    {
        if (s == null || !artBounds.TryGetValue(s, out RectInt a) || a.width <= 0) return size;
        return size * s.rect.width / a.width;
    }

    // 그림 가로:세로 비 (납작한 고리를 원으로 늘릴 때)
    private static float ArtAspect(Sprite s)
    {
        if (s == null || !artBounds.TryGetValue(s, out RectInt a) || a.height <= 0) return s != null ? s.rect.width / Mathf.Max(1f, s.rect.height) : 1f;
        return (float)a.width / a.height;
    }

    // 시트 한 장의 픽셀 주인 (0 = 없음, 그 외 = 줄 x 열 수 + 칸 + 1) 과 프레임마다 그림 영역
    private class FrameMap
    {
        public byte[] owner;
        public RectInt[] box;
    }

    private static readonly Dictionary<Texture2D, FrameMap> frameMaps = new Dictionary<Texture2D, FrameMap>();

    private static bool TryOwner(Texture2D tex, out byte[] owner)
    {
        bool found = frameMaps.TryGetValue(tex, out FrameMap map);
        owner = found ? map.owner : null;
        return found;
    }

    private const int ArtAlpha = 40;          // 이보다 진하면 그림
    private const int TailGrow = 14;          // 그림에 이어진 옅은 꼬리를 포함하는 거리 (픽셀)
    private const float CoreRatio = 0.15f;    // 프레임에서 가장 큰 덩어리의 이 비율 이상이면 본체, 그보다 작으면 튄 조각

    private static FrameMap MapOf(Texture2D tex, Fx f)
    {
        if (frameMaps.TryGetValue(tex, out FrameMap done))
            return done;
        Color32[] src = ReadSheet(tex);
        if (src == null)
            return null;
        done = Analyze(src, tex.width, tex.height, f, SheetModes(tex));
        frameMaps[tex] = done;
        return done;
    }

    // 줄마다 배경 처리 방식 (설정·텍스처를 읽으므로 메인 스레드에서 미리)
    private static int[] SheetModes(Texture2D tex)
    {
        LoadCuts();
        int[] modes = new int[tex.height];
        for (int y = 0; y < modes.Length; y++) modes[y] = SheetMode(tex, y);
        return modes;
    }

    // 픽셀 배열만으로 계산 (유니티 오브젝트를 건드리지 않아 다른 스레드에서도 부를 수 있음)
    private static FrameMap Analyze(Color32[] src, int W, int H, Fx f, int[] modes)
    {
        int cols = GridDef[(int)f, 2], rows = GridDef[(int)f, 3];
        float cw = (float)W / cols, ch = (float)H / rows;

        byte[] alpha = new byte[W * H];
        for (int y = 0; y < H; y++)
        {
            int mode = modes[y];
            for (int x = 0; x < W; x++) alpha[y * W + x] = KeyPixel(src[y * W + x], mode).a;
        }

        // 1) 이어진 덩어리 (가로 구간을 윗줄 구간과 합침, 대각선 포함)
        List<int> parent = new List<int> { 0 };
        System.Func<int, int> root = i => { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; };
        int[] label = new int[W * H];
        List<Vector3Int> prev = new List<Vector3Int>(), cur = new List<Vector3Int>();
        for (int y = 0; y < H; y++)
        {
            cur.Clear();
            int p = 0;
            for (int x = 0; x < W; x++)
            {
                if (alpha[y * W + x] <= ArtAlpha) continue;
                int start = x;
                while (x < W && alpha[y * W + x] > ArtAlpha) x++;
                while (p < prev.Count && prev[p].y < start) p++;
                int id = 0;
                for (int q = p; q < prev.Count && prev[q].x <= x; q++)
                {
                    int other = root(prev[q].z);
                    if (id == 0) id = other;
                    else if (other != id) parent[other] = id;
                }
                if (id == 0) { id = parent.Count; parent.Add(id); }
                cur.Add(new Vector3Int(start, x, id));
                for (int i = start; i < x; i++) label[y * W + i] = id;
            }
            List<Vector3Int> swap = prev; prev = cur; cur = swap;
        }

        // 2) 덩어리별 크기·중심·영역
        int n = parent.Count;
        int[] area = new int[n], x0 = new int[n], y0 = new int[n], x1 = new int[n], y1 = new int[n], row = new int[n], col = new int[n];
        double[] sx = new double[n], sy = new double[n];
        for (int i = 0; i < n; i++) { x0[i] = y0[i] = int.MaxValue; x1[i] = y1[i] = -1; }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int k = label[y * W + x];
                if (k == 0) continue;
                k = root(k);
                label[y * W + x] = k;
                area[k]++; sx[k] += x; sy[k] += y;
                if (x < x0[k]) x0[k] = x; if (x > x1[k]) x1[k] = x;
                if (y < y0[k]) y0[k] = y; if (y > y1[k]) y1[k] = y;
            }
        List<int> blobs = new List<int>();
        for (int i = 1; i < n; i++)
            if (area[i] > 0) { blobs.Add(i); sx[i] /= area[i]; sy[i] /= area[i]; }

        // 3) 줄 → 칸 배정: 칸 가운데에서 시작해 실제 그림이 모인 가운데로 기준을 옮겨 가며 가장 가까운 곳으로
        float[] rowMid = new float[rows];
        for (int r = 0; r < rows; r++) rowMid[r] = H - (r + 0.5f) * ch;
        Settle(blobs, sy, area, rowMid, row);
        for (int r = 0; r < rows; r++)
        {
            float[] colMid = new float[cols];
            for (int c = 0; c < cols; c++) colMid[c] = (c + 0.5f) * cw;
            Settle(blobs.FindAll(i => row[i] == r), sx, area, colMid, col);
        }

        // 4) 튄 작은 조각은 가장 가까운 본체 쪽으로
        int cells = rows * cols;
        int[] big = new int[cells];
        foreach (int i in blobs) { int c = row[i] * cols + col[i]; big[c] = Mathf.Max(big[c], area[i]); }
        RectInt[] box = new RectInt[cells];
        foreach (int i in blobs)
        {
            int c = row[i] * cols + col[i];
            if (area[i] >= big[c] * CoreRatio) box[c] = Join(box[c], x0[i], y0[i], x1[i], y1[i]);
        }
        RectInt[] core = (RectInt[])box.Clone();
        byte[] frameOf = new byte[n];
        foreach (int i in blobs)
        {
            int c = row[i] * cols + col[i];
            if (area[i] < big[c] * CoreRatio)
            {
                float own = Gap(core[c], sx[i], sy[i]), near = own;
                int to = c;
                for (int k = 0; k < cells; k++)
                {
                    float g = core[k].width > 0 ? Gap(core[k], sx[i], sy[i]) : float.MaxValue;
                    if (g < near) { near = g; to = k; }
                }
                if (near < own * 0.5f - 1f) c = to;
            }
            frameOf[i] = (byte)(c + 1);
            box[c] = Join(box[c], x0[i], y0[i], x1[i], y1[i]);
        }

        // 5) 픽셀 주인: 그림 + 이어진 옅은 꼬리
        byte[] owner = new byte[W * H];
        List<int> edge = new List<int>(), next = new List<int>();
        for (int i = 0; i < owner.Length; i++)
        {
            if (label[i] == 0) continue;
            owner[i] = frameOf[label[i]];
            edge.Add(i);
        }
        for (int step = 0; step < TailGrow && edge.Count > 0; step++)
        {
            next.Clear();
            foreach (int i in edge)
            {
                int x = i % W;
                if (x > 0) Grow(i - 1, owner[i], owner, alpha, next);
                if (x < W - 1) Grow(i + 1, owner[i], owner, alpha, next);
                if (i >= W) Grow(i - W, owner[i], owner, alpha, next);
                if (i < owner.Length - W) Grow(i + W, owner[i], owner, alpha, next);
            }
            List<int> swap = edge; edge = next; next = swap;
        }

        // 6) 그림으로 완전히 둘러싸인 안쪽(조준 원 안의 옅은 바탕 등)은 꼬리 거리보다 멀어도 그 그림 것
        //    시트 가장자리에서 주인 없는 픽셀만 밟고 닿는 곳이 바깥이고, 닿지 못한 주인 없는 픽셀이 안쪽 (안 채우면 원 한가운데가 네모나게 뚫림)
        bool[] outside = new bool[W * H];
        int[] stack = new int[W * H];
        int sp = 0;
        for (int x = 0; x < W; x++)
        {
            if (owner[x] == 0 && !outside[x]) { outside[x] = true; stack[sp++] = x; }
            int t = (H - 1) * W + x;
            if (owner[t] == 0 && !outside[t]) { outside[t] = true; stack[sp++] = t; }
        }
        for (int y = 0; y < H; y++)
        {
            int l = y * W, r = y * W + W - 1;
            if (owner[l] == 0 && !outside[l]) { outside[l] = true; stack[sp++] = l; }
            if (owner[r] == 0 && !outside[r]) { outside[r] = true; stack[sp++] = r; }
        }
        while (sp > 0)
        {
            int i = stack[--sp], x = i % W;
            if (x > 0 && owner[i - 1] == 0 && !outside[i - 1]) { outside[i - 1] = true; stack[sp++] = i - 1; }
            if (x < W - 1 && owner[i + 1] == 0 && !outside[i + 1]) { outside[i + 1] = true; stack[sp++] = i + 1; }
            if (i >= W && owner[i - W] == 0 && !outside[i - W]) { outside[i - W] = true; stack[sp++] = i - W; }
            if (i < owner.Length - W && owner[i + W] == 0 && !outside[i + W]) { outside[i + W] = true; stack[sp++] = i + W; }
        }
        for (int y = 0; y < H; y++)
        {
            byte last = 0;                                   // 같은 줄에서 바로 왼쪽에 있는 그림 = 이 안쪽을 둘러싼 그림
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (owner[i] != 0) last = owner[i];
                else if (!outside[i]) owner[i] = last;
            }
        }

        return new FrameMap { owner = owner, box = box };
    }

    private static void Grow(int i, byte id, byte[] owner, byte[] alpha, List<int> next)
    {
        if (owner[i] != 0 || alpha[i] == 0) return;
        owner[i] = id;
        next.Add(i);
    }

    // 1차원 묶기: 가장 가까운 기준에 배정 → 기준을 배정된 덩어리들의 가운데로 (큰 덩어리 우선) 반복
    private static void Settle(List<int> blobs, double[] pos, int[] area, float[] mid, int[] result)
    {
        for (int pass = 0; pass < 12; pass++)
        {
            double[] sum = new double[mid.Length], weight = new double[mid.Length];
            foreach (int i in blobs)
            {
                int best = 0;
                for (int k = 1; k < mid.Length; k++)
                    if (System.Math.Abs(pos[i] - mid[k]) < System.Math.Abs(pos[i] - mid[best])) best = k;
                result[i] = best;
                double w = System.Math.Sqrt(area[i]);
                sum[best] += pos[i] * w;
                weight[best] += w;
            }
            for (int k = 0; k < mid.Length; k++)
                if (weight[k] > 0) mid[k] = (float)(sum[k] / weight[k]);
        }
    }

    private static RectInt Join(RectInt b, int x0, int y0, int x1, int y1)
    {
        if (b.width <= 0) return new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        int xMin = Mathf.Min(b.xMin, x0), yMin = Mathf.Min(b.yMin, y0);
        return new RectInt(xMin, yMin, Mathf.Max(b.xMax, x1 + 1) - xMin, Mathf.Max(b.yMax, y1 + 1) - yMin);
    }

    private static float Gap(RectInt b, double x, double y)
    {
        float dx = Mathf.Max(0f, Mathf.Max(b.xMin - (float)x, (float)x - b.xMax)), dy = Mathf.Max(0f, Mathf.Max(b.yMin - (float)y, (float)y - b.yMax));
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static Rect[] Refit(Sprite sheet, Rect[] cells)
    {
        if (refitCache.TryGetValue(cells, out Rect[] done))
            return done;
        Texture2D tex = sheet.texture;
        Fx f = rowSheet[cells];
        Vector2Int at = rowCell[cells];                          // x = 줄, y = 시작 칸
        FrameMap map = cells.Length > 0 ? MapOf(tex, f) : null;
        if (map == null)
            return cells;
        int W = tex.width, H = tex.height, first = at.x * GridDef[(int)f, 2] + at.y;

        // 1) 줄 공통 크기
        RectInt[] boxes = new RectInt[cells.Length];
        float rw = 0f, rh = 0f;
        int ground = int.MaxValue, top = int.MinValue;
        for (int i = 0; i < cells.Length; i++)
        {
            RectInt b = map.box[first + i];
            if (b.width <= 0) b = new RectInt((int)cells[i].center.x, (int)cells[i].center.y, 1, 1);   // 빈 칸
            boxes[i] = b;
            rw = Mathf.Max(rw, b.width + 16f);
            rh = Mathf.Max(rh, b.height + 16f);
            ground = Mathf.Min(ground, b.yMin);
            top = Mathf.Max(top, b.yMax);
        }
        // 재생 크기는 자른 칸의 가로 폭 기준이라, 칸 폭이 정해진 줄은 빈 여백을 더해 화면에 보이는 크기를 유지
        if (RowWidth.TryGetValue((int)f * 100 + at.x, out float wide)) rw = Mathf.Max(rw, wide);

        // 2) 기준점: 바닥 기준 줄은 바닥선, 고리는 무게중심 / 아래 고리 중심, 나머지는 그림 가운데
        bool bottom = bottomRows.Contains(cells);
        if (bottom) rh = top - ground + 16f;
        anchorMode.TryGetValue(cells, out int am);
        Color32[] src = am > 0 ? ReadSheet(tex) : null;
        Vector2[] centers = new Vector2[cells.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            RectInt b = boxes[i];
            centers[i] = b.center;
            if (am == 0) continue;
            int yTop = am == 2 ? b.yMin + Mathf.RoundToInt(b.height * 0.4f) : b.yMax - 1;
            byte id = (byte)(first + i + 1);
            double sumX = 0, sumY = 0, n = 0;
            for (int y = b.yMin; y <= yTop; y++)
            {
                int mode = SheetMode(tex, y);
                for (int x = b.xMin; x < b.xMax; x++)
                {
                    if (map.owner[y * W + x] != id) continue;
                    int a = KeyPixel(src[y * W + x], mode).a;
                    if (a <= ArtAlpha) continue;
                    sumX += x * a; sumY += y * a; n += a;
                }
            }
            if (n > 0) centers[i] = new Vector2((float)(sumX / n), (float)(sumY / n));
            rw = Mathf.Max(rw, 2f * Mathf.Max(centers[i].x - b.xMin, b.xMax - centers[i].x) + 16f);
            rh = Mathf.Max(rh, 2f * Mathf.Max(centers[i].y - b.yMin, b.yMax - centers[i].y) + 16f);
        }
        rw = Mathf.Min(W, Mathf.Ceil(rw));
        rh = Mathf.Min(H, Mathf.Ceil(rh));

        Rect[] result = new Rect[cells.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            Vector2 c = centers[i];
            if (bottom) c.y = ground;
            float x = Mathf.Clamp(Mathf.Round(c.x - rw * 0.5f), 0f, W - rw);
            float y = Mathf.Clamp(Mathf.Round(bottom ? ground - 8f : c.y - rh * 0.5f), 0f, H - rh);
            result[i] = new Rect(x, y, rw, rh);
            framePivot[(tex, result[i])] = new Vector2((c.x - x) / rw, (c.y - y) / rh);   // 시트 끝에 걸려 옮겨져도 기준점은 그대로
            frameId[(tex, result[i])] = (byte)(first + i + 1);
        }
        refitCache[cells] = result;
        return result;
    }

    // 시트 배경 처리: 1 = 검은 배경(밝기를 투명도로), 2 = 빛 안개(옅은 부분 걷어 냄), 3 = 불투명하게 칠해진 어두운 빛무리를 투명하게, 0 = 그대로
    private static int SheetMode(Texture2D texture, int y)
    {
        if (Config == null || texture == null)
            return 0;
        if (Is(Config.fxParticle1, texture))
        {
            int row = (texture.height - 1 - y) * GridDef[(int)Fx.P1, 3] / texture.height;
            return row == 2 || row == 3 ? 0 : 3;                  // 돌·연기 줄은 어두운 색이 그림 자체
        }
        if (Is(Config.fxVfx1, texture) || Is(Config.fxVfx2, texture) || Is(Config.fxVfx3, texture) || Is(Config.heavySkillSheet, texture))
            return 1;
        if (Is(Config.fxVfx4, texture) || Is(Config.fxVfx5, texture) || Is(Config.fxObject1, texture) || Is(Config.fxParticle2, texture)
            || Is(Config.fxSub2, texture) || Is(Config.fxSub3, texture))
            return 2;
        return 0;
    }

    private static bool Is(Sprite s, Texture2D t) => s != null && s.texture == t;

    // 배경 처리 기준값 (픽셀마다 설정을 다시 읽지 않도록 시트를 처리하기 전에 한 번만)
    private static int blackCut, glowCut, hazeCut;

    private static void LoadCuts()
    {
        if (Config == null) return;
        blackCut = Config.fxBlackCut;
        glowCut = Config.fxGlowCut;
        hazeCut = Config.fxHazeCut;
    }

    private static Color32 KeyPixel(Color32 c, int mode)
    {
        if (mode == 1 || mode == 3)
        {
            int m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            int cut = mode == 1 ? blackCut : glowCut;
            if (m <= cut) return new Color32(0, 0, 0, 0);
            float a = Mathf.Clamp01((m - cut) / (float)(200 - cut));
            float k = 255f / m;                                   // 밝기를 빼고 색만 남김 (검은 배경이 섞인 만큼 되돌림)
            return new Color32((byte)Mathf.Min(255f, c.r * k), (byte)Mathf.Min(255f, c.g * k), (byte)Mathf.Min(255f, c.b * k), (byte)(a * c.a));
        }
        if (mode == 2)
        {
            int cut = hazeCut;
            c.a = (byte)(Mathf.Clamp01((c.a - cut) / (float)(255 - cut)) * 255f);
            return c;
        }
        return c;
    }

    internal static Color32[] ReadSheet(Texture2D texture)
    {
        if (sheetPixels.TryGetValue(texture, out Color32[] pixels))
            return pixels;

        if (texture.isReadable)
        {
            pixels = texture.GetPixels32();
        }
        else
        {
            // 읽기 불가 텍스처는 GPU에서 복사해 읽음
            RenderTexture rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(texture, rt);
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0, false);
            copy.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            pixels = copy.GetPixels32();
            Object.Destroy(copy);
        }
        sheetPixels[texture] = pixels;
        return pixels;
    }

    public static Sprite[] Crop(Sprite sheet, Rect[] rects)
    {
        if (sheet == null || rects == null)
            return new Sprite[0];
        if (rowSheet.ContainsKey(rects))
            rects = Refit(sheet, rects);                          // 새 격자 시트: 실제 그림 영역에 맞춰 다시 자름

        Sprite[] sprites = new Sprite[rects.Length];
        for (int i = 0; i < rects.Length; i++)
        {
            sprites[i] = Crop(sheet, rects[i]);
        }
        return sprites;
    }

    // 이미 나뉜 프레임의 가장자리를 부드럽게 (옆 칸에 바짝 붙은 빛무리가 직선으로 잘려 보이지 않게)
    public static Sprite[] Soften(Sprite[] frames)
    {
        if (frames == null) return null;
        Sprite[] result = new Sprite[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            Sprite f = frames[i];
            if (f == null) continue;
            framePivot[(f.texture, f.rect)] = new Vector2(f.pivot.x / f.rect.width, f.pivot.y / f.rect.height);   // 원 중심에 맞춘 기준점 유지
            result[i] = Crop(f, f.rect);
        }
        return result;
    }

    // ---------------------------------------------------------------
    // 격자로 미리 나뉜 고리 그림 다시 자르기 (보스 원형 예고 Range_effect_2·3)
    // 시트의 고리가 칸 경계에 걸쳐 있어 격자대로 자르면 한쪽이 잘리고 옆 칸 조각이 섞여, 프레임을 넘길 때 좌우로 움찔거림.
    // 같은 줄에서 이어진 그림 덩어리를 찾아 프레임마다 자기 고리만 남기고, 고리 한가운데를 기준점으로 맞춘다. 칸 크기는 그대로라 화면 크기는 같다.
    // ---------------------------------------------------------------
    private static readonly Dictionary<Sprite[], Sprite[]> recutCache = new Dictionary<Sprite[], Sprite[]>();
    public static float LastRecutShift { get; private set; }   // 확인용: 마지막으로 다시 자른 줄에서 기준점이 옮겨진 최대 거리 (픽셀)

    public static Sprite[] Recut(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null)
            return frames;
        if (recutCache.TryGetValue(frames, out Sprite[] done) && done.Length > 0 && done[0] != null)
            return done;
        Texture2D tex = frames[0].texture;
        Color32[] src = ReadSheet(tex);
        if (src == null)
            return frames;

        // 줄 전체 띠 (프레임 칸을 모두 덮는 영역)
        int n = frames.Length, W = tex.width;
        int bx0 = int.MaxValue, by0 = int.MaxValue, bx1 = 0, by1 = 0, cellW = 1, cellH = 1;
        foreach (Sprite f in frames)
        {
            if (f == null || f.texture != tex) return frames;
            Rect r = f.rect;
            bx0 = Mathf.Min(bx0, Mathf.RoundToInt(r.xMin)); by0 = Mathf.Min(by0, Mathf.RoundToInt(r.yMin));
            bx1 = Mathf.Max(bx1, Mathf.RoundToInt(r.xMax)); by1 = Mathf.Max(by1, Mathf.RoundToInt(r.yMax));
            cellW = Mathf.Max(cellW, Mathf.RoundToInt(r.width)); cellH = Mathf.Max(cellH, Mathf.RoundToInt(r.height));
        }
        int bw = bx1 - bx0, bh = by1 - by0;

        // 1) 이어진 덩어리 (대각선 포함)
        int[] label = new int[bw * bh];
        int[] stack = new int[bw * bh];
        List<int> area = new List<int> { 0 }, x0 = new List<int> { 0 }, x1 = new List<int> { 0 }, y0 = new List<int> { 0 }, y1 = new List<int> { 0 };
        List<double> sumX = new List<double> { 0 };
        for (int start = 0; start < label.Length; start++)
        {
            if (label[start] != 0 || src[(by0 + start / bw) * W + bx0 + start % bw].a <= ArtAlpha) continue;
            int id = area.Count, sp = 0;
            area.Add(0); x0.Add(bw); x1.Add(-1); y0.Add(bh); y1.Add(-1); sumX.Add(0);
            label[start] = id; stack[sp++] = start;
            while (sp > 0)
            {
                int i = stack[--sp], x = i % bw, y = i / bw;
                area[id]++; sumX[id] += x;
                if (x < x0[id]) x0[id] = x; if (x > x1[id]) x1[id] = x;
                if (y < y0[id]) y0[id] = y; if (y > y1[id]) y1[id] = y;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= bw || ny >= bh) continue;
                        int k = ny * bw + nx;
                        if (label[k] != 0 || src[(by0 + ny) * W + bx0 + nx].a <= ArtAlpha) continue;
                        label[k] = id; stack[sp++] = k;
                    }
            }
        }

        // 2) 덩어리 → 프레임: 원래 기준점에서 시작해 실제 그림 가운데로 맞춰 가며 가장 가까운 프레임으로
        //    띠 위아래 끝에 닿은 덩어리는 다른 줄 그림이라 버림. 옆 고리와 붙어 칸보다 넓은 덩어리는 픽셀마다 나눔
        int blobs = area.Count;
        float[] mid = new float[n];
        for (int k = 0; k < n; k++) mid[k] = frames[k].rect.x + frames[k].pivot.x - bx0;
        float[] before = (float[])mid.Clone();
        int[] frameOf = new int[blobs];
        bool[] wide = new bool[blobs];
        for (int pass = 0; pass < 4; pass++)
        {
            int[] lo = new int[n], hi = new int[n];
            for (int k = 0; k < n; k++) { lo[k] = int.MaxValue; hi[k] = int.MinValue; }
            for (int b = 1; b < blobs; b++)
            {
                frameOf[b] = -1;
                if (y0[b] <= 0 || y1[b] >= bh - 1) continue;
                wide[b] = x1[b] - x0[b] + 1 > cellW * 1.15f;
                if (wide[b]) continue;
                float cx = (float)(sumX[b] / area[b]);
                int best = 0;
                for (int k = 1; k < n; k++) if (Mathf.Abs(cx - mid[k]) < Mathf.Abs(cx - mid[best])) best = k;
                frameOf[b] = best;
                lo[best] = Mathf.Min(lo[best], x0[b]); hi[best] = Mathf.Max(hi[best], x1[b]);
            }
            for (int k = 0; k < n; k++) if (hi[k] >= lo[k]) mid[k] = (lo[k] + hi[k] + 1) * 0.5f;
        }

        // 3) 픽셀 주인과 프레임마다 그림 영역
        byte[] own = new byte[bw * bh];
        int[] fx0 = new int[n], fx1 = new int[n], fy0 = new int[n], fy1 = new int[n];
        for (int k = 0; k < n; k++) { fx0[k] = fy0[k] = int.MaxValue; fx1[k] = fy1[k] = int.MinValue; }
        for (int i = 0; i < own.Length; i++)
        {
            int b = label[i];
            if (b == 0) continue;
            int x = i % bw, y = i / bw, k = frameOf[b];
            if (wide[b])
            {
                k = 0;
                for (int j = 1; j < n; j++) if (Mathf.Abs(x - mid[j]) < Mathf.Abs(x - mid[k])) k = j;
            }
            if (k < 0) continue;
            own[i] = (byte)(k + 1);
            if (x < fx0[k]) fx0[k] = x; if (x > fx1[k]) fx1[k] = x;
            if (y < fy0[k]) fy0[k] = y; if (y > fy1[k]) fy1[k] = y;
        }
        int outW = cellW, outH = cellH;
        for (int k = 0; k < n; k++)
        {
            if (fx1[k] < fx0[k]) return frames;                // 그림을 못 찾은 프레임이 있으면 원래 것을 그대로
            outW = Mathf.Max(outW, fx1[k] - fx0[k] + 1 + 4);
            outH = Mathf.Max(outH, fy1[k] - fy0[k] + 1 + 4);
        }

        // 4) 프레임마다 고리 가운데에 맞춘 새 그림 (자기 덩어리 + 그 둘레의 옅은 빛)
        const int halo = 12;
        Sprite[] result = new Sprite[n];
        float shift = 0f;
        for (int k = 0; k < n; k++)
        {
            float cx = (fx0[k] + fx1[k] + 1) * 0.5f, cy = (fy0[k] + fy1[k] + 1) * 0.5f;
            shift = Mathf.Max(shift, Mathf.Abs(cx - before[k]));
            int ox = Mathf.RoundToInt(cx - outW * 0.5f), oy = Mathf.RoundToInt(cy - outH * 0.5f);
            Color32[] dst = new Color32[outW * outH];
            for (int y = 0; y < outH; y++)
            {
                int sy = oy + y;
                if (sy < 0 || sy >= bh) continue;
                for (int x = 0; x < outW; x++)
                {
                    int sx = ox + x;
                    if (sx < 0 || sx >= bw) continue;
                    int i = sy * bw + sx;
                    bool mine = own[i] == k + 1;
                    if (!mine && label[i] == 0)
                    {
                        // 옅은 빛: 자기 그림 둘레 안이고 이 프레임이 가장 가까울 때만
                        mine = sx >= fx0[k] - halo && sx <= fx1[k] + halo && sy >= fy0[k] - halo && sy <= fy1[k] + halo;
                        for (int j = 0; mine && j < n; j++) if (j != k && Mathf.Abs(sx - mid[j]) < Mathf.Abs(sx - mid[k])) mine = false;
                    }
                    if (mine) dst[y * outW + x] = src[(by0 + sy) * W + bx0 + sx];
                }
            }
            Texture2D t = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            t.name = "Fx " + tex.name;
            t.filterMode = tex.filterMode;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(dst);
            t.Apply(false, true);
            result[k] = Sprite.Create(t, new Rect(0f, 0f, outW, outH), new Vector2(0.5f, 0.5f), frames[k].pixelsPerUnit, 0, SpriteMeshType.FullRect);
            result[k].name = frames[k].name + " recut";
        }
        LastRecutShift = shift;
        recutCache[frames] = result;
        return result;
    }

    // 이펙트 오브젝트 + 그리는 순서 지정
    private static SpriteRenderer CreateRenderer(Vector3 position, Transform parent, bool flipX, int sortingOffset)
    {
        GameManager gm = GameManager.instance;
        SpriteRenderer playerSprite = gm != null ? gm.player.GetComponent<SpriteRenderer>() : null;

        GameObject go = new GameObject("Fx");
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
        }
        go.transform.position = position;

        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.flipX = flipX;
        if (playerSprite != null)
        {
            renderer.sharedMaterial = playerSprite.sharedMaterial;
            if (sortingOffset == Ground)
            {
                // 바닥 범위·먼지도 나무·캠프에 가려지지 않게 맨 위 레이어에 (무기·탄보다는 아래 순서)
                renderer.sortingLayerID = WeaponLayer(playerSprite);
                renderer.sortingOrder = -20;
            }
            else if (sortingOffset < 0)
            {
                renderer.sortingLayerID = playerSprite.sortingLayerID;
                renderer.sortingOrder = playerSprite.sortingOrder + sortingOffset;
            }
            else
            {
                renderer.sortingLayerID = WeaponLayer(playerSprite);
                renderer.sortingOrder = 5 + sortingOffset;      // 무기(3), 보스 탄(2)보다 앞
            }
        }
        return renderer;
    }

    private static int weaponLayer = int.MinValue;

    private static int WeaponLayer(SpriteRenderer fallback)
    {
        if (weaponLayer == int.MinValue)
        {
            int id = SortingLayer.NameToID("Weapon");
            weaponLayer = SortingLayer.IsValid(id) ? id : fallback.sortingLayerID;
        }
        return weaponLayer;
    }

    // 프레임 애니메이션 재생. size: 월드 기준 가로 크기, parent가 있으면 따라다님
    public static GameObject Play(Sprite[] frames, Vector3 position, float size, float fps,
        Transform parent = null, bool flipX = false, float holdLast = 0.15f, int sortingOffset = 4)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null)
            return null;

        SpriteRenderer renderer = CreateRenderer(position, parent, flipX, sortingOffset);
        renderer.gameObject.AddComponent<SpriteFxAnimator>().Init(renderer, frames, size, fps, holdLast);
        return renderer.gameObject;
    }

    public static GameObject Play(Sprite frame, Vector3 position, float size, float duration,
        Transform parent = null, int sortingOffset = 4)
    {
        return Play(new[] { frame }, position, size, 1f / Mathf.Max(0.05f, duration * 0.5f), parent, false, duration * 0.5f, sortingOffset);
    }

    // 색/투명도를 바꿔서 재생
    private static GameObject PlayTinted(Sprite[] frames, Vector3 position, float size, float fps, Color color,
        Transform parent = null, float holdLast = 0.15f, int sortingOffset = 4)
    {
        GameObject go = Play(frames, position, size, fps, parent, false, holdLast, sortingOffset);
        if (go != null)
        {
            go.GetComponent<SpriteFxAnimator>().SetColor(color);
        }
        return go;
    }

    // 반복 이펙트 (오라). lifetime이 음수면 Stop()을 부를 때까지 유지
    public static SpriteFxAnimator Loop(Sprite[] frames, Transform parent, Vector3 localOffset, float size, float fps,
        float lifetime, int sortingOffset, Color color, bool flipX = false)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null)
            return null;

        Vector3 position = parent != null ? parent.position + localOffset : localOffset;
        SpriteRenderer renderer = CreateRenderer(position, parent, flipX, sortingOffset);
        renderer.color = color;
        SpriteFxAnimator animator = renderer.gameObject.AddComponent<SpriteFxAnimator>();
        animator.InitLoop(renderer, frames, size, fps, lifetime);
        return animator;
    }

    public static void Stop(SpriteFxAnimator animator)
    {
        if (animator != null)
        {
            animator.Stop();
        }
    }

    // 방향(오른쪽 기준 각도)으로 돌려서 재생. 왼쪽을 볼 때는 위아래를 뒤집어 그림이 거꾸로 보이지 않게 함
    private static GameObject PlayDir(Sprite sheet, Rect[] rects, Vector3 position, Vector2 direction, float size,
        float fps, Transform parent = null, float holdLast = 0.12f, int sortingOffset = 5, float angleOffset = 0f)
    {
        GameObject go = Play(Crop(sheet, rects), position, size, fps, parent, false, holdLast, sortingOffset);
        if (go != null && direction.sqrMagnitude > 0.0001f)
        {
            bool left = direction.x < 0f;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + (left ? -angleOffset : angleOffset);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            go.GetComponent<SpriteRenderer>().flipY = left;
        }
        return go;
    }

    // 캐릭터 발밑 위치 (오라 고리를 발에 맞추기 위해 target 기준 상대 위치로)
    private static Vector3 FeetOffset(Transform target, float lift = 0.05f)
    {
        SpriteRenderer renderer = target.GetComponent<SpriteRenderer>();
        float bottom = renderer != null ? renderer.bounds.min.y - target.position.y : -0.5f;
        return Vector3.up * (bottom + lift);
    }

    // 캐릭터 머리 위 위치 (머리 위 이펙트가 캐릭터를 가리지 않도록)
    private static Vector3 AboveHead(Transform target, float extra = 0.25f)
    {
        SpriteRenderer renderer = target.GetComponent<SpriteRenderer>();
        float top = renderer != null ? renderer.bounds.max.y - target.position.y : 0.6f;
        return target.position + Vector3.up * (top + extra);
    }

    private static Rect R(float x, float y, float w, float h) => new Rect(x, y, w, h);

    // ---------------------------------------------------------------
    // 새 이펙트 시트 격자 (칸 번호: 위 줄부터 row, 왼쪽부터 col)
    // ---------------------------------------------------------------
    private enum Fx { V1, V2, V3, V4, V5, Obj, P1, P2, S2, S3 }

    private static Sprite SheetOf(Fx f)
    {
        switch (f)
        {
            case Fx.V1: return Config.fxVfx1;
            case Fx.V2: return Config.fxVfx2;
            case Fx.V3: return Config.fxVfx3;
            case Fx.V4: return Config.fxVfx4;
            case Fx.V5: return Config.fxVfx5;
            case Fx.Obj: return Config.fxObject1;
            case Fx.P1: return Config.fxParticle1;
            case Fx.P2: return Config.fxParticle2;
            case Fx.S2: return Config.fxSub2;
            default: return Config.fxSub3;
        }
    }

    // 시트 크기와 칸 수 (가로, 세로, 열, 줄)
    private static readonly int[,] GridDef =
    {
        { 1536, 1024, 6, 8 }, { 1774, 887, 7, 8 }, { 1774, 887, 7, 8 }, { 1536, 1024, 6, 10 }, { 1536, 1024, 6, 10 },
        { 1536, 1024, 6, 5 }, { 1472, 1264, 7, 6 }, { 1536, 1024, 7, 8 }, { 1536, 1024, 8, 6 }, { 1536, 1024, 8, 8 },
    };

    // 한 줄의 칸들 (from 부터 count 칸, count < 0 이면 끝까지)
    private static Rect[] Row(Fx f, int row, int from = 0, int count = -1)
    {
        int i = (int)f;
        float W = GridDef[i, 0], H = GridDef[i, 1];
        int cols = GridDef[i, 2], rows = GridDef[i, 3];
        float cw = W / cols, ch = H / rows;
        if (count < 0) count = cols - from;
        Rect[] r = new Rect[count];
        for (int k = 0; k < count; k++)
            r[k] = new Rect(Mathf.Round((from + k) * cw), Mathf.Round(H - (row + 1) * ch), Mathf.Floor(cw), Mathf.Floor(ch));
        return r;
    }

    // 프레임 배열 → 어느 시트인지 (지운 시트 1·4·5 의 프레임 이름은 그대로 두고 새 시트로 연결)
    private static readonly Dictionary<Rect[], Fx> rowSheet = new Dictionary<Rect[], Fx>();
    private static readonly Dictionary<Rect[], Vector2Int> rowCell = new Dictionary<Rect[], Vector2Int>();   // x = 줄, y = 시작 칸

    private static Rect[] Reg(Fx f, int row, int from = 0, int count = -1)
    {
        Rect[] r = Row(f, row, from, count);
        rowSheet[r] = f;
        rowCell[r] = new Vector2Int(row, from);
        int key = ((int)f) * 100 + row;
        if (BottomRows.Contains(key)) bottomRows.Add(r);
        if (CenterRows.Contains(key)) anchorMode[r] = 1;
        if (RingRows.Contains(key)) anchorMode[r] = 2;
        return r;
    }

    // 아래에서 위로 솟는 그림 (폭발·땅 터짐·먼지·번개 고리): 프레임마다 위쪽으로 커져도 바닥이 고정되게
    private static readonly HashSet<int> BottomRows = new HashSet<int>
    {
        (int)Fx.Obj * 100 + 1, (int)Fx.Obj * 100 + 4,
        (int)Fx.V1 * 100 + 2, (int)Fx.V1 * 100 + 5, (int)Fx.V1 * 100 + 6,
        (int)Fx.V2 * 100 + 2, (int)Fx.V2 * 100 + 6, (int)Fx.V2 * 100 + 7,
        (int)Fx.P1 * 100 + 1, (int)Fx.P1 * 100 + 2, (int)Fx.P1 * 100 + 3,
        (int)Fx.S3 * 100 + 6, (int)Fx.S2 * 100 + 5, (int)Fx.P2 * 100 + 4,
    };
    private static readonly HashSet<Rect[]> bottomRows = new HashSet<Rect[]>();
    // 자른 칸 폭 (픽셀). 이 폭에 맞춰 정한 재생 크기가 많아 그대로 유지 (그림은 가운데, 나머지는 빈 여백)
    private static readonly Dictionary<int, float> RowWidth = new Dictionary<int, float>
    {
        { (int)Fx.V1 * 100 + 0, 381f }, { (int)Fx.V1 * 100 + 1, 388f }, { (int)Fx.V1 * 100 + 2, 385f }, { (int)Fx.V1 * 100 + 4, 388f },
        { (int)Fx.V1 * 100 + 5, 380f }, { (int)Fx.V1 * 100 + 6, 363f }, { (int)Fx.V1 * 100 + 7, 429f },
        { (int)Fx.V2 * 100 + 0, 389f }, { (int)Fx.V2 * 100 + 1, 390f }, { (int)Fx.V2 * 100 + 2, 375f }, { (int)Fx.V2 * 100 + 4, 397f },
        { (int)Fx.V2 * 100 + 5, 369f }, { (int)Fx.V2 * 100 + 6, 375f }, { (int)Fx.V2 * 100 + 7, 385f },
        { (int)Fx.V3 * 100 + 4, 290f }, { (int)Fx.V3 * 100 + 7, 304f }, { (int)Fx.V4 * 100 + 4, 257f },
        { (int)Fx.Obj * 100 + 0, 269f }, { (int)Fx.Obj * 100 + 2, 236f }, { (int)Fx.S2 * 100 + 1, 216f }, { (int)Fx.S3 * 100 + 1, 216f },
    };

    // 가운데를 기준으로 커지는 고리 (조준 원, 충격 고리): 그림 무게중심을 기준점으로
    private static readonly HashSet<int> CenterRows = new HashSet<int> { (int)Fx.Obj * 100 + 0, (int)Fx.V1 * 100 + 7, (int)Fx.V3 * 100 + 4, (int)Fx.S2 * 100 + 1, (int)Fx.S3 * 100 + 1, (int)Fx.V3 * 100 + 7 };
    // 바닥 고리 위로 번개가 솟는 그림: 아래쪽 고리 부분의 중심을 기준점으로
    private static readonly HashSet<int> RingRows = new HashSet<int> { (int)Fx.Obj * 100 + 2 };
    private static readonly Dictionary<Rect[], int> anchorMode = new Dictionary<Rect[], int>();   // 1 = 무게중심, 2 = 아래 고리
    private static readonly Dictionary<(Texture2D, Rect), Vector2> framePivot = new Dictionary<(Texture2D, Rect), Vector2>();

    private static Sprite S(Rect[] rects) => rects != null && rowSheet.TryGetValue(rects, out Fx f) ? SheetOf(f) : null;

    // 미리 잘라 둠 (전투 중 처음 쓰는 순간 끊기지 않게). 타이틀에서 시작하고, 덜 끝났으면 게임 시작 때 이어서 함
    // 시트 분석은 다른 스레드에서, 자르기는 한 프레임에 fxWarmupBudget(ms)만큼씩. 한 번 만들면 씬을 다시 열어도 유지
    public static bool WarmupDone { get; private set; }      // 확인용
    public static System.Collections.IEnumerator Warmup()
    {
        if (Config == null) yield break;
        float began = Time.realtimeSinceStartup;
        foreach (Rect[] rects in new List<Rect[]>(rowSheet.Keys))
        {
            if (refitCache.ContainsKey(rects)) continue;
            Sprite sheet = S(rects);
            if (sheet == null) continue;
            Texture2D tex = sheet.texture;
            if (!frameMaps.ContainsKey(tex))
            {
                Color32[] src = ReadSheet(tex);
                yield return null;
                if (src != null && !frameMaps.ContainsKey(tex))
                {
                    int[] modes = SheetModes(tex);
                    int w = tex.width, h = tex.height;
                    Fx f = rowSheet[rects];
                    System.Threading.Tasks.Task<FrameMap> task = System.Threading.Tasks.Task.Run(() => Analyze(src, w, h, f, modes));
                    while (!task.IsCompleted) yield return null;
                    if (task.IsFaulted) Debug.LogException(task.Exception);
                    else if (!frameMaps.ContainsKey(tex)) frameMaps[tex] = task.Result;   // 그사이 게임에서 먼저 만들었으면 그것을 씀
                }
                began = Time.realtimeSinceStartup;
            }
            foreach (Rect r in Refit(sheet, rects))
            {
                Crop(sheet, r);
                if ((Time.realtimeSinceStartup - began) * 1000f < Config.fxWarmupBudget) continue;
                yield return null;
                began = Time.realtimeSinceStartup;
            }
        }
        WarmupDone = true;
    }

    private static readonly Dictionary<string, Rect[]> namedRows = new Dictionary<string, Rect[]>();

    // 외부(UI 연출 등)에서 쓰는 새 시트 프레임
    public static Sprite[] Frames(string sheet, int row, int from = 0, int count = -1)
    {
        Fx f = (Fx)System.Enum.Parse(typeof(Fx), sheet);
        string key = sheet + "_" + row + "_" + from + "_" + count;
        if (!namedRows.TryGetValue(key, out Rect[] rects))
        {
            rects = Reg(f, row, from, count);                     // 등록해서 실제 그림 영역 맞춤이 적용되게
            namedRows[key] = rects;
        }
        return Crop(SheetOf(f), rects);
    }

    // 자주 쓰는 새 프레임
    private static readonly Rect[] VCrescent = Reg(Fx.V1, 0);          // 회색 초승달 베기
    private static readonly Rect[] VSwipeDust = Reg(Fx.V1, 1);         // 휘두름 + 먼지
    private static readonly Rect[] VSpike = Reg(Fx.V1, 2);             // 땅 가시 + 돌
    private static readonly Rect[] VDashDust = Reg(Fx.V1, 3);          // 속도선 + 먼지
    private static readonly Rect[] VDustBlast = Reg(Fx.V1, 5);         // 흙 폭발
    private static readonly Rect[] VWhite = Reg(Fx.V2, 0);             // 흰 초승달 (크게)
    private static readonly Rect[] VGoldSpin = Reg(Fx.V2, 1);          // 금빛 회전 고리
    private static readonly Rect[] VGround = Reg(Fx.V2, 2);            // 땅 터짐
    private static readonly Rect[] VCrater = Reg(Fx.V2, 4);            // 충격 구덩이 고리
    private static readonly Rect[] VBackWind = Reg(Fx.V2, 3);          // 바람 줄기 → 먼지 구름
    private static readonly Rect[] VSparks = Reg(Fx.V2, 5);            // 불꽃 튐
    private static readonly Rect[] VCrack = Reg(Fx.V2, 6);             // 땅 균열 번개
    private static readonly Rect[] VRocks = Reg(Fx.V2, 7);             // 돌무더기
    private static readonly Rect[] VBlue = Reg(Fx.V3, 0);              // 푸른 초승달
    private static readonly Rect[] VThrust = Reg(Fx.V3, 1);            // 찌르기 섬광
    private static readonly Rect[] VShock = Reg(Fx.V3, 4);             // 충격 고리
    private static readonly Rect[] VPebbles = Reg(Fx.V3, 5);           // 돌 튐
    private static readonly Rect[] VDiagSpark = Reg(Fx.V3, 6);         // 사선 불꽃
    private static readonly Rect[] VWhirl = Reg(Fx.V3, 7);             // 회오리 고리
    private static readonly Rect[] VChevron = Reg(Fx.V4, 1);           // 겹화살표
    private static readonly Rect[] ArrowFlow = Reg(Fx.V4, 4, 2, 2);    // 큰 빛 화살, 다 뻗은 두 장 (활 각성)
    private static readonly Rect[] ChevronFlow = Reg(Fx.V4, 1, 2, 2);  // 겹화살표, 다 뻗은 두 장 (활 각성)
    private static readonly Rect[] OFire = Reg(Fx.Obj, 1);             // 불꽃 폭발
    private static readonly Rect[] OZap = Reg(Fx.Obj, 2);              // 노란 번개 고리 (마비)
    private static readonly Rect[] OGas = Reg(Fx.Obj, 3);              // 연기 구름
    private static readonly Rect[] ORing = Reg(Fx.Obj, 4);             // 땅 고리 폭발
    private static readonly Rect[] RangeCircle = Reg(Fx.Obj, 0, 2, 4); // 다 그려진 붉은 조준 원 (반복용)
    private static readonly Rect[] ZapRing = Reg(Fx.Obj, 2, 1, 4);     // 번개 고리 (반복용)
    private static readonly Rect[] RainRing = Reg(Fx.V1, 7);           // 흙빛 충격 고리 (화살비)
    private static readonly Rect[] PStar = Reg(Fx.P1, 0);              // 별 폭발
    private static readonly Rect[] PSmoke = Reg(Fx.P1, 3);             // 연기
    private static readonly Rect[] PDebris = Reg(Fx.P2, 7);            // 파편 조각
    private static readonly Rect[] PZap = Reg(Fx.P2, 4);               // 노란 번개 폭발 (바닥에서 솟음)
    private static readonly Rect[] VWindBlade = Reg(Fx.V4, 0);         // 큰 칼바람 초승달
    private static readonly Rect[] SSparkleA = Reg(Fx.S2, 0);          // 큰 반짝임
    private static readonly Rect[] SGoldSwirl = Reg(Fx.S2, 1);         // 금빛 회전 고리
    private static readonly Rect[] SGoldPillar = Reg(Fx.S2, 2);        // 금빛 기둥
    private static readonly Rect[] SLeaves = Reg(Fx.S2, 4);            // 나뭇잎
    private static readonly Rect[] SPuff = Reg(Fx.S2, 5);              // 먼지 퍼프
    private static readonly Rect[] SSparkle = Reg(Fx.S3, 0);           // 작은 반짝임 무리
    private static readonly Rect[] SRing = Reg(Fx.S3, 1);              // 금빛 고리
    private static readonly Rect[] SFan = Reg(Fx.S3, 2);               // 금빛 부채
    private static readonly Rect[] SRise = Reg(Fx.S3, 3);              // 금빛 솟구침
    private static readonly Rect[] SDust = Reg(Fx.S3, 6);              // 먼지 구름
    private static readonly Rect[] SOrbs = Reg(Fx.S3, 7);              // 빛 구슬

    // 시트 4: Effect_2 / 시트 5: Effect_3
    private static readonly Rect[] GoldRingE2 = Reg(Fx.S3, 1);
    private static readonly Rect[] GoldStarE2 = Reg(Fx.S3, 0);
    private static readonly Rect[] LightningE2 = Reg(Fx.V1, 4);
    private static readonly Rect[] SlashCutFrames = { R(0, 550, 344, 110), R(0, 440, 365, 110), R(0, 330, 434, 110), R(0, 220, 440, 110), R(0, 110, 408, 110), R(0, 0, 403, 110) };
    private static readonly Rect[] GoldSpikeE2 = Reg(Fx.S2, 2, 1, 6);
    private static readonly Rect[] ArrowStreakE2 = Reg(Fx.V4, 4, 3, 1);
    private static readonly Rect[] StreakLinesE2 = Reg(Fx.V3, 1, 3, 1);
    private static readonly Rect[] CrossE3 = Reg(Fx.V2, 0);
    private static readonly Rect[] StarBurstE3 = Reg(Fx.V3, 2);

    // ---------------------------------------------------------------
    // 프레임 목록 (픽셀, 왼쪽 아래 기준)
    // ---------------------------------------------------------------
    // 시트 1: effect_1
    private static readonly Rect[] DustPuff = Reg(Fx.S3, 6, 0, 7);
    private static readonly Rect[] SmallDust = Reg(Fx.S2, 5, 0, 7);
    private static readonly Rect[] SpeedLines = Reg(Fx.V3, 1, 1, 5);
    private static readonly Rect[] DustSwirl = Reg(Fx.V3, 7);
    private static readonly Rect[] GroundBurstFrames = Reg(Fx.V2, 2);
    private static readonly Rect[] HitStar = Reg(Fx.P1, 0);
    private static readonly Rect[] StarRing = Reg(Fx.V3, 4);
    private static readonly Rect[] FireBoom = Reg(Fx.Obj, 1);
    private static readonly Rect[] Crystal = Reg(Fx.V1, 6);
    private static readonly Rect[] RedCircle = Reg(Fx.Obj, 0);
    private static readonly Rect[] RedPillar = Reg(Fx.P1, 1);
    private static readonly Rect[] WhiteSlash = Reg(Fx.V2, 0);
    private static readonly Rect[] BlueSwirl = Reg(Fx.Obj, 2);
    private static readonly Rect[] DoubleExclaim = Reg(Fx.Obj, 0, 4, 1);
    private static readonly Rect[] Target = Reg(Fx.Obj, 0, 3, 1);

    // 시트 2: Weapon_effect_1 (줄마다 무기 하나)
    private static readonly Rect[] DBSlash = { R(33, 731, 151, 85), R(237, 709, 186, 138), R(477, 724, 171, 108) };
    private static readonly Rect[] DBCross = { R(682, 720, 185, 135) };
    private static readonly Rect[] DBWhirl = { R(896, 709, 187, 150), R(1111, 711, 206, 148) };
    private static readonly Rect[] DBDash = { R(1349, 739, 194, 92), R(1558, 719, 201, 134) };
    private static readonly Rect[] ArrowShotFrames = { R(24, 571, 172, 38), R(256, 573, 184, 39) };
    private static readonly Rect[] ArrowFan = { R(496, 524, 145, 140), R(697, 513, 177, 161) };
    private static readonly Rect[] GSCrescent = { R(30, 355, 104, 73), R(179, 322, 150, 149), R(330, 322, 162, 149) };
    private static readonly Rect[] GSGround = { R(905, 337, 176, 72), R(1108, 338, 209, 102), R(1334, 336, 213, 136) };
    private static readonly Rect[] MuzzleFrames = { R(20, 185, 176, 98), R(246, 191, 172, 139) };
    private static readonly Rect BulletTrail = R(479, 205, 151, 35);
    // 총구 불꽃만 (그림 왼쪽의 총신 부분은 잘라냄)
    private static readonly Rect[] MuzzleFlash = { R(88, 185, 108, 98), R(1417, 182, 96, 93) };
    private static readonly Rect[] Thrust = { R(37, 60, 159, 38), R(240, 56, 199, 51), R(468, 49, 200, 62) };
    private static readonly Rect GunSmoke = R(1156, 195, 137, 72);
    private static readonly Rect ShieldGlow = R(701, 30, 144, 108);
    private static readonly Rect[] ShieldParry = { R(891, 28, 181, 116), R(1108, 25, 181, 124) };
    private static readonly Rect[] ChargeDust = { R(1333, 34, 189, 77), R(1552, 36, 205, 94) };

    // 시트 3: sub_effect_1
    private static readonly Rect[] Sparkle = { R(52, 912, 24, 26), R(117, 908, 49, 48), R(187, 906, 58, 62), R(260, 903, 70, 73) };
    private static readonly Rect[] GoldArc = { R(375, 889, 118, 115), R(515, 889, 126, 115), R(648, 889, 153, 115), R(818, 889, 150, 115) };
    private static readonly Rect[] SparkleCluster = { R(966, 884, 152, 122), R(1119, 884, 143, 122), R(1264, 884, 246, 122) };
    private static readonly Rect[] Butterflies = { R(577, 762, 390, 100) };
    private static readonly Rect[] Petals = { R(368, 768, 182, 95) };
    private static readonly Rect[] GoldStreak = { R(60, 660, 50, 62), R(128, 660, 75, 62), R(216, 660, 88, 62) };
    private static readonly Rect[] Rocks = { R(335, 650, 235, 95) };
    private static readonly Rect[] DustCloud = { R(590, 655, 98, 80), R(688, 655, 112, 80), R(801, 655, 112, 70), R(925, 655, 87, 70), R(1025, 655, 84, 70), R(1122, 655, 95, 70) };
    private static readonly Rect[] Wind = { R(1227, 655, 104, 72), R(1331, 655, 90, 72), R(1421, 655, 99, 72) };
    private static readonly Rect[] GoldRing = { R(21, 510, 123, 37) };   // 금빛 기둥 첫 장의 바닥 고리만
    private static readonly Rect[] GoldPillar = { R(14, 500, 140, 125), R(155, 500, 140, 125), R(297, 500, 140, 125) };
    private const float PillarRingDrop = 0.27f;     // 기둥 그림에서 고리 중심이 그림 중심보다 아래에 있는 비율 (그림 높이 기준)
    private static readonly Rect[] GoldRingSparkle = { R(455, 500, 140, 125), R(598, 500, 125, 125), R(727, 500, 106, 125) };
    private static readonly Rect[] PurpleCircle = { R(853, 500, 128, 125) };
    private static readonly Rect[] BlueCircle = { R(998, 500, 118, 125), R(1131, 500, 115, 125), R(1256, 500, 118, 125), R(1390, 500, 130, 125) };
    private static readonly Rect[] Crescent = { R(18, 392, 124, 82), R(146, 392, 126, 82), R(286, 388, 92, 90) };
    private static readonly Rect[] WindSwirl = { R(404, 390, 94, 85), R(509, 390, 101, 85), R(623, 390, 123, 85) };
    private static readonly Rect[] Bubbles = { R(911, 390, 72, 80), R(991, 387, 99, 101), R(1100, 395, 67, 75) };
    private static readonly Rect[] Ripple = { R(1196, 393, 103, 68), R(1310, 393, 100, 70), R(1418, 393, 101, 66) };
    private static readonly Rect[] SmallFire = { R(102, 270, 60, 66), R(176, 270, 74, 75), R(268, 270, 69, 72) };
    private static readonly Rect[] DemonFlame = { R(89, 272, 72, 80), R(174, 272, 72, 80), R(256, 272, 72, 80) };   // 같은 크기·같은 바닥 (흔들리지 않게)
    private static readonly Rect[] RainDust = { R(152, 514, 216, 92), R(382, 514, 216, 92), R(604, 514, 216, 92), R(827, 514, 216, 92) };   // Attack_vfx_5 흙먼지 구름 (같은 크기, 오른쪽 끝 기준)
    private static readonly Rect[] SwordWind = { R(634, 892, 192, 122) };   // Attack_vfx_5 날카로운 흰 초승달 (오른쪽을 향함)
    private static readonly Rect[] PurpleShards = { R(675, 275, 195, 80) };
    private static readonly Rect[] GoldCloud = { R(24, 86, 236, 136) };
    private static readonly Rect[] BlueCloud = { R(286, 92, 205, 131) };
    private static readonly Rect[] GreenOrbs = { R(715, 85, 230, 145) };
    private static readonly Rect[] LightRays = { R(969, 85, 236, 161) };

    private static RunConfig Config => RunConfig.Instance;
    private static Sprite Sheet1 => Config.effectSheet1;
    private static Sprite Sheet2 => Config.effectSheet2;
    private static Sprite Sheet3 => Config.effectSheet3;
    private static Sprite Sheet4 => Config.effectSheet4;   // Effect_2
    private static Sprite Sheet5 => Config.effectSheet5;   // Effect_3

    // ---------------------------------------------------------------
    // 공통 / 아이템
    // ---------------------------------------------------------------
    // 폭발 (폭탄 통): 불꽃 폭발 + 땅 터짐 + 튀는 돌 + 연기 구름
    // 폭발 이펙트가 화면에 남는 시간 (초)
    public static float ExplosionTime => Mathf.Max(FireBoom.Length / 14f + 0.15f, PSmoke.Length / 10f + 0.2f, VRocks.Length / 14f + 0.1f);

    // full: 연기·돌까지 / false면 불꽃만 (한꺼번에 많이 터질 때). 그림이 나왔으면 true
    public static bool Explosion(Vector3 position, float size, bool full = true)
    {
        // position = 폭발 중심. 불꽃 폭발은 바닥에서 솟으므로 바닥선을 중심보다 조금 아래에
        Vector3 ground = position + Vector3.down * size * 0.3f;
        GameObject fire = Play(Crop(S(FireBoom), FireBoom), ground, size * 1.4f, 14f, null, false, 0.15f, 6);
        if (!full) return fire != null;
        PlayTinted(Crop(S(PSmoke), PSmoke), ground + Vector3.up * size * 0.1f, size * 1.1f, 10f, new Color(1f, 1f, 1f, 0.6f), null, 0.2f, 5);
        Play(Crop(S(VRocks), VRocks), ground, size * 0.9f, 14f, null, false, 0.1f, 7);
        return fire != null;
    }

    // 벼락 (연쇄 번개 완성): 화면 위에서 내리꽂히는 큰 번개 기둥 2겹 + 땅 터짐·고리·튀는 돌 + 둘레로 번지는 번개
    // ground: 떨어진 자리, top: 기둥이 시작되는 높이(월드), width: 기둥 폭, impact: 땅 폭발 그림 크기
    public static void ThunderStrike(Vector3 ground, float top, float width, float impact)
    {
        float height = Mathf.Max(1f, top - ground.y);
        Vector3 mid = new Vector3(ground.x, ground.y + height * 0.5f, ground.z);
        if (S(LightningE2) != null)
        {
            Sprite[] bolt = Crop(S(LightningE2), LightningE2);
            Stretched(bolt, mid, width, height, 0f, 16f, 0.14f, 11, false);
            Stretched(bolt, mid, width * 0.55f, height, 0f, 22f, 0.05f, 12, false, true);          // 안쪽 심지 (좌우 뒤집어 갈라진 모양이 겹치지 않게)
        }
        Sprite[] zap = Crop(S(PZap), PZap);
        Play(Crop(S(VGround), VGround), ground, impact, 14f, null, false, 0.18f, 8);
        PlayTinted(Crop(S(ORing), ORing), ground, impact * 1.15f, 14f, new Color(1f, 0.95f, 0.6f, 0.85f), null, 0.12f, 7);
        Play(zap, ground, impact * 0.9f, 14f, null, false, 0.12f, 13);
        Play(Crop(S(VRocks), VRocks), ground, impact * 0.8f, 13f, null, false, 0.12f, 9);
        StarBurst(ground, impact * 0.8f);
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
            Vector3 p = ground + new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.6f, 0f) * impact * 0.42f;
            Play(zap, p, impact * Random.Range(0.26f, 0.36f), Random.Range(13f, 18f), null, Random.value < 0.5f, 0.08f, 10);
        }
    }

    // 회피: 뒤쪽으로 뻗는 속도선 + 바람 + 출발 지점 흙먼지 (모두 캐릭터 뒤)
    public static void DodgeDust(Vector3 position, Vector2 direction)
    {
        // 회피: 속도선+먼지가 길게 남고, 출발점에 흙먼지 퍼프 (잘 보이게 크게)
        PlayDir(S(VDashDust), VDashDust, position - (Vector3)(direction.normalized * 0.3f) + Vector3.down * 0.2f, direction, Config.dodgeDustSize * 1.2f, 16f, null, 0.1f, -1);
        PlayTinted(Crop(S(SPuff), SPuff), position + Vector3.down * 0.3f, Config.dodgeDustSize * 1.3f, 16f, new Color(1f, 1f, 1f, 0.9f), null, 0.08f, -2);
        PlayDir(S(SpeedLines), SpeedLines, position, direction, Config.dodgeDustSize * 1.2f, 14f, null, 0.1f, -1);
        PlayDir(Sheet3, Wind, position - (Vector3)(direction.normalized * 0.4f), -direction, Config.dodgeDustSize, 16f, null, 0.1f, -2);
        Play(Crop(S(DustPuff), DustPuff), position + Vector3.down * 0.3f, Config.dodgeDustSize, 14f, null, direction.x > 0f, 0.15f, -1);
    }

    // 이동 중 발밑 작은 흙먼지
    public static void MoveDust(Vector3 position, Vector2 direction)
    {
        Play(Crop(S(SmallDust), SmallDust), position + Vector3.down * 0.35f, 0.45f, 10f, null, direction.x > 0f, 0.15f, -2);
    }

    // 마비 두꺼비 터짐: 파란 마법진이 솟고 물결이 퍼지며 거품과 푸른 빛 구름
    public static void Zap(Vector3 position, float size)
    {
        // 범위 예고(번개 고리)와 다른 그림: 가운데 큰 번개 폭발 + 실제 범위 가장자리를 따라 번개가 둘러 터지고, 안쪽에도 번개
        float r = size * 0.5f;
        Sprite[] zap = Crop(S(PZap), PZap);
        float k = zap.Length > 3 ? ArtFit(zap[3], 1f) : 1f;          // 칸 여백을 빼고 번개 그림 폭 기준으로
        Play(zap, position + Vector3.down * r * 0.15f, size * 0.6f * k, 16f, null, Random.value < 0.5f, 0.12f, 5);
        int edge = Mathf.Max(4, Config.toadZapEdgeCount);
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < edge; i++)
        {
            float a = (turn + 360f * i / edge) * Mathf.Deg2Rad;
            Vector3 p = position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r * 0.78f;
            Play(zap, p, size * Random.Range(0.3f, 0.36f) * k, Random.Range(15f, 19f), null, Random.value < 0.5f, 0.08f, 5);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = position + (Vector3)(Random.insideUnitCircle * r * 0.5f);
            Play(zap, p, size * Random.Range(0.26f, 0.32f) * k, Random.Range(15f, 19f), null, Random.value < 0.5f, 0.08f, 5);
        }
    }

    // 마비된 적 위 작은 파란 소용돌이
    public static void StunSpark(Transform target, float duration)
    {
        Play(Crop(S(BlueSwirl), BlueSwirl), AboveHead(target, 0.15f), 0.7f, 8f, target, false, Mathf.Min(duration, 1f), 6);
    }

    // 금빛 반짝임 (코인 획득) - 캐릭터 뒤
    public static void GoldSpark(Vector3 position, float size, Transform parent = null)
    {
        Play(Crop(Sheet3, Sparkle), position, size, 18f, parent, false, 0.1f, -1);
    }

    // 회복: 발밑에서 금빛 마법진이 솟고 초록 빛방울이 떠오름 + 머리 위 반짝임 (캐릭터는 가리지 않음)
    public static void Heal(Transform target)
    {
        Play(Crop(Sheet3, GoldPillar), target.position + FeetOffset(target) + Vector3.up * 0.45f, 1.5f, 8f, target, false, 0.3f, -1);
        GameObject orbs = PlayTinted(Crop(Sheet3, GreenOrbs), target.position + Vector3.up * 0.1f, 1.4f, 4f,
            new Color(1f, 1f, 1f, 0.9f), target, 0.5f, -2);
        if (orbs != null)
        {
            orbs.GetComponent<SpriteFxAnimator>().SetDrift(Vector3.up * 0.7f);
        }
        Play(Crop(Sheet3, Sparkle), AboveHead(target), 0.5f, 14f, target, false, 0.2f, 6);
    }

    // 레벨업: 금빛 기둥 + 머리 위 반짝임
    public static void LevelUp(Transform target)
    {
        Play(Crop(Sheet3, GoldPillar), target.position + FeetOffset(target) + Vector3.up * 0.55f, 1.8f, 8f, target, false, 0.3f, -1);
        Play(Crop(Sheet3, SparkleCluster), AboveHead(target, 0.35f), 1.1f, 8f, target, false, 0.2f, 6);
    }

    // 랜스 돌진 모드 보호막: 원 대신 오라(LanceChargeAura)를 사용
    public static Sprite ShieldDome => null;

    // 무기에 맞은 적 위치에 작은 별 (초당 개수 제한)
    private static float sparkWindowStart;
    private static int sparkCount;

    public static void HitSpark(Vector3 position, float sizeScale = 1f)
    {
        if (TimeStop.MuteHits) return;                        // 시간 정지가 풀릴 때 쌓인 타격은 대상마다 한 번만
        if (Time.time - sparkWindowStart >= 0.25f)
        {
            sparkWindowStart = Time.time;
            sparkCount = 0;
        }
        if (sparkCount >= Mathf.Max(1, Config.hitSparksPerSecond / 4))
            return;
        sparkCount++;

        Vector3 jitter = (Vector3)(Random.insideUnitCircle * 0.25f);
        GameObject fx = Play(Crop(S(HitStar), HitStar), position + jitter * sizeScale, Config.hitSparkSize * 1.4f * sizeScale, 28f, null, false, 0.05f);
        if (fx != null)
        {
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
        }
    }

    // 몬스터 처치: 작은 흙먼지 + 반짝임 (한꺼번에 많이 죽어도 너무 많아지지 않게 제한)
    private static float popWindowStart;
    private static int popCount;

    public static void EnemyPop(Vector3 position)
    {
        if (Time.time - popWindowStart >= 0.25f)
        {
            popWindowStart = Time.time;
            popCount = 0;
        }
        if (popCount >= 6)
            return;
        popCount++;

        Play(Crop(S(DustPuff), DustPuff), position, 0.9f, 14f, null, Random.value < 0.5f, 0.1f, -3);
        Play(Crop(Sheet3, Sparkle), position, 0.5f, 18f, null, false, 0.05f, 5);
    }

    // 처치 파편: 일반은 작은 돌 조각, 엘리트·대장·중간보스는 크게 (동시 처치 때 개수 제한, 큰 파편은 항상 나옴)
    private static float shardWindowStart;
    private static int shardCount;

    public static void KillShards(Vector3 position, bool big)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        if (Time.time - shardWindowStart >= 0.25f || Time.time < shardWindowStart)
        {
            shardWindowStart = Time.time;
            shardCount = 0;
        }
        if (big)
        {
            Play(Crop(S(VRocks), VRocks), position, d.killShardBigSize, 14f, null, Random.value < 0.5f, 0.1f, 6);
            Play(Crop(S(VPebbles), VPebbles), position + Vector3.up * 0.2f, d.killShardBigSize * 0.8f, 16f, null, Random.value < 0.5f, 0.1f, 7);
            return;
        }
        if (shardCount >= d.killShardLimit)
            return;
        shardCount++;
        Play(Crop(S(VPebbles), VPebbles), position, d.killShardSize, 18f, null, Random.value < 0.5f, 0.05f, 3);
    }

    // 중간보스 쓰러짐: 발밑에서 흙먼지 한 번 (겹치지 않게 한 장만)
    public static void BossDeathDust(Vector3 feet, float size)
    {
        PlayTinted(Crop(S(VDustBlast), VDustBlast), feet, size, 13f, new Color(1f, 1f, 1f, 0.9f), null, 0.15f, 2);
    }

    // 중간보스 걸음 먼지 (발밑, 진행 반대쪽으로)
    public static void BossStepDust(Vector3 feet, float size, bool flip)
    {
        PlayTinted(Crop(S(SDust), SDust), feet + Vector3.down * 0.05f, size * 0.6f, 14f, new Color(1f, 1f, 1f, 0.7f), null, 0.08f, 2);   // 발 높이에서 낮게 (몸은 가리지 않음)
    }

    // 돌진 직전 크게 퍼지는 먼지구름
    // behindBoss: 최종 보스 몸 뒤에 그림 (몸 가운데 발밑 먼지가 주둥이를 덮지 않게)
    public static void BossDustBurst(Vector3 feet, float size, bool behindBoss = false)
    {
        // 매번 다른 먼지 그림을 골라 크기·좌우·위치를 조금씩 다르게 (같은 모양 반복 방지)
        Rect[][] big = { VDustBlast, VRocks, VSpike };
        Rect[] main = big[Random.Range(0, big.Length)];
        GameObject center = Play(Crop(S(main), main), feet, size * Random.Range(0.85f, 1.1f), Random.Range(12f, 16f), null, Random.value < 0.5f, 0.1f, 2);
        if (behindBoss) BossDepthSort.Attach(center, true);
        Rect[][] side = { SDust, SPuff, VSwipeDust };
        for (int i = 0; i < 2; i++)
        {
            Rect[] r = side[Random.Range(0, side.Length)];
            float dir = i == 0 ? -1f : 1f;
            GameObject puff = PlayTinted(Crop(S(r), r), feet + new Vector3(dir * size * Random.Range(0.25f, 0.45f), Random.Range(-0.05f, 0.1f), 0f),
                size * Random.Range(0.45f, 0.7f), Random.Range(11f, 15f), new Color(1f, 1f, 1f, 0.85f), null, 0.1f, 2);
            if (behindBoss) BossDepthSort.Attach(puff, true);
        }
    }

    // 돌진 중 튀는 작은 파편
    public static void BossDebris(Vector3 feet, Vector2 direction, float size)
    {
        GameObject fx = PlayDir(S(VPebbles), VPebbles, feet, -direction, size, 18f, null, 0.05f, 2);
        if (fx == null) return;
        fx.GetComponent<SpriteRenderer>().flipY = false;
    }

    // 땅 찍기 (갑각군주 소환): 땅 터짐 + 균열 + 먼지구름
    public static void BossSlam(Vector3 feet, float size)
    {
        Play(Crop(S(VGround), VGround), feet + Vector3.up * size * 0.1f, size, 16f, null, false, 0.1f, 4);
        Play(Crop(S(VCrack), VCrack), feet, size * 1.1f, 14f, null, false, 0.15f, Ground);
        Play(Crop(S(VDustBlast), VDustBlast), feet + Vector3.up * size * 0.1f, size * 1.2f, 14f, null, false, 0.1f, 2);
    }

    // 소환된 몬스터 반짝임
    public static void SummonSparkle(Vector3 position)
    {
        Play(Crop(S(SSparkleA), SSparkleA), position + Vector3.up * 0.4f, 1.2f, 16f, null, false, 0.05f, 6);
    }

    // 강화(엘리트) 몬스터 오라: 발밑 붉은 회전 고리가 계속 돎 (몬스터 아래)
    // size·offsetY: 큰 몸집(메인 보스 2페이즈 오라)은 발밑 위치와 크기를 따로 넘김
    public static SpriteFxAnimator EliteAura(Transform target, Color color, float size = 1.2f, float offsetY = -0.15f)
    {
        return Loop(Crop(S(SGoldSwirl), SGoldSwirl), target, Vector3.up * offsetY, size, 10f, -1f, Ground, color);   // 몬스터 중심 바로 아래
    }

    // 사슴벌레 격려를 받은 몬스터 머리 위 표시 (붉은 금빛 반짝임 반복)
    public static GameObject RallyMark(Transform target)
    {
        SpriteFxAnimator fx = Loop(Crop(S(SSparkle), SSparkle), target, AboveHead(target, 0.05f) - target.position, 0.7f, 10f, -1f, 6, new Color(1f, 0.7f, 0.5f, 1f));
        return fx != null ? fx.gameObject : null;
    }

    // 랜스 패링 표시용 방패 (Weapon_effect_1)
    public static Sprite ShieldIconSprite => Sheet2 != null ? Crop(Sheet2, ShieldGlow) : null;

    // 쌍검 각성: 화면 꼭대기부터 땅까지 길게 내리꽂히는 번개 (effect_2 번개 프레임을 세로로 늘림)
    public static void LightningStrikes(int count)
    {
        if (S(LightningE2) == null || count <= 0)
            return;
        Sprite[] all = Crop(S(LightningE2), LightningE2);
        Sprite[] frames = all;
        Rect screen = SynergyAwakening.ScreenRect();
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(screen.xMin + 1.5f, screen.xMax - 1.5f, (i + Random.Range(0.25f, 0.75f)) / count);
            float ground = Random.Range(screen.yMin + screen.height * 0.15f, screen.yMin + screen.height * 0.5f);
            float height = screen.yMax - ground + 0.5f;
            Stretched(frames, new Vector3(x, ground + height * 0.5f, 0f), Random.Range(3.2f, 4.2f), height, 0f, 20f, 0.12f, 9, false, Random.value < 0.5f);
        }
    }

    // 프레임 애니메이션을 가로(width) x 세로(height) 크기에 맞춰 늘려 재생 (angle: 회전, 부모를 늘려 자식은 그대로 재생)
    public static GameObject Stretched(Sprite[] frames, Vector3 center, float width, float height, float angle, float fps,
        float holdLast, int sortingOffset, bool unscaled, bool flipX = false)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null)
            return null;
        Sprite first = frames[frames.Length / 2];
        float naturalHeight = width * first.bounds.size.y / Mathf.Max(0.01f, first.bounds.size.x);

        GameObject holder = new GameObject("Fx Stretched");
        holder.transform.position = center;
        holder.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        holder.transform.localScale = new Vector3(1f, height / Mathf.Max(0.01f, naturalHeight), 1f);
        GameObject fx = Play(frames, center, width, fps, holder.transform, flipX, holdLast, sortingOffset);
        if (fx != null)
        {
            fx.transform.localRotation = Quaternion.identity;
            fx.GetComponent<SpriteFxAnimator>().unscaled = unscaled;
        }
        Object.Destroy(holder, frames.Length / Mathf.Max(1f, fps) + holdLast + 0.5f);
        return fx;
    }

    // 대검 각성: 화면을 가르는 금빛 베기 한 줄 (effect_3 베기를 다듬은 Effect_3_slash, a→b 길이로 늘림)
    public static void ScreenCut(Vector3 a, Vector3 b, float thickness, float duration)
    {
        Sprite sheet = Config.effectSlash;
        if (sheet == null)
            return;
        Sprite[] frames = Crop(sheet, SlashCutFrames);
        Vector3 diff = b - a;
        float length = diff.magnitude;
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
        // 가로로 긴 그림이라 가로를 길이에 맞추고, 세로(두께)는 holder 세로 배율로
        Sprite mid = frames[frames.Length / 2];
        float naturalThickness = length * mid.bounds.size.y / Mathf.Max(0.01f, mid.bounds.size.x);
        GameObject holder = new GameObject("Fx Screen Cut");
        holder.transform.position = (a + b) * 0.5f;
        holder.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        holder.transform.localScale = new Vector3(1f, thickness / Mathf.Max(0.01f, naturalThickness), 1f);
        GameObject fx = Play(frames, holder.transform.position, length, frames.Length / Mathf.Max(0.05f, duration), holder.transform, false, 0.25f, 12);
        if (fx != null)
        {
            fx.transform.localRotation = Quaternion.identity;
            fx.GetComponent<SpriteFxAnimator>().unscaled = true;
        }
        Object.Destroy(holder, duration + 1f);
    }

    // 천지 가르기 불기둥: effect_1 붉은 기둥을 세로로 길게 늘려 위에서 내리꽂힘 + 발밑 금빛 불꽃 (정지 중에도 재생)
    public static void FirePillar(Vector3 ground, float height, float width)
    {
        Sprite[] frames = Crop(S(RedPillar), RedPillar);
        if (frames.Length == 0 || frames[0] == null)
            return;

        float naturalHeight = width * frames[0].bounds.size.y / Mathf.Max(0.01f, frames[0].bounds.size.x);
        GameObject column = new GameObject("Fire Pillar");
        column.transform.position = ground + Vector3.up * height * 0.5f;
        column.transform.localScale = new Vector3(1f, height / Mathf.Max(0.1f, naturalHeight), 1f);   // 세로로만 늘림
        GameObject fx = Play(frames, column.transform.position, width, 16f, column.transform, false, 0.3f, 10);
        if (fx != null)
        {
            fx.GetComponent<SpriteFxAnimator>().unscaled = true;
            fx.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 0.85f, 0.7f, 1f));
        }
        Object.Destroy(column, 2f);

        if (S(GoldSpikeE2) != null)
        {
            GameObject flame = Play(Crop(S(GoldSpikeE2), GoldSpikeE2), ground, width * 1.4f, 14f, null, false, 0.3f, 11);
            if (flame != null)
            {
                flame.GetComponent<SpriteFxAnimator>().unscaled = true;
            }
        }
    }

    // 시너지 팝업용 금빛 고리 / 반짝임 별 프레임 (UI Image에 씀)
    public static Sprite[] PopupRingFrames => S(SRise) != null ? Crop(S(SRise), SRise) : null;          // 시너지 달성: 카드 뒤 금빛 솟구침
    public static Sprite[] PopupStarFrames => S(SSparkleA) != null ? Crop(S(SSparkleA), SSparkleA) : null; // 카드 둘레 큰 반짝임

    // effect_3 빛 폭발 (별 모양)
    public static void StarBurst(Vector3 position, float size)
    {
        Play(Crop(S(StarBurstE3), StarBurstE3), position, size, 16f, null, false, 0.12f, 8);
    }

    // 천지 가르기: 정지 중 X 베기가 그어짐 (앞 3프레임을 정지 시간 동안 unscaled로)
    public static void CrossSlash(Vector3 center, float size, float time)
    {
        Sprite[] frames = Crop(S(CrossE3), CrossE3);
        if (frames.Length < 6)
            return;
        GameObject fx = Play(new[] { frames[0], frames[1], frames[2] }, center, size, 3f / Mathf.Max(0.05f, time), null, false, 0.05f, 12);
        if (fx != null)
        {
            fx.GetComponent<SpriteFxAnimator>().unscaled = true;
        }
    }

    // 천지 가르기: 정지가 풀리며 X가 크게 터지고 잔상
    public static void CrossBurst(Vector3 center, float size)
    {
        Sprite[] frames = Crop(S(CrossE3), CrossE3);
        if (frames.Length < 6)
            return;
        Play(new[] { frames[3], frames[4], frames[5] }, center, size * 1.1f, 12f, null, false, 0.2f, 12);
        GameObject after = Play(new[] { frames[4], frames[5] }, center + new Vector3(0.3f, -0.3f, 0f), size * 1.25f, 6f, null, false, 0.35f, 11);   // 잔상
        if (after != null)
        {
            after.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 0.95f, 0.8f, 0.45f));
        }
    }

    // 활 각성: 화살 뒤로 뻗는 빛 줄기 (화살을 따라다님)
    public static void AttachArrowStreak(Transform arrow, Vector2 dir, float length)
    {
        if (S(ArrowStreakE2) == null)
            return;
        GameObject fx = Play(new[] { Crop(S(ArrowStreakE2), ArrowStreakE2)[0] }, arrow.position - (Vector3)(dir.normalized * length * 0.35f), length * 1.1f, 0.2f, null, false, 3f, 7);
        if (fx != null)
        {
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            fx.transform.SetParent(arrow, true);
            fx.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 0.95f, 0.75f, 0.95f));
        }
    }

    // 두 점을 잇는 속도선 줄기 하나 (effect_2 가로 줄기를 길이만큼 늘림)
    public static StreakLine Streak(Vector3 a, Vector3 b, float thickness, Color color)
    {
        Sprite sprite = S(StreakLinesE2) != null ? Crop(S(StreakLinesE2), StreakLinesE2)[0] : null;
        GameObject go = new GameObject("Streak");
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        GameManager gm = GameManager.instance;
        SpriteRenderer playerSprite = gm != null ? gm.player.GetComponent<SpriteRenderer>() : null;
        if (playerSprite != null)
        {
            renderer.sharedMaterial = playerSprite.sharedMaterial;
            renderer.sortingLayerID = WeaponLayer(playerSprite);
            renderer.sortingOrder = 9;
        }
        StreakLine line = go.AddComponent<StreakLine>();
        line.Init(renderer, a, b, thickness, color);
        return line;
    }

    // 거대 화살 꼬리 빛 입자
    public static void TrailSpark(Vector3 position)
    {
        GameObject fx = Play(Crop(Sheet3, Sparkle), position + (Vector3)(Random.insideUnitCircle * 0.25f), Random.Range(0.35f, 0.6f), 14f, null, false, 0.15f, 6);
        if (fx != null)
        {
            fx.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 0.95f, 0.7f, 0.9f));
        }
    }

    // 활 끝에 빛이 모이는 연출 (주위 반짝임이 한 점으로 모여들고, 가운데 effect_3 빛이 점점 커짐)
    public static void BeamCharge(Transform follow, Vector3 localTip, float time)
    {
        if (time <= 0f)
            return;
        Vector3 tip = follow.position + localTip;
        for (int i = 0; i < 8; i++)
        {
            Vector2 from = Random.insideUnitCircle.normalized * Random.Range(0.8f, 1.3f);
            GameObject fx = Play(Crop(Sheet3, Sparkle), tip + (Vector3)from, 0.35f, 1f / Mathf.Max(0.05f, time / Sparkle.Length), null, false, 0.05f, 6);
            if (fx != null)
            {
                fx.GetComponent<SpriteFxAnimator>().SetDrift(-(Vector3)from / time);
            }
        }
        Sprite[] burst = Crop(S(StarBurstE3), StarBurstE3);
        if (burst.Length >= 4)
        {
            Play(new[] { burst[0], burst[1], burst[2], burst[3] }, tip, 1f, 4f / Mathf.Max(0.05f, time), null, false, 0.05f, 7);
        }
    }

    // 반짝임 한 프레임 (UI 빛 입자용, 0이 가장 작음)
    public static Sprite SparkleSprite(int index)
    {
        return Crop(Sheet3, Sparkle[Mathf.Clamp(index, 0, Sparkle.Length - 1)]);
    }

    // 바닥 범위 표시 (폭탄 통: 붉은 경고 원, 마비 두꺼비: 파란 물결)
    public static SpriteFxAnimator BombRange(Transform device, float diameter)
    {
        // 프레임마다 가시 모양이 달라 꾸물거리므로, 다 그려진 조준 원 한 장만 크기 고정으로 (투명도만 은은하게)
        Sprite[] ring = Crop(S(RangeCircle), RangeCircle);
        Sprite still = ring.Length > 3 ? ring[3] : (ring.Length > 0 ? ring[0] : null);
        SpriteFxAnimator a = Loop(new[] { still }, device, Vector3.zero, ArtFit(still, diameter * Config.rangeSpikeScale), 1f, -1f, Ground, new Color(1f, 1f, 1f, 0.85f));
        PutUnder(a, device);
        if (a != null)
        {
            a.steady = true;
            a.gameObject.AddComponent<FxPulse>();
        }
        return a;
    }

    public static SpriteFxAnimator ToadRange(Transform device, float diameter)
    {
        Sprite[] ring = Crop(S(ZapRing), ZapRing);
        Sprite still = ring.Length > 2 ? ring[2] : (ring.Length > 0 ? ring[0] : null);   // 고리가 다 그려진 한 장 (기준점 = 고리 중심)
        // 두꺼비 몸 가운데가 고리 중심에 오게 (발밑에 붙어 보이지 않게)
        SpriteRenderer body = device.GetComponentInChildren<SpriteRenderer>();
        float lift = body != null ? body.bounds.center.y - device.position.y : 0f;
        SpriteFxAnimator a = Loop(new[] { still }, device, Vector3.up * lift, ArtFit(still, diameter), 1f, -1f, Ground, new Color(1f, 1f, 1f, 0.85f));   // 고리 폭 = 실제 범위
        PutUnder(a, device);
        if (a != null)
        {
            a.stretchY = Config.toadRangeStretchY;                 // 납작한 고리를 세로로 늘려 두꺼비를 감싸게
            a.steady = true;                                       // 크기 고정 (꾸물거리지 않게)
            a.gameObject.AddComponent<FxPulse>();                  // 위치는 고정, 투명도만 은은하게
        }
        return a;
    }

    // 범위 표시를 기기(폭탄·두꺼비) 바로 아래 순서로 (기기가 위에 보이게)
    private static void PutUnder(SpriteFxAnimator fx, Transform device)
    {
        if (fx == null || device == null) return;
        SpriteRenderer r = fx.GetComponent<SpriteRenderer>();
        SpriteRenderer dev = null;
        foreach (SpriteRenderer s in device.GetComponentsInChildren<SpriteRenderer>())
            if (s != r && s.GetComponent<SpriteFxAnimator>() == null) { dev = s; break; }
        if (dev == null || r == null) return;
        // 범위는 이펙트 레이어 바닥 순서, 기기는 그 바로 위 (둘 다 바닥·나무에 가려지지 않음)
        r.sortingLayerID = WeaponLayer(dev);
        r.sortingOrder = -21;
        dev.sortingLayerID = r.sortingLayerID;
        dev.sortingOrder = -20;
    }

    // ---------------------------------------------------------------
    // 버프 오라 (캐릭터 뒤에 반복 재생)
    // ---------------------------------------------------------------
    // 음식 섭취: 발밑 금빛 반짝임 고리 + 양옆 작은 불꽃 (지속 시간 동안)
    public static void FoodAura(Transform target, float duration)
    {
        Vector3 feet = FeetOffset(target);
        Loop(Crop(S(SGoldSwirl), SGoldSwirl), target, feet + Vector3.up * 0.15f, 1.6f, 10f, duration, -1, new Color(1f, 0.9f, 0.7f, 0.9f));
        Loop(Crop(S(SOrbs), SOrbs), target, feet + Vector3.up * 0.7f, 1.3f, 8f, duration, -2, new Color(1f, 1f, 1f, 0.85f));
        Loop(Crop(Sheet3, SmallFire), target, feet + new Vector3(-0.45f, 0.2f, 0f), 0.35f, 8f, duration, -2, Color.white);
        Loop(Crop(Sheet3, SmallFire), target, feet + new Vector3(0.45f, 0.2f, 0f), 0.35f, 8f, duration, -2, Color.white);
        Play(Crop(Sheet3, SparkleCluster), AboveHead(target), 0.9f, 8f, target, false, 0.2f, 6);
    }

    // 미니 데몬 (가쟈부): 발밑 붉은 마법진 + 양옆 불꽃 (버프가 끝나면 StopAura)
    public static GameObject DemonAura(Transform target)
    {
        GameObject root = AuraRoot(target, "Demon Aura");
        // 기둥 그림은 고리가 아래쪽에 있어, 고리 중심이 캐릭터 발(좌우 가운데)에 오도록 그림 중심을 올림
        const float ringSize = 1.4f;
        Vector3 feet = FeetOffset(target, 0.12f);
        float lift = ringSize * (125f / 140f) * PillarRingDrop;
        // 캐릭터 뒤에서 붉은 불꽃이 활활 타오름 (가운데 큰 불꽃 + 양옆 불꽃, 박자를 엇갈리게) + 앞쪽으로 작은 불씨
        Sprite[] f = Crop(Sheet3, DemonFlame);
        if (f.Length == 3)
        {
            float big = Config.demonFlameSize;
            Color fire = Config.demonFlameColor;
            // 불꽃 그림 바닥(칸 아래 4px 위)이 캐릭터 다리 끝에 오도록: 그림 중심 = 바닥 + 크기 x 0.5
            Vector3 legs = FeetOffset(target, 0f) + Vector3.up * Config.demonFlameBaseOffset;
            Loop(new[] { f[0], f[1], f[2], f[1] }, root.transform, legs + Vector3.up * big * 0.5f, big, 9f, -1f, -3, fire);
            float side = big * 0.75f;
            Loop(new[] { f[1], f[2], f[1], f[0] }, root.transform, legs + new Vector3(-big * 0.14f, side * 0.5f, 0f), side, 10f, -1f, -4, fire, true);
            Loop(new[] { f[2], f[1], f[0], f[1] }, root.transform, legs + new Vector3(big * 0.14f, side * 0.5f, 0f), side, 11f, -1f, -4, fire);
        }
        Loop(Crop(S(SSparkle), SSparkle), root.transform, feet + Vector3.up * 0.9f, ringSize * 0.9f, 8f, -1f, 7, new Color(1f, 0.6f, 0.45f, 0.7f));
        Play(Crop(Sheet3, SparkleCluster), AboveHead(target), 1f, 8f, target, false, 0.2f, 6);
        return root;
    }

    // 흔들흔들 저격 모드: 발밑 붉은 조준 원 + 머리 위 조준경 (저격 중이라는 표시)
    public static GameObject SniperAura(Transform target)
    {
        GameObject root = AuraRoot(target, "Sniper Aura");
        Loop(Crop(S(RedCircle), RedCircle), root.transform, FeetOffset(target), 1.9f, 5f, -1f, -1, new Color(1f, 1f, 1f, 0.85f));
        Sprite up = DamageUpIcon();
        Loop(new[] { up != null ? up : Crop(S(Target), Target)[0] }, root.transform, AboveHead(target, 0.3f) - target.position, 0.5f, 1f, -1f, 6, Color.white);
        return root;
    }

    // 공격력 증가 아이콘 (레벨업 '공격력 증가' 카드 그림)
    private static Sprite DamageUpIcon()
    {
        if (global::LevelUp.instance == null || global::LevelUp.instance.Items == null) return null;
        foreach (Item it in global::LevelUp.instance.Items)
            if (it != null && it.data != null && it.data.itemType == ItemData.ItemType.Damage_Up) return it.data.itemIcon;
        return null;
    }

    // 랜스 방어(패링) 자세: 방패 뒤로 은은한 방패 빛 + 발밑 흙먼지 (캐릭터 뒤)
    public static GameObject GuardAura(Transform target)
    {
        GameObject root = AuraRoot(target, "Guard Aura");
        Loop(new[] { Crop(Sheet2, ShieldGlow) }, root.transform, Vector3.zero, 1.9f, 1f, -1f, -1, new Color(1f, 1f, 1f, 0.35f));
        Loop(Crop(S(SRing), SRing), root.transform, FeetOffset(target, 0.1f), 1.8f, 10f, -1f, -2, new Color(1f, 1f, 1f, 0.8f));
        Play(Crop(S(DustPuff), DustPuff), target.position + Vector3.down * 0.35f, 1.3f, 14f, null, false, 0.1f, -2);
        return root;
    }

    // 랜스 돌진 모드 (피해 감소): 캐릭터 뒤 바람 소용돌이 + 발밑 흙먼지 소용돌이
    public static GameObject LanceChargeAura(Transform target, float size)
    {
        GameObject root = AuraRoot(target, "Charge Aura");
        Loop(Crop(Sheet3, WindSwirl), root.transform, Vector3.zero, size, 10f, -1f, -1, new Color(1f, 1f, 1f, 0.7f));
        Loop(Crop(S(DustSwirl), DustSwirl), root.transform, FeetOffset(target, 0.2f), size * 0.8f, 9f, -1f, -2, new Color(1f, 1f, 1f, 0.8f));
        return root;
    }

    // 대검 기 모으기: 캐릭터 주위로 풍압이 감도는 바람 소용돌이 + 발밑 흙먼지 (단계마다 커짐)
    public static GameObject ChargeAura(Transform target, float size)
    {
        GameObject root = AuraRoot(target, "Charge Aura");
        Loop(Crop(Sheet3, WindSwirl), root.transform, Vector3.zero, size, 11f, -1f, -1, new Color(1f, 1f, 1f, 0.75f));
        Loop(Crop(S(DustSwirl), DustSwirl), root.transform, FeetOffset(target, 0.2f), size * 0.85f, 10f, -1f, -2, new Color(1f, 1f, 1f, 0.85f));
        return root;
    }

    private static GameObject AuraRoot(Transform target, string name)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(target, false);
        return root;
    }

    // 오라 색 (피격 번쩍임, 단계 색 등)
    public static void TintAura(GameObject aura, Color color)
    {
        if (aura == null)
            return;
        foreach (SpriteFxAnimator animator in aura.GetComponentsInChildren<SpriteFxAnimator>())
        {
            animator.SetColor(color);
        }
    }

    // 오라를 서서히 끄고 제거
    public static void StopAura(GameObject aura)
    {
        if (aura == null)
            return;
        foreach (SpriteFxAnimator animator in aura.GetComponentsInChildren<SpriteFxAnimator>())
        {
            animator.Stop();
        }
        Object.Destroy(aura, 0.5f);
    }

    // ---------------------------------------------------------------
    // 무기
    // ---------------------------------------------------------------
    // 쌍검 베기 (조준 방향): 흰 초승달 + 잔상 초승달, 교차 베기는 푸른 초승달을 겹치고 불꽃 튐
    public static void DualSlash(Vector3 position, Vector2 direction, bool cross)
    {
        if (WeaponSynergy.IsAwakening)
        {
            // 각성: 큰 칼바람 초승달 + 뒤따르는 겹바람 (기본 베기 그림 대신)
            Vector2 d = direction.normalized;
            PlayDir(S(VWindBlade), VWindBlade, position + (Vector3)(d * 0.2f), direction, cross ? 4.4f : 3.9f, 24f, null, 0.04f, 5);
            GameObject wind = PlayDir(S(VChevron), VChevron, position - (Vector3)(d * 0.3f), direction, 2.2f, 24f, null, 0.03f, 4);
            if (wind != null) wind.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 1f, 1f, 0.7f));
        }
        else
        {
            // 초승달 한 장만 (잔상을 겹치지 않음), 교차 베기만 작은 불꽃
            PlayDir(S(VWhite), VWhite, position, direction, cross ? 2.4f : 2.1f, 26f, null, 0.03f, 5);
        }
        if (cross)
        {
            PlayDir(S(VDiagSpark), VDiagSpark, position + (Vector3)(direction.normalized * 0.9f), direction, 1f, 24f, null, 0.03f, 6);
        }
    }

    // 메인무기 공격 끝에 붙는 작은 금빛 반짝임 (강해진 느낌)
    private static float boostWindow;
    private static int boostCount;

    public static void BoostSpark(Vector3 position, float size)
    {
        if (!WeaponSynergy.IsAwakening) return;                     // 각성 시너지(메인무기·짝 무기 5레벨)일 때만
        if (Time.time - boostWindow > 0.2f) { boostWindow = Time.time; boostCount = 0; }
        if (++boostCount > 3) return;                               // 연속 공격에도 과하지 않게
        // 각성: 금빛 회전 고리가 휘감고, 부채꼴 빛이 터지며, 큰 별이 반짝임
        float s = size * 2.2f;
        if (boostCount == 1)
        {
            GameObject ring = PlayTinted(Crop(S(SGoldSwirl), SGoldSwirl), position, s * 1.2f, 22f, new Color(1f, 0.92f, 0.6f, 0.95f), null, 0.03f, 6);
            if (ring != null) ring.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            Play(Crop(S(SFan), SFan), position + Vector3.up * s * 0.1f, s, 22f, null, false, 0.03f, 7);
        }
        Play(Crop(S(SSparkleA), SSparkleA), position + (Vector3)(Random.insideUnitCircle * s * 0.3f), s * 0.6f, 20f, null, false, 0.03f, 8);
        Play(Crop(S(SSparkle), SSparkle), position + (Vector3)(Random.insideUnitCircle * s * 0.4f), s * 0.7f, 18f, null, false, 0.03f, 8);
    }

    // 쌍검 칼이 지나간 자리 바람 궤적 (swing: 칼이 움직이는 방향, length: 판정 길이)
    public static void BladeTrail(Vector3 position, Vector2 swing, float length)
    {
        GameObject fx = PlayDir(S(VCrescent), VCrescent, position, swing, length * 1.2f, 26f, null, 0.05f, 4);
        if (fx != null)
        {
            fx.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 1f, 1f, 0.3f));
        }
    }

    // 쌍검 회전 베기 (회전하는 동안 계속 호출, 캐릭터 뒤): 회오리 고리 + 금빛 회전
    public static void DualWhirl(Transform target, float size)
    {
        GameObject whirl = Play(Crop(S(VWhirl), VWhirl), target.position, size * 1.1f, 18f, target, false, 0.05f, -1);
        if (whirl != null)
        {
            whirl.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));
        }
    }

    // 쌍검 검풍 (오른쪽을 향함)
    public static Sprite SwordWindSprite => Crop(Config.fxVfx5, SwordWind)[0];

    // 각성 회전 베기 (회전하는 동안 계속 호출): 크게 겹친 회오리 + 금빛 고리(캐릭터 뒤) + 바깥 둘레를 도는 날카로운 칼바람·불꽃
    public static void DualWhirlAwaken(Transform target, float size, int step)
    {
        float s = size * WeaponSynergy.Data.awakenSpinScale;
        Vector3 center = target.position;
        GameObject whirl = PlayTinted(Crop(S(VWhirl), VWhirl), center, s * 1.2f, 24f, Color.white, target, 0.04f, -1);
        if (whirl != null) whirl.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
        if (step % 2 == 0)
        {
            Sprite[] gold = Crop(S(VGoldSpin), VGoldSpin);
            GameObject ring = PlayTinted(gold, center, ArtFit(gold[3], s), 26f, new Color(1f, 0.95f, 0.8f, 0.9f), target, 0.03f, -2);
            if (ring != null) ring.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f));
        }
        for (int k = 0; k < 2; k++)
        {
            float a = (-step * 50f + k * 180f) * Mathf.Deg2Rad;          // 칼과 같은 시계 방향, 두 자루가 마주 봄
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            PlayDir(Config.fxVfx5, SwordWind, center + (Vector3)(d * s * 0.32f), d, s * 0.5f, 26f, null, 0.1f, 5);
            if (step % 2 == k)
                PlayDir(S(VDiagSpark), VDiagSpark, center + (Vector3)(d * s * 0.5f), d, s * 0.3f, 24f, null, 0.03f, 6);
        }
    }

    // 별 하나가 작게 켜졌다가 커지고 다시 작아지며 꺼지는 반짝임
    private static Sprite[] glintFrames;
    private static Sprite[] GlintFrames
    {
        get
        {
            if (glintFrames != null && glintFrames.Length > 0 && glintFrames[0] != null) return glintFrames;
            Sprite[] f = TwinkleFrames;
            return glintFrames = f.Length < 4 ? f : new[] { f[0], f[1], f[2], f[3], f[2], f[1], f[0] };
        }
    }

    // 각성 회전 베기 마무리: 충격 고리 + 칼바람이 사방으로 퍼지며 사라짐 (그림만, 피해 없음)
    public static void DualSpinBurst(Vector3 center, float size)
    {
        float s = size * WeaponSynergy.Data.awakenSpinScale;
        Sprite[] shock = Crop(S(VShock), VShock);
        Play(shock, center, ArtFit(shock[3], s * 1.2f), 24f, null, false, 0.05f, -1);
        int count = WeaponSynergy.Data.awakenSpinBurst;
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            float a = (turn + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            GameObject fx = PlayDir(Config.fxVfx5, SwordWind, center + (Vector3)(d * s * 0.35f), d, s * 0.38f, 20f, null, 0.16f, 5);
            if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetDrift(d * s * 1.2f);
        }
        // 작은 금빛 반짝임이 칼바람 사이로 함께 흩어지며 사라짐 (캐릭터를 덮지 않게 바깥 둘레에서만)
        WeaponSynergyData data = WeaponSynergy.Data;
        for (int i = 0; i < data.awakenGlintCount; i++)
        {
            float a = (turn + 360f * (i + Random.Range(0.25f, 0.75f)) / data.awakenGlintCount) * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            GameObject glint = PlayTinted(GlintFrames, center + d * s * Random.Range(0.36f, 0.5f), data.awakenGlintSize * Random.Range(0.75f, 1.2f),
                Random.Range(13f, 18f), new Color(1f, 0.93f, 0.7f, data.awakenGlintAlpha), null, 0.02f, 6);
            if (glint != null) glint.GetComponent<SpriteFxAnimator>().SetDrift(d * s * data.awakenGlintDrift);
        }
    }

    // 쌍검 돌진 회전베기: 앞쪽 섬광 + 지나간 자리 속도선·흙먼지
    public static void DualDash(Vector3 position, Vector2 direction)
    {
        Vector2 dir = direction.normalized;
        PlayDir(S(VThrust), VThrust, position + (Vector3)(dir * 1.4f), direction, 3.2f, 18f, null, 0.06f, 5);
        PlayDir(S(VDashDust), VDashDust, position - (Vector3)(dir * 0.4f) + Vector3.down * 0.25f, direction, 1.4f, 16f, null, 0.1f, -2);
        PlayTinted(Crop(S(SDust), SDust), position + Vector3.down * 0.3f, 1.6f, 14f, new Color(1f, 1f, 1f, 0.8f), null, 0.1f, -3);
    }

    // 활 발사: 시위를 놓을 때 짧은 섬광과 바람 (부채꼴이면 조금 크게)
    public static void ArrowShot(Vector3 position, Vector2 direction, bool fan)
    {
        Vector2 dir = direction.normalized;
        GameObject flash = PlayDir(S(VThrust), VThrust, position + (Vector3)(dir * 0.9f), direction, fan ? 1.5f : 1.2f, 26f, null, 0.03f, 4);
        if (flash != null) flash.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 1f, 1f, 0.75f));
        PlayTinted(Crop(S(SPuff), SPuff), position + (Vector3)(dir * 0.3f), fan ? 0.8f : 0.6f, 20f, new Color(1f, 1f, 1f, 0.6f), null, 0.04f, 3);
        if (WeaponSynergy.IsAwakening) AwakenedShotWind(position, dir, fan ? 1.25f : 1f);
    }

    // 화살비 조준 표시 (조준경 모양)
    public static Sprite RainIndicatorSprite => Crop(S(Target), Target)[0];

    // 화살비 범위 (지속 시간 동안 바닥에 붉은 조준 원)
    public static SpriteFxAnimator RainArea(Vector3 center, float diameter, float duration)
    {
        // 쏟아지는 동안: 실제 공격 범위(지름)를 흙빛 고리 한 장으로 둥글게 표시 (크기 고정, 꾸물거리지 않음)
        Sprite[] ring = Crop(S(RainRing), RainRing);
        Sprite still = ring.Length > 2 ? ring[2] : (ring.Length > 0 ? ring[0] : null);   // 다 그려진 고리 (옆 프레임과 겹치지 않는 칸)
        SpriteFxAnimator a = Loop(new[] { still }, null, center, ArtFit(still, diameter), 1f, duration, Ground, new Color(1f, 0.95f, 0.85f, 0.95f));
        if (a != null && still != null)
        {
            a.steady = true;
            a.stretchY = ArtAspect(still);                         // 납작한 고리를 원으로 (고리 폭 = 실제 범위 지름)
        }
        return a;
    }

    // 화살비 범위 가장자리에서 흙먼지 구름이 피어오름 (Attack_vfx_5, 바깥쪽으로 흘러감)
    public static void RainEdgeDust(Vector3 center, float radius)
    {
        Sprite[] f = Crop(Config.fxVfx5, RainDust);
        if (f.Length == 0) return;
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector3 p = center + (Vector3)(dir * radius * Random.Range(0.85f, 1f));
        float size = Config.rainDustSize * 1.08f * Random.Range(0.85f, 1.15f);   // 1.08 = 자른 칸을 넓힌 만큼 (보이는 크기 유지)
        // 구름 그림은 오른쪽으로 흘러가므로, 왼쪽 가장자리에서는 좌우를 뒤집어 바깥쪽으로 흐르게
        GameObject fx = PlayTinted(f, p, size, Random.Range(9f, 12f), new Color(1f, 0.97f, 0.9f, 0.85f), null, 0.15f, -3);
        if (fx != null)
        {
            fx.GetComponent<SpriteRenderer>().flipX = dir.x < 0f;
            fx.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(dir.x * 0.3f, dir.y * 0.15f + 0.1f, 0f));
        }
    }

    // 각성 날카로운 총알 뒤에 붙는 빛 궤적 (오른쪽을 향함)
    public static Sprite SlugStreakSprite
    {
        get { Sprite[] f = Crop(S(VThrust), VThrust); return f.Length > 3 ? f[3] : null; }
    }

    // 각성 날카로운 총알이 지나간 자리: 가는 바람결 + 가끔 금빛 반짝임
    public static void SlugWake(Vector3 position, Vector2 direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        GameObject wind = Stretched(Crop(S(VThrust), VThrust), position - (Vector3)(direction.normalized * 0.5f), 1.5f, 0.32f, angle, 26f, 0.03f, 5, false, false);
        if (wind != null)
        {
            SpriteFxAnimator a = wind.GetComponentInChildren<SpriteFxAnimator>();
            if (a != null) a.SetColor(new Color(1f, 0.88f, 0.5f, 0.8f));
        }
        if (Random.value < 0.6f)
            PlayTinted(Crop(S(SSparkle), SSparkle), position + (Vector3)(Random.insideUnitCircle * 0.2f), 0.45f, 20f, new Color(1f, 0.9f, 0.55f, 0.9f), null, 0.03f, 6);
    }

    // 헤비보우건 은신: 몸 주위로 나뭇잎이 휘날림 (Stop으로 끔)
    public static SpriteFxAnimator StealthLeaves(Transform target)
    {
        return Loop(Crop(S(SLeaves), SLeaves), target, Vector3.up * 0.1f, 1.6f, 10f, -1f, 5, new Color(1f, 1f, 1f, 0.9f));
    }

    // 화살이 땅에 박힐 때: 작은 땅 가시 + 흙먼지
    public static void ArrowLand(Vector3 position)
    {
        Play(Crop(S(VSpike), VSpike), position + Vector3.up * 0.1f, 0.7f, 18f, null, Random.value < 0.5f, 0.05f, -3);
    }

    // 대검 베기 궤적 (회전 공격이 끝날 때): 큰 흰 초승달 + 휘두름 먼지 + 불꽃
    public static void GreatSlash(Vector3 position, Vector2 direction, float size)
    {
        PlayDir(S(VWhite), VWhite, position, direction, size * 1.15f, 18f, null, 0.08f, 5);
        PlayDir(S(VSwipeDust), VSwipeDust, position + Vector3.down * 0.2f, direction, size * 0.9f, 16f, null, 0.1f, -2);
        PlayDir(S(VDiagSpark), VDiagSpark, position + (Vector3)(direction.normalized * size * 0.35f), direction, size * 0.5f, 20f, null, 0.04f, 6);
        BoostSpark(position + (Vector3)(direction.normalized * size * 0.3f), 0.8f);
    }

    // 대검 공격: 캐릭터 주위로 옅은 먼지가 바깥으로 퍼짐 (캐릭터 뒤)
    public static void GreatDust(Vector3 center, float radius)
    {
        WeaponSynergyData data = WeaponSynergy.Data;
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < data.greatDustCount; i++)
        {
            float a = (turn + 360f * i / data.greatDustCount) * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.6f, 0f);      // 바닥에 깔리게 납작한 원
            Rect[] r = i % 2 == 0 ? SDust : SPuff;
            GameObject fx = PlayTinted(Crop(S(r), r), center + Vector3.down * 0.3f + d * radius * 0.45f, data.greatDustSize * Random.Range(0.8f, 1.2f),
                Random.Range(13f, 17f), new Color(1f, 1f, 1f, data.greatDustAlpha), null, 0.12f, -3);
            if (fx == null) continue;
            fx.GetComponent<SpriteRenderer>().flipX = d.x < 0f;
            fx.GetComponent<SpriteFxAnimator>().SetDrift(d * radius * 0.8f + Vector3.up * 0.1f);
        }
    }

    // 대검 검기 스프라이트 (흰 초승달, 오른쪽을 향함)
    public static Sprite SwordWaveSprite => Crop(S(VWhite), VWhite)[3];

    // 대검 기 모으기 단계 상승: 발밑 회오리 + 흙먼지, 3단계는 금빛 기둥
    public static void ChargeUp(Transform target, int stage)
    {
        float size = 1.6f + stage * 0.4f;
        PlayTinted(Crop(S(VWhirl), VWhirl), target.position + Vector3.down * 0.2f, size * 1.2f, 16f, new Color(1f, 1f, 1f, 0.85f), target, 0.05f, -1);
        PlayTinted(Crop(S(SDust), SDust), target.position + new Vector3(-0.45f, -0.35f, 0f), size * 0.55f, 14f, new Color(1f, 1f, 1f, 0.8f), null, 0.1f, -2);
        PlayTinted(Crop(S(SDust), SDust), target.position + new Vector3(0.45f, -0.35f, 0f), size * 0.55f, 14f, new Color(1f, 1f, 1f, 0.8f), null, 0.1f, -2);
        if (stage >= 3)
        {
            Play(Crop(S(SGoldPillar), SGoldPillar), target.position + FeetOffset(target) + Vector3.up * 0.6f, size * 0.9f, 14f, target, false, 0.1f, -3);
        }
    }

    // 대검 모아 베기 발동: 땅이 터지고 갈라지며, 흙 폭발·돌무더기·충격 고리
    public static void GreatCharge(Vector3 position, Vector2 direction, int stage)
    {
        float size = 2.4f + stage * 0.8f;
        Vector2 dir = direction.normalized;
        Vector3 front = position + (Vector3)(dir * size * 0.35f);
        Vector3 floor = front + Vector3.down * 0.4f;              // 바닥 기준 그림은 이 높이에서 솟음
        Play(Crop(S(VGround), VGround), floor, size * 1.1f, 18f, null, false, 0.12f, 3);
        Play(Crop(S(VCrack), VCrack), floor, size * 1.1f, 16f, null, false, 0.15f, -3);
        Play(Crop(S(VDustBlast), VDustBlast), floor, size * 1.0f, 14f, null, false, 0.15f, 2);
        Play(Crop(S(VRocks), VRocks), floor, size * 0.8f, 14f, null, false, 0.15f, 4);
        Play(Crop(S(VShock), VShock), front + Vector3.down * 0.25f, size * 1.3f, 18f, null, false, 0.05f, -3);
    }

    // 헤비보우건 발사: muzzle = 총구 끝. 별 섬광 + 앞쪽 섬광 줄기, 기본 사격은 연기가 위로 흩어짐
    public static void Muzzle(Vector3 muzzle, Vector2 direction, bool rapid)
    {
        Vector2 dir = direction.normalized;
        // 총구에서 옅은 연기가 피어올라 흩어짐 (연사는 작게)
        float size = rapid ? 0.8f : 0.95f;
        GameObject smoke = PlayTinted(Crop(S(SPuff), SPuff), muzzle + (Vector3)(dir * size * 0.3f), size, rapid ? 14f : 12f,
            new Color(0.88f, 0.88f, 0.88f, rapid ? 0.6f : 0.6f), null, 0.1f, 3);
        if (WeaponSynergy.IsAwakening && (!rapid || Time.time - lastRapidWind > 0.18f))
        {
            if (rapid) lastRapidWind = Time.time;                  // 연사는 너무 겹치지 않게
            AwakenedShotWind(muzzle - (Vector3)(dir * 0.5f), dir, rapid ? 0.85f : 1.15f);
            PlayTinted(Crop(S(SDust), SDust), muzzle + (Vector3)(dir * 0.2f) + Vector3.down * 0.15f, rapid ? 0.9f : 1.3f, 14f,
                new Color(0.92f, 0.92f, 0.92f, 0.7f), null, 0.1f, 3);
        }
        if (WeaponSynergy.IsAwakening)
        {
            HeavyShock(rapid);
            if (rapid) HeavyBlast(muzzle, dir);
        }
        if (smoke != null)
        {
            smoke.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(dir.x * 0.5f, 0.5f, 0f));
        }
    }

    private static float lastRapidWind;
    private static float lastRapidShock;
    private static float lastBlast;

    // 헤비보우건 각성 사격: 다리 아래에서 충격파 고리가 퍼지고 뒤로 흙먼지 (Attack_vfx_1, 캐릭터 뒤)
    private static void HeavyShock(bool rapid)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        if (rapid && Time.time - lastRapidShock < d.heavyShockRapidInterval) return;
        if (rapid) lastRapidShock = Time.time;
        Transform player = GameManager.instance.player.transform;
        Vector3 feet = player.position + FeetOffset(player);
        float size = rapid ? d.heavyShockRapidSize : d.heavyShockSize;
        Sprite[] ring = Crop(S(RainRing), RainRing);
        Play(ring, feet, ArtFit(ring[3], size), rapid ? 26f : 20f, null, false, 0.06f, -1);
        if (rapid) return;
        Sprite[] dust = Crop(S(VDustBlast), VDustBlast);
        PlayTinted(dust, feet, ArtFit(dust[3], size * 0.75f), 18f, new Color(1f, 1f, 1f, 0.7f), null, 0.08f, -2);
    }

    // 헤비보우건 각성 연사: 총구에서 불꽃이 크게 뿜어지고, 총과 몸 주위로 연기가 계속 피어오름
    private static void HeavyBlast(Vector3 muzzle, Vector2 dir)
    {
        WeaponSynergyData d = WeaponSynergy.Data;
        if (Time.time - lastBlast < d.heavyBlastInterval) return;
        lastBlast = Time.time;
        float flame = d.heavyFlameSize * Random.Range(0.85f, 1.15f);
        Sprite[] sparks = Crop(S(VSparks), VSparks);
        PlayDir(S(VSparks), VSparks, muzzle + (Vector3)(dir * flame * 0.2f), dir, ArtFit(sparks[2], flame), 28f, null, 0.03f, 6, -90f);   // 위로 튀는 그림을 쏘는 쪽으로
        PlayDir(S(RedPillar), RedPillar, muzzle - (Vector3)(dir * 0.1f), dir, flame * 0.75f, 30f, null, 0.03f, 5, -90f);                // 불길
        for (int i = 0; i < d.heavySmokeCount; i++)
        {
            bool front = i % 2 == 0;                                   // 절반은 총구 앞, 절반은 총과 몸 주위(캐릭터 뒤)
            Vector3 p = muzzle + (Vector3)(dir * (front ? Random.Range(0f, 0.5f) : -Random.Range(0.4f, 1.3f)) + Random.insideUnitCircle * 0.35f);
            Rect[] r = Random.value < 0.5f ? PSmoke : SPuff;
            GameObject fx = PlayTinted(Crop(S(r), r), p, d.heavySmokeSize * Random.Range(0.7f, 1.2f), Random.Range(11f, 15f),
                new Color(0.85f, 0.85f, 0.85f, front ? 0.5f : 0.65f), null, 0.15f, front ? 3 : -2);
            if (fx == null) continue;
            fx.GetComponent<SpriteRenderer>().flipX = Random.value < 0.5f;
            fx.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(-dir.x * 0.5f + Random.Range(-0.3f, 0.3f), Random.Range(0.5f, 1.1f), 0f));
        }
    }

    // 각성 사격: 발밑 뒤로 흙먼지가 튀고, 앞으로 겹바람이 뻗음 (활·헤비보우건)
    private static void AwakenedShotWind(Vector3 position, Vector2 dir, float scale)
    {
        GameObject dust = PlayDir(S(VDashDust), VDashDust, position - (Vector3)(dir * 0.35f) + Vector3.down * 0.2f, dir, 1.03f * scale, 18f, null, 0.08f, 3);
        if (dust != null) dust.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 1f, 1f, 0.8f));
        GameObject wind = PlayDir(S(VChevron), VChevron, position + (Vector3)(dir * 1.1f), dir, 1.6f * scale, 24f, null, 0.03f, 5);
        if (wind != null) wind.GetComponent<SpriteFxAnimator>().SetColor(new Color(1f, 1f, 1f, 0.75f));
    }

    // 날카로운 칼바람 초승달 한 장 (오른쪽을 향함) - 칼날 폭풍 유도 검풍
    public static Sprite WindBladeSprite => Crop(S(VWindBlade), VWindBlade)[3];

    // 칼날 호위 칼바람: 몸 주위를 도는 회오리 (target을 따라다님, Stop으로 끔)
    public static SpriteFxAnimator GuardWind(Transform target, float diameter)
    {
        return Loop(Crop(S(VWhirl), VWhirl), target, Vector3.zero, diameter, 14f, -1f, 3, new Color(1f, 1f, 1f, 0.75f));
    }

    // 칼날 호위 칼바람 날 하나 (blade를 따라 돌며 진행 방향을 향함)
    public static SpriteFxAnimator GuardWindBlade(Transform blade, float size)
    {
        Sprite[] f = Crop(S(VWindBlade), VWindBlade);
        if (f == null || f.Length < 5) return null;
        SpriteFxAnimator a = Loop(new[] { f[2], f[3], f[4], f[3] }, blade, Vector3.zero, size, 12f, -1f, 5, new Color(1f, 1f, 1f, 0.9f));
        if (a != null) a.transform.localRotation = Quaternion.identity;
        return a;
    }

    // 헤비보우건 연사탄 (빛나는 탄 궤적, 오른쪽을 향함)
    // 반짝임 (sub_effect_1, 작은 별이 커졌다 사라짐) - UI 장식용
    public static Sprite[] TwinkleFrames => Crop(Sheet3, Sparkle);

    // 나비 (sub_effect_1) - UI 장식용
    public static Sprite ButterflySprite => Crop(Sheet3, Butterflies)[0];

    // 작은 불꽃 (sub_effect_1) - UI 장식용
    public static Sprite[] SmallFireFrames => Crop(Sheet3, SmallFire);

    public static Sprite RapidBulletSprite => Crop(Sheet2, BulletTrail);

    // 랜스 찌르기: 창끝 앞으로 찌르기 섬광 + 끝에 겹화살표 풍압
    public static void LanceThrust(Vector3 position, Vector2 direction, float length)
    {
        Vector2 dir = direction.normalized;
        // 가늘고 날카로운 찌르기 섬광 한 줄 (풍압을 넓게 퍼뜨리지 않음)
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Stretched(Crop(S(VThrust), VThrust), position + (Vector3)(dir * (0.9f + length * 0.55f)), length * 1.3f, 0.32f, angle, 24f, 0.03f, 5, false, false);
        BoostSpark(position + (Vector3)(dir * (1f + length)), 0.5f);
    }

    // 랜스 각성 찌르기: 발 뒤로 바람 줄기가 뻗고 먼지 구름이 밀려남 (Attack_vfx_2, 캐릭터 뒤)
    public static void LanceBackWind(Transform target, Vector2 direction)
    {
        Vector2 back = -direction.normalized;
        float size = WeaponSynergy.Data.lanceBackDustSize;
        Vector3 feet = target.position + FeetOffset(target, 0.2f);
        Sprite[] wind = Crop(S(VBackWind), VBackWind);
        GameObject fx = PlayDir(S(VBackWind), VBackWind, feet + (Vector3)(back * size * 0.5f), back, ArtFit(wind[2], size), 22f, null, 0.1f, -1);
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetDrift(back * 0.8f);
    }

    // 원 둘레에서 바깥으로 밀려나는 먼지 (충격파 가장자리)
    private static void RingDust(Vector3 center, float radius, int count, float size, float alpha, int order = 1)
    {
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            float a = (turn + 360f * i / count) * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Rect[] r = i % 2 == 0 ? SDust : SPuff;
            GameObject fx = PlayTinted(Crop(S(r), r), center + d * radius * 0.75f, size * Random.Range(0.8f, 1.2f), Random.Range(12f, 16f),
                new Color(1f, 1f, 1f, alpha), null, 0.12f, order);
            if (fx == null) continue;
            fx.GetComponent<SpriteRenderer>().flipX = d.x < 0f;
            fx.GetComponent<SpriteFxAnimator>().SetDrift(d * radius * 0.7f);
        }
    }

    // 고리 그림을 원에 가깝게 세워서 재생 (시트의 고리는 납작한 타원)
    private static GameObject RoundRing(Rect[] rects, Vector3 center, float diameter, float fps, Color color, int sortingOffset)
    {
        Sprite[] frames = Crop(S(rects), rects);
        if (frames.Length == 0) return null;
        Sprite mid = frames[Mathf.Min(3, frames.Length - 1)];
        GameObject fx = PlayTinted(frames, center, ArtFit(mid, diameter), fps, color, null, 0.1f, sortingOffset);
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().stretchY = Mathf.Clamp(ArtAspect(mid) * 0.85f, 1f, 2.2f);
        return fx;
    }

    // 랜스 강철의 영역: 창이 꽂히는 순간. 땅이 터지고 금이 가며, 충격 고리와 먼지가 범위 끝까지 퍼짐
    public static void LanceImpact(Vector3 center, float radius, Color tint)
    {
        RoundRing(VCrater, center, radius * 2.2f, 16f, Color.white, Ground);
        RoundRing(VShock, center, radius * 2.6f, 20f, new Color(tint.r, tint.g, tint.b, 1f), 3);
        Sprite[] burst = Crop(S(VGround), VGround);
        if (burst.Length > 3) Play(burst, center + Vector3.up * 0.1f, ArtFit(burst[3], radius * 1.5f), 20f, null, false, 0.1f, 2);
        Sprite[] crack = Crop(S(VCrack), VCrack);
        if (crack.Length > 3) PlayTinted(crack, center, ArtFit(crack[3], radius * 1.6f), 16f, new Color(tint.r, tint.g, tint.b, 0.9f), null, 0.2f, Ground);
        RingDust(center, radius, 10, radius * 0.55f, 0.75f);
        BoostSpark(center, radius * 0.5f);
    }

    // 랜스 강철의 영역 파장: 가운데에서 범위 끝으로 퍼지는 고리 + 가장자리 먼지 + 땅 금
    public static void LanceWave(Vector3 center, float radius, Color tint)
    {
        RoundRing(VShock, center, radius * 2.3f, 22f, new Color(tint.r, tint.g, tint.b, 1f), 3);
        RoundRing(VCrater, center, radius * 1.9f, 20f, new Color(1f, 1f, 1f, 0.8f), Ground);
        Sprite[] crack = Crop(S(VCrack), VCrack);
        if (crack.Length > 3) PlayTinted(crack, center, ArtFit(crack[3], radius * 1.3f), 18f, new Color(tint.r, tint.g, tint.b, 0.75f), null, 0.15f, Ground);
        RingDust(center, radius, 8, radius * 0.4f, 0.6f);
    }

    // 레벨업: 플레이어 둘레로 퍼지는 빛 고리 두 겹 + 작은 반짝임
    public static void LevelUpRing(Vector3 center, float radius, Color tint)
    {
        RoundRing(VShock, center, radius * 2.2f, 18f, tint, 3);
        RoundRing(VShock, center, radius * 1.4f, 14f, new Color(1f, 1f, 1f, 0.7f), 4);
        for (int i = 0; i < 6; i++)
            Play(Crop(Sheet3, Sparkle), center + Quaternion.Euler(0f, 0f, i * 60f + Random.Range(-15f, 15f)) * Vector3.right * radius * Random.Range(0.5f, 0.8f),
                Random.Range(0.4f, 0.65f), 12f, null, false, 0.15f, 6);
    }

    // 경험치 구슬 획득 반짝임 (한꺼번에 많이 주울 때 개수 제한)
    private static float pickupWindowStart;
    private static int pickupCount;
    public static void PickupSpark(Vector3 position)
    {
        if (Time.time - pickupWindowStart >= 0.25f || Time.time < pickupWindowStart)
        {
            pickupWindowStart = Time.time;
            pickupCount = 0;
        }
        if (pickupCount >= Config.pickupSparkLimit)
            return;
        pickupCount++;
        GoldSpark(position, Config.pickupSparkSize);
    }

    // 보물상자보다 뒤 (상자 -10, 그림자 -11). 순서는 플레이어(5) 기준으로 더하는 값
    private const int BehindChest = -17;

    // 보물상자에 다가갔을 때 발밑을 두르는 마법진 (Stop()까지)
    // 고리 한 장으로 고정하고 밝기만 바꿈: 장마다 고리 크기·위치가 달라 넘기면 울렁거림
    public static SpriteFxAnimator ChestGlow(Vector3 position, float size, float pulse, float pulseSpeed)
    {
        SpriteFxAnimator a = Loop(Crop(Sheet3, GoldRing), null, position, size, 1f, -1f, BehindChest, Color.white);
        if (a == null) return null;
        a.steady = true;
        a.glowPulse = pulse;
        a.glowPulseSpeed = pulseSpeed;
        return a;
    }

    // 보물상자 착지: 상자 뒤에서 별빛이 번쩍이고 양옆으로 먼지가 퍼짐 (상자를 가리지 않음)
    public static void ChestLand(Vector3 position, float dustSize)
    {
        Play(Crop(S(StarBurstE3), StarBurstE3), position + Vector3.up * 0.6f, dustSize * 1.2f, 16f, null, false, 0.12f, BehindChest);
        BuildDust(position + Vector3.up * 0.2f, dustSize, BehindChest);
    }

    // 포탑 완성·상자 착지: 바닥에서 양옆으로 퍼지는 먼지
    public static void BuildDust(Vector3 position, float size, int order = 2)
    {
        Play(Crop(S(DustPuff), DustPuff), position + new Vector3(-size * 0.2f, -0.2f, 0f), size * 0.6f, 12f, null, false, 0.15f, order);
        Play(Crop(S(DustPuff), DustPuff), position + new Vector3(size * 0.2f, -0.2f, 0f), size * 0.6f, 12f, null, true, 0.15f, order);
        RingDust(position, size * 0.35f, 8, size * 0.2f, 0.6f, Mathf.Min(order, 1));
    }

    // 되감기 도착: 푸른 고리 두 겹이 퍼지고 별빛이 흩어짐
    public static void RewindArrive(Vector3 center, float size, Color tint)
    {
        RoundRing(VShock, center, size, 20f, new Color(tint.r, tint.g, tint.b, 1f), 4);
        RoundRing(VShock, center, size * 0.6f, 14f, new Color(1f, 1f, 1f, 0.8f), 5);
        Play(Crop(S(PStar), PStar), center, size * 0.45f, 20f, null, false, 0.06f, 7);
        for (int i = 0; i < 8; i++)
        {
            Vector3 side = Quaternion.Euler(0f, 0f, i * 45f + Random.Range(-12f, 12f)) * Vector3.right;
            PlayTinted(Crop(Sheet3, Sparkle), center + side * size * Random.Range(0.3f, 0.5f), Random.Range(0.45f, 0.75f), 12f,
                new Color(tint.r, tint.g, tint.b, 1f), null, 0.2f, 6);
        }
    }

    // 랜스 패링 성공: 반투명 방패 + 충격 고리 + 별 섬광 + 양옆 불꽃
    public static void Parry(Vector3 position, float size)
    {
        // 막아 낸 자리에서 별이 터지고 고리가 퍼짐 + 양옆 불꽃 + 옅은 발밑 먼지 (방패 그림은 쓰지 않음)
        Play(Crop(S(StarBurstE3), StarBurstE3), position, size * 0.7f, 22f, null, false, 0.08f, 6);
        RoundRing(VShock, position, size * 1.05f, 22f, new Color(1f, 1f, 1f, 0.85f), 4);
        Play(Crop(S(PStar), PStar), position, size * 0.6f, 24f, null, false, 0.04f, 7);
        PlayDir(S(VDiagSpark), VDiagSpark, position + Vector3.left * size * 0.3f, Vector2.left, size * 0.42f, 22f, null, 0.04f, 6);
        PlayDir(S(VDiagSpark), VDiagSpark, position + Vector3.right * size * 0.3f, Vector2.right, size * 0.42f, 22f, null, 0.04f, 6);
        RingDust(position + Vector3.down * 0.2f, size * 0.4f, 4, size * 0.18f, 0.4f);
    }

    // 랜스 돌진 모드 질주: 속도선 + 흙먼지 (이동 반대쪽)
    public static void ChargeTrail(Vector3 position, Vector2 direction)
    {
        PlayDir(S(VDashDust), VDashDust, position + Vector3.down * 0.25f, direction, 1.03f, 16f, null, 0.08f, -1);
    }

    // ---------------------------------------------------------------
    // 필살기 소환
    // ---------------------------------------------------------------
    // 꿀벌레 (아이루): 반짝이는 빛과 나비가 모이며 나타남
    public static void HoneyBugSpawn(Vector3 position)
    {
        position += Vector3.down * 0.2f;                          // 오라 위치 조금 아래로
        PlayTinted(Crop(Sheet3, GoldCloud), position, 1.74f, 4f, new Color(1f, 1f, 1f, 0.7f), null, 0.4f, Ground);
        Play(Crop(Sheet3, SparkleCluster), position + Vector3.up * 0.3f, 1.2f, 8f, null, false, 0.3f, 6);
        Play(Crop(S(SOrbs), SOrbs), position + Vector3.up * 0.4f, 1.6f, 10f, null, false, 0.2f, 7);
        Play(Crop(S(SLeaves), SLeaves), position, 1.8f, 10f, null, false, 0.2f, 6);
        GameObject butterflies = PlayTinted(Crop(Sheet3, Butterflies), position, 1.6f, 3f, new Color(1f, 1f, 1f, 0.9f), null, 0.5f, 7);
        if (butterflies != null)
        {
            butterflies.GetComponent<SpriteFxAnimator>().SetDrift(Vector3.up * 0.5f);
        }
    }

    // 미끼 설치 (보와보와): 흙먼지가 피어오르고 꽃잎이 흩날림
    // 미끼가 있는 동안 주위에 나뭇잎·반짝임이 계속 흩날림 (Stop 으로 끝냄)
    public static GameObject DecoyAura(Transform decoy)
    {
        GameObject root = AuraRoot(decoy, "Decoy Aura");
        Loop(Crop(S(SLeaves), SLeaves), root.transform, Vector3.down * 0.15f, 1.8f, 8f, -1f, 5, new Color(1f, 1f, 1f, 0.85f));
        Loop(Crop(S(SSparkle), SSparkle), root.transform, Vector3.up * 0.2f, 1.2f, 9f, -1f, 6, new Color(1f, 1f, 1f, 0.8f));
        return root;
    }

    public static void DecoySpawn(Vector3 position)
    {
        PlayTinted(Crop(Sheet3, DustCloud), position + Vector3.down * 0.2f, 1.8f, 12f, new Color(1f, 1f, 1f, 0.85f), null, 0.2f, -3);
        Play(Crop(S(SPuff), SPuff), position, 2f, 14f, null, false, 0.1f, 5);
        Play(Crop(S(SSparkleA), SSparkleA), position + Vector3.up * 0.5f, 1.2f, 14f, null, false, 0.1f, 6);
        Play(Crop(Sheet3, Ripple), position + Vector3.down * 0.3f, 1.8f, 8f, null, false, 0.25f, Ground);
        GameObject petals = PlayTinted(Crop(Sheet3, Petals), position + Vector3.up * 0.4f, 1.2f, 3f, new Color(1f, 1f, 1f, 0.9f), null, 0.5f, 6);
        if (petals != null)
        {
            petals.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(0.3f, 0.4f, 0f));
        }
    }

    // ---------------------------------------------------------------
    // 보스 (보스가 커서 이펙트도 크게)
    // ---------------------------------------------------------------
    // 돌진 예고: 머리 위 "!!" + 발밑 붉은 경고 원
    public static void BossWarning(Transform boss, float duration)
    {
        SpriteRenderer renderer = boss.GetComponent<SpriteRenderer>();
        float top = renderer != null ? renderer.bounds.extents.y : 2f;
        // 발밑 붉은 원 하나만: 다 그려진 원 한 장을 크기 고정으로 (그려지는 프레임을 넘기면 원이 점점 퍼져 보임)
        // 머리 위 표시는 없음 (칸에 든 그림이 붉은 원이라 원이 하나 더 떠 보였음. 방향은 예고 화살표가 알려 줌)
        Sprite[] ring = Crop(S(RangeCircle), RangeCircle);
        Sprite still = ring.Length > 3 ? ring[3] : (ring.Length > 0 ? ring[0] : null);
        if (still == null) return;
        SpriteFxAnimator a = Loop(new[] { still }, boss, Vector3.down * (top * 0.7f), 9f, 1f, duration, -1, Color.white);
        if (a == null) return;
        a.steady = true;
        // 발밑 원이라 보스 몸 아래에 그림 (플레이어 층에 두면 보스 다리를 덮음)
        SpriteRenderer ringRenderer = a.GetComponent<SpriteRenderer>();
        if (renderer != null) { ringRenderer.sortingLayerID = renderer.sortingLayerID; ringRenderer.sortingOrder = renderer.sortingOrder - 1; }
    }

    // 화염 발사: 큰 불꽃 폭발
    public static void BossFire(Vector3 position)
    {
        Play(Crop(S(FireBoom), FireBoom), position, 7f, 14f, null, false, 0.25f, 8);
        Play(Crop(S(StarRing), StarRing), position, 4f, 14f, null, false, 0.1f, 9);
    }

    // 칼날 발사: 칼날과 같은 초승달 바람 두 겹이 칼날을 뒤따라 흘러가며 사라짐
    // (창처럼 뾰족한 섬광·사선 불꽃은 제자리에 남아 칼날과 따로 놀아서 쓰지 않음)
    // position = 칼날이 나가는 자리. 바람이 칼날보다 앞서지 않게 뒤로 물리고, 보스와 겹치는 동안은 몸 뒤에 그려 얼굴을 가리지 않음
    public static void BossSlash(Vector3 position, Vector2 direction, float slashSize, float windSize, float windSpeed, float windFps, Color color)
    {
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? (Vector3)direction.normalized : Vector3.right;
        BladeWind(PlayDir(S(WhiteSlash), WhiteSlash, position - dir * slashSize * 0.3f, dir, slashSize, windFps, null, 0.08f, 6), dir * windSpeed, color);
        BladeWind(PlayDir(S(VBlue), VBlue, position - dir * windSize * 0.4f, dir, windSize, windFps, null, 0.08f, 7), dir * windSpeed, color);
    }

    private static void BladeWind(GameObject wind, Vector3 velocity, Color color)
    {
        if (wind == null) return;
        SpriteFxAnimator a = wind.GetComponent<SpriteFxAnimator>();
        a.SetColor(color);
        a.SetDrift(velocity);
        BossDepthSort.Attach(wind, true);
    }

    // 칼날 연속 쏘기 준비: 입 앞으로 빛이 모여들고 발밑에 먼지가 일어남
    public static void BossBladeCharge(Transform boss, Vector3 localMouth, Vector3 feet, float time)
    {
        BeamCharge(boss, localMouth, time);
        BossDustBurst(feet, 2.2f, true);
    }

    // 보스 포효·위압 파동: 몸에서 바닥을 타고 퍼지는 고리 + 발밑 양옆 먼지 (가만히 서서 소리만 지르는 것처럼 보이지 않게)
    public static void BossRoarWave(Vector3 feet, float size)
    {
        // 바닥에 깔리는 고리라 보스 몸 아래에 그림 (위에 그리면 보스를 덮음)
        BossDepthSort.Attach(RoundRing(VShock, feet, size, 18f, new Color(1f, 0.93f, 0.85f, 0.85f), 1), true);
        BossDepthSort.Attach(RoundRing(VCrater, feet, size * 0.7f, 16f, new Color(1f, 1f, 1f, 0.7f), Ground), true);
        // 고리 가운데(feet)는 몸 그림자 자리라 먼지는 발끝 높이로 더 내림
        BossStepDust(feet + new Vector3(-2.1f, -0.7f, 0f), 1.3f, false);
        BossStepDust(feet + new Vector3(2.1f, -0.7f, 0f), 1.3f, true);
    }

    // 보스 숨고르기 입김: 입 아래로 옅은 김 한 덩이가 천천히 내려가며 사라짐 (크고 진하면 콧바람처럼 보임)
    public static void BossBreath(Vector3 mouth, float size) { BossBreath(mouth, size, new Color(1f, 1f, 1f, 0.36f)); }
    public static void BossBreath(Vector3 mouth, float size, Color color)
    {
        GameObject fx = PlayTinted(Crop(S(SPuff), SPuff), mouth + Vector3.down * size * 0.25f, size * Random.Range(0.9f, 1.1f), 9f, color, null, 0.3f, 6);
        if (fx == null) return;
        fx.GetComponent<SpriteRenderer>().flipX = Random.value < 0.5f;
        fx.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(Random.Range(-0.12f, 0.12f), -size * 0.4f, 0f));
    }

    // 광폭화 모으기: 둘레에서 몸으로 빨려 드는 불티 1개
    public static void RageGather(Vector3 center, float radius, float size, Color color)
    {
        Vector2 from = Random.insideUnitCircle.normalized * radius * Random.Range(0.75f, 1.1f);
        float time = Random.Range(0.3f, 0.45f);
        GameObject fx = PlayTinted(Crop(Sheet3, Sparkle), center + (Vector3)from, size * Random.Range(0.7f, 1.3f), Sparkle.Length / time, color, null, 0.05f, 6);
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetDrift(-(Vector3)from * 0.8f / time);
    }

    // 광폭화 폭발: 붉은 고리 + 큰 땅 터짐 + 땅 금 + 양발 돌 파편 (고리·땅은 보스 몸 뒤)
    public static void RageBurst(Vector3 feet, float ringSize, Color color)
    {
        RageRing(feet, ringSize, color);
        BossDepthSort.Attach(Play(Crop(S(VCrack), VCrack), feet, ringSize * 0.75f, 12f, null, false, 0.35f, Ground), true);
        BossDepthSort.Attach(Play(Crop(S(GroundBurstFrames), GroundBurstFrames), feet, ringSize * 0.85f, 16f, null, false, 0.25f, 1), true);
        for (int s = -1; s <= 1; s += 2)
            Play(Crop(S(DustPuff), DustPuff), feet + new Vector3(s * ringSize * 0.32f, -0.2f, 0f), ringSize * 0.42f, 10f, null, s > 0, 0.2f, 0);
    }

    public static void RageRing(Vector3 feet, float size, Color color)
    {
        BossDepthSort.Attach(RoundRing(VShock, feet, size, 15f, color, 1), true);
    }

    // 광폭화 불기둥: 보스 양옆 땅에서 한 쌍
    public static void RagePillars(Vector3 feet, float side, float size)
    {
        for (int s = -1; s <= 1; s += 2)
            Play(Crop(S(RedPillar), RedPillar), feet + new Vector3(s * side, 0f, 0f), size, 13f, null, s < 0, 0.12f, 4);
    }

    // 광폭화 유지: 몸 둘레에서 피어오르는 불티 1개
    public static void RageEmber(Bounds body, float size, float rise, Color color)
    {
        Vector3 at = new Vector3(body.center.x + Random.Range(-0.42f, 0.42f) * body.size.x, Mathf.Lerp(body.min.y, body.max.y, Random.Range(0.1f, 0.75f)), 0f);
        GameObject fx = PlayTinted(Crop(Sheet3, Sparkle), at, size * Random.Range(0.6f, 1.2f), 6f, color, null, 0.25f, 6);
        if (fx != null) fx.GetComponent<SpriteFxAnimator>().SetDrift(new Vector3(Random.Range(-0.4f, 0.4f), rise * Random.Range(0.7f, 1.2f), 0f));
    }

    // 광폭화 때 주변을 어둡게 하는 판 (보스 바로 뒤)
    public static SpriteRenderer RageDim(SpriteRenderer body)
    {
        if (dimSprite == null) dimSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        SpriteRenderer r = CreateRenderer(body.transform.position, null, false, 0);
        r.name = "Boss Enrage Dim";
        r.sprite = dimSprite;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder - 2;
        return r;
    }

    private static Sprite dimSprite, heatSprite;

    // 광폭화 유지: 보스 발밑 땅이 붉게 달아오른 빛 (납작한 원, 보스 몸 바로 뒤). 도트 그림에 맞게 단계로 끊어 옅어짐
    public static SpriteRenderer RageHeat(SpriteRenderer body)
    {
        if (heatSprite == null)
        {
            const int w = 96, h = 40;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Ceil(Mathf.SmoothStep(0f, 1f, a * 1.3f) * 6f) / 6f));
                }
            tex.Apply();
            heatSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);   // 가로 1칸
        }
        SpriteRenderer r = CreateRenderer(body.transform.position, body.transform, false, 0);
        r.name = "Boss Enrage Heat";
        r.sprite = heatSprite;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder - 1;
        return r;
    }

    // 땅 튀김 (보스 돌진 출발, 점프)
    // behindBoss: 최종 보스 몸 뒤에 그림 (발밑에서 솟는 흙이 얼굴을 덮지 않게)
    public static void GroundBurst(Vector3 position, float size, bool behindBoss = false)
    {
        GameObject burst = Play(Crop(S(GroundBurstFrames), GroundBurstFrames), position, size, 22f, null, false, 0.2f, 1);
        GameObject swirl = Play(Crop(S(DustSwirl), DustSwirl), position, size * 0.8f, 14f, null, false, 0.1f, 0);
        if (!behindBoss) return;
        BossDepthSort.Attach(burst, true);
        BossDepthSort.Attach(swirl, true);
    }

    // 착지: 큰 땅 터짐 + 흙먼지 + 양발 바깥에서 솟는 불꽃. 땅 터짐은 몸 뒤에 그려 얼굴을 덮지 않음
    public static void LandingRing(Vector3 position, float size, float footSpread)
    {
        // position = 보스 발 높이. 바닥에 붙는 먼지는 밑면이 평평해 몸통 높이에 두면 잘린 것처럼 보임
        BossDepthSort.Attach(Play(Crop(S(GroundBurstFrames), GroundBurstFrames), position, size, 20f, null, false, 0.25f, 1), true);
        Play(Crop(S(DustPuff), DustPuff), position + new Vector3(-size * 0.3f, -0.15f, 0f), size * 0.5f, 10f, null, false, 0.2f, 0);
        Play(Crop(S(DustPuff), DustPuff), position + new Vector3(size * 0.3f, -0.25f, 0f), size * 0.5f, 10f, null, true, 0.2f, 0);
        RingDust(position + Vector3.up * 0.1f, size * 0.36f, 10, size * 0.17f, 0.8f);   // 둥근 먼지가 사방으로 밀려나며 바닥 선을 가림
        for (int side = -1; side <= 1; side += 2)
            Play(Crop(S(RedPillar), RedPillar), position + Vector3.right * side * (footSpread + size * 0.1f), size * 0.22f, 14f, null, side < 0, 0.1f, 4);
    }

    // 착지 직후 튀는 파편
    public static void RockBurst(Vector3 position, float size)
    {
        Play(Crop(S(Crystal), Crystal), position, size, 14f, null, false, 0.2f, 2);
        Play(Crop(Sheet3, Rocks), position + Vector3.up * 0.5f, size * 1.2f, 4f, null, false, 0.3f, 3);
    }
}
