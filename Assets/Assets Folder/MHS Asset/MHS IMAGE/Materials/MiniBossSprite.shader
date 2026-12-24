// 중간보스 몸 전용: 흐릿한 반투명 테두리(알파가 _Cutoff 미만)는 잘라 내고 남은 픽셀은 불투명하게 그림
// → 어두운 그림이 바닥과 섞여 반투명·흐리게 보이는 것을 막음. 정점 색(SpriteRenderer.color)의 알파는 그대로 적용 (사망 시 서서히 사라짐)
Shader "MonNyang/MiniBoss Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Cutoff ("잘라 낼 알파", Range(0, 1)) = 0.45
        [HideInInspector] _FlashAmount ("흰색 섞기 (HitFeedback)", Range(0, 1)) = 0
        [HideInInspector] _Squash ("찌그러짐: 기준 x, 기준 y, 가로 증가, 세로 증가 (월드)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_OUTPUTS half4 color : COLOR; };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // 재질 값은 모두 이 묶음 안에 둔다 (밖에 두면 유니티 6에서 앞 그림의 텍스처가 뒤 그림으로 새어 나감)
            CBUFFER_START(UnityPerMaterial)
                half _Cutoff;
                half _FlashAmount;
                float4 _Squash;
            CBUFFER_END

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(UnityFlipSprite(v.positionOS, unity_SpriteProps.xy));
                w.xy += (w.xy - _Squash.xy) * _Squash.zw;          // 피격 찌그러짐: 발밑 기준으로 그림만 늘이고 줄임
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(c.a - _Cutoff);
                c.a = 1;
                c *= i.color;
                c.rgb = lerp(c.rgb, 1, _FlashAmount);              // 피격 흰색 플래시 (투명도는 유지)
                return c;
            }
            ENDHLSL
        }
    }
}
