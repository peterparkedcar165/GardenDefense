// the light of Rhodiola's revive (Tommy, 2027-01-01, GD - Rhodiola Revive Prompt): the blossom on the ground, the ring as the plant is
// back, and the light from the sky. worked out for every game pixel (RhodiolaReviveLight.hlsl) on a flat quad that is never turned,
// its corner on the 64 a tile grid (RhodiolaRevive). drawn as SpriteGlowBright is, without the lights, so it stays bright at night
Shader "GardenDefense/RhodiolaReviveLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which light it is (0 the blossom, 1 the ring, 2 the light from the sky), and the seconds since
        // the cast
        [HideInInspector] _Quad("Quad", Vector) = (111,63,0,0)
        // the revive's middle pixel, counted from the quad's bottom left one, and for the light from the sky how many pixels over it
        // the top of the camera is and how strong it is
        [HideInInspector] _From("From", Vector) = (55,31,0,1)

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

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Quad;
                float4 _From;
            CBUFFER_END

            #include "RhodiolaReviveLight.hlsl"

            Varyings LightVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 LightFragment(Varyings input) : SV_Target
            {
                float2 px = floor(input.uv * _Quad.xy) - _From.xy;
                float4 drawn;
                if (_Quad.z < 0.5)
                    drawn = RhodiolaReviveBlossom(px, _Quad.w);
                else if (_Quad.z < 1.5)
                    drawn = RhodiolaReviveRing(px, _Quad.w);
                else
                    drawn = RhodiolaRevivePillar(px, _Quad.w, _From.z, _From.w);
                return half4(drawn.rgb * input.color.rgb, drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
