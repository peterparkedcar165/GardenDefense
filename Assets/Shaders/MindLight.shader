// the Poison Shroom's psychic light (Tommy, 2027-01-01, GD - Poison Shroom Confusion Prompt, GD - Poison Shroom Mind Effects Prompt): the
// rings that close on an insect and open on him, the burst of a hit, the ring of a Neurotoxin tick, the spiral, the rings and the threads of
// Mind Control's cast, and the spiral and the wave of an insect under it. made as RhodiolaHealLight was, with the same blend and the same lights: every game pixel is worked out
// (MindLight.hlsl and MindEffects.hlsl, Tommy's numbers) on a flat square that is never turned (PixelLight, MindLook)
Shader "GardenDefense/MindLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which piece it is (the order of MindLook), and its seconds
        [HideInInspector] _Quad("Quad", Vector) = (93,93,0,0)
        // which of its kind, or the seconds since it began, seconds until the hit, how big
        [HideInInspector] _Look("Look", Vector) = (0,0.4,1,0)
        // the two ends of the threads, in game pixels from the square's bottom left corner
        [HideInInspector] _Ends("Ends", Vector) = (0,0,0,0)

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
                float4 _Ends;
            CBUFFER_END

            #include "MindEffects.hlsl"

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
                float2 px = floor(input.uv * _Quad.xy) - floor(_Quad.xy * 0.5);
                float4 drawn;
                if (_Quad.z < 0.5) drawn = MindRingClosing(px, _Look.x, _Quad.w, _Look.y, _Look.z);
                else if (_Quad.z < 1.5) drawn = MindRingOpening(px, _Look.x, _Quad.w);
                else if (_Quad.z < 2.5) drawn = MindBurst(px, _Quad.w, _Look.z);
                else if (_Quad.z < 3.5) drawn = NeurotoxinRing(px, _Look.x, _Quad.w);
                else if (_Quad.z < 4.5) drawn = MindCastSpiral(px, _Quad.w);
                else if (_Quad.z < 5.5) drawn = MindCastRingClosing(px, _Look.x, _Quad.w);
                else if (_Quad.z < 6.5) drawn = MindCastRingOpening(px, _Look.x, _Quad.w);
                else if (_Quad.z < 7.5) drawn = MindCastThread(floor(input.uv * _Quad.xy) + 0.5, _Ends.xy, _Ends.zw, _Quad.w);
                else if (_Quad.z < 8.5) drawn = MindControlledSpiral(px, _Quad.w);
                else drawn = MindControlledWave(px, _Look.x, _Quad.w);
                // most of the square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
