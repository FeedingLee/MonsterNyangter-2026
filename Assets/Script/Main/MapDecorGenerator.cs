using System.Collections.Generic;
using UnityEngine;

// 맵 환경 장식 생성기 (매 판 다른 시드, 같은 시드 = 같은 배치)
// - 꽃밭·풀숲·바위 자리·통나무 자리처럼 함께 자라는 '장면' 단위로 심음 (MapDecorConfig.patches)
//   장면 사이 거리는 Perlin 노이즈로 달라져 우거진 구역과 트인 들판이 나뉘고, 같은 장면은 가까이 반복되지 않음
// - 나무 밑동 둘레, 숲 가장자리, 길가에는 그 자리에 어울리는 풀. 낙엽은 나무 가까이에 많이
// - 자리는 밑동 거리 대신 '실제로 보이는 그림 네모'로 확인해, 장식끼리·길·꽃 타일·나무 잎과 겹치지 않음
// - 기존 맵 경계(Wall 태그 벽 4개) 안쪽에만. 시작 위치·캠프 주변은 비움. 충돌체 없음
public static class MapDecorGenerator
{
    public static int CurrentSeed { get; private set; }
    public static bool Generated => root != null;

    private static GameObject root;
    private static DecorDepthSort depth;                          // 몬스터와 앞뒤 정렬

    private struct Spot { public Vector2 position; public float radius; public MapDecorConfig.Patch patch; }

    private const float Cell = 4f;
    private struct Area { public Rect box; public bool round; }           // round: 풀처럼 둥근 그림 (네모 모서리는 비어 있어 비스듬히 더 붙을 수 있음)
    private static readonly Dictionary<Vector2Int, List<Area>> taken = new Dictionary<Vector2Int, List<Area>>();   // 이미 쓴 자리 (막힌 곳 + 놓은 장식)
    private static readonly Dictionary<Sprite, Rect> visible = new Dictionary<Sprite, Rect>();                     // 그림에서 투명한 둘레를 뺀 부분
    private static readonly List<Spot> spots = new List<Spot>();          // 장면 자리
    private static readonly List<Vector2> treeFeet = new List<Vector2>();  // 맵 안에 서 있는 나무 밑동
    private static readonly List<Rect> roads = new List<Rect>();
    private static System.Random rng;
    private static Vector2 noiseOffset;
    private static Rect area;
    private static Vector2 spawnPoint;
    private static Vector2 campPoint;
    private static bool hasCamp;
    private static bool hasSpawnPoint;
    private static int objectCount;

    // 새 판 시작
    public static void NewRun()
    {
        hasSpawnPoint = false;
        GenerateRandom();
    }

    public static void GenerateRandom()
    {
        Generate(System.Environment.TickCount ^ Random.Range(int.MinValue, int.MaxValue));
    }

    // 지정한 시드로 생성 (기존 장식은 지우고 다시)
    public static void Generate(int seed)
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        if (c == null)
            return;

        Clear();
        CurrentSeed = seed;
        rng = new System.Random(seed);
        noiseOffset = new Vector2((float)rng.NextDouble() * 10000f, (float)rng.NextDouble() * 10000f);
        objectCount = 0;
        spots.Clear();
        if (!FindArea(c.wallMargin))
            return;

        // 시작 위치는 처음 생성할 때 한 번만 기록 (같은 시드로 다시 만들 때 캐릭터가 움직였어도 같은 배치)
        if (!hasSpawnPoint)
        {
            GameManager gm = GameManager.instance;
            spawnPoint = gm != null ? (Vector2)gm.player.transform.position : Vector2.zero;
            GameObject camp = GameObject.Find(MapDecorConfig.Instance.campObjectName);   // 가운데 캠프
            hasCamp = camp != null;
            campPoint = Vector2.zero;
            if (hasCamp)
            {
                // 오브젝트 기준점이 아니라 캠프 그림(텐트·의자·모닥불 등) 전체 영역의 가운데
                Renderer[] parts = camp.GetComponentsInChildren<Renderer>();
                Bounds b = parts.Length > 0 ? parts[0].bounds : new Bounds(camp.transform.position, Vector3.zero);
                foreach (Renderer r in parts) b.Encapsulate(r.bounds);
                campPoint = b.center;
            }
            hasSpawnPoint = true;
        }
        CollectBlocked();

        root = new GameObject("Map Decor");
        Transform t = root.transform;
        depth = root.AddComponent<DecorDepthSort>();
        depth.AddSceneTrees(c.sceneTreeLayer, c.sceneTreeBasePad);

