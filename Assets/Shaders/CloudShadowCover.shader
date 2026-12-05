// the cloud shadows drawn once over the screen (Tommy, 2026-12-04, GD - Wispy Cloud Shadows Prompt): a sprite as big as
// the camera's view, on the Weather layer where the shadows were, black at the coverage texture's value (Custom/
// CloudShadowMask, read at this pixel of the screen) times the colour's alpha (the style's opacity, faded with the
// weather). soft edges come through soft, and overlapping shadows darken a pixel once. with no coverage texture yet it
// reads black: nothing is darkened
Shader "Custom/CloudShadowCover"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _CloudMask ("Coverage", 2D) = "black" {}
        _Color ("Colour", Color) = (0, 0, 0, 0.5)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _CloudMask;
            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 screen : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                fixed cover = tex2D(_CloudMask, uv).r;
                return fixed4(_Color.rgb, cover * _Color.a * i.color.a);
            }
            ENDCG
        }
    }
}
