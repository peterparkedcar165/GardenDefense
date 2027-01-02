// the Dandelion's psychic hold (Tommy, 2027-01-01, GD - Dandelion Hold Prompt): the beam from his wand to a shot he caught, the glow round
// that shot, the light on it, and a ring and a star as he throws it. made as the other lights are, with the blend and the lights of
// SpriteGlow: every game pixel is worked out (PsychicHold.hlsl, his numbers) on a flat square that is never turned. only the light on the
// shot goes by the shot's own picture, on a copy of its sprite. their numbers come with the renderer, so all of them share one material
// (PsychicPiece)
Shader "GardenDefense/PsychicHold"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 the beam, 1 the glow, 2 the light on the shot, 3 a star, 4 the ring), and its
        // seconds, or the star's age, 0 to 1
        [HideInInspector] _Quad("Quad", Vector) = (31,31,3,0)
        // where the square's corner is in the world, in game pixels
        [HideInInspector] _From("From", Vector) = (0,0,0,0)
        // the beam: how far it has shot out and how strong it is. the glow and the light: how far they came up. a star: its radius, how
        // many points and which way the first one looks
        [HideInInspector] _Look("Look", Vector) = (7,4,0,0)
        // the beam's two ends, in the world
        [HideInInspector] _Ends("Ends", Vector) = (0,0,0,0)
        // how far a game pixel goes in the picture of how far away the shot is, where the square's corner is there, and that picture's size
        [HideInInspector] _ToCell("ToCell", Vector) = (1,0,0,1)
        [HideInInspector] _Cells("Cells", Vector) = (0,0,1,1)
        [HideInInspector] [NoScaleOffset] _Away("Away", 2D) = "black" {}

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
                float4 _From;
                float4 _Look;
                float4 _Ends;
                float4 _ToCell;
                float4 _Cells;
            CBUFFER_END

            TEXTURE2D(_Away);

            #include "PsychicHold.hlsl"

            // a linear colour as a screen colour, the way back of PsToLinear
            float3 ToScreen(float3 c) { return max(1.055 * pow(max(c, 0.0), 1.0 / 2.4) - 0.055, 0.0); }

            // how far this pixel is from the shot, in game pixels, and far off outside that picture. under the shot itself it goes on, so
            // no gap shows where the shot doesn't lie right on the game's pixels (Claude's pick)
            float AwayFromShot(float2 here)
            {
                float2 cell = floor(_Cells.xy + float2(dot(_ToCell.xy, here), dot(_ToCell.zw, here)));
                if (cell.x < 0.0 || cell.y < 0.0 || cell.x >= _Cells.z || cell.y >= _Cells.w) return 99.0;
                return max(0.01, LOAD_TEXTURE2D(_Away, int2(cell)).r);
            }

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
                float4 drawn;
                if (_Quad.z > 1.5 && _Quad.z < 2.5)
                {
                    // the light mixes with the shot's picture in screen colours, and the whole lies over it
                    float4 own = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                    if (own.a <= 0.0) discard;
                    own.rgb = ToScreen(own.rgb);
                    float4 light = PsychicLit(own, _Look.x, _Quad.w);
                    return half4(Lit(input, PsToLinear(lerp(own.rgb, light.rgb, light.a / own.a))) * own.a, own.a);
                }
                float2 here = floor(input.uv * _Quad.xy), px = here - floor(_Quad.xy * 0.5);
                if (_Quad.z < 0.5) drawn = PsychicBeam(here + 0.5 + _From.xy, _Ends.xy, _Ends.zw, _Look.x, _Look.y, _Quad.w);
                else if (_Quad.z < 1.5) drawn = PsychicGlow(AwayFromShot(here + 0.5), _Look.x, _Quad.w);
                else if (_Quad.z < 3.5) drawn = PsychicStar(px, _Look.x, _Look.y, _Look.z, _Quad.w);
                else drawn = PsychicRing(px, _Quad.w);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
