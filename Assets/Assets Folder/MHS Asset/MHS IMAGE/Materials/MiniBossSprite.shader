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
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed _Cutoff;
            fixed _FlashAmount;
            float4 _Squash;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                float4 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1));
                w.xy += (w.xy - _Squash.xy) * _Squash.zw;          // 피격 찌그러짐: 발밑 기준, 그림만
                o.pos = mul(UNITY_MATRIX_VP, w);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                clip(c.a - _Cutoff);
                c.a = 1;
                c *= i.color;
                c.rgb = lerp(c.rgb, 1, _FlashAmount);              // 피격 흰색 플래시 (투명도는 유지)
                return c;
            }
            ENDCG
        }
    }
}
