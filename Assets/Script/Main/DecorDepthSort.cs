using System.Collections.Generic;
using UnityEngine;

// 식생과 몬스터의 앞뒤 정렬 (MapDecorGenerator가 "Map Decor"에 붙임. 수치는 MapDecorConfig '앞뒤 정렬' 칸)
// 1) 서 있는 풀·버섯: 평소에는 바닥 장식(몬스터·경험치 구슬 아래). 몬스터가 밑동보다 뒤(화면 위쪽)에서 겹치는 동안만
//    몬스터 층으로 올리고, 뒤에 있는 몬스터는 그 아래로 보냄 → 풀에 하반신이 가려짐. 밑동보다 앞에 있는 몬스터는 그대로 위
// 2) 나무·바위·통나무·키 큰 풀, 맵 안에 따로 서 있는 나무: 중간보스·최종 보스는 이들보다 위에 그려지므로
//    보스가 밑동보다 뒤에서 겹치는 동안만 보스보다 앞으로 올림 (일반 몬스터는 원래 나무 아래에 그려짐)
public class DecorDepthSort : MonoBehaviour
{
    private class Decor
    {
        public SpriteRenderer r;
        public float baseY;                                  // 밑동 높이 (이보다 위에 발이 있으면 뒤)
        public int layer, order;                             // 원래 층·순서
        public bool raised;
    }

    private const int BehindOrder = 0;                       // 풀 뒤로 보낸 몬스터 (군락 둥지 뒤로 보낼 때와 같은 값)
    private const int PlantOrder = 1;                        // 올린 풀 (몬스터 2보다 아래, 뒤로 보낸 몬스터보다 위)

    private readonly List<Decor> plants = new List<Decor>();
    private readonly List<Decor> tall = new List<Decor>();
    private readonly Dictionary<SpriteRenderer, int> sent = new Dictionary<SpriteRenderer, int>();   // 뒤로 보낸 몬스터 → 원래 순서
    private readonly HashSet<SpriteRenderer> behindNow = new HashSet<SpriteRenderer>();
    private readonly List<SpriteRenderer> release = new List<SpriteRenderer>();
    private static readonly Collider2D[] hits = new Collider2D[64];

    // 확인용: 지금 올려진 풀·나무 수, 풀 뒤로 보낸 몬스터 수
    public int RaisedPlants { get; private set; }
    public int RaisedTall { get; private set; }
    public int BehindCount => sent.Count;

    public void AddPlant(SpriteRenderer r, float baseY) => plants.Add(Make(r, baseY));
    public void AddTall(SpriteRenderer r, float baseY) => tall.Add(Make(r, baseY));

    private static Decor Make(SpriteRenderer r, float baseY) =>
        new Decor { r = r, baseY = baseY, layer = r.sortingLayerID, order = r.sortingOrder };

