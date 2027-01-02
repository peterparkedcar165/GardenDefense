// the light of the Wood Ant and the Bombardier Beetle (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): stars, rings, the ball at the beetle's tail,
// the circle of a bomb, sparks, the dots of an ant that aims, and a splat of acid on the ground. made as the Snowdrop's ice is: every
// game pixel is worked out (ShooterInsects.hlsl, his numbers) on a flat square on the game's pixels (ShooterPiece). the acid, the fire and the
// clouds, which are lists of pieces, are ShooterMass, and the small things ShooterBit. what Scorch does to a body is in MindBody
Shader "GardenDefense/ShooterLight"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 a star, 1 a ring, 2 the ball, 3 the circle, 4 a spark, 5 the dots, 6 a splat), and its
        // age: 0 to 1, for a spark how bright it is, and for the dots how far they have run
        [HideInInspector] _Quad("Quad", Vector) = (57,57,0,0)
        // what each is told, as ShooterPiece has it
        [HideInInspector] _Look("Look", Vector) = (22,6,0,0)
        // 1 for an insect that faces right, 1 for fire, and how far an ant has charged
        [HideInInspector] _Tell("Tell", Vector) = (0,0,0,0)
        // the dots: where the square's corner is in the world, in game pixels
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
                float4 _Tell;
                float4 _From;
            CBUFFER_END

            #include "ShooterInsects.hlsl"

            // strong: how solid its renderer is, which only a splat goes by here
            float4 Shooter(float2 at, float strong)
            {
                // from the middle pixel of the square
                float2 px = floor(at) - floor(_Quad.xy * 0.5), turned = float2(_Tell.x > 0.5 ? -px.x : px.x, px.y);
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = ShooterStar(turned, _Look.x, _Look.y, _Look.z, _Quad.w, _Look.w, _Tell.y);
                else [branch] if (_Quad.z < 1.5) drawn = ShooterRing(px, _Look.x, _Look.y, _Quad.w, _Tell.y);
                else [branch] if (_Quad.z < 2.5) drawn = ShooterBall(px, _Look.x, _Look.y);
                else [branch] if (_Quad.z < 3.5) drawn = BombCircle(px, _Look.x, _Look.y, _Look.z);
                else [branch] if (_Quad.z < 4.5) drawn = FireSpark(px, _Look.xy, _Look.zw, _Quad.w);
                else [branch] if (_Quad.z < 5.5) drawn = AimDots(floor(_From.xy + at), _Look.xy, _Look.zw, _Quad.w, _Tell.z);
                else drawn = AcidSplat(px, _Look.x, strong, _Time.y);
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
                float4 drawn = Shooter(input.uv * _Quad.xy, input.color.a);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb), drawn.a) * (_Quad.z > 5.5 ? 1.0 : input.color.a);
            }
            ENDHLSL
        }
    }
}
