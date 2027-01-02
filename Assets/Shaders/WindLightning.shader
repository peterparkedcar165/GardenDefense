// the Dandelion's lightning in Wind's own colour (Tommy, 2027-01-01, GD - Dandelion Lightning Prompt): a bolt or the arcs over an insect, drawn
// from a list of short pieces (WindLightning.cs), and a star of light. made as the other lights are, with the blend and the lights of
// SpriteGlow: every game pixel is worked out (WindLightning.hlsl, his numbers) on a flat square that is never turned. the square's numbers
// come with its renderer, so all of them share one material (WindPiece). the renderer's colour tints it
Shader "GardenDefense/WindLightning"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 lightning, 1 a star), and how many pieces there are or the star's age, 0 to 1
        [HideInInspector] _Quad("Quad", Vector) = (55,55,1,0)
        // where the square's corner is, from where the pieces are counted
        [HideInInspector] _From("From", Vector) = (0,0,0,0)
        // the star: its radius, how many points and which way the first one looks
        [HideInInspector] _Look("Look", Vector) = (21,5,0.4,0)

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
                // from x and y to x and y, and half its thickness, how strong, how white
                float4 _Pieces[64];
                float4 _Looks[64];
            CBUFFER_END

            #include "WindLightning.hlsl"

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
                float2 here = floor(input.uv * _Quad.xy);
                float4 drawn = _Quad.z < 0.5 ? WindLightning(here + 0.5 + _From.xy, _Pieces, _Looks, (int)(_Quad.w + 0.5))
                    : WindStar(here - floor(_Quad.xy * 0.5), _Look.x, _Look.y, _Look.z, _Quad.w);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
