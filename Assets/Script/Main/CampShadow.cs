using System.Collections.Generic;
using UnityEngine;

// 중앙 캠프 구조물(텐트·울타리·문·상자·화덕·의자) 그림자
// - 각 구조물 그림의 윤곽을 바닥에 눕혀 그림자 그림을 게임 시작 때 한 번 만듦 (씬 파일은 건드리지 않음)
// - 여러 구조물의 그림자가 겹치는 칸은 한 번만 칠해 겹친 곳이 더 진해지지 않음
// - 그림자는 구조물의 자식이라 캠프 철수(CampWithdraw) 때 구조물과 함께 작아지며 사라짐
// - 문처럼 그림이 바뀌는 구조물은 바뀐 그림으로 그림자를 다시 만듦
// - 충돌체 없음. CampZoneGenerated를 붙여 울타리 영역 계산·앞뒤 정렬 대상에서 빠짐
// 수치는 RunConfig의 "캠프 그림자" 항목
public class CampShadow : MonoBehaviour
{
    private class Piece
    {
        public SpriteRenderer owner;
        public Texture2D texture;
        public Vector2 min;                                  // 왼쪽 아래 (월드)
        public List<Vector2Int> cells;                       // 이 그림자가 칠한 칸
        public Sprite source;                                // 그림자를 만들 때의 구조물 그림
        public SpriteRenderer shadow;
    }

    private readonly List<Piece> pieces = new List<Piece>();
    private readonly HashSet<Vector2Int> used = new HashSet<Vector2Int>();   // 이미 칠한 칸
    private Texture2D atlas;
    private float shownAlpha = -1f;

    public static void Create(CampZone zone)
    {
        RunConfig c = RunConfig.Instance;
        if (c.campShadowAlpha <= 0f) return;
        GameObject go = new GameObject("Camp Shadow");
        go.AddComponent<CampZoneGenerated>();
        go.transform.SetParent(zone.transform, false);
        go.AddComponent<CampShadow>().Build(c);
    }

