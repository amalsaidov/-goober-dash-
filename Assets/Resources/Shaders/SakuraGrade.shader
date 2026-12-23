// U42fix: static settings preview — one game frame graded the way the picture options would look in a race
// (colour matrix for the colour-blind filter, greyscale, brightness / saturation / contrast, pixel size for low quality).
// Lives in Resources so Shader.Find keeps it in the WebGL build.
Shader "Hidden/SakuraGrade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _MR ("Matrix row R", Vector) = (1,0,0,0)
        _MG ("Matrix row G", Vector) = (0,1,0,0)
        _MB ("Matrix row B", Vector) = (0,0,1,0)
        _Gray ("Greyscale", Float) = 0
        _Bright ("Brightness", Float) = 1
        _Sat ("Saturation", Float) = 1
        _Contrast ("Contrast", Float) = 1
        _Pix ("Pixel grid (w,h; 0 = off)", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MR, _MG, _MB, _Pix;
            float _Gray, _Bright, _Sat, _Contrast;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Pix.x > 0) uv = (floor(uv * _Pix.xy) + 0.5) / _Pix.xy;
                fixed4 t = tex2D(_MainTex, uv);
                float3 c = t.rgb;
                c = float3(dot(_MR.rgb, c), dot(_MG.rgb, c), dot(_MB.rgb, c));
                float g = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(float3(g, g, g), c, _Sat);
                c = lerp(c, float3(g, g, g), _Gray);
                c = (c - 0.5) * _Contrast + 0.5;
                c *= _Bright;
                return fixed4(saturate(c), t.a) * i.color;
            }
            ENDCG
        }
    }
}
