// the Snowdrop's ice (Tommy, 2027-01-02, GD - Snowdrop Ice Prompt): his shot, a shard of ice with a snowflake on it, his Snow Mark, his Ice Beam and his Snow Bond. made as the
// Dandelion's lightning is: every game pixel is worked out (SnowdropIce.hlsl, his numbers) on a flat square. the square's numbers come with
// its renderer, so all of them share one material (IcePiece). his small flakes and sparkles have a shader of their own (SnowdropIceBit)
Shader "GardenDefense/SnowdropIce"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 a spot of light, 1 a star, 2 a ring, 3 a snowflake, 4 his shot, 5 soft snow, 6 his
        // beam, 7 the threads of his bond), and its age: 0 to 1 for a star or a ring, else in seconds
        [HideInInspector] _Quad("Quad", Vector) = (33,33,4,0)
        // where the square's corner is in the world, in game pixels, and what it lies along
        [HideInInspector] _From("From", Vector) = (0,0,1,0)
        // what each is told, as IcePiece has it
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
                // soft snow: x, y, radius, strength
                float4 _Puffs[32];
            CBUFFER_END

            #include "SnowdropIce.hlsl"

            float4 Ice(float2 at)
            {
                // from the middle pixel of the square, and in the world, whichever way the square lies
                float2 px = floor(at) - floor(_Quad.xy * 0.5);
                float2 here = floor(_From.xy + at.x * _From.zw + at.y * float2(-_From.w, _From.z));
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = IceSpot(px, _Look.x, _Look.y);
                else [branch] if (_Quad.z < 1.5) drawn = IceStar(px, _Look.x, _Look.y, _Look.z, _Quad.w);
                else [branch] if (_Quad.z < 2.5) drawn = IceRing(px, _Look.x, _Look.y, _Quad.w);
                else [branch] if (_Quad.z < 3.5) drawn = IceFlake(px, _Look.x, _Look.y, _Look.z, _Look.w, _More.x, _More.y);
                else [branch] if (_Quad.z < 4.5) drawn = IceShot(px, _Look.xy, _Quad.w);
                else [branch] if (_Quad.z < 5.5) drawn = IceFog(here, _Puffs, (int)(_Look.x + 0.5), _Quad.w, _Look.y);
                // both ends are told as places, and the middle of a pixel is half a one on
                else [branch] if (_Quad.z < 6.5) drawn = IceBeam(here + 0.5, _Look.xy, _Look.zw, _More.x, _Quad.w);
                else drawn = IceThreads(here + 0.5, _Look.xy, _Look.zw, _More.x, _More.y, _Quad.w);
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
                float4 drawn = Ice(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