    private void Build(RunConfig c)
    {
        List<SpriteRenderer> owners = CampWithdraw.Structures();
        owners.Sort((a, b) => a.bounds.min.y.CompareTo(b.bounds.min.y));
        foreach (SpriteRenderer owner in owners)
        {
            Piece piece = Bake(owner, c, used);
            if (piece != null) pieces.Add(piece);
        }
        if (pieces.Count == 0) return;

        // 한 장으로 모아 그리기 횟수를 줄임
        Texture2D[] textures = pieces.ConvertAll(p => p.texture).ToArray();
        atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Camp Shadow" };
        Rect[] rects = atlas.PackTextures(textures, 2, 4096, false);
        atlas.filterMode = FilterMode.Point;
        SpriteRenderer body = GameManager.instance != null && GameManager.instance.player != null ? GameManager.instance.player.GetComponent<SpriteRenderer>() : null;
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece p = pieces[i];
            Rect rect = new Rect(rects[i].x * atlas.width, rects[i].y * atlas.height, p.texture.width, p.texture.height);
            Transform parent = p.owner.transform;
            GameObject go = new GameObject("Camp Shadow Piece");
            go.AddComponent<CampZoneGenerated>();
            go.transform.SetParent(parent, false);           // 위치는 구조물과 같게 두고 그림 기준점으로 맞춤
            go.transform.rotation = Quaternion.identity;
            Vector3 s = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = Sprite.Create(atlas, rect, Pivot(p, c), c.campShadowPixelsPerUnit, 0, SpriteMeshType.FullRect);
            if (body != null) r.sharedMaterial = body.sharedMaterial;
            r.sortingLayerName = c.campShadowSortingLayer;
            r.sortingOrder = c.campShadowSortingOrder;
            p.shadow = r;
            Destroy(p.texture);
            p.texture = null;
        }
        UpdateAlpha();
    }

    // 구조물 위치를 그림자 그림의 기준점으로 (0~1 밖일 수 있음)
    private static Vector2 Pivot(Piece p, RunConfig c) =>
        ((Vector2)p.owner.transform.position - p.min) * c.campShadowPixelsPerUnit / new Vector2(p.texture.width, p.texture.height);

    // 구조물 그림이 바뀌면 그 구조물의 그림자만 다시 만듦 (문 여닫기)
    private void Rebake(Piece p)
    {
        RunConfig c = RunConfig.Instance;
        p.source = p.owner.sprite;
        foreach (Vector2Int cell in p.cells) used.Remove(cell);
        Piece next = p.owner.sprite != null ? Bake(p.owner, c, used) : null;
        if (p.shadow.sprite != null) Destroy(p.shadow.sprite);
        if (p.texture != null) Destroy(p.texture);
        p.shadow.sprite = null;
        p.texture = null;
        p.cells.Clear();
        if (next == null) return;
        p.texture = next.texture;
        p.texture.filterMode = FilterMode.Point;
        p.min = next.min;
        p.cells = next.cells;
        p.shadow.sprite = Sprite.Create(p.texture, new Rect(0f, 0f, p.texture.width, p.texture.height), Pivot(p, c), c.campShadowPixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    // 구조물 하나의 그림자: 윤곽을 발밑 기준으로 눕힌 그림자 + 바닥에 닿은 곳의 얇은 그늘
    private static Piece Bake(SpriteRenderer owner, RunConfig c, HashSet<Vector2Int> used)
    {
        Sprite sprite = owner.sprite;
        Color32[] pixels = SpriteFx.ReadSheet(sprite.texture);
        if (pixels == null) return null;
        int texWidth = sprite.texture.width;
        Rect source = sprite.rect;
        Transform t = owner.transform;

        bool Solid(Vector2 world)
        {
            Vector2 local = t.InverseTransformPoint(new Vector3(world.x, world.y, t.position.z));
            if (owner.flipX) local.x = -local.x;
            if (owner.flipY) local.y = -local.y;
            Vector2 p = local * sprite.pixelsPerUnit + sprite.pivot;
            if (p.x < 0f || p.y < 0f || p.x >= source.width || p.y >= source.height) return false;
            return pixels[(int)(source.y + p.y) * texWidth + (int)(source.x + p.x)].a > 127;
        }

        // 발밑: 그림에서 색이 칠해진 가장 아래 높이
        float cell = 1f / c.campShadowPixelsPerUnit;
        Bounds b = owner.bounds;
        float ground = float.NaN, top = b.min.y;
        for (float y = b.min.y + cell * 0.5f; y < b.max.y; y += cell)
        {
            for (float x = b.min.x + cell * 0.5f; x < b.max.x; x += cell)
            {
                if (!Solid(new Vector2(x, y))) continue;
                if (float.IsNaN(ground)) ground = y;
                top = y;
                break;
            }
        }
        if (float.IsNaN(ground)) return null;

        bool cast = System.Array.IndexOf(c.campShadowContactOnly, owner.name) < 0;
        Vector2 slope = c.campShadowSlope;
        if (Mathf.Abs(slope.y) < 0.01f) slope.y = 0.01f;
        float height = Mathf.Min(top - ground, c.campShadowMaxHeight);
        Vector2 contact = c.campShadowContact;

        float xMin = b.min.x + Mathf.Min(0f, slope.x * height, contact.x), xMax = b.max.x + Mathf.Max(0f, slope.x * height, contact.x);
        float yMin = ground + Mathf.Min(0f, slope.y * height, contact.y), yMax = ground + Mathf.Max(c.campShadowContactHeight, slope.y * height);
        int x0 = Mathf.FloorToInt(xMin / cell) - 1, x1 = Mathf.CeilToInt(xMax / cell) + 1;
        int y0 = Mathf.FloorToInt(yMin / cell) - 1, y1 = Mathf.CeilToInt(yMax / cell) + 1;
        int w = x1 - x0, h = y1 - y0;
        Color32[] result = new Color32[w * h];
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 world = new Vector2((x0 + x + 0.5f) * cell, (y0 + y + 0.5f) * cell);
                float up = (world.y - ground) / slope.y;     // 이 칸에 그림자를 드리우는 부분의 높이
                bool dark = cast && up >= 0f && up <= height && Solid(new Vector2(world.x - up * slope.x, ground + up));
                if (!dark)
                {
                    Vector2 from = world - contact;
                    dark = from.y >= ground - cell && from.y <= ground + c.campShadowContactHeight && Solid(from);
                }
                if (!dark || !used.Add(new Vector2Int(x0 + x, y0 + y))) continue;
                result[y * w + x] = new Color32(255, 255, 255, 255);
                cells.Add(new Vector2Int(x0 + x, y0 + y));
            }
        }
        if (cells.Count == 0) return null;
        Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        texture.SetPixels32(result);
        texture.Apply(false);
        return new Piece { owner = owner, texture = texture, min = new Vector2(x0 * cell, y0 * cell), cells = cells, source = sprite };
    }

    private void Update()
    {
        if (CampZone.Instance == null) return;               // 철수가 시작되면 CampWithdraw가 투명도를 다룸
        UpdateAlpha();
        string[] still = RunConfig.Instance.campShadowContactOnly;
        foreach (Piece p in pieces)
        {
            if (p.owner != null && p.owner.sprite != p.source && System.Array.IndexOf(still, p.owner.name) < 0) Rebake(p);
        }
    }

    // 낮에는 진하게, 밤에는 옅게
    private void UpdateAlpha()
    {
        RunConfig c = RunConfig.Instance;
        float alpha = c.campShadowAlpha * Mathf.Lerp(c.campShadowNightMul, 1f, DayNightCycle.Daylight);
        if (Mathf.Abs(alpha - shownAlpha) < 0.002f) return;
        shownAlpha = alpha;
        Color color = c.campShadowColor;
        color.a = alpha;
        foreach (Piece p in pieces) if (p.shadow != null) p.shadow.color = color;
    }

    private void OnDestroy()
    {
        foreach (Piece p in pieces)
        {
            if (p.shadow != null && p.shadow.sprite != null) Destroy(p.shadow.sprite);
            if (p.texture != null) Destroy(p.texture);
        }
        if (atlas != null) Destroy(atlas);
    }
}
