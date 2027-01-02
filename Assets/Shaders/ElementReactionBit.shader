// the small things of the elemental reactions (Tommy, 2027-01-02, GD - Elemental Reactions Prompt): sparkles, flakes, bubbles, drops and chips of
// armor, a cell of his sheet (ReactionBits.png, its plain numbers) with ReactionBit of ElementReactions.hlsl. what one is, and so its
// colour and its glow, goes by its row in the sheet, so all of them share one look and are drawn together. how solid one is comes in its
// renderer's alpha
Shader "GardenDefense/ElementReactionBit"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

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
                half4 _Color;            CBUFFER_END

            #include "ElementReactions.hlsl"

            // the colour of the light a row adds
            float Element(float row)
            {
                return row < 3.0 ? ER_ICE : row < 6.0 ? ER_FIRE : row < 8.0 ? ER_ICE : row < 11.0 ? ER_WATER : row < 14.0 ? ER_POISON : row < 17.0 ? ER_ACID : ER_POISON;
            }

            float4 Bit(float2 uv, float solid)
            {
                float row = floor((1.0 - uv.y) * 32.0), glow = row < 6.0 ? 0.15 : row < 20.0 ? 0.05 : 0.0;
                return ReactionBit(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv), solid, glow, Element(row));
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
                float4 drawn = Bit(input.uv, input.color.a);
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb), drawn.a);
            }
            ENDHLSL
        }
    }
}
