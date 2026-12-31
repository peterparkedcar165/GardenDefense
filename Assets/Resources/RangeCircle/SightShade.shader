// the red part of a range circle, drawn per screen pixel (Tommy, 2026-12-24: it got pixelated on a huge range, as it was a
// picture painted 512 texels across however wide the circle). each screen pixel takes the game pixel it lies in (64 a unit)
// and is red when that pixel's middle is inside the circle and further from where the plant looks from than its nearest line
// gets (RayFan, half a pixel apart at the reach). the lines' reaches come in _Rays, one float a line, row after row; the
// colour is the sprite renderer's, unlit like the circle. for a plant that walks in its range (the Iris) the red pixels come
// ready made in _Ground instead (WalkShape). SightShade sets the rest
Shader "Hidden/GardenDefense/SightShade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Rays ("Ray reaches", 2D) = "black" {}
        _Ground ("Ground it can't walk on", 2D) = "black" {}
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Rays;
            // x: the texture's width, y: its height, z: how many lines
            float4 _RaysInfo;
            // xy: where the lines start, z: how far they were cast
            float4 _Fan;
            // xy: the circle's middle, z: its radius
            float4 _Circle;
            float _PixelsPerUnit;
            sampler2D _Ground;
            // xy: the picture's lower left corner, z: how wide it is, w: 1 to use it instead of the lines
            float4 _GroundInfo;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 world : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = (floor(i.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                clip(_Circle.z - length(p - _Circle.xy));
                if (_GroundInfo.w > 0.5)
                {
                    clip(tex2Dlod(_Ground, float4((p - _GroundInfo.xy) / _GroundInfo.z, 0, 0)).r - 0.5);
                    return i.color;
                }
                float2 d = p - _Fan.xy;
                float dist = length(d);
                clip(dist - 1e-4);
                // the line nearest its direction, as RayFan.Index01: a turn from the right, counter clockwise
                float turn = atan2(d.y, d.x) * (0.5 / UNITY_PI);
                turn = turn < 0 ? turn + 1 : turn;
                float count = _RaysInfo.z;
                float index = fmod(round(turn * count), count);
                float row = floor(index / _RaysInfo.x);
                float col = index - row * _RaysInfo.x;
                float clearTo = tex2Dlod(_Rays, float4((col + 0.5) / _RaysInfo.x, (row + 0.5) / _RaysInfo.y, 0, 0)).r;
                // seen when it's no further than its line gets (RayFan.Seen)
                clip(dist - clearTo - 1e-4);
                return i.color;
            }
            ENDCG
        }
    }
}
