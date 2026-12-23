// 몬스터·보스·군락 둥지 몸: Sprites/Default와 같은 그리기 + 피격 흰색 플래시·찌그러짐 (값은 HitFeedback이 맞은 대상에만 넣음)
// 몸 색(SpriteRenderer.color)·투명도·transform·충돌체는 바꾸지 않는다
Shader "MonNyang/Hit Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _FlashAmount ("흰색 섞기 (HitFeedback)", Range(0, 1)) = 0
        [HideInInspector] _Squash ("찌그러짐: 기준 x, 기준 y, 가로 증가, 세로 증가 (월드)", Vector) = (0, 0, 0, 0)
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
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb = lerp(c.rgb, 1, _FlashAmount);              // 흰색 섞기 (투명도는 유지)
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
