// the smoke of the Leaf Assassin's shadow (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt): all the puffs of one layer in one mesh of small
// squares. the vertex shader puts each square round its puff, from a list that comes with the renderer (LeafShade.cs), and
// LeafAssassinCuts.hlsl works every game pixel of it out. for a MeshRenderer, made as the Dandelion's tornado is: what its object is turned
// or scaled by never reaches it
Shader "GardenDefense/LeafAssassinSmoke"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // how many puffs, its seconds, and how solid they are
        [HideInInspector] _Smoke("Smoke", Vector) = (0,0,0.8,0)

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

            struct Attributes
            {
                COMMON_2D_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                // its puff: x, y, radius, strength
                nointerpolation float4 puff : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Smoke;
                float4 _Puffs[512];
            CBUFFER_END

            // the noise is only for the shadow, which this one doesn't draw
            #define LEAF_NOISE(at) 0.0
            #include "LeafAssassinCuts.hlsl"

            // a corner: the number of its square in x, and which corner it is in y and z, 0 or 1 across and up
            Varyings LightVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int n = (int)(input.positionOS.x + 0.5);
                // no puff for this one: all of its corners in one place
                if (n >= (int)(_Smoke.x + 0.5)) return o;
                float4 puff = _Puffs[n];
                float2 low = floor(puff.xy - puff.z), at = lerp(low, ceil(puff.xy + puff.z), input.positionOS.yz);
                o.positionCS = TransformWorldToHClip(float3(at / 64.0, 0.0));
                o.lightingUV = half2(ComputeScreenPos(o.positionCS / o.positionCS.w).xy);
                o.uv = at;
                o.puff = puff;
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
                float4 drawn = SmokePuff(floor(input.uv), input.puff, _Smoke.y, _Smoke.z);
                if (drawn.a <= 0.0) discard;
                return half4(Lit(input, drawn.rgb), drawn.a);
            }
            ENDHLSL
        }
    }
}
