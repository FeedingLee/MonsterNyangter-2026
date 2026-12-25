using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 화면을 회색으로 (URP 후처리 Color Adjustments의 채도). 화면 위 UI(오버레이 캔버스)는 원래 색 그대로
// 켜는 쪽이 매 프레임 Set으로 진하기를 정하고, 끝나면 0으로 돌려놓음
public static class ScreenGray
{
    private static Volume volume;
    private static ColorAdjustments color;
    private static LensDistortion lens;
    private static ChromaticAberration aberration;
    private static Vignette vignette;

    // 확인용: 지금 진하기
    public static float Weight => volume != null ? volume.weight : 0f;

    // weight: 0(원래 색) ~ 1, saturation: 진하기 1일 때 채도 (-100 = 완전 회색)
    public static void Set(float weight, float saturation = -100f)
    {
        if (volume == null)
        {
            if (weight <= 0f) return;
            GameObject go = new GameObject("Screen Gray");   // Default 레이어: Main 카메라의 후처리 대상 레이어
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            color = volume.profile.Add<ColorAdjustments>();
            lens = volume.profile.Add<LensDistortion>();
            aberration = volume.profile.Add<ChromaticAberration>();
            vignette = volume.profile.Add<Vignette>();
        }
        color.saturation.Override(saturation);
        volume.weight = Mathf.Clamp01(weight);
        volume.enabled = weight > 0f;
        if (weight <= 0f) Warp(Color.white, 0f, 0f, 0f);     // 다음에 회색만 쓸 때 남지 않게
    }

    // 회색에 더하는 되감기 화면 효과 (Set 다음에 부름, 진하기는 Set의 weight를 함께 따름)
    public static void Warp(Color filter, float bend, float fringe, float dark)
    {
        if (volume == null) return;
        color.colorFilter.Override(filter);
        lens.intensity.Override(-bend);                      // 음수 = 가운데로 빨려 드는 모양
        lens.scale.Override(1f);
        aberration.intensity.Override(fringe);
        vignette.intensity.Override(dark);
        vignette.smoothness.Override(0.5f);
    }
}
