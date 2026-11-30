// the settings menu's Brightness (Tommy, 2026-11-30, GD - Settings Menu Prompt): one overlay over the whole screen that
// multiplies what is already drawn by its colour. darker: blend DstColor Zero, the screen times a colour under 1;
// brighter: blend DstColor One, the screen times 1 plus the colour. ScreenBrightness picks the blend
Shader "Hidden/GardenDefense/ScreenBrightness"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _DstBlend ("Dst Blend", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend DstColor [_DstBlend]
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(i.color.rgb, 1);
            }
            ENDCG
        }
    }
}
