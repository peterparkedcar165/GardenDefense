// the Waterlily's water (Tommy, 2027-01-01, GD - Waterlily Water Prompt): her bubbles at any size, the ring where one bursts, the splash on
// the ground and the ripples in her pond. made as the other lights are, with the blend and the lights of SpriteGlow: every game pixel is
// worked out (WaterlilyWater.hlsl, his numbers) on a flat square that is never turned. the square's numbers come with its renderer, so
// all of them share one material (WaterPiece). a ripple wears one with _Marked on Equal: it is only where the water marked itself as
// flat (WaterSurface, stencil bit 64) and lies as high as the ground she is on, as her reflection is (WaterReflection)
Shader "GardenDefense/WaterlilyWater"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 a bubble, 1 where one bursts, 2 the splash, 3 a ripple), and a bubble's turn or the
        // seconds since the others started
        [HideInInspector] _Quad("Quad", Vector) = (25,25,0,0)
        // a bubble: its radius, its wobble and how solid it is. the others: their size, and how long a burst takes
        [HideInInspector] _Look("Look", Vector) = (11,0.01,0.55,0)
        // the square's corner in the world, in game pixels, and for a ripple how high its water lies, one up
        [HideInInspector] _Place("Place", Vector) = (0,0,1,0)
        // the stencil test: 8 always, 3 only where the water marked itself
        [HideInInspector] _Marked("Marked", Float) = 8

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 0
                Comp [_Marked]
            }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LightVertex
            #pragma fragment LightFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Quad;
                float4 _Look;
                float4 _Place;
            CBUFFER_END

            // how high the water lies, a pixel for each tile, and the corner of the map's first tile, set by WaterReflections
            TEXTURE2D(_WaterGround);
            float4 _WaterCorner;

            #include "WaterlilyWater.hlsl"

            Varyings LightVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            // the lights fall on a colour as if it were opaque (they drop a pixel whose alpha is 0, where a glow still has colour)
            half3 Lit(Varyings input, half3 colour)
            {
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(colour, 1, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData).rgb;
            }

            half4 LightFragment(Varyings input) : SV_Target
            {
                float2 here = floor(input.uv * _Quad.xy), px = here - floor(_Quad.xy * 0.5);
                float4 drawn;
                if (_Quad.z < 0.5) drawn = WaterlilyBubble(px, _Look.x, _Look.y, _Quad.w, _Look.z);
                else if (_Quad.z < 1.5) drawn = WaterlilyPop(px, _Look.x, _Quad.w, _Look.y);
                else if (_Quad.z < 2.5) drawn = WaterlilySplash(px, _Look.x, _Quad.w);
                else
                {
                    float ground = LOAD_TEXTURE2D(_WaterGround, int2(floor((_Place.xy + here + 0.5) / 64.0 - _WaterCorner.xy))).r * 255.0;
                    drawn = abs(ground - _Place.z) < 0.5 ? WaterlilyRipple(px, _Look.x, _Quad.w) : float4(0.0, 0.0, 0.0, 0.0);
                }
                // most of a ring's square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
