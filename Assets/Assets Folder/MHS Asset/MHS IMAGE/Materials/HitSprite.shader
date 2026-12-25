// 몬스터·보스·군락 둥지 몸: Sprites/Default와 같은 그리기 + 피격 흰색 플래시·찌그러짐 (값은 HitFeedback이 맞은 대상에만 넣음)
// 몸 색(SpriteRenderer.color)·투명도·transform·충돌체는 바꾸지 않는다
Shader "MonNyang/Hit Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _FlashAmount ("흰색 섞기 (HitFeedback)", Range(0, 1)) = 0
        [HideInInspector] _Solid ("단색 실루엣 (대검 후광)", Range(0, 1)) = 0
        [HideInInspector] _Squash ("찌그러짐: 기준 x, 기준 y, 가로 증가, 세로 증가 (월드)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Offset ("그림 위치 이동 (월드, 충돌체는 그대로)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Glow ("몸에서 나는 빛 (보스 광폭화: 색, a = 세기)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BreathRect ("숨쉬기: 그림의 UV 영역 (u최소, v최소, u최대, v최대)", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Breath ("숨쉬기: 몸통 넓어짐, 위로 올라감 (그림 크기 대비)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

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
                half _FlashAmount;
                half _Solid;
                float4 _Squash;
                float4 _Offset;
                float4 _BreathRect;
                float4 _Breath;
                float4 _Glow;
            CBUFFER_END

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(UnityFlipSprite(v.positionOS, unity_SpriteProps.xy));
                w.xy += (w.xy - _Squash.xy) * _Squash.zw;          // 피격 찌그러짐: 발밑 기준으로 그림만 늘이고 줄임
                w.xy += _Offset.xy;
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // 숨쉬기: 발과 그림 맨 위는 그대로 두고 몸통 가운데만 조금 넓어지고 올라감 (그림 전체를 늘이면 고무줄처럼 보임)
                float2 size = max(_BreathRect.zw - _BreathRect.xy, 0.00001);
                float2 n = (i.uv - _BreathRect.xy) / size;
                float body = smoothstep(0.3, 0.6, n.y) * (1 - smoothstep(0.78, 1, n.y));
                n.x = 0.5 + (n.x - 0.5) / (1 + _Breath.x * body);
                n.y -= _Breath.y * body;
                // 숨쉬지 않을 때는 영역으로 자르지 않음 (영역 값이 다른 그림의 것이면 몸 전체가 사라짐)
                float2 uv = _Breath.x != 0 || _Breath.y != 0 ? _BreathRect.xy + saturate(n) * size : i.uv;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                c.rgb = lerp(c.rgb, 1, _Solid);                                      // 단색 실루엣 (그림 색 대신 SpriteRenderer.color)
                c *= i.color;
                // 달아오른 몸: 다른 색을 죽여 붉게 물들이고, 밝은 곳(비늘 가장자리·이빨)일수록 빛을 더함. 반투명 바닥 그림자는 제외
                half heat = smoothstep(0.5, 0.9, c.a) * _Glow.a;
                half lum = dot(c.rgb, half3(0.3, 0.59, 0.11));
                c.rgb = lerp(c.rgb, c.rgb * saturate(_Glow.rgb + 0.35), saturate(heat)) + _Glow.rgb * (heat * (0.12 + 0.9 * lum));
                c.rgb = lerp(c.rgb, 1, _FlashAmount * smoothstep(0.5, 0.9, c.a));   // 흰색 섞기 (투명도는 유지, 그림에 함께 그려진 반투명 바닥 그림자는 제외)
                c.rgb *= c.a;
                return c;
            }
            ENDHLSL
        }
    }
}
