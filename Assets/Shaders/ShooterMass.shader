// the acid of the Wood Ant, the fire of the Bombardier Beetle and their clouds (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): lists of round
// pieces that run into each other, worked out for every game pixel (ShooterInsects.hlsl, his numbers) in a square that holds them all
// (ShooterPiece)
Shader "GardenDefense/ShooterMass"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 acid, 1 fire, 2 a cloud), and seconds
        [HideInInspector] _Quad("Quad", Vector) = (57,57,0,0)
        // how many pieces, and what a cloud is made of
        [HideInInspector] _Look("Look", Vector) = (0,0,0,0)
        // where the square's corner is in the world, in game pixels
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Quad;
                float4 _Look;
                float4 _From;
                // x, y and radius, and for fire its heat. and a cloud's puffs: x, y, radius, strength
                float4 _Pieces[64];
                float4 _Puffs[32];
            CBUFFER_END

            #include "ShooterInsects.hlsl"

            float4 Mass(float2 at)
            {
                float2 here = floor(_From.xy + at);
                int count = (int)(_Look.x + 0.5);
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = AcidSlime(here, _Pieces, count);
                else [branch] if (_Quad.z < 1.5) drawn = FireBlaze(here, _Pieces, count, _Quad.w);
                else drawn = ShooterCloud(here, _Puffs, count, _Quad.w, _Look.y);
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
                float4 drawn = Mass(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
