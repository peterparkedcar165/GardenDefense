// god rays while the sun is out (Tommy, 2026-12-03, SunRays): many thin beams worked out every frame from scrolling
// noise across the way the light falls, so they shimmer, split and merge forever. world positions snapped to the
// map's pixels (64 a tile, Tommy's no mixels rule), brightest where the light comes in (the area's top left) and
// fading toward the far corner. added on top of the scene (additive), on the unlit Weather layer. the numbers are
// set every frame from SunRayStyle by SunRays; _RayTime is real seconds, so they move while the game is paused
Shader "Custom/SunRays"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Light colour", Color) = (1, 0.88, 0.58, 1)
        _Strength ("Strength", Float) = 0.5
        _RayTime ("Real seconds (set by SunRays)", Float) = 0
        _Lean ("Lean from straight down toward the right, radians", Float) = 0.55
        _Scale ("Noise cycles a tile: wide rays, thin rays", Vector) = (0.7, 1.8, 0, 0)
        _Speed ("Noise cycles a second: wide rays, thin rays", Vector) = (0.25, -0.42, 0, 0)
        _Cut ("Threshold (higher: fewer, thinner rays)", Float) = 0.42
        _Fade ("Fade toward the far corner", Float) = 0.75
        _PixelsPerUnit ("Pixel snap, pixels a tile (0 off)", Float) = 64
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Strength;
            float _RayTime;
            float _Lean;
            float4 _Scale;
            float4 _Speed;
            float _Cut;
            float _Fade;
            float _PixelsPerUnit;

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
                float2 world : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            float Hash(float i)
            {
                return frac(sin(i * 12.9898) * 43758.5453);
            }

            // smooth value noise along one line
            float Noise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                float u = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(i), Hash(i + 1.0), u);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 w = i.world;
                if (_PixelsPerUnit > 0.0) w = (floor(w * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                // the way the light falls (down, leaning right) and the line across it the rays are spread along
                float2 across = float2(cos(_Lean), sin(_Lean));
                float p = dot(w, across);
                float v = Noise(p * _Scale.x + _RayTime * _Speed.x) * 0.62 + Noise(p * _Scale.y + _RayTime * _Speed.y) * 0.38;
                v = saturate((v - _Cut) / max(0.001, 1.0 - _Cut));
                v *= v;
                // brightest at the area's top left, where the light comes in
                float q = saturate((i.uv.x + (1.0 - i.uv.y)) * 0.5);
                float fade = 1.0 - q * _Fade;
                return fixed4(_Color.rgb, saturate(v * fade * _Strength * i.color.a));
            }
            ENDCG
        }
    }
}
