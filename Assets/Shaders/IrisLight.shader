// the Iris's light (Tommy, 2027-01-01, GD - Iris Light Prompt): her sigil on the floor, the star where her shield is hit and the light
// on that shield, over the picture she shows (BodyPicture.hlsl). made as the other lights are, with the blend and the lights of
// SpriteGlow: every game pixel is worked out (IrisLight.hlsl, his numbers) on a flat square that is never turned (PixelLight, IrisSigil,
// IrisBlock, IrisStrike)
Shader "GardenDefense/IrisLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 the sigil, 1 the star, 2 her shield), and its seconds, for the star 0 to 1
        [HideInInspector] _Quad("Quad", Vector) = (69,69,0,0)
        // how strong it is, and the star's radius, its points and its turn
        [HideInInspector] _Look("Look", Vector) = (1,8,12,0)
        // the star's colour (0 violet, 1 gold, 2 water blue), and -1 for one to the right
        [HideInInspector] _Star("Star", Vector) = (0,1,0,0)
        // the picture (BodyPicture.hlsl), for the sigil her emblem
        [HideInInspector] _Sheet("Sheet", 2D) = "black" {}
        [HideInInspector] _Cell("Cell", Vector) = (0,0,128,128)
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
                float4 _Look;
                float4 _Star;
                BODY_PICTURE
            CBUFFER_END

            #include "IrisLight.hlsl"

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
                float2 here = input.uv * _Quad.xy, px = floor(here) - floor(_Quad.xy * 0.5);
                float4 drawn;
                if (_Quad.z < 0.5)
                {
                    // her emblem is 64 by 64, its pixel (32, 32) from the top left is the middle one
                    float4 emblem = BodyPictureAt(px + float2(32.5, 31.5), float4(0.0, 0.0, 64.0, 64.0), 1.0 / 64.0);
                    drawn = IrisSigil(px, float4(LinearToSRGB(emblem.rgb), emblem.a), _Quad.w, _Look.x);
                }
                else if (_Quad.z < 1.5) drawn = IrisStar(float2(px.x * _Star.y, px.y), _Look.y, _Look.z, _Look.w, _Quad.w, _Star.x, _Look.x);
                else
                {
                    float2 cell = BODY_CELL(here);
                    float4 own = BodyPictureAt(cell, _Cell, _SheetSize.xy);
                    drawn = IrisShieldLit(float4(LinearToSRGB(own.rgb), own.a), float2(floor(cell.x), _Cell.w - 1.0 - floor(cell.y)), _Quad.w);
                    drawn.rgb = SRGBToLinear(drawn.rgb) * drawn.a;
                }
                // most of the square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
