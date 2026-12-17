// UI shader for "stacked alpha" hero videos: left half = premultiplied colour, right half = alpha matte.
Shader "UI/StackedAlpha"
{
    Properties { [PerRendererData] _MainTex ("Video", 2D) = "black" {} _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            sampler2D _MainTex; fixed4 _Color;
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color * _Color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 uc = float2(i.uv.x * 0.5, i.uv.y);
                float2 ua = float2(0.5 + i.uv.x * 0.5, i.uv.y);
                fixed3 c = tex2D(_MainTex, uc).rgb;
                fixed  a = tex2D(_MainTex, ua).r;
                // premultiplied colour, tinted by vertex colour (RimGlow uses a pink tint)
                return fixed4(c * i.color.rgb * i.color.a, a * i.color.a);
            }
            ENDCG
        }
    }
}
