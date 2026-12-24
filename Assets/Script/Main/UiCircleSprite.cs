using UnityEngine;

// UI에서 별도 이미지 없이 쓸 수 있는, 가장자리가 부드러운 흰색 원 스프라이트를 생성
public static class UiCircleSprite
{
    private const int TextureSize = 256;

    public static Sprite Create()
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        float radius = TextureSize * 0.5f;
        Vector2 center = new Vector2(radius, radius);
        Color[] pixels = new Color[TextureSize * TextureSize];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, TextureSize, TextureSize),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect);
    }

    // 공격 범위 표시용 원: 안쪽은 가운데로 갈수록 옅고, 가장자리에 또렷한 테두리 + 안쪽 가는 줄
    // (단색 원은 바닥에 스티커를 붙인 것처럼 투박해 보임). 흰색으로 만들어 쓰는 쪽에서 색을 곱함
    public static Sprite CreateRange()
    {
        RunConfig rc = RunConfig.Instance;
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        float radius = TextureSize * 0.5f;
        float rim = Mathf.Max(1.5f, radius * rc.rangeRimWidth);            // 테두리 두께 (픽셀)
        float line = radius * (1f - rc.rangeInnerLineGap);                 // 안쪽 가는 줄 위치
        float glow = Mathf.Max(1f, radius * rc.rangeGlowWidth);            // 테두리 안쪽으로 번지는 빛 너비
        Color[] pixels = new Color[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                float t = Mathf.Clamp01(d / radius);
                float a = Mathf.Lerp(rc.rangeFillCenter, rc.rangeFillEdge, t * t);                       // 안쪽 채움
                a = Mathf.Max(a, rc.rangeGlowAlpha * Mathf.Clamp01(1f - (radius - rim - d) / glow));     // 테두리 안쪽 빛
                a = Mathf.Max(a, rc.rangeInnerLineAlpha * Mathf.Clamp01(1f - Mathf.Abs(d - line) / 1.2f)); // 안쪽 가는 줄
                if (d >= radius - rim) a = 1f;                                                           // 테두리
                pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, a * Mathf.Clamp01(radius - d));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // 여러 곳에서 같이 쓰는 범위 원 한 장 (처음 쓸 때 만들고 지우지 않음)
    private static Sprite sharedRange;
    public static Sprite Range
    {
        get
        {
            if (sharedRange == null) sharedRange = CreateRange();
            return sharedRange;
        }
    }

    public static void Release(Sprite sprite)
    {
        if (sprite == null)
            return;

        Object.Destroy(sprite.texture);
        Object.Destroy(sprite);
    }
}
