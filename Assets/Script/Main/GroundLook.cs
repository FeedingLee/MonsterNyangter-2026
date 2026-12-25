using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 게임 화면 바탕 다듬기 (판정·충돌에는 영향 없음, 게임 시작 때 한 번만 만듦)
// - 풀밭: 같은 무늬가 바둑판처럼 반복돼 보이지 않게 넓은 얼룩(짙은 풀·햇빛 받은 풀)을 도트로 깖
// - 캠프: 어두운 바닥이 풀밭과 칼로 자른 듯 나뉘지 않게, 둘레에 옅은 그늘을 깔고 바닥 색을 풀밭 쪽으로 조금 당김
// - 전체 색감: 대비·채도를 조금 올림 (화면 위 UI는 그대로)
// - 캐릭터 그림자: 땅 타일보다 아래 층에 있어 가려지던 것을 땅 위로 올림
// 수치는 RunConfig '화면 바탕 다듬기'
public class GroundLook : MonoBehaviour
{
    private static GroundLook instance;
    private RunConfig rc;
    private Texture2D fieldTex, campTex;
    private VolumeProfile profile;

    public static void Create()
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = new GameObject("Ground Look").AddComponent<GroundLook>();
    }

    private IEnumerator Start()
    {
        rc = RunConfig.Instance;
        BuildGrade();
        RaisePlayerShadow();
        // 캠프 바닥 범위는 캠프가 만들어진 뒤에 알 수 있음
        float wait = 3f;
        Rect camp = default;
        bool hasCamp = false;
        while (wait > 0f && !(hasCamp = CampLoiterPenalty.TryGetFloor(out camp))) { wait -= Time.unscaledDeltaTime; yield return null; }
        BuildGround(hasCamp, camp);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (fieldTex != null) Destroy(fieldTex);
        if (campTex != null) Destroy(campTex);
        if (profile != null) Destroy(profile);
    }

    // 화면 전체 색감 (URP 후처리). 되감기의 회색 화면(ScreenGray)이 켜지면 그쪽이 덮어씀
    private void BuildGrade()
    {
        if (Mathf.Approximately(rc.gradeContrast, 0f) && Mathf.Approximately(rc.gradeSaturation, 0f)) return;
        Volume volume = gameObject.AddComponent<Volume>();       // Default 레이어: Main 카메라의 후처리 대상
        volume.isGlobal = true;
        volume.priority = 0f;
        profile = volume.profile;
        ColorAdjustments color = profile.Add<ColorAdjustments>();
        color.contrast.Override(rc.gradeContrast);
        color.saturation.Override(rc.gradeSaturation);
    }

    private void RaisePlayerShadow()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null || string.IsNullOrEmpty(rc.playerShadowLayer)) return;
        foreach (SpriteRenderer sr in player.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.name != "Shadow") continue;
            sr.sortingLayerName = rc.playerShadowLayer;
            sr.sortingOrder = rc.playerShadowOrder;
        }
    }

    private void BuildGround(bool hasCamp, Rect camp)
    {
        if (!OffscreenSpawn.TryGetMapRect(out Rect map)) return;
        float seed = Random.Range(0f, 500f);
        float px = Mathf.Max(1f, rc.groundTonePixels);
        if (rc.groundToneAlpha > 0f || rc.campEdgeAlpha > 0f)
        {
            fieldTex = Paint(map, px, (x, y) =>
            {
                if (hasCamp && camp.Contains(new Vector2(x, y))) return Color.clear;   // 캠프 안은 따로 칠함
                Color c = Tone(x, y, seed);
                if (!hasCamp || rc.campEdgeAlpha <= 0f) return c;
                float dx = Mathf.Max(camp.xMin - x, 0f, x - camp.xMax), dy = Mathf.Max(camp.yMin - y, 0f, y - camp.yMax);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 가장자리는 풀숲처럼 들쭉날쭉하게, 3단계로 옅어짐
                float k = 1f - (d + (Mathf.PerlinNoise(x * 0.9f + seed, y * 0.9f) - 0.5f) * rc.campEdgeWidth) / Mathf.Max(0.1f, rc.campEdgeWidth);
                float a = Mathf.Ceil(Mathf.Clamp01(k) * 3f) / 3f * rc.campEdgeAlpha;
                return a > c.a ? new Color(rc.groundDarkColor.r, rc.groundDarkColor.g, rc.groundDarkColor.b, a) : c;
            });
            Place("Field Tone", fieldTex, map, px);
        }
        if (hasCamp && rc.campFloorBlend.a > 0f)
        {
            campTex = Paint(camp, px, (x, y) =>
            {
                Color c = rc.campFloorBlend;
                c.a *= 1f + (Mathf.PerlinNoise(x * 0.35f + seed, y * 0.35f + 40f) > 0.55f ? 0.35f : 0f);
                return c;
            });
            Place("Camp Tone", campTex, camp, px);
        }
    }

    // 넓은 얼룩: 큰 덩어리에 작은 덩어리를 섞고, 경계가 보이지 않게 가운데 색에서 서서히 짙어지거나 밝아짐
    private Color Tone(float x, float y, float seed)
    {
        float s = Mathf.Max(0.5f, rc.groundToneSize);
        float n = Mathf.PerlinNoise(x / s + seed, y / s + seed) * 0.7f + Mathf.PerlinNoise(x / s * 3.1f + seed, y / s * 3.1f + 90f) * 0.3f;
        Color c = n < 0.48f ? rc.groundDarkColor : rc.groundLightColor;
        c.a = rc.groundToneAlpha * (n < 0.48f ? Mathf.SmoothStep(0f, 1f, (0.48f - n) / 0.2f) : Mathf.SmoothStep(0f, 0.6f, (n - 0.48f) / 0.2f));
        return c;
    }

    private static Texture2D Paint(Rect area, float px, System.Func<float, float, Color> at)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(area.width * px), 1, 1024), h = Mathf.Clamp(Mathf.RoundToInt(area.height * px), 1, 1024);
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Ground Look" };
        Color[] c = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                c[y * w + x] = at(area.xMin + (x + 0.5f) / w * area.width, area.yMin + (y + 0.5f) / h * area.height);
        tex.SetPixels(c);
        tex.Apply(false, true);
        return tex;
    }

    // 땅 타일은 두 층(BackGround·ForeGround 0)에 나뉘어 깔려 있어 그 위에 그려야 네모나게 잘려 보이지 않음
    private void Place(string name, Texture2D tex, Rect area, float px)
    {
        SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.transform.position = area.center;
        sr.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), px, 0, SpriteMeshType.FullRect);
        sr.transform.localScale = new Vector3(area.width * px / tex.width, area.height * px / tex.height, 1f);
        sr.sortingLayerName = "ForeGround";
        sr.sortingOrder = 1;
    }
}
