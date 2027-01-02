// the light that washes up a body as it is healed (Tommy, 2027-01-01, GD - Healing Particles Prompt), over the picture it shows this
// frame (BodyPicture.hlsl). lit as the body is. Tommy's numbers are in HealLight.hlsl, and it is set up by HealLight.cs
Shader "GardenDefense/HealWash"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, the seconds since the heal, and how many rows of the body are drawn
        [HideInInspector] _Quad("Quad", Vector) = (66,66,0,64)
        // its hue, how colourful it is, and the row its feet are on from the square's corner
        [HideInInspector] _Wash("Wash", Vector) = (125,0.9,1,0)
        // the picture (BodyPicture.hlsl)
        [HideInInspector] _Sheet("Sheet", 2D) = "black" {}
        [HideInInspector] _Cell("Cell", Vector) = (0,0,64,64)
        [HideInInspector] _SheetSize("Sheet Size", Vector) = (1,1,0,0)
        [HideInInspector] _ToCell("To Cell", Vector) = (1,0,0,1)
        [HideInInspector] _From("From", Vector) = (0,0,0,0)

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

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "BodyPicture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Quad;
                float4 _Wash;
                BODY_PICTURE
            CBUFFER_END

            #include "HealLight.hlsl"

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
                float2 here = input.uv * _Quad.xy;
                float4 own = BodyPictureAt(BODY_CELL(here), _Cell, _SheetSize.xy);
                if (own.a <= 0.0) discard;
                float4 wash = HealWash(float4(LinearToSRGB(own.rgb), own.a), floor(here.y) - _Wash.z, _Quad.w, _Quad.z, _Wash.x, _Wash.y);
                wash.a *= input.color.a;
                return half4(Lit(input, SRGBToLinear(wash.rgb)) * wash.a, wash.a);
            }
            ENDHLSL
        }
    }
}
