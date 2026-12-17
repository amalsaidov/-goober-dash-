// Pixel-art look for the menu's 3D heroes: flat cel bands + limited palette + ink outline.
// Rendered into a LOW-RES RenderTexture shown with point filtering → reads as a 2D pixel sprite.
Shader "Sakura/HeroToon"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _KeyDir ("Key dir (view space)", Vector) = (-0.45, 0.55, 0.70, 0)
        _Shadow ("Shadow tint", Color) = (0.58, 0.46, 0.74, 1)
        _Rim ("Rim", Color) = (1.0, 0.42, 0.72, 1)
        _Levels ("Palette levels", Float) = 9
        _Ink ("Outline", Color) = (0.10, 0.05, 0.16, 1)
        _InkWidth ("Outline width", Float) = 0.012
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }   // project uses the URP 2D Renderer
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float4 _KeyDir; fixed4 _Shadow; fixed4 _Rim; float _Levels;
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
                // flatten the baked 3D shading a bit (pixel art has flat colour areas)
                float l = dot(base, float3(0.299, 0.587, 0.114));
                base = lerp(base, base / max(l, 0.08) * 0.55, 0.30);
                float3 n = normalize(i.nV);
                float ndl = dot(n, normalize(_KeyDir.xyz));
                float band = step(0.05, ndl);                                  // HARD two-tone cel
                fixed3 col = base * lerp(_Shadow.rgb, fixed3(1.08, 1.04, 1.0), band);
                float rim = step(0.72, 1.0 - saturate(dot(n, normalize(i.vV))));  // hard pink rim pixels
                col = lerp(col, col * 0.6 + _Rim.rgb * 0.55, rim * band * 0.8);
                col = saturate(col * 1.08);
                col = floor(col * _Levels + 0.5) / _Levels;                     // limited palette
                return fixed4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            // inverted-hull ink outline (pixel-art dark contour)
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Ink; float _InkWidth;
            struct a2v { float4 vertex : POSITION; float3 normal : NORMAL; };
            float4 vert (a2v v) : SV_POSITION
            {
                float4 p = UnityObjectToClipPos(v.vertex);
                float3 nC = normalize(mul((float3x3)UNITY_MATRIX_MVP, v.normal));
                p.xy += normalize(nC.xy) * _InkWidth * p.w;
                return p;
            }
            fixed4 frag () : SV_Target { return _Ink; }
            ENDCG
        }
    }
}
