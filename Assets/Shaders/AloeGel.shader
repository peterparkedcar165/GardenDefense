// the Aloe Vera's gel (Tommy, 2027-01-02, GD - Aloe Vera Gel Prompt): her droplet and its shadow, the wave of its burst, stars, crowns, her puddles and
// her Hydrating Tsunami with the water it leaves. made as the Dandelion's lightning is: every game pixel is worked out (AloeGel.hlsl, his
// numbers) on a flat square. the square's numbers come with its renderer, so all of them share one material (AloePiece). it is as dark as
// the lights leave it, as gel isn't light. her drops, bubbles, sparkles and crosses have a shader of their own (AloeGelBit)
Shader "GardenDefense/AloeGel"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // the streaks in the gel, as plain numbers
        [NoScaleOffset] _GelNoise("Noise", 2D) = "gray" {}
        // across and up in game pixels, which it is (0 the droplet, 1 the wave of its burst, 2 a star, 3 a crown, 4 a puddle, 5 the Tsunami, 6 the
        // water behind it, 7 the droplet's shadow), and its age: 0 to 1 for what goes off once, else in seconds
        [HideInInspector] _Quad("Quad", Vector) = (33,33,0,0)
        // the pixel of the world it is counted from, and the square's corner from there, in game pixels
        [HideInInspector] _From("From", Vector) = (0,0,0,0)
        // what each is told, as AloePiece has it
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
                // a puddle's: x, y from its middle, age, 1
                float4 _Ripples[4];
            CBUFFER_END

            TEXTURE2D(_GelNoise);
            SAMPLER(sampler_GelNoise);
            #define GEL_NOISE(at) SAMPLE_TEXTURE2D_LOD(_GelNoise, sampler_GelNoise, (floor(at) + 0.5) / 128.0, 0.0).r
            #include "AloeGel.hlsl"

            // the droplet's shadow on the ground, an oval
            float4 GelShadow(float2 px, float2 halves, float solid)
            {
                float2 p = px / halves;
                return dot(p, p) > 1.0 ? float4(0.0, 0.0, 0.0, 0.0) : AgMix(float3(8.0, 24.0, 12.0) / 255.0 * solid, solid);
            }

            float4 Gel(float2 at)
            {
                float2 px = floor(at) + _From.zw;
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = GelBubble(px, _Quad.w);
                else [branch] if (_Quad.z < 1.5) drawn = GelRing(px, _Look.x, _Quad.w);
                else [branch] if (_Quad.z < 2.5) drawn = GelStar(px, _Look.x, _Look.y, _Look.z, _Quad.w);
                else [branch] if (_Quad.z < 3.5) drawn = GelCrown(px, _Look.x, _Look.y, _Quad.w);
                else [branch] if (_Quad.z < 4.5) drawn = GelPuddle(px, _From.xy, _Look.x, _Look.y, _Look.z, _Ripples, (int)(_Look.w + 0.5));
                else [branch] if (_Quad.z < 5.5) drawn = GelWave(px, _Look.xy, _Look.zw, _More.x, _Quad.w);
                else [branch] if (_Quad.z < 6.5) drawn = GelWake(px, _From.xy, _Look.xy, _Look.zw, _More.x, _More.y, _Quad.w);
                else drawn = GelShadow(px, _Look.xy, _Look.z);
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
                float4 drawn = Gel(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb), drawn.a);
            }
            ENDHLSL
        }
    }
}
