using System.Collections.Generic;
using UnityEngine;

// 설치물(폭탄 통·마비 두꺼비) 예고 범위 그림. 지름 1칸짜리 도트 그림을 코드로 만들어 실제 반경에 맞춰 늘려 씀
// Fill: 가운데는 옅고 가장자리로 갈수록 진한 바닥 / Rim: 실제 범위 끝을 나타내는 또렷한 테두리 / Dash: 안쪽에서 도는 끊긴 선
public static class RangeCircleSprite
{
    public enum Part { Fill, Rim, Dash }
    private static readonly Dictionary<(Part, int), Sprite> cache = new Dictionary<(Part, int), Sprite>();

    // px: 지름에 들어가는 도트 수 (적을수록 도트가 굵음)
    public static Sprite Get(Part part, int px)
    {
        px = Mathf.Clamp(px, 16, 256);
        if (cache.TryGetValue((part, px), out Sprite s) && s != null) return s;
        Texture2D tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
        tex.name = "Range " + part;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = px * 0.5f;
        for (int y = 0; y < px; y++)
        {
            for (int x = 0; x < px; x++)
            {
                float dx = x + 0.5f - half, dy = y + 0.5f - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0f;
                if (part == Part.Fill)
                {
                    // 단계가 보이는 도트 느낌의 농도 (4단계)
                    if (r <= half) a = Mathf.Lerp(0.35f, 1f, Mathf.Floor(Mathf.Pow(r / half, 2f) * 4f) / 3f);
                }
                else if (part == Part.Rim)
                {
                    if (r <= half && r > half - 1.6f) a = 1f;
                    else if (r <= half - 1.6f && r > half - 3f) a = 0.4f;
                }
                else if (r <= half && r > half - 1.6f)
                {
                    float turn = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2f), 1f) * 12f;   // 12토막
                    if (Mathf.Repeat(turn, 1f) < 0.55f) a = 1f;
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0f, 0f, px, px), new Vector2(0.5f, 0.5f), px, 0, SpriteMeshType.FullRect);
        cache[(part, px)] = s;
        return s;
    }
}
