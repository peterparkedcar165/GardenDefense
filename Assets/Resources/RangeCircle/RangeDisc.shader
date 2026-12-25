// a range circle's disc, drawn per screen pixel (Tommy, 2026-12-24: a huge range's circle got pixelated, as the 256 px circle
// picture was stretched across it). each screen pixel takes the game pixel it lies in (64 a unit) and is inside when that
// pixel's middle is within the circle, so the edge is as crisp as the art at any size. the circle fills the sprite's square
// (its uv 0 to 1 across); its middle and size come from how the world and the uv change across the screen, so circles still
// batch. the colour is the sprite renderer's, unlit as before (Sprite-Unlit-Default)
Shader "Hidden/GardenDefense/RangeDisc"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _PixelsPerUnit ("Game pixels a unit", Float) = 64
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _PixelsPerUnit;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                // a batched sprite's vertices are already in the world (its matrix the identity), an unbatched one's aren't
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // world units the sprite spans: the world's rate of change over the uv's, the same on every pixel of it
                float across = (length(ddx(i.world)) + length(ddy(i.world))) / max(1e-7, length(ddx(i.uv)) + length(ddy(i.uv)));
                float2 centre = i.world - (i.uv - 0.5) * across;
                float2 p = (floor(i.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                clip(across * 0.5 - length(p - centre));
                return i.color;
            }
            ENDCG
        }
    }
}
