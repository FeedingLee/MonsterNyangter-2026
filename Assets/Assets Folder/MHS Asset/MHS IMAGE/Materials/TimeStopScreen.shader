// 시간 정지 화면 (TimeStopScreen이 카메라 그림 전체에 덧입힘. 화면 위 UI는 그 뒤에 그려져 원래 색)
// 0번: 화면 - 플레이어에서 퍼지는 파동(휘어짐·색 갈라짐) → 색이 뒤집힌 띠 → 회색 세상 + 시계 눈금. _Layer에 그려진 몸은 원래 색
// 1번: 지우개 - 원래 색 몸보다 앞에 있는 그림의 자리를 _Layer에서 지움
Shader "MonNyang/Time Stop Screen"
{
    Properties
    {
        [HideInInspector] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "Screen"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_Layer);
            float4 _View;          // xy = 화면의 월드 크기
            float4 _In;            // xy = 파동의 중심 (카메라 기준 월드), z = 앞 파동 반지름, w = 세기
            float4 _Out;           // 풀릴 때의 파동 (z < 0 = 아직 안 풀림)
            float4 _Wave;          // x = 회색이 시작되는 반지름, y = 두께, z = 휘어짐, w = 색 갈라짐
            float4 _WaveColor, _BandColor, _LightColor, _ShadowColor;
            float4 _World;         // x = 명암, y = 가장자리 어두움
            float4 _Dial;          // x = 반지름, y = 남은 시간 비율, z = 진하기, w = 1칸(월드 1)당 도트 수
            float4 _DialCenter;    // xy = 플레이어 (카메라 기준 월드)
            float4 _Body;          // x = 원래 색 몸의 진하기, y = 번쩍임

            // 파동 고리의 세기 (가운데 1)
            float Ring(float d, float radius)
            {
                float k = (d - radius) / _Wave.y;
                return exp(-k * k * 4);
            }

            half3 Screen(float2 uv)
            {
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                return LinearToSRGB(saturate(c));              // 눈에 보이는 밝기로 계산
            }

            // 시계 고리와 눈금 12개: 위에서부터 시계 방향으로 지난 시간만큼 어두워짐, 지금 자리에 점
            half Dial(float2 p)
            {
                p = (floor(p * _Dial.w) + 0.5) / _Dial.w;      // 도트에 맞춤
                float r = length(p);
                float turn = frac(atan2(p.x, p.y) / TWO_PI + 1);
                half on = step(abs(r - _Dial.x), 0.04);        // 고리
                float index = round(turn * 12);
                float a = index / 12 * TWO_PI;
                bool big = fmod(index, 3) < 0.5;
                float side = abs(dot(p, float2(cos(a), -sin(a))));
                on = max(on, step(side, big ? 0.11 : 0.075) * step(_Dial.x - (big ? 0.5 : 0.28), r) * step(r, _Dial.x));
                float passed = 1 - _Dial.y;
                half hand = step(abs(r - _Dial.x), 0.13) * step(abs(turn - passed) * TWO_PI * r, 0.13);   // 지금 시각 자리의 점
                return max(on * (turn >= passed ? 1 : 0.2), hand) * _Dial.z;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float2 world = (uv - 0.5) * _View.xy;
                float2 fromIn = world - _In.xy, fromOut = world - _Out.xy;
                float dIn = length(fromIn), dOut = length(fromOut);

                float ringIn = Ring(dIn, _In.z) * _In.w;
                float ringOut = _Out.z < 0 ? 0 : Ring(dOut, _Out.z) * _Out.w;
                float2 bend = (fromIn / max(dIn, 0.001) * ringIn + fromOut / max(dOut, 0.001) * ringOut) * _Wave.z / _View.xy;
                float2 at = uv - bend;
                half3 c = Screen(at);
                c.r = Screen(at - bend * _Wave.w).r;           // 고리에서 색이 갈라짐
                c.b = Screen(at + bend * _Wave.w).b;

                half lum = dot(c, half3(0.299, 0.587, 0.114));
                half inside = 1 - smoothstep(_In.z - 0.15, _In.z + 0.15, dIn);
                half still = 1 - smoothstep(_Wave.x - 0.6, _Wave.x + 0.6, dIn);
                if (_Wave.x <= 0) still = 0;
                half held = _Out.z < 0 ? 1 : smoothstep(_Out.z - 0.4, _Out.z + 0.4, dOut);   // 풀리는 파동이 지나간 안쪽은 원래 색

                half3 flipped = lerp(1 - c, (1 - lum) * _BandColor.rgb, _BandColor.a);
                half3 stopped = lerp(_ShadowColor.rgb, _LightColor.rgb, saturate((lum - 0.5) * _World.x + 0.5));
                float2 edge = (uv - 0.5) * float2(1.15, 1.25);
                stopped *= 1 - _World.y * smoothstep(0.3, 0.85, length(edge));
                stopped += Dial(world - _DialCenter.xy) * _LightColor.rgb;

                half body = _Body.x > 0 ? SAMPLE_TEXTURE2D_X(_Layer, sampler_LinearClamp, at).a * _Body.x : 0;
                stopped = lerp(stopped, c + _Body.y, body);

                half3 o = lerp(c, lerp(flipped, stopped, still), inside * held);
                o += _WaveColor.rgb * _WaveColor.a * (ringIn + ringOut);
                return half4(SRGBToLinear(saturate(o)), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Erase"
            Blend Zero OneMinusSrcAlpha
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_OUTPUTS half4 color : COLOR; };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(UnityFlipSprite(v.positionOS, unity_SpriteProps.xy)));
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                return half4(0, 0, 0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.color.a);
            }
            ENDHLSL
        }
    }
}
