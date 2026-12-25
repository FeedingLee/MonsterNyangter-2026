using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// 시간 정지 화면: 플레이어에서 파동이 퍼지며 색이 뒤집혔다가 회색 세상이 되고, 풀릴 때 다시 파동이 퍼지며 색이 돌아옴
// - Main 카메라 그림에만 한 번 덧입히므로 화면 위 UI는 원래 색. 정지 중일 때만 그림
// - 플레이어 둘레의 시계 눈금은 남은 시간만큼 켜져 있음
// - 최종 보스가 제 속도로 돌아오면 그 몸만 원래 색으로 (보스보다 앞에 있는 그림은 회색 그대로)
// - 모양과 시간은 GimmickCatalog '시간 정지 화면', 셰이더는 Time Stop Screen
public static class TimeStopScreen
{
    private static float inTime = -1f, outTime = -1f;        // 멈춘 뒤, 풀린 뒤 지난 시간 (-1 = 아직)
    private static float length;                             // 이번 정지의 길이
    private static Vector3 inAt, outAt;                      // 두 파동의 중심 (월드)
    private static float body, flash;                        // 원래 색으로 돌아온 정도, 돌아오는 순간의 번쩍임
    private static Material material;
    private static Pass pass;
    private static bool drawing;

    public static bool Showing => inTime >= 0f;              // 확인용
    public static float BossColor => body;                   // 확인용: 최종 보스 몸 색이 돌아온 정도

    private static Vector3 PlayerCenter
    {
        get
        {
            GameManager gm = GameManager.instance;
            if (gm == null || gm.player == null) return outTime >= 0f ? outAt : inAt;
            return gm.player.TryGetComponent(out SpriteRenderer r) && r.sprite != null ? r.bounds.center : gm.player.transform.position;
        }
    }

    internal static void Begin(float seconds)
    {
        inTime = 0f;
        outTime = -1f;
        length = seconds;
        body = flash = 0f;
        inAt = PlayerCenter;
        Draw(true);
    }

    internal static void End()
    {
        if (!Showing) return;
        outTime = 0f;
        outAt = PlayerCenter;
    }

    internal static void Clear()
    {
        inTime = outTime = -1f;
        body = flash = 0f;
        Draw(false);
    }

    internal static void Tick(float dt)
    {
        if (!Showing) return;
        GimmickCatalog c = GimmickCatalog.Instance;
        inTime += dt;
        if (outTime >= 0f)
        {
            outTime += dt;
            if (outTime >= c.timeStopWaveOutTime) Clear();
            return;
        }
        // 최종 보스: 느려진 구간이 끝나 제 속도로 돌아오면 색도 돌아옴
        BossPattern boss = BossPattern.Current;
        bool free = boss != null && boss.isActiveAndEnabled && TimeStop.Active && TimeStop.Boss.scale >= 1f;
        if (free && body <= 0f) flash = 1f;
        body = Mathf.MoveTowards(body, free ? 1f : 0f, dt / Mathf.Max(0.01f, c.timeStopBossColorTime));
        flash = Mathf.MoveTowards(flash, 0f, dt / Mathf.Max(0.01f, c.timeStopBossColorTime));
    }

    private static void Draw(bool on)
    {
        if (on == drawing) return;
        if (on)
        {
            Shader shader = GimmickCatalog.Instance.timeStopShader;
            if (shader == null) return;
            if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
            if (pass == null) pass = new Pass();
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }
        else RenderPipelineManager.beginCameraRendering -= OnCamera;
        drawing = on;
    }

