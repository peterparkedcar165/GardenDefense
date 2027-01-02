// the Acorn Knight's light: his sword, Buckler Bash, Guard Stance, the throw and his buckler (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt).
// made as the Snowdrop's ice is: every game pixel is worked out (AcornEffects.hlsl, his numbers) on a flat square on the game's pixels
// (AcornPiece). the small things have a shader of their own (AcornBit), and the gold on a body itself is in MindBody
Shader "GardenDefense/AcornEffects"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which it is (0 a star, 1 a spark, 2 a ring, 3 a spot, 4 the trail, 5 the arcs, 6 dust, 7 a shadow of
        // light), and its age: 0 to 1, for dust seconds, and for a spark how bright it is
        [HideInInspector] _Quad("Quad", Vector) = (57,57,0,0)
        // what each is told, as AcornPiece has it
        [HideInInspector] _Look("Look", Vector) = (22,6,0,0)
        // 1 for one to his right
        [HideInInspector] _Mirror("Mirror", Float) = 0
        // a shadow's picture (BodyPicture.hlsl). dust: From is where the square's corner is in the world, in game pixels
        [HideInInspector] _Sheet("Sheet", 2D) = "black" {}
        [HideInInspector] _Cell("Cell", Vector) = (0,0,64,64)
        [HideInInspector] _SheetSize("Sheet Size", Vector) = (1,1,0,0)
        [HideInInspector] _ToCell("To Cell", Vector) = (1,0,0,1)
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

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "BodyPicture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Quad;
                float4 _Look;
                float _Mirror;
                BODY_PICTURE
                // dust: x, y, radius, strength
                float4 _Puffs[32];
            CBUFFER_END

            #include "AcornEffects.hlsl"

            float4 Acorn(float2 at)
            {
                // from the middle pixel of the square
                float2 px = floor(at) - floor(_Quad.xy * 0.5), turned = float2(_Mirror > 0.5 ? -px.x : px.x, px.y);
                float4 drawn = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (_Quad.z < 0.5) drawn = AcornStar(turned, _Look.x, _Look.y, _Look.z, _Quad.w, _Look.w);
                else [branch] if (_Quad.z < 1.5) drawn = AcornSpark(px, _Look.xy, _Look.zw, _Quad.w);
                else [branch] if (_Quad.z < 2.5) drawn = AcornRing(turned, _Look.x, _Look.y, _Quad.w, _Look.z);
                else [branch] if (_Quad.z < 3.5) drawn = AcornSpot(px, _Look.x, _Look.y);
                else [branch] if (_Quad.z < 4.5) drawn = AcornTrail(px, _Look.xy, _Look.z);
                else [branch] if (_Quad.z < 5.5) drawn = AcornArcs(turned, _Look.x, _Look.y);
                else [branch] if (_Quad.z < 6.5) drawn = AcornDust(floor(_From.xy + at), _Puffs, (int)(_Look.x + 0.5), _Quad.w);
                else
                {
                    float4 picture = BodyPictureAt(BODY_CELL(at), _Cell, _SheetSize.xy);
                    drawn = AcornGhost(float4(LinearToSRGB(picture.rgb), picture.a), _Look.x, _Look.y);
                }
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
                float4 drawn = Acorn(input.uv * _Quad.xy);
                // most of its square is empty
                if (dot(drawn, float4(1.0, 1.0, 1.0, 1.0)) <= 0.0) discard;
                return half4(Lit(input, drawn.rgb * input.color.rgb), drawn.a) * input.color.a;
            }
            ENDHLSL
        }
    }
}
