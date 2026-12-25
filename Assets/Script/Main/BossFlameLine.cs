using System.Collections.Generic;
using UnityEngine;

// 바닥 직선 불길 그림 (FireWall_1·2): a→b 선분을 따라 불길을 줄지어 세우고, 솟음 → 유지(반복) → 꺼짐 순서로 재생
// 판정은 쓰는 쪽(화염의 벽 2, 광폭 돌진 화염 흔적)이 따로 함. 그림이 없으면 단색 선으로 대신 그림
public class BossFlameLine : MonoBehaviour
{
    private static readonly List<BossFlameLine> all = new List<BossFlameLine>();
    public static int ActiveCount { get { all.RemoveAll(f => f == null); return all.Count; } }

    private readonly List<SpriteRenderer> parts = new List<SpriteRenderer>();
    private BossFxArt art;
    private float life, time, partSize;
    private Vector2 lineA, lineB;
    private LineRenderer fallback;
    private SpriteRenderer glow;             // 바닥 불빛 띠 (불길 아래, 판정 폭을 알려 줌)
    private float glowWidth;

    // 폭 방향으로 가운데가 진하고 가장자리가 흐린 띠 (왼쪽 끝이 기준점)
    private static Sprite glowSprite;
    private static Sprite GlowSprite
    {
        get
        {
            if (glowSprite == null)
            {
                const int n = 32;
                Texture2D t = new Texture2D(4, n, TextureFormat.RGBA32, false);
                t.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < n; y++)
                {
                    float a = Mathf.Clamp01(1f - Mathf.Abs((y + 0.5f) / n * 2f - 1f));
                    a = a * a * (3f - 2f * a);
                    for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                t.Apply();
                glowSprite = Sprite.Create(t, new Rect(0f, 0f, 4f, n), new Vector2(0f, 0.5f), n);
            }
            return glowSprite;
        }
    }

    private void PlaceGlow()
    {
        if (glow == null) return;
        Vector2 d = lineB - lineA;
        glow.transform.position = lineA;
        glow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        glow.transform.localScale = new Vector3(d.magnitude / Mathf.Max(0.001f, GlowSprite.bounds.size.x), glowWidth, 1f);
    }

    public static BossFlameLine Create(BossFxArt art, Vector2 a, Vector2 b, float width, float life, BossPattern boss, Color fallbackColor)
    {
        BossFlameLine f = new GameObject("BossFlameLine").AddComponent<BossFlameLine>();
        f.art = art;
        f.life = life;
        f.lineA = a; f.lineB = b;
        all.Add(f);
        bool hasArt = art != null && art.firewallLoop != null && art.firewallLoop.Length > 0 && art.firewallLoop[0] != null;
        if (!hasArt)
        {
            f.fallback = BossLaserPattern.NewLine("BossFlameLine_Line", fallbackColor, width, boss);
            f.fallback.transform.SetParent(f.transform, false);
            f.fallback.SetPosition(0, a); f.fallback.SetPosition(1, b);
            return f;
        }

        SpriteRenderer body = boss != null ? boss.GetComponent<SpriteRenderer>() : null;
        f.partSize = width * art.firewallSizeMul * art.firewallThickness;
        float spacing = Mathf.Max(0.1f, width * art.firewallSpacingMul);
        float len = Vector2.Distance(a, b);
        int count = Mathf.Max(1, Mathf.CeilToInt(len / spacing) + 1);
        for (int i = 0; i < count; i++)
        {
            Vector2 p = count > 1 ? Vector2.Lerp(a, b, i / (float)(count - 1)) : a;
            SpriteRenderer r = new GameObject("Flame").AddComponent<SpriteRenderer>();
            r.transform.SetParent(f.transform, false);
            r.transform.position = p;
            if (body != null) { r.sortingLayerID = body.sortingLayerID; r.sortingOrder = body.sortingOrder - 1; }
            f.parts.Add(r);
        }
        if (art.firewallGlowWidth > 0f)
        {
            f.glow = new GameObject("Glow").AddComponent<SpriteRenderer>();
            f.glow.transform.SetParent(f.transform, false);
            f.glow.sprite = GlowSprite;
            f.glow.color = new Color(art.firewallGlowColor.r, art.firewallGlowColor.g, art.firewallGlowColor.b, 0f);
            if (body != null) { f.glow.sortingLayerID = body.sortingLayerID; f.glow.sortingOrder = -6000; }   // 불빛 띠는 모든 불길 아래
            f.glowWidth = width * art.firewallGlowWidth;
            f.PlaceGlow();
        }
        f.Apply();
        return f;
    }