    private static void OnCamera(ScriptableRenderContext context, Camera cam)
    {
        if (cam != Camera.main || material == null) return;
        Apply(cam);
        cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    // 중심에서 화면의 가장 먼 모서리까지
    private static float Reach(Vector2 center, Vector2 half)
    {
        return new Vector2(Mathf.Abs(center.x) + half.x, Mathf.Abs(center.y) + half.y).magnitude;
    }

    private static float EaseOut(float k) => 1f - (1f - k) * (1f - k);

    private static void Apply(Camera cam)
    {
        GimmickCatalog c = GimmickCatalog.Instance;
        Vector3 eye = cam.transform.position;
        Vector2 view = new Vector2(cam.orthographicSize * 2f * cam.aspect, cam.orthographicSize * 2f);
        Vector2 from = inAt - eye, to = outAt - eye, player = PlayerCenter - eye;
        float width = Mathf.Max(0.05f, c.timeStopWaveWidth);

        // 앞 파동 → 색이 뒤집힌 띠 → 뒤 파동(회색)
        float reach = Reach(from, view * 0.5f) + width * 2f;
        float k = Mathf.Clamp01(inTime / c.timeStopWaveTime);
        float back = Mathf.Clamp01((inTime - c.timeStopWaveGap) / c.timeStopWaveTime);
        bool settled = k >= 1f;
        material.SetVector("_View", view);
        material.SetVector("_In", new Vector4(from.x, from.y, settled ? 100000f : reach * EaseOut(k), settled ? 0f : 1f - k * k));
        material.SetVector("_Wave", new Vector4(back >= 1f ? 100000f : reach * EaseOut(back), width, c.timeStopWaveBend, c.timeStopWaveFringe));

        float o = Mathf.Clamp01(outTime / c.timeStopWaveOutTime);
        material.SetVector("_Out", outTime < 0f ? new Vector4(0f, 0f, -1f, 0f)
            : new Vector4(to.x, to.y, (Reach(to, view * 0.5f) + width * 2f) * EaseOut(o), 1f - o * o));

        material.SetVector("_WaveColor", c.timeStopWaveColor);
        material.SetVector("_BandColor", c.timeStopBandColor);
        material.SetVector("_LightColor", c.timeStopLightColor);
        material.SetVector("_ShadowColor", c.timeStopShadowColor);
        material.SetVector("_World", new Vector4(c.timeStopContrast, c.timeStopVignette, 0f, 0f));

        float dial = Mathf.Clamp01((inTime - c.timeStopWaveGap) / 0.2f);   // 뒤 파동이 지나가며 큰 원에서 제자리로
        float left = length > 0f ? Mathf.Clamp01(TimeStop.Remaining / length) : 0f;
        material.SetVector("_Dial", new Vector4(c.timeStopDialRadius * Mathf.Lerp(1.5f, 1f, EaseOut(dial)), left, c.timeStopDialAlpha * dial, DotsPerUnit(cam)));
        material.SetVector("_DialCenter", player);
        material.SetVector("_Body", new Vector4(BodyWeight(c), flash * 0.6f, 0f, 0f));
        pass.Collect(BodyWeight(c) > 0f, body > 0f, c.timeStopPlayerColor);
    }

    // 플레이어 색을 켜면 그쪽은 처음부터 원래 색이므로 몸 전체 진하기는 1
    private static float BodyWeight(GimmickCatalog c) => c.timeStopPlayerColor ? 1f : body;

    private static float DotsPerUnit(Camera cam)
    {
        return cam.TryGetComponent(out PixelPerfectCamera pixel) ? pixel.assetsPPU : 14f;
    }

    // 그리기: 원래 색으로 남길 몸을 따로 그려 자리를 표시한 뒤, 화면 전체에 셰이더를 한 번 적용
    private class Pass : ScriptableRenderPass
    {
        private class LayerData
        {
            public List<(SpriteRenderer renderer, bool erase)> bodies;
            public Material eraser;
        }

        private class ScreenData
        {
            public TextureHandle source, layer;
            public Material material;
        }

        private static readonly int LayerId = Shader.PropertyToID("_Layer");
        private readonly List<(SpriteRenderer renderer, bool erase)> bodies = new List<(SpriteRenderer, bool)>();
        private readonly List<SpriteRenderer> colored = new List<SpriteRenderer>(), found = new List<SpriteRenderer>();

        public Pass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        // 원래 색 몸과, 그보다 앞에 겹쳐 있는 그림(지울 것)을 그리는 순서대로 모음
        public void Collect(bool any, bool boss, bool player)
        {
            bodies.Clear();
            colored.Clear();
            if (!any) return;
            if (boss && BossPattern.Current != null) AddBody(BossPattern.Current.transform);
            if (player && GameManager.instance != null && GameManager.instance.player != null) AddBody(GameManager.instance.player.transform);
            if (colored.Count == 0) return;

            Bounds area = colored[0].bounds;
            foreach (SpriteRenderer r in colored)
            {
                area.Encapsulate(r.bounds);
                bodies.Add((r, false));
            }
            foreach (SpriteRenderer r in Object.FindObjectsByType<SpriteRenderer>())
            {
                if (!r.enabled || r.sprite == null || r.color.a <= 0.01f || colored.Contains(r) || !Overlaps(r.bounds, area)) continue;
                foreach (SpriteRenderer b in colored)
                {
                    if (Compare(r, b) <= 0) continue;
                    bodies.Add((r, true));
                    break;
                }
            }
            bodies.Sort((a, b) => Compare(a.renderer, b.renderer));
        }

        private void AddBody(Transform root)
        {
            root.GetComponentsInChildren(false, found);
            foreach (SpriteRenderer r in found)
            {
                if (r.enabled && r.sprite != null) colored.Add(r);
            }
        }

        private static bool Overlaps(Bounds a, Bounds b)
        {
            return a.min.x < b.max.x && a.max.x > b.min.x && a.min.y < b.max.y && a.max.y > b.min.y;
        }

        // 양수 = a가 더 앞에 그려짐
        private static int Compare(SpriteRenderer a, SpriteRenderer b)
        {
            int layer = SortingLayer.GetLayerValueFromID(a.sortingLayerID).CompareTo(SortingLayer.GetLayerValueFromID(b.sortingLayerID));
            if (layer != 0) return layer;
            return a.sortingOrder.CompareTo(b.sortingOrder);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || material == null) return;

            TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
            desc.name = "Time Stop Screen";
            desc.clearBuffer = false;
            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;
            TextureHandle result = graph.CreateTexture(desc);

            TextureHandle layer = graph.defaultResources.blackTexture;
            if (bodies.Count > 0)
            {
                TextureDesc small = desc;
                small.name = "Time Stop Bodies";
                small.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm;
                small.clearBuffer = true;
                small.clearColor = Color.clear;
                layer = graph.CreateTexture(small);
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Time Stop Bodies", out LayerData data))
                {
                    data.bodies = bodies;
                    data.eraser = material;
                    builder.SetRenderAttachment(layer, 0);
                    builder.SetRenderFunc((LayerData d, RasterGraphContext context) =>
                    {
                        foreach ((SpriteRenderer renderer, bool erase) in d.bodies)
                        {
                            if (renderer == null) continue;
                            // 원래 색 몸은 자기 재질 그대로 그려 피격 찌그러짐·숨쉬기까지 모양이 같게
                            if (erase) context.cmd.DrawRenderer(renderer, d.eraser, 0, 1);
                            else context.cmd.DrawRenderer(renderer, renderer.sharedMaterial, 0, 0);
                        }
                    });
                }
            }

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Time Stop Screen", out ScreenData data))
            {
                data.source = resources.activeColorTexture;
                data.layer = layer;
                data.material = material;
                builder.UseTexture(data.source);
                builder.UseTexture(data.layer);
                builder.SetRenderAttachment(result, 0);
                builder.SetRenderFunc((ScreenData d, RasterGraphContext context) =>
                {
                    d.material.SetTexture(LayerId, d.layer);
                    Blitter.BlitTexture(context.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, 0);
                });
            }
            resources.cameraColor = result;
        }
    }
}
