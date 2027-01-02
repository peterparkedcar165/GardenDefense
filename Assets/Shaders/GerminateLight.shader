// the light of Germinate (Tommy, 2027-01-02, GD - Germinate Prompt): its stars, its rings and waves, and the big flower. made as the Snowdrop's ice is:
// every game pixel is worked out (Germinate.hlsl, his numbers) on a flat square on the game's pixels (GerminatePiece). the leaves and small
// flowers have a shader of their own (GerminateBit), and the green on the insect itself is in MindBody
Shader "GardenDefense/GerminateLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 a star, 1 a ring, 2 the big flower), and its age, 0 to 1
        [HideInInspector] _Quad("Quad", Vector) = (57,57,0,0)
        // what each is told, as GerminatePiece has it
        [HideInInspector] _Look("Look", Vector) = (22,6,0,0)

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
                float4 _Look;
            CBUFFER_END

            #include "Germinate.hlsl"

            float4 Bloom(float2 at)
            {
                // from the middle pixel of the square
                float2 px = floor(at) - floor(_Quad.xy * 0.5);
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = GerminateStar(px, _Look.x, _Look.y, _Look.z, _Quad.w);
                else [branch] if (_Quad.z < 1.5) drawn = GerminateRing(px, _Look.x, _Look.y, _Quad.w);
                else drawn = GerminateFlower(px, _Look.x, _Look.y, _Look.z, _Look.w);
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
                float4 drawn = Bloom(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
