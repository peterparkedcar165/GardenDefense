// the cloud shadows' coverage (Tommy, 2026-12-04, GD - Wispy Cloud Shadows Prompt): every shadow drawn white at its shape's
// alpha into the coverage texture (CloudShadows' mask camera), keeping the largest value at each pixel (BlendOp Max), so
// where two soft edged shadows overlap the pixel is as dark as the darker of them, never darker, whatever order they draw
// in. Custom/CloudShadowCover then darkens the screen by it once
Shader "Custom/CloudShadowMask"
{
    Properties
    {
        _MainTex ("Shapes", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        BlendOp Max
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).a * i.color.a;
                return fixed4(a, a, a, a);
            }
            ENDCG
        }
    }
}
