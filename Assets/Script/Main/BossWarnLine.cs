using System.Collections.Generic;
using UnityEngine;

// 보스 직선 패턴 예고: 케스킹 돌진 예고와 같은 겹화살표(>>)를 범위 방향으로 줄지어 깔고, 뒤에서 앞으로 차례로 켜는 물결
// (그림·색·간격은 MiniBossConfig의 chargeWarn* 값을 그대로 씀, 화살표 크기만 판정 폭에 맞춤)
public class BossWarnLine : MonoBehaviour
{
    private static readonly List<BossWarnLine> all = new List<BossWarnLine>();
    public static int ActiveCount { get { all.RemoveAll(w => w == null); return all.Count; } }

    private readonly List<SpriteRenderer> marks = new List<SpriteRenderer>();
    private Vector2 origin, dir = Vector2.right;
    private float length, size, spacing, duration, time;
    private int layerId, order;

    // origin에서 dir 방향 length 길이, 폭 width 범위 예고. duration 뒤 자동 제거 (0 이하면 Stop까지 유지)
    public static BossWarnLine Create(Vector2 origin, Vector2 dir, float length, float width, float duration, SpriteRenderer layerRef)
    {
        MiniBossConfig cfg = MiniBossConfig.Instance;
        BossWarnLine w = new GameObject("BossWarnLine").AddComponent<BossWarnLine>();
        float baseSize = cfg != null ? cfg.chargeWarnWidth : 1.4f;
        w.size = Mathf.Max(0.3f, width);
        w.spacing = (cfg != null ? cfg.chargeWarnSpacing : 1.3f) * w.size / Mathf.Max(0.1f, baseSize);
        w.duration = duration;
        if (layerRef != null) { w.layerId = layerRef.sortingLayerID; w.order = layerRef.sortingOrder - 1; }
        w.Set(origin, dir, length);
        all.Add(w);
        return w;
    }

    public static void ClearAll()
    {
        foreach (BossWarnLine w in all) if (w != null) Destroy(w.gameObject);
        all.Clear();
    }

    public void Stop() { if (this != null) Destroy(gameObject); }

    public void Set(Vector2 newOrigin, Vector2 newDir, float newLength)
    {
        origin = newOrigin;
        dir = newDir.sqrMagnitude > 0.0001f ? newDir.normalized : Vector2.right;
        length = Mathf.Max(0f, newLength);
        Layout();
    }

    private void Update()
    {
        time += TimeStop.Boss.deltaTime;
        if (duration > 0f && time >= duration) { Destroy(gameObject); return; }
        Layout();
    }

    private void OnDestroy() { all.Remove(this); }

    private void Layout()
    {
        MiniBossConfig cfg = MiniBossConfig.Instance;
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0f, length - size) / Mathf.Max(0.1f, spacing)) + 1);
        while (marks.Count < count)
        {
            SpriteRenderer r = new GameObject("Arrow").AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sortingLayerID = layerId;
            r.sortingOrder = order;
            if (cfg != null && cfg.bodyMaterial != null)
            {
                // 케스킹 예고와 같은 재질 (흐린 빛 부분까지 진하게)
                r.sharedMaterial = cfg.bodyMaterial;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetFloat("_Cutoff", cfg.warnMarkCutoff);
                r.SetPropertyBlock(block);
            }
            marks.Add(r);
        }

        Sprite[] frames = cfg != null ? cfg.chargeWarnFrames : null;
        bool hasFrames = frames != null && frames.Length > 0 && frames[0] != null;
        Color c = cfg != null ? cfg.chargeWarnColor : new Color(1f, 0.3f, 0.2f, 1f);
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float k = duration > 0f ? Mathf.Clamp01(time / duration) : 1f;
        float from = size * 0.5f, to = Mathf.Max(from, length - size * 0.5f);
        for (int i = 0; i < marks.Count; i++)
        {
            SpriteRenderer mark = marks[i];
            bool on = i < count;
            mark.gameObject.SetActive(on);
            if (!on) continue;
            float along = count > 1 ? Mathf.Lerp(from, to, i / (float)(count - 1)) : (from + to) * 0.5f;
            mark.transform.position = origin + dir * along;
            mark.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            float wave = Mathf.Repeat(time * 2.5f - i / (float)count, 1f);
            if (hasFrames)
            {
                Sprite s = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(wave * frames.Length))];
                mark.sprite = s;
                mark.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, s.bounds.size.x));
            }
            else
            {
                mark.sprite = CombatUtil.Circle;
                mark.transform.localScale = Vector3.one * size * 0.3f;
            }
            float appear = Mathf.Clamp01(k * count * 1.5f - i);   // 예고 동안 뒤에서부터 하나씩 나타남
            mark.color = new Color(c.r, c.g, c.b, c.a * appear * (0.55f + 0.45f * (1f - wave)));
        }
    }
}
