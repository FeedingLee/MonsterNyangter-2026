using System.Collections.Generic;
using UnityEngine;

// 꺾인 번개 줄기 (그림만, 피해 없음): 위에서 아래로 순식간에 뻗고, 지직거리며 모양이 바뀌다가 가늘어지며 사라짐
// 한 줄기 = 바깥 푸른 빛 + 하늘색 몸통 + 흰 심지, 곁가지는 몸통 + 심지
public class LightningBoltFx : MonoBehaviour
{
    private static readonly Color GlowColor = new Color(0.2f, 0.5f, 1f, 0.16f);   // 두 겹으로 겹쳐 안쪽이 더 진함
    private static readonly Color BodyColor = new Color(0.36f, 0.74f, 1f, 0.95f);
    private static readonly Color CoreColor = new Color(0.96f, 1f, 1f, 1f);

    private const float StrikeTime = 0.045f;                 // 끝까지 뻗는 시간
    private const float JitterTime = 0.05f;                  // 모양이 바뀌는 간격
    private const float PointGap = 0.42f;                    // 꺾이는 점 사이 거리 (월드)

    private class Path
    {
        public LineRenderer[] lines;
        public float[] widths;
        public Color[] colors;
        public Vector3[] points;
    }

    private readonly List<Path> paths = new List<Path>();    // 0 = 줄기, 나머지 = 곁가지
    private Vector3 from, to;
    private float jag, life, time, nextJitter, hold;
    private float flicker = 1f;

    // hold: 사라지기 시작하기 전까지 유지하는 시간 (0이면 바로 life 동안 사라짐)
    public static LightningBoltFx Strike(Vector3 from, Vector3 to, float width, float life, float jag, int branches, bool behindPlayer, float hold = 0f)
    {
        LightningBoltFx fx = new GameObject("Lightning Bolt").AddComponent<LightningBoltFx>();
        fx.from = from;
        fx.to = to;
        fx.jag = jag;
        fx.life = Mathf.Max(0.05f, life);
        fx.hold = hold;

        SpriteRenderer player = GameManager.instance != null ? GameManager.instance.player.GetComponent<SpriteRenderer>() : null;
        int layer = SortingLayer.NameToID("Weapon");
        int order = 20;
        if (player != null && (behindPlayer || !SortingLayer.IsValid(layer)))
        {
            layer = player.sortingLayerID;
            order = player.sortingOrder - 6;
        }
        fx.paths.Add(fx.CreatePath(new[] { width, width * 0.62f, width * 0.27f, width * 0.12f }, new[] { GlowColor, GlowColor, BodyColor, CoreColor }, layer, order, 0.55f));
        for (int i = 0; i < branches; i++)
        {
            fx.paths.Add(fx.CreatePath(new[] { width * 0.34f, width * 0.15f, width * 0.06f }, new[] { GlowColor, BodyColor, CoreColor }, layer, order + 1, 0f));
        }
        fx.Shape();
        fx.Draw();
        return fx;
    }

    private Path CreatePath(float[] widths, Color[] colors, int layer, int order, float endWidth)
    {
        Path p = new Path { widths = widths, colors = colors, lines = new LineRenderer[widths.Length] };
        for (int i = 0; i < widths.Length; i++)
        {
            GameObject go = new GameObject("Line");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.material = SynergyAwakening.LineMaterial;
            line.numCornerVertices = 2;                      // 꺾인 곳이 끊겨 보이지 않게
            line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, endWidth);   // 곁가지는 끝이 뾰족하게
            line.sortingLayerID = layer;
            line.sortingOrder = order + i;
            p.lines[i] = line;
        }
        return p;
    }

    // 꺾이는 점을 새로 뽑음 (양 끝은 고정)
    private void Shape()
    {
        Vector3 diff = to - from;
        paths[0].points = Zigzag(from, to, jag);
        float length = diff.magnitude;
        Vector3 dir = diff / Mathf.Max(0.01f, length);
        Vector3[] main = paths[0].points;
        for (int i = 1; i < paths.Count; i++)
        {
            float k = Mathf.Lerp(0.15f, 0.85f, (i - Random.value) / Mathf.Max(1, paths.Count - 1));
            Vector3 root = main[Mathf.Clamp(Mathf.RoundToInt(k * (main.Length - 1)), 0, main.Length - 1)];
            float turn = Random.Range(24f, 52f) * (i % 2 == 0 ? 1f : -1f);
            Vector3 tip = root + Quaternion.Euler(0f, 0f, turn) * dir * Mathf.Clamp(length * Random.Range(0.14f, 0.28f), 0.6f, 2.6f);
            paths[i].points = Zigzag(root, tip, jag * 0.45f);
        }
    }

    private static Vector3[] Zigzag(Vector3 a, Vector3 b, float width)
    {
        Vector3 diff = b - a;
        int count = Mathf.Clamp(Mathf.CeilToInt(diff.magnitude / PointGap), 3, 28) + 1;
        Vector3 side = new Vector3(-diff.y, diff.x, 0f).normalized;
        Vector3[] p = new Vector3[count];
        float wander = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i % 3 == 0) wander = Random.Range(-0.6f, 0.6f);         // 크게 휘고 그 위에 잘게 꺾임
            float k = i / (count - 1f);
            float room = Mathf.Clamp01(Mathf.Min(k, 1f - k) * 5f);      // 양 끝에 가까울수록 덜 꺾임
            p[i] = a + diff * k + side * ((wander + Random.Range(-0.35f, 0.35f)) * width * room);
        }
        return p;
    }

    private void Update()
    {
        time += Time.deltaTime;
        if (time >= hold + life)
        {
            Destroy(gameObject);
            return;
        }
        if (time >= nextJitter)
        {
            nextJitter = time + JitterTime;
            if (time > StrikeTime) Shape();
            flicker = Random.Range(0.75f, 1.15f);
        }
        Draw();
    }

    // 지금 유지 중인 번개를 바로 사라지게 함
    public void Release()
    {
        hold = Mathf.Min(hold, time);
    }

    private void Draw()
    {
        float reach = Mathf.Clamp01((time + 0.015f) / StrikeTime);
        float fade = Mathf.Clamp01((time - hold) / life);
        float strength = 1f - fade * fade;
        for (int i = 0; i < paths.Count; i++)
        {
            Path p = paths[i];
            int shown = i == 0 ? Mathf.Max(2, Mathf.CeilToInt(p.points.Length * reach)) : (reach >= 1f ? p.points.Length : 0);
            for (int n = 0; n < p.lines.Length; n++)
            {
                LineRenderer line = p.lines[n];
                line.positionCount = shown;
                for (int k = 0; k < shown; k++) line.SetPosition(k, p.points[k]);
                line.widthMultiplier = p.widths[n] * flicker * Mathf.Lerp(0.35f, 1f, strength);
                Color c = p.colors[n];
                c.a *= strength;
                line.startColor = c;
                line.endColor = c;
            }
        }
    }
}
