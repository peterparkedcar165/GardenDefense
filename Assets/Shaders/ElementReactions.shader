// the light of the elemental reactions (Tommy, 2027-01-02, GD - Elemental Reactions Prompt): the balls of two elements that meet, stars, rings,
// Windshear's blades, steam and smoke, and the frost on the ground. made as the Snowdrop's ice is: every game pixel is worked out
// (ElementReactions.hlsl, his numbers) on a flat square on the game's pixels (ReactionPiece). the small things have a shader of their own
// (ElementReactionBit), and the colours on the body itself are in MindBody
Shader "GardenDefense/ElementReactions"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // the frost on the ground, as plain numbers
        [NoScaleOffset] _FrostGround("Frost Ground", 2D) = "black" {}
        // across and up in game pixels, which it is (0 a star, 1 a ring, 2 a blade, 3 a ball, 4 steam or smoke, 5 the frost), and its age: 0 to
        // 1, and for steam and smoke seconds
        [HideInInspector] _Quad("Quad", Vector) = (33,33,0,0)
        // steam and smoke: where the square's corner is in the world, in game pixels
        [HideInInspector] _From("From", Vector) = (0,0,0,0)
        // what each is told, as ReactionPiece has it
        [HideInInspector] _Look("Look", Vector) = (0,0,0,0)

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
                // steam and smoke: x, y, radius, strength
                float4 _Puffs[32];
            CBUFFER_END

            #include "ElementReactions.hlsl"

            TEXTURE2D(_FrostGround);

            float4 Reaction(float2 at)
            {
                // from the middle pixel of the square
                float2 px = floor(at) - floor(_Quad.xy * 0.5);
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = ReactionStar(px, _Look.x, _Look.y, _Look.z, _Quad.w, _Look.w);
                else [branch] if (_Quad.z < 1.5) drawn = ReactionRing(px, _Look.x, _Look.y, _Quad.w, _Look.z);
                else [branch] if (_Quad.z < 2.5) drawn = WindBlade(px, _Look.x, _Quad.w);
                else [branch] if (_Quad.z < 3.5) drawn = MeetBall(px, _Look.x, _Quad.w, _Look.y);
                else [branch] if (_Quad.z < 4.5) drawn = ReactionFog(floor(_From.xy + at), _Puffs, (int)(_Look.x + 0.5), _Quad.w, _Look.y);
                else drawn = FrostGround(LOAD_TEXTURE2D(_FrostGround, int2(at)), _Look.x);
                return drawn;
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
                float4 drawn = Reaction(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
