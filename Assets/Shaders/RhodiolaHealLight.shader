// the light of Rhodiola's heal (Tommy, 2027-01-01, GD - Rhodiola Healing Beam Prompt): the beam from her staff to an ally and the
// circle at each end of it. a copy of SpriteGlow, with the same blend and the same lights so they match the other glows at night,
// but its colour is worked out for every game pixel (RhodiolaHealLight.hlsl) and not read from a picture, so at any angle and length
// all of it is on the 64 a tile grid. drawn on a flat quad that is never turned, its corner on that grid (RhodiolaHealRay)
Shader "GardenDefense/RhodiolaHealLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which light it is (0 the beam, 1 the circle on her staff, -1 the one on the ally), and the
        // seconds since this heal's light began
        [HideInInspector] _Quad("Quad", Vector) = (33,33,1,0)
        // in game pixels from the quad's bottom left corner: the beam's two ends, or the circle's middle
        [HideInInspector] _Ends("Ends", Vector) = (16.5,16.5,0,0)
        // the part of the beam's way that is lit, from and to, or how wide the circle is
        [HideInInspector] _Lit("Lit", Vector) = (0,0,0,0)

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

            #pragma vertex HealVertex
            #pragma fragment HealFragment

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
                float4 _Ends;
                float4 _Lit;
            CBUFFER_END

            #include "RhodiolaHealLight.hlsl"

            Varyings HealVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 HealFragment(Varyings input) : SV_Target
            {
                float2 px = floor(input.uv * _Quad.xy) + 0.5;
                float4 drawn;
                if (_Quad.z == 0.0)
                    drawn = RhodiolaHealBeam(px, _Ends.xy, _Ends.zw, _Lit.x, _Lit.y, _Quad.w);
                else
                    drawn = RhodiolaHealCircle(px, _Ends.xy, _Lit.x, _Quad.z, _Quad.w);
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
