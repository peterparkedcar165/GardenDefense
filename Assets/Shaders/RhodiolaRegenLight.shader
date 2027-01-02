// the blossom of light on the ground under whoever has Rejuvenating Burgeon (Tommy, 2027-01-01, GD - Rhodiola Regeneration Prompt).
// a copy of SpriteGlow, with the same blend and the same lights so it matches the other glows at night, but its colour is worked out
// for every game pixel (RhodiolaRegenLight.hlsl) and not read from a picture. drawn on a flat quad that is never turned, its corner
// on the 64 a tile grid, with the blossom in its middle pixel (BurgeonBlossom)
Shader "GardenDefense/RhodiolaRegenLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, the seconds since it opened, and 1 until the end, then down to 0
        [HideInInspector] _Quad("Quad", Vector) = (89,53,0,0)
        // the heals that have landed since it opened, the seconds since the last one, and the seconds between two
        [HideInInspector] _Beat("Beat", Vector) = (0,0,1,0)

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

            #pragma vertex RegenVertex
            #pragma fragment RegenFragment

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
                float4 _Beat;
            CBUFFER_END

            #include "RhodiolaRegenLight.hlsl"

            Varyings RegenVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 RegenFragment(Varyings input) : SV_Target
            {
                float2 px = floor(input.uv * _Quad.xy) + 0.5;
                float4 drawn = RhodiolaRegenBlossom(px, _Quad.xy * 0.5, _Quad.z, _Quad.w, _Beat.x, _Beat.y, _Beat.z);
                // most of the quad is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;

                // the lights fall on the colour as if it were opaque (they drop a pixel whose alpha is 0, where a glow still has colour)
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(drawn.rgb * input.color.rgb, 1, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half3 lit = CombinedShapeLightShared(surfaceData, inputData).rgb;
                return half4(lit, drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