    // 맵 안에 따로 서 있는 나무 (씬에 배치된 것). 맵 둘레의 숲은 몬스터가 갈 수 없는 곳이라 빼 둠
    public void AddSceneTrees(string layerName, float basePad)
    {
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (r.sprite == null || r.sortingLayerName != layerName || !r.sprite.name.StartsWith("Tree")) continue;
            AddTall(r, r.bounds.min.y + basePad);
        }
    }

    private void LateUpdate()
    {
        MapDecorConfig c = MapDecorConfig.Instance;
        if (c == null || !c.depthSort)
        {
            ReleaseAll();
            return;
        }
        SortPlants();
        SortTall(c);
    }

    private void SortPlants()
    {
        behindNow.Clear();
        RaisedPlants = 0;
        int enemyLayer = CombatUtil.EnemySortingLayer;
        Rect screen = SynergyAwakening.ScreenRect();
        int mask = LayerMask.GetMask("Enemy");
        foreach (Decor d in plants)
        {
            if (d.r == null) continue;
            Bounds b = d.r.bounds;
            bool raise = false;
            if (b.max.x > screen.xMin && b.min.x < screen.xMax && b.max.y > screen.yMin && b.min.y < screen.yMax)
            {
                int count = Physics2D.OverlapBoxNonAlloc(b.center, b.size, 0f, hits, mask);
                for (int i = 0; i < count; i++)
                {
                    Collider2D col = hits[i];
                    if (col.bounds.min.y <= d.baseY) continue;           // 발이 밑동보다 아래 = 풀 앞
                    SpriteRenderer unit = col.GetComponent<SpriteRenderer>();
                    if (unit == null || unit.sortingLayerID != enemyLayer || col.GetComponent<Enemy>() == null) continue;
                    raise = true;
                    behindNow.Add(unit);
                    if (unit.sortingOrder > PlantOrder)
                    {
                        sent[unit] = unit.sortingOrder;
                        unit.sortingOrder = BehindOrder;
                    }
                }
            }
            if (raise) RaisedPlants++;
            SetRaised(d, raise, enemyLayer, PlantOrder);
        }

        // 벗어난 몬스터는 원래 순서로 (그사이 죽거나 다시 쓰여 순서가 바뀌었으면 건드리지 않음)
        release.Clear();
        foreach (KeyValuePair<SpriteRenderer, int> pair in sent)
        {
            if (pair.Key != null && behindNow.Contains(pair.Key)) continue;
            if (pair.Key != null && pair.Key.sortingOrder == BehindOrder) pair.Key.sortingOrder = pair.Value;
            release.Add(pair.Key);
        }
        foreach (SpriteRenderer r in release) sent.Remove(r);
    }

    private void SortTall(MapDecorConfig c)
    {
        RaisedTall = 0;
        BossPattern boss = BossPattern.Current;
        if (boss == null && MiniBoss.Alive.Count == 0 && !anyTallRaised) return;
        anyTallRaised = false;
        foreach (Decor d in tall)
        {
            if (d.r == null) continue;
            SpriteRenderer front = boss != null ? Behind(d, boss) : null;
            for (int i = 0; front == null && i < MiniBoss.Alive.Count; i++)
                if (MiniBoss.Alive[i] != null) front = Behind(d, MiniBoss.Alive[i]);
            if (front != null)
            {
                RaisedTall++;
                anyTallRaised = true;
                SetRaised(d, true, front.sortingLayerID, front.sortingOrder + 1);
            }
            else SetRaised(d, false, 0, 0);
        }
    }

    private bool anyTallRaised;

    // 큰 몬스터의 발이 밑동보다 뒤에 있고 그림이 겹치면 그 몬스터의 그림
    private static SpriteRenderer Behind(Decor d, Component unit)
    {
        SpriteRenderer body = unit.GetComponent<SpriteRenderer>();
        Collider2D col = unit.GetComponent<Collider2D>();
        if (body == null || !body.enabled || col == null) return null;
        float feet = col.enabled ? col.bounds.min.y : body.bounds.min.y;
        return feet > d.baseY && body.bounds.Intersects(new Bounds((Vector2)d.r.bounds.center, (Vector3)(Vector2)d.r.bounds.size + Vector3.forward * 100f)) ? body : null;
    }

    private static void SetRaised(Decor d, bool raise, int layer, int order)
    {
        if (!raise && !d.raised) return;
        d.raised = raise;
        int wantLayer = raise ? layer : d.layer, wantOrder = raise ? order : d.order;
        if (d.r.sortingLayerID != wantLayer) d.r.sortingLayerID = wantLayer;
        if (d.r.sortingOrder != wantOrder) d.r.sortingOrder = wantOrder;
    }

    private void ReleaseAll()
    {
        foreach (Decor d in plants) if (d.r != null) SetRaised(d, false, 0, 0);
        foreach (Decor d in tall) if (d.r != null) SetRaised(d, false, 0, 0);
        foreach (KeyValuePair<SpriteRenderer, int> pair in sent)
            if (pair.Key != null && pair.Key.sortingOrder == BehindOrder) pair.Key.sortingOrder = pair.Value;
        sent.Clear();
        RaisedPlants = RaisedTall = 0;
    }

    private void OnDisable() => ReleaseAll();
}