    public static void ClearAll()
    {
        foreach (BossFlameLine f in all) if (f != null) Destroy(f.gameObject);
        all.Clear();
    }

    private void OnDestroy() { all.Remove(this); }

    // 회전 불길처럼 실행 중 이동하는 직선의 불길 조각을 다시 배치
    public void SetLine(Vector2 a, Vector2 b)
    {
        lineA = a; lineB = b;
        if (fallback != null) { fallback.SetPosition(0, a); fallback.SetPosition(1, b); return; }
        for (int i = 0; i < parts.Count; i++)
            parts[i].transform.position = parts.Count > 1 ? Vector2.Lerp(a, b, i / (float)(parts.Count - 1)) : a;
        PlaceGlow();
    }

    private void Update()
    {
        time += TimeStop.Boss.deltaTime;
        if (time >= life) { Destroy(gameObject); return; }
        Apply();
    }

    private void Apply()
    {
        if (fallback != null || art == null) return;
        float fps = Mathf.Max(1f, art.firewallFps);
        float riseTime = Len(art.firewallRise) / fps;
        float endTime = Len(art.firewallEnd) / fps;
        if (glow != null)
        {
            // 솟을 때 밝아지고 꺼질 때 어두워짐
            float k = Mathf.Clamp01(time / Mathf.Max(0.05f, riseTime)) * Mathf.Clamp01((life - time) / Mathf.Max(0.05f, endTime));
            Color c = art.firewallGlowColor;
            glow.color = new Color(c.r, c.g, c.b, c.a * k);
        }
        for (int i = 0; i < parts.Count; i++)
        {
            Sprite s;
            if (time < riseTime) s = Frame(art.firewallRise, time * fps);
            else if (time > life - endTime && Len(art.firewallEnd) > 0) s = Frame(art.firewallEnd, (time - (life - endTime)) * fps);
            else s = Wrap(art.firewallLoop, (time - riseTime) * fps);   // 한 줄의 불길은 같은 프레임으로 움직여 조각이 따로 꿈틀거리지 않게
            if (s == null) continue;
            int order = OrderAt(parts[i].transform.position.y, i);
            if (parts[i].sortingOrder != order) parts[i].sortingOrder = order;
            parts[i].sprite = s;
            parts[i].transform.localScale = Vector3.one * (partSize / Mathf.Max(0.01f, s.bounds.size.x));
        }
    }

    // 불길 그리는 순서: 화면 아래쪽(앞)에 있는 불길일수록 위에 그림 → 불길 줄끼리 겹쳐도 앞뒤가 맞고 번갈아 깜빡이지 않음
    // 보스 발 선보다 위에 있는 불길은 보스 뒤, 아래에 있는 불길은 보스 앞
    private static int OrderAt(float y, int index)
    {
        BossPattern boss = BossPattern.Current;
        bool behind = boss != null && y > boss.FeetY;
        return (behind ? -3000 : 3000) - Mathf.Clamp(Mathf.RoundToInt(y * 20f), -2000, 2000) * 1 - (index & 1);
    }

    private static int Len(Sprite[] f) => f != null ? f.Length : 0;

    // 솟음·꺼짐: 끝 프레임에서 멈춤
    private static Sprite Frame(Sprite[] f, float index)
    {
        if (f == null || f.Length == 0) return null;
        return f[Mathf.Clamp(Mathf.FloorToInt(index), 0, f.Length - 1)];
    }

    // 유지: 반복
    private static Sprite Wrap(Sprite[] f, float index)
    {
        if (f == null || f.Length == 0) return null;
        return f[(int)Mathf.Repeat(Mathf.FloorToInt(index), f.Length)];
    }
}