        PlaceTrees(c, t);
        foreach (Vector2 foot in treeFeet) Grow(c, t, c.underTree, foot);
        PlacePatches(c, t);
        PlaceEdge(c, t);
        PlaceRoadside(c, t);
        PlaceLoose(c, t, c.tuft, c.tuftCount, 0f);
        PlaceLoose(c, t, c.randomScatter, c.stoneCount, 0f);
        PlaceLoose(c, t, c.leaf, c.leafCount, c.leafNearTree);
    }

    public static void Clear()
    {
        if (root != null)
        {
            root.SetActive(false);                           // 이번 프레임에 새로 심을 때 옛 장식을 막힌 자리로 세지 않게
            if (Application.isPlaying) Object.Destroy(root);
            else Object.DestroyImmediate(root);
            root = null;
        }
    }

    // ---------------------------------------------------------------
    // 영역 / 막힌 곳
    // ---------------------------------------------------------------
    private static readonly List<Rect> interiorWalls = new List<Rect>();

    private static bool FindArea(float margin)
    {
        float left = float.MinValue, right = float.MaxValue, bottom = float.MinValue, top = float.MaxValue;
        Bounds all = new Bounds();
        bool any = false;
        List<Collider2D> walls = new List<Collider2D>();
        foreach (Collider2D col in Object.FindObjectsOfType<Collider2D>())
        {
            if (!col.CompareTag("Wall"))
                continue;
            walls.Add(col);
            if (!any) { all = col.bounds; any = true; } else all.Encapsulate(col.bounds);
        }
        if (!any)
            return false;

        interiorWalls.Clear();
        foreach (Collider2D col in walls)
        {
            Bounds b = col.bounds;
            // 맵 가장자리 벽(가늘고 긴 벽)만 영역을 정함. 캠프 울타리·숲 입구처럼 안쪽에 있는 벽은 피할 곳으로만
            // (안쪽 벽까지 가장자리로 보면 영역이 몇 칸 높이로 줄어들어 식생이 거의 안 나옴)
            float thin = Mathf.Min(b.size.x, b.size.y), length = Mathf.Max(b.size.x, b.size.y);
            float span = b.size.y > b.size.x ? all.size.y : all.size.x;
            if (thin > 3f || length < span * 0.5f)
            {
                interiorWalls.Add(new Rect(b.min.x, b.min.y, b.size.x, b.size.y));
                continue;
            }
            if (b.size.y > b.size.x)
            {
                if (b.center.x < all.center.x) left = Mathf.Max(left, b.max.x);
                else right = Mathf.Min(right, b.min.x);
            }
            else
            {
                if (b.center.y < all.center.y) bottom = Mathf.Max(bottom, b.max.y);
                else top = Mathf.Min(top, b.min.y);
            }
        }
        if (left == float.MinValue) left = all.min.x;
        if (right == float.MaxValue) right = all.max.x;
        if (bottom == float.MinValue) bottom = all.min.y;
        if (top == float.MaxValue) top = all.max.y;

        area = Rect.MinMaxRect(left + margin, bottom + margin, right - margin, top - margin);
        return area.width > 1f && area.height > 1f;
    }

    // 기존 나무 잎·울타리·천막, 길·캠프 바닥·꽃 타일 자리는 피함
    private static void CollectBlocked()
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        taken.Clear();
        treeFeet.Clear();
        roads.Clear();
        foreach (Rect wall in interiorWalls) Take(wall);     // 캠프 울타리·숲 입구 벽 안쪽에는 놓지 않음
        foreach (SpriteRenderer r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (r.sprite == null) continue;
            string layer = r.sortingLayerName;
            bool standing = layer == c.sceneTreeLayer && r.sprite.name.StartsWith("Tree");   // 맵 안에 따로 서 있는 나무
            bool big = standing || layer.StartsWith("Tree") || layer.Contains("Fence");
            string lower = r.gameObject.name.ToLower();
            bool camp = lower.Contains("tent") || lower.Contains("camp") || r.gameObject.name.Contains("천막");
            if (!big && !camp)
                continue;
            Bounds b = r.bounds;
            if (b.size.x > 30f || b.size.y > 30f)
                continue;
            Rect box = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
            if (standing)
            {
                // 잎은 통째로, 줄기는 가운데만 막아 밑동 옆에 풀이 날 수 있게
                Take(Rect.MinMaxRect(box.xMin, box.yMin + box.height * c.treeCanopyFrom, box.xMax, box.yMax));
                Take(new Rect(box.center.x - box.width * 0.13f, box.yMin, box.width * 0.26f, box.height * c.treeCanopyFrom));
                treeFeet.Add(new Vector2(box.center.x, box.yMin + c.sceneTreeBasePad));
            }
            else Take(box);
        }
        treeFeet.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));   // 찾은 순서와 상관없이 같은 시드 = 같은 배치

        foreach (UnityEngine.Tilemaps.Tilemap map in Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None))
        {
            UnityEngine.Tilemaps.TilemapRenderer tr = map.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>();
            if (tr == null || tr.sortingLayerName != "ForeGround")
                continue;
            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            {
                Sprite s = map.GetSprite(cell);
                if (s == null) continue;
                if (c.plantTileJitter > 0f && s.name.StartsWith(c.plantTileName))
                {
                    // 칸에 딱 맞춰 줄지어 선 꽃을 조금씩 흩뜨림 (실행 중에만, 매번 원래 칸에서 다시 계산)
                    map.SetTileFlags(cell, UnityEngine.Tilemaps.TileFlags.None);
                    map.SetTransformMatrix(cell, Matrix4x4.TRS(Random2() * c.plantTileJitter, Quaternion.identity, new Vector3(rng.Next(2) == 0 ? 1f : -1f, 1f, 1f) * Range(0.9f, 1.1f)));
                }
                Matrix4x4 m = map.GetTransformMatrix(cell);  // 길 타일은 확대·이동해 쓰므로 실제 그려지는 네모를 구함
                Vector3 zoom = m.lossyScale;
                Vector2 size = new Vector2(s.bounds.size.x * Mathf.Abs(zoom.x), s.bounds.size.y * Mathf.Abs(zoom.y));
                Vector2 at = map.GetCellCenterWorld(cell) + (Vector3)m.GetColumn(3);
                Rect tile = new Rect(at - size * 0.5f, size);
                Take(Pad(tile, c.tilePad));
                string name = map.GetTile(cell).name;
                foreach (string road in c.roadTileNames)
                    if (name.Contains(road)) { roads.Add(tile); break; }
            }
        }
    }

    // ---------------------------------------------------------------
    // 자리 확인 (보이는 그림 네모끼리)
    // ---------------------------------------------------------------
    private static Rect Pad(Rect r, float pad) => new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);

    private static void Take(Rect r, bool round = false)
    {
        for (int x = Mathf.FloorToInt(r.xMin / Cell); x <= Mathf.FloorToInt(r.xMax / Cell); x++)
            for (int y = Mathf.FloorToInt(r.yMin / Cell); y <= Mathf.FloorToInt(r.yMax / Cell); y++)
            {
                Vector2Int key = new Vector2Int(x, y);
                if (!taken.TryGetValue(key, out List<Area> list)) taken[key] = list = new List<Area>();
                list.Add(new Area { box = r, round = round });
            }
    }

    private static bool Free(Rect r, bool round = false)
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        if (r.xMin < area.xMin || r.xMax > area.xMax || r.yMin < area.yMin || r.yMax > area.yMax)
            return false;
        Vector2 foot = new Vector2(r.center.x, r.yMin);
        if ((foot - spawnPoint).sqrMagnitude < c.spawnClearRadius * c.spawnClearRadius)
            return false;
        if (hasCamp && (foot - campPoint).sqrMagnitude < c.campClearRadius * c.campClearRadius)
            return false;                                    // 가운데 캠프 주변은 비움
        for (int x = Mathf.FloorToInt(r.xMin / Cell); x <= Mathf.FloorToInt(r.xMax / Cell); x++)
            for (int y = Mathf.FloorToInt(r.yMin / Cell); y <= Mathf.FloorToInt(r.yMax / Cell); y++)
                if (taken.TryGetValue(new Vector2Int(x, y), out List<Area> list))
                    foreach (Area other in list)
                    {
                        if (!other.box.Overlaps(r)) continue;
                        if (!round || !other.round) return false;
                        // 둥근 것끼리: 두 타원이 닿는지
                        float dx = (r.center.x - other.box.center.x) * 2f / (r.width + other.box.width), dy = (r.center.y - other.box.center.y) * 2f / (r.height + other.box.height);
                        if (dx * dx + dy * dy < c.plantRoom * c.plantRoom) return false;
                    }
        return true;
    }

    // 그림에서 실제로 보이는 부분 (기준점 기준, 월드 크기 1배)
    private static Rect Visible(Sprite s)
    {
        if (visible.TryGetValue(s, out Rect r)) return r;
        Vector2 lo = Vector2.one * float.MaxValue, hi = -lo;
        foreach (Vector2 v in s.vertices) { lo = Vector2.Min(lo, v); hi = Vector2.Max(hi, v); }
        return visible[s] = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
    }

    // 밑동이 foot에 오는 장식이 차지하는 네모
    private static Rect Box(Sprite s, Vector2 foot, float scale)
    {
        Rect v = Visible(s);
        return new Rect(foot.x - v.width * scale * 0.5f, foot.y, v.width * scale, v.height * scale);
    }

    private static bool Has(Sprite[] list, Sprite s) => list != null && System.Array.IndexOf(list, s) >= 0;

    private static bool IsRound(MapDecorConfig c, Sprite s) => Has(c.smallPlant, s) || Has(c.bush, s) || Has(c.mushroom, s);

    private static float ScaleOf(MapDecorConfig c, Sprite s)
    {
        float k = Has(c.tree, s) ? c.treeScale : Has(c.rock, s) || Has(c.log, s) ? c.propScale : Has(c.bush, s) ? c.bushScale
            : Has(c.mushroom, s) ? c.mushroomScale : Has(c.bones, s) ? c.boneScale : Has(c.leaf, s) ? c.leafScale : Has(c.randomScatter, s) ? c.stoneScale : c.smallPlantScale;
        return k * Range(c.scaleRange.x, c.scaleRange.y);
    }

    private static float Noise(Vector2 p)
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        return Mathf.PerlinNoise(noiseOffset.x + p.x * c.noiseScale, noiseOffset.y + p.y * c.noiseScale);
    }

    private static float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

    private static Vector2 RandomPoint() => new Vector2(Range(area.xMin, area.xMax), Range(area.yMin, area.yMax));

    private static Vector2 Random2()
    {
        float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)rng.NextDouble());
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    private static Sprite Pick(Sprite[] list) => list == null || list.Length == 0 ? null : list[rng.Next(list.Length)];

    private static int Count(Vector2Int range) => rng.Next(range.x, Mathf.Max(range.x, range.y) + 1);

    // ---------------------------------------------------------------
    // 장면
    // ---------------------------------------------------------------
    private static void PlaceTrees(MapDecorConfig c, Transform t)
    {
        if (c.tree == null || c.tree.Length == 0) return;
        for (int attempt = 0, made = 0; attempt < c.treeCount * 60 && made < c.treeCount; attempt++)
        {
            Vector2 p = RandomPoint();
            Sprite s = Pick(c.tree);
            if (s == null) continue;                         // 그림이 지워져 빈 칸으로 남은 경우
            float scale = ScaleOf(c, s);
            if (!Free(Pad(Box(s, p, scale), 1f)) || !FarFromSpots(p, c.patchSpacing)) continue;
            Put(t, s, p, scale);
            treeFeet.Add(p);
            spots.Add(new Spot { position = p, radius = c.patchSpacing });
            made++;
        }
    }

    private static bool FarFromSpots(Vector2 p, float radius)
    {
        foreach (Spot s in spots)
        {
            float need = (s.radius + radius) * 0.5f;
            if ((p - s.position).sqrMagnitude < need * need) return false;
        }
        return true;
    }

    // 들판의 장면들: 노이즈가 높은 곳은 촘촘히, 낮은 곳은 트이게
    private static void PlacePatches(MapDecorConfig c, Transform t)
    {
        if (c.patches == null || c.patches.Length == 0) return;
        foreach (Vector2 foot in treeFeet) spots.Add(new Spot { position = foot, radius = c.patchSpacing * 0.8f });
        int made = 0;
        for (int attempt = 0; attempt < c.patchCount * 60 && made < c.patchCount; attempt++)
        {
            Vector2 p = RandomPoint();
            float radius = c.patchSpacing * Mathf.Lerp(c.patchSpacingRange.y, c.patchSpacingRange.x, Mathf.InverseLerp(0.3f, 0.7f, Noise(p)));
            if (!FarFromSpots(p, radius)) continue;
            MapDecorConfig.Patch patch = PickPatch(c, p);
            if (patch == null || Grow(c, t, patch, p) < 2) continue;
            spots.Add(new Spot { position = p, radius = radius, patch = patch });
            made++;
        }
    }

    private static MapDecorConfig.Patch PickPatch(MapDecorConfig c, Vector2 p)
    {
        float total = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            float roll = pass == 0 ? 0f : (float)rng.NextDouble() * total;
            foreach (MapDecorConfig.Patch patch in c.patches)
            {
                bool near = false;
                foreach (Spot s in spots)
                    if (s.patch == patch && (s.position - p).sqrMagnitude < c.sameSpacing * c.sameSpacing) { near = true; break; }
                if (near) continue;
                if (pass == 0) total += patch.weight;
                else if ((roll -= patch.weight) <= 0f) return patch;
            }
            if (total <= 0f) return null;
        }
        return null;
    }

    // 한 장면 심기: 가운데 하나 → 중심 풀 → 둘레 풀. 심은 개수를 돌려줌
    private static int Grow(MapDecorConfig c, Transform t, MapDecorConfig.Patch patch, Vector2 at)
    {
        if (patch == null) return 0;
        int made = 0;
        Sprite middle = Pick(patch.center);
        if (middle != null)
        {
            float scale = ScaleOf(c, middle);
            if (!Free(Box(middle, at, scale)) || !Put(t, middle, at, scale)) return 0;
            made++;
            at += Vector2.up * (Visible(middle).height * scale * 0.25f);   // 둘레 풀은 가운데 그림의 밑동 높이에서 퍼짐
        }
        // 중심 풀은 한 종류가 대부분이고 비슷한 그림이 조금 섞임. 바깥으로 갈수록 작게
        float turn = Range(0f, Mathf.PI * 2f), stretch = Range(1f, 1.5f);   // 장면마다 길쭉한 방향이 다름
        int core = Count(patch.coreCount), fringe = Count(patch.fringeCount);
        for (int i = 0; i < core; i++)
            if (Tuck(c, t, Pick(patch.core), at, Mathf.Lerp(1.06f, 0.94f, i / (float)Mathf.Max(1, core)), 6, turn, stretch)) made++;
        for (int i = 0; i < fringe; i++)
            if (Tuck(c, t, Pick(patch.fringe), at, c.fringeScale, 2, turn, stretch)) made++;
        return made;
    }

    // 가운데에서 여러 방향으로 나가며 처음 들어맞는 자리를 찾고, 그중 가장 안쪽을 씀 (방향 수가 적을수록 흩어짐)
    private static bool Tuck(MapDecorConfig c, Transform t, Sprite s, Vector2 at, float size, int rays, float turn, float stretch)
    {
        if (s == null) return false;
        float scale = ScaleOf(c, s) * size, gap = Range(c.plantGap.x, c.plantGap.y), best = float.MaxValue;
        Vector2 spot = Vector2.zero;
        for (int i = 0; i < rays; i++)
        {
            float a = Range(0f, Mathf.PI * 2f);
            float longer = Mathf.Lerp(1f, stretch, Mathf.Abs(Mathf.Cos(a - turn)));
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * c.patchFlatten) * longer;
            for (float d = Range(0f, 0.3f); d < c.patchReach && d < best; d += 0.12f)
            {
                Vector2 p = at + dir * d;
                if (!Free(Pad(Box(s, p, scale), gap), IsRound(c, s))) continue;
                best = d;
                spot = p;
                break;
            }
        }
        return best < float.MaxValue && Put(t, s, spot, scale);
    }

    // 숲 가장자리: 네 변을 따라 고사리·풀이 숲에서 번져 나온 것처럼
    private static void PlaceEdge(MapDecorConfig c, Transform t)
    {
        float round = (area.width + area.height) * 2f, step = round / Mathf.Max(1, c.edgeCount);
        for (int i = 0; i < c.edgeCount; i++)
        {
            float s = Mathf.Repeat((i + Range(-0.35f, 0.35f)) * step, round), into = Range(0.3f, c.edgeDepth);
            Vector2 p;
            if (s < area.width) p = new Vector2(area.xMin + s, area.yMin + into);
            else if ((s -= area.width) < area.height) p = new Vector2(area.xMax - into, area.yMin + s);
            else if ((s -= area.height) < area.width) p = new Vector2(area.xMin + s, area.yMax - into - 1.5f);   // 그림 높이만큼 아래
            else p = new Vector2(area.xMin + into, area.yMin + s - area.width);
            Grow(c, t, c.forestEdge, p);
        }
    }

    // 길가: 길 타일 바로 옆에 한 포기씩
    private static void PlaceRoadside(MapDecorConfig c, Transform t)
    {
        if (roads.Count == 0 || c.tuft == null || c.tuft.Length == 0) return;
        List<Vector2> used = new List<Vector2>();
        for (int attempt = 0; attempt < c.roadsideCount * 30 && used.Count < c.roadsideCount; attempt++)
        {
            Rect road = roads[rng.Next(roads.Count)];
            Sprite s = rng.NextDouble() < 0.75 ? Pick(c.tuft) : Pick(c.randomScatter);
            if (s == null) continue;
            float scale = ScaleOf(c, s) * c.fringeScale, off = c.tilePad + Range(0.05f, 0.5f);
            Rect box = Box(s, Vector2.zero, scale);
            Vector2 p;
            switch (rng.Next(4))
            {
                case 0: p = new Vector2(Range(road.xMin, road.xMax), road.yMax + off); break;
                case 1: p = new Vector2(Range(road.xMin, road.xMax), road.yMin - off - box.height); break;
                case 2: p = new Vector2(road.xMax + off + box.width * 0.5f, Range(road.yMin, road.yMax)); break;
                default: p = new Vector2(road.xMin - off - box.width * 0.5f, Range(road.yMin, road.yMax)); break;
            }
            bool close = false;
            foreach (Vector2 u in used) if ((u - p).sqrMagnitude < 9f) { close = true; break; }
            if (close || !Free(Box(s, p, scale)) || !Put(t, s, p, scale)) continue;
            used.Add(p);
        }
    }

    // 하나씩 흩어진 것 (풀 한 포기·돌·낙엽). nearTree: 나무·숲 가장자리 가까이에 놓을 비율
    private static void PlaceLoose(MapDecorConfig c, Transform t, Sprite[] sprites, int count, float nearTree)
    {
        if (sprites == null || sprites.Length == 0) return;
        for (int attempt = 0, made = 0; attempt < count * 30 && made < count; attempt++)
        {
            Vector2 p = RandomPoint();
            bool under = rng.NextDouble() < nearTree;
            if (under && treeFeet.Count > 0 && rng.NextDouble() < 0.6)
            {
                float a = Range(0f, Mathf.PI * 2f), d = Range(1.2f, 5f);
                p = treeFeet[rng.Next(treeFeet.Count)] + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * c.patchFlatten) * d;
            }
            else if (under)
            {
                float into = Range(0.3f, c.edgeDepth * 2f);
                if (rng.Next(2) == 0) p.x = rng.Next(2) == 0 ? area.xMin + into : area.xMax - into;
                else p.y = rng.Next(2) == 0 ? area.yMin + into : area.yMax - into - 1f;
            }
            Sprite s = Pick(sprites);
            if (s == null) continue;
            float scale = ScaleOf(c, s);
            if (!Free(Pad(Box(s, p, scale), under ? c.looseGap * 0.4f : c.looseGap))) continue;
            if (!Put(t, s, p, scale)) return;
            made++;
        }
    }

    private static bool Put(Transform parent, Sprite sprite, Vector2 foot, float s)
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        if (objectCount >= c.maxObjects)
            return false;

        GameObject go = new GameObject(sprite.name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * s;
        bool flip = rng.NextDouble() < 0.5;
        // foot = 보이는 그림의 아래 가운데. 그림 기준점이 어디든 밑동이 foot에 오게 옮김
        Rect v = Visible(sprite);
        go.transform.position = new Vector3(foot.x - (flip ? -v.center.x : v.center.x) * s, foot.y - v.yMin * s, (foot.y - area.yMin) * 0.0005f);   // 화면 아래쪽 풀이 앞에

        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.flipX = flip;
        if (Has(c.tree, sprite) || Has(c.rock, sprite) || Has(c.log, sprite) || Has(c.bush, sprite))
        {
            // 키 큰 장식: 플레이어·몬스터보다 위. 장식끼리는 화면 아래쪽(밑동이 낮은 것)이 앞에
            r.sortingLayerName = c.decorLayer;
            r.sortingOrder = c.decorOrder + Mathf.Clamp(Mathf.RoundToInt((area.yMax - foot.y) * 2f), 0, 400);
            depth.AddTall(r, foot.y);
        }
        else
        {
            // 바닥 장식: 캐릭터·몬스터·보스가 위로 지나감
            r.sortingLayerName = c.groundLayer;
            r.sortingOrder = c.groundOrder;
            float height = r.bounds.size.y;
            if ((Has(c.smallPlant, sprite) || Has(c.mushroom, sprite)) && height >= c.standMinHeight) depth.AddPlant(r, r.bounds.min.y + height * c.standBaseRate);
        }
        Take(Box(sprite, foot, s), IsRound(c, sprite));
        objectCount++;
        return true;
    }
}
