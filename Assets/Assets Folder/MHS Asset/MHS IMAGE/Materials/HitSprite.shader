// 몬스터·보스·군락 둥지 몸: Sprites/Default와 같은 그리기 + 피격 흰색 플래시·찌그러짐 (값은 HitFeedback이 맞은 대상에만 넣음)
// 몸 색(SpriteRenderer.color)·투명도·transform·충돌체는 바꾸지 않는다
Shader "MonNyang/Hit Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _FlashAmount ("흰색 섞기 (HitFeedback)", Range(0, 1)) = 0
        [HideInInspector] _Squash ("찌그러짐: 기준 x, 기준 y, 가로 증가, 세로 증가 (월드)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BreathRect ("숨쉬기: 그림의 UV 영역 (u최소, v최소, u최대, v최대)", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Breath ("숨쉬기: 몸통 넓어짐, 위로 올라감 (그림 크기 대비)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed _FlashAmount;
            float4 _Squash;
            float4 _BreathRect;
            float4 _Breath;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                float4 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1));
                w.xy += (w.xy - _Squash.xy) * _Squash.zw;          // 발밑 기준으로 그림만 늘이고 줄임
                o.pos = mul(UNITY_MATRIX_VP, w);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 숨쉬기: 발과 그림 맨 위는 그대로 두고 몸통 가운데만 조금 넓어지고 올라감 (그림 전체를 늘이면 고무줄처럼 보임)
                float2 size = max(_BreathRect.zw - _BreathRect.xy, 0.00001);
                float2 n = (i.uv - _BreathRect.xy) / size;
                float body = smoothstep(0.3, 0.6, n.y) * (1 - smoothstep(0.78, 1, n.y));
                n.x = 0.5 + (n.x - 0.5) / (1 + _Breath.x * body);
                n.y -= _Breath.y * body;
                fixed4 c = tex2D(_MainTex, _BreathRect.xy + saturate(n) * size) * i.color;
                c.rgb = lerp(c.rgb, 1, _FlashAmount * smoothstep(0.5, 0.9, c.a));   // 흰색 섞기 (투명도는 유지, 그림에 함께 그려진 반투명 바닥 그림자는 제외)
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
