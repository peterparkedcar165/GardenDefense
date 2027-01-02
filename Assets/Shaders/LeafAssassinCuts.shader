// the Leaf Assassin's cuts (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt): a straight cut, a star, a ring, a shard, and the shadow on the ground while
// his Thousand Cuts run. made as the Dandelion's lightning is: every game pixel is worked out (LeafAssassinCuts.hlsl, his numbers) on a flat
// square. the square's numbers come with its renderer, so all of them share one material (LeafPiece). his sparks (LeafAssassinBit) and the
// smoke of the shadow (LeafAssassinSmoke) have shaders of their own
Shader "GardenDefense/LeafAssassinCuts"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // the clouds of the shadow, as plain numbers
        [NoScaleOffset] _LeafNoise("Noise", 2D) = "gray" {}
        // across and up in game pixels, which it is (0 a cut, 1 a star, 2 a ring, 3 a shard, 4 the shadow), and its age: 0 to 1, for the
        // shadow in seconds, and for a shard how strong it is
        [HideInInspector] _Quad("Quad", Vector) = (33,33,1,0)
        // where the square's corner is in the world, in game pixels, and what it lies along
        [HideInInspector] _From("From", Vector) = (0,0,1,0)
        // what each is told, as LeafPiece has it
        [HideInInspector] _Look("Look", Vector) = (0,0,0,0)
        [HideInInspector] _More("More", Vector) = (0,0,0,0)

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
                float4 _More;
            CBUFFER_END

            TEXTURE2D(_LeafNoise);
            SAMPLER(sampler_LeafNoise);
            #define LEAF_NOISE(at) SAMPLE_TEXTURE2D_LOD(_LeafNoise, sampler_LeafNoise, (floor(at) + 0.5) / 256.0, 0.0).r
            #include "LeafAssassinCuts.hlsl"

            float4 Leaf(float2 at)
            {
                // from the middle pixel of the square. a cut and a shard count from a pixel of the world, whichever way their square lies
                float2 px = floor(at) - floor(_Quad.xy * 0.5);
                float2 here = floor(_From.xy + at.x * _From.zw + at.y * float2(-_From.w, _From.z)) - _More.xy;
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = LeafCut(here, _Look.xy, _Look.zw, _More.z, _Quad.w);
                else [branch] if (_Quad.z < 1.5) drawn = LeafStar(px, _Look.x, _Look.y, _Look.z, _Quad.w);
                else [branch] if (_Quad.z < 2.5) drawn = LeafRing(px, _Look.x, _Look.y, _Quad.w);
                else [branch] if (_Quad.z < 3.5) drawn = LeafShard(here, _Look.xy, _Look.zw, _More.z, _Quad.w);
                else drawn = SmokeShadow(px, _Look.x, _Look.y, _Look.z, _Quad.w);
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
                float4 drawn = Leaf(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb), drawn.a);
            }
            ENDHLSL
        }
    }
}
