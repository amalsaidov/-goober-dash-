// U44 high contrast: flat-colour silhouette of a sprite (vertex colour × texture alpha) — used for the light outline
// drawn behind hazards. Lives in Resources so Shader.Find keeps it in the WebGL build.
Shader "Hidden/SakuraSilhouette"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed a = saturate((tex2D(_MainTex, i.uv).a - 0.15) * 3.0);
                return fixed4(i.color.rgb, i.color.a * a);
            }
            ENDCG
        }
    }
}
