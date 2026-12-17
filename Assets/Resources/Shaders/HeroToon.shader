// Self-lit toon shader for the menu's 3D heroes (no scene lights needed → identical on every device).
// Soft two-band shading from a fixed key direction + warm fill + sakura-pink rim.
Shader "Sakura/HeroToon"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _KeyDir ("Key dir (view space)", Vector) = (-0.45, 0.55, 0.70, 0)
        _Shadow ("Shadow tint", Color) = (0.62, 0.52, 0.72, 1)
        _Rim ("Rim", Color) = (1.0, 0.40, 0.70, 1)
        _RimPow ("Rim power", Float) = 3.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float4 _KeyDir; fixed4 _Shadow; fixed4 _Rim; float _RimPow;
            struct a2v { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 nV : TEXCOORD1; float3 vV : TEXCOORD2; };
            v2f vert (a2v v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.nV = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                o.vV = -normalize(UnityObjectToViewPos(v.vertex));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 base = tex2D(_MainTex, i.uv).rgb;
                float3 n = normalize(i.nV);
                float ndl = dot(n, normalize(_KeyDir.xyz));
                float band = smoothstep(-0.05, 0.25, ndl);                  // soft cel step
                fixed3 col = base * lerp(_Shadow.rgb, fixed3(1.06, 1.02, 0.98), band);
                float rim = pow(saturate(1.0 - dot(n, normalize(i.vV))), _RimPow);
                col += _Rim.rgb * rim * 0.55;
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
