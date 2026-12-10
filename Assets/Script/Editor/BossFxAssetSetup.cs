using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 보스 패턴 그림 준비 (에디터 전용, 메뉴 MonNyang > 보스 이펙트 에셋 설정)
// - FireWall_1·2(각 8x2), Boss1_groundFire(8x2), Range_effect_2(7칸)·Range_effect_3(6칸) 바닥 고리 자르기
// - boss1_footprint_clean(8x3, 원본의 어두운 배경을 지운 사본), stun_effect(6x3) 칸 자르기
// - Boss_Anjanath_EyesClosed(원본 시트의 서기·지침 프레임 눈을 칠한 사본)에 원본과 같은 가져오기 설정·칸 이름 적용
// - 보스 프리팹에 BossFxArt를 붙이고 그림 연결
public static class BossFxAssetSetup
{
    private const string Img = "Assets/Assets Folder/MHS Asset/MHS IMAGE/";
    private const string PrefabPath = "Assets/Prefabs/[Enemy] Boss.prefab";

    // 균일 칸 자르기. rows: 줄마다 (위 기준 y0, y1) 픽셀 범위. pivotY: 칸 아래 기준 비율
    private static Dictionary<string, Sprite> SliceGrid(string file, string prefix, int cols, Vector2Int[] rows, float pivotY, float[] pivotXs = null)
    {
        string path = Img + file;
        int h = UiAssetSetup.TexHeight(path);
        Texture2D probe = new Texture2D(2, 2);
        probe.LoadImage(System.IO.File.ReadAllBytes(path));
        int w = probe.width;
        Object.DestroyImmediate(probe);
        List<SpriteMetaData> list = new List<SpriteMetaData>();
        for (int r = 0; r < rows.Length; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int x0 = c * w / cols, x1 = (c + 1) * w / cols;
                int y0 = rows[r].x, y1 = rows[r].y;
                list.Add(new SpriteMetaData
                {
                    name = prefix + "_r" + r + "_c" + c,
                    rect = new Rect(x0, h - y1, x1 - x0, y1 - y0),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(pivotXs != null && c < pivotXs.Length ? pivotXs[c] : 0.5f, pivotY),
                });
            }
        }
        UiAssetSetup.Apply(path, list);
        return UiAssetSetup.Load(path);
    }

    private static Sprite[] Row(Dictionary<string, Sprite> map, string prefix, int row, int from, int to)
    {
        List<Sprite> list = new List<Sprite>();
        for (int c = from; c <= to; c++) { Sprite s = UiAssetSetup.Get(map, prefix + "_r" + row + "_c" + c); if (s != null) list.Add(s); }
        return list.ToArray();
    }

    // 눈 감은 사본: 원본 시트와 같은 가져오기 설정·칸(이름 같음)
    private static Sprite[] EyesClosed()
    {
        string src = Img + "Boss_Anjanath.png", dst = Img + "Boss_Anjanath_EyesClosed.png";
        TextureImporter a = (TextureImporter)AssetImporter.GetAtPath(src);
        TextureImporter b = (TextureImporter)AssetImporter.GetAtPath(dst);
        if (a == null || b == null) return new Sprite[0];
        TextureImporterSettings st = new TextureImporterSettings();
        a.ReadTextureSettings(st);
        b.SetTextureSettings(st);
        b.textureType = a.textureType;
        b.spriteImportMode = a.spriteImportMode;
        b.maxTextureSize = a.maxTextureSize;
        b.textureCompression = a.textureCompression;
        b.filterMode = a.filterMode;
        b.mipmapEnabled = a.mipmapEnabled;
        foreach (string platform in new[] { "Standalone", "WebGL", "Windows Store Apps", "Android", "iPhone" })
        {
            TextureImporterPlatformSettings ps = a.GetPlatformTextureSettings(platform);
            ps.name = platform;
            b.SetPlatformTextureSettings(ps);
        }
        b.SaveAndReimport();

        var factory = new UnityEditor.U2D.Sprites.SpriteDataProviderFactories();
        factory.Init();
        var pa = factory.GetSpriteEditorDataProviderFromObject(a); pa.InitSpriteEditorDataProvider();
        List<SpriteMetaData> list = new List<SpriteMetaData>();
        foreach (SpriteRect r in pa.GetSpriteRects())
        {
            if (!r.name.StartsWith("Anjanath_move_") && !r.name.StartsWith("Anjanath_tired_")) continue;   // 숨고르기에 쓰는 서기·지침 프레임만
            list.Add(new SpriteMetaData { name = r.name, rect = r.rect, alignment = (int)r.alignment, pivot = r.pivot, border = r.border });
        }
        UiAssetSetup.Apply(dst, list);
        // Apply가 점 필터·무압축으로 바꾸므로 원본 설정으로 되돌림
        b = (TextureImporter)AssetImporter.GetAtPath(dst);
        b.filterMode = a.filterMode;
        b.textureCompression = a.textureCompression;
        b.SaveAndReimport();
        List<Sprite> sprites = new List<Sprite>();
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(dst)) if (o is Sprite s) sprites.Add(s);
        sprites.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        return sprites.ToArray();
    }

    [MenuItem("MonNyang/보스 이펙트 에셋 설정")]
    public static void Run()
    {
        // FireWall 시트: 2048x683, 8칸 x 2줄. 1번 위 줄은 솟음, 아래 줄은 유지, 2번 아래 줄은 꺼짐에 사용
        Dictionary<string, Sprite> fw1 = SliceGrid("FireWall_1.png", "firewall1", 8, new[] { new Vector2Int(0, 341), new Vector2Int(341, 683) }, 0.12f);
        Dictionary<string, Sprite> fw2 = SliceGrid("FireWall_2.png", "firewall2", 8, new[] { new Vector2Int(0, 341), new Vector2Int(341, 683) }, 0.12f);
        // 땅 불길: 2048x683, 8칸 x 2줄. 윗줄은 상승, 아랫줄은 사그라드는 프레임
        Dictionary<string, Sprite> ground = SliceGrid("Boss1_groundFire.png", "groundFire", 8, new[] { new Vector2Int(0, 341), new Vector2Int(341, 683) }, 0.1f);
        // 링 중심이 프레임마다 셀 중앙에서 어긋나 있어 원의 중심에 맞춰 각 프레임 피벗을 보정
        float[] range2Pivots = { 0.694f, 0.632f, 0.612f, 0.548f, 0.467f, 0.358f, 0.306f }; // Range_effect_2 7프레임
        float[] range3Pivots = { 0.759f, 0.587f, 0.515f, 0.443f, 0.372f, 0.287f }; // Range_effect_3 6프레임
        Dictionary<string, Sprite> range2 = SliceGrid("Range_effect_2.png", "range2", 7, new[] { new Vector2Int(720, 1000) }, 0.5f, range2Pivots);
        Dictionary<string, Sprite> range3 = SliceGrid("Range_effect_3.png", "range3", 6, new[] { new Vector2Int(720, 1000) }, 0.5f, range3Pivots);
        // boss1_footprint_clean: 1536x1024, 8칸 x 3줄 (터짐 / 바닥 금 / 흙먼지), 줄 높이가 고르지 않아 그림이 있는 범위로
        Dictionary<string, Sprite> fp = SliceGrid("boss1_footprint_clean.png", "footprint", 8, new[] { new Vector2Int(110, 370), new Vector2Int(400, 590), new Vector2Int(610, 830) }, 0.5f);
        // stun_effect: 1536x1024, 6칸 x 3줄 (첫 줄 = 별이 도는 기절)
        Dictionary<string, Sprite> st = SliceGrid("stun_effect.png", "stun", 6, new[] { new Vector2Int(170, 355), new Vector2Int(455, 610), new Vector2Int(725, 860) }, 0.5f);
        Dictionary<string, Sprite> e0 = UiAssetSetup.Load(Img + "Boss1_effect_0.png");
        Sprite[] eyes = EyesClosed();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            BossFxArt art = root.GetComponent<BossFxArt>();
            if (art == null) art = root.AddComponent<BossFxArt>();
            art.firewallSizeMul = 1.05f;
            art.firewallSpacingMul = 1f;
            art.groundFireFadeOut = 0.45f;
            BossSpinFlamePattern spin = root.GetComponent<BossSpinFlamePattern>();
            if (spin != null) spin.spinCenterGap = 3.5f;
            art.firewallRise = Row(fw1, "firewall1", 0, 0, 7);
            art.firewallLoop = Row(fw1, "firewall1", 1, 0, 7);
            art.firewallEnd = Row(fw2, "firewall2", 1, 0, 7);
            art.groundFireFrames = Row(ground, "groundFire", 0, 0, 7).Concat(Row(ground, "groundFire", 1, 0, 7)).ToArray(); // 위 줄 상승 뒤 아래 줄이 작아지며 사그라듦
            BossFireTrailPattern trail = root.GetComponent<BossFireTrailPattern>();
            if (trail != null)
            {
                trail.warningFrames = Row(range2, "range2", 0, 0, 6);
                trail.stompWarningFrames = Row(range3, "range3", 0, 0, 5);
            }
            art.fireballFrames = new[] { "Boss1_effect_0_r1_c0", "Boss1_effect_0_r1_c1", "Boss1_effect_0_r1_c2", "Boss1_effect_0_r1_c3" }
                .Select(n => UiAssetSetup.Get(e0, n)).Where(s => s != null).ToArray();
            art.footprintBurst = Row(fp, "footprint", 0, 0, 7);
            art.footprintCrack = Row(fp, "footprint", 1, 0, 7);
            art.footprintDust = Row(fp, "footprint", 2, 0, 7);
            art.stunFrames = Row(st, "stun", 0, 2, 5);   // 별 2~3개가 도는 칸만 반복
            art.eyesClosedFrames = eyes;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            string rangeCount = trail != null ? trail.warningFrames.Length + "/" + trail.stompWarningFrames.Length : "없음";
            Debug.Log($"[BossFxAssetSetup] FireWall {art.firewallRise.Length}/{art.firewallLoop.Length}/{art.firewallEnd.Length}, 땅 불길 {art.groundFireFrames.Length}, 범위 {rangeCount}, 불덩이 {art.fireballFrames.Length}, 발자국 {art.footprintBurst.Length}/{art.footprintCrack.Length}/{art.footprintDust.Length}, 기절 {art.stunFrames.Length}, 눈 감기 {art.eyesClosedFrames.Length}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }
}
