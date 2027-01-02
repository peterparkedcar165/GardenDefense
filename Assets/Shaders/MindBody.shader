// a body the Poison Shroom's mind works on (Tommy, 2027-01-01, GD - Poison Shroom Confusion Prompt), drawn from the picture it shows
// this frame (BodyPicture.hlsl): the glow round its shape, and a copy of it with its rows pushed about and turned purple, which stands in
// for the body itself. the copy wears the tint and the red of a hit that the body has on (SpriteHitFlash, SpriteLitTint). lit as the
// body is. Tommy's numbers are in MindLight.hlsl, and it is set up by BodySpot
Shader "GardenDefense/MindBody"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which of them it is (0 the glow, 1 the copy), and seconds
        [HideInInspector] _Quad("Quad", Vector) = (84,84,0,0)
        // the pixel the middle of the body is in, from the square's corner, and how strong the glow is
        [HideInInspector] _Middle("Middle", Vector) = (42,42,0,0)
        // how strong his hold is, its seconds, and how purple it makes the body
        [HideInInspector] _Hold("Hold", Vector) = (0,0,0,0)
        // the picture (BodyPicture.hlsl)
        [HideInInspector] _Sheet("Sheet", 2D) = "black" {}
        [HideInInspector] _Cell("Cell", Vector) = (0,0,64,64)
        [HideInInspector] _SheetSize("Sheet Size", Vector) = (1,1,0,0)
        [HideInInspector] _ToCell("To Cell", Vector) = (1,0,0,1)
        [HideInInspector] _From("From", Vector) = (0,0,0,0)
        // the tint it wears and how strong it is and how much of it on black, and the colour a hit gives it, its alpha how much
        [HideInInspector] _SpriteTint("Sprite Tint", Color) = (1,1,1,1)
        [HideInInspector] _SpriteTintBy("Sprite Tint By", Vector) = (0,0,0,0)
        [HideInInspector] _Flash("Flash", Color) = (1,0,0,0)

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
                float4 _Middle;
                float4 _Hold;
                BODY_PICTURE
                half4 _SpriteTint;
                float4 _SpriteTintBy;
                half4 _Flash;
            CBUFFER_END

            #include "MindLight.hlsl"
            #include "SpriteTint.hlsl"

            float4 Picture(float2 here) { return BodyPictureAt(BODY_CELL(here), _Cell, _SheetSize.xy); }

            // how far the row this many pixels up in the square is pushed to the right
            float Pushed(float up) { return _Hold.x <= 0.0 ? 0.0 : MindWarp(64.0 - (up - _Middle.y), _Hold.y, _Hold.x); }

            // how far the nearest pixel of the warped body is, as MindGlow counts it. 0 on it
            float Away(float2 p)
            {
                if (Picture(p + float2(0.5 - Pushed(p.y), 0.5)).a > 0.157) return 0.0;
                float away = 99.0;
                [loop] for (int y = -MD_REACH; y <= MD_REACH; y++)
                {
                    float pushed = Pushed(p.y + y);
                    [loop] for (int x = -MD_REACH; x <= MD_REACH; x++)
                    {
                        float far = MindStep(float2(x, y));
                        if (far < away && Picture(p + float2(x + 0.5 - pushed, y + 0.5)).a > 0.157) away = far;
                    }
                }
                return away;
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
                float2 here = input.uv * _Quad.xy;
                if (_Quad.z < 0.5)
                {
                    float2 p = floor(here);
                    float away = Away(p);
                    if (away <= 0.0 || away > 7.0) discard;
                    float4 glow = MindGlow(away, float2(64.0 + p.x - _Middle.x, 64.0 - p.y + _Middle.y), _Quad.w, _Middle.z);
                    return half4(Lit(input, glow.rgb * input.color.rgb), glow.a) * input.color.a;
                }

                float4 own = Picture(here - float2(Pushed(floor(here.y)), 0.0));
                if (own.a <= 0.0) discard;
                own.rgb = SpriteTinted(own.rgb * input.color.rgb, _SpriteTint.rgb, _SpriteTintBy.x, _SpriteTintBy.y);
                float3 drawn = MindTint(LinearToSRGB(own.rgb), _Hold.z);
                drawn = lerp(SRGBToLinear(drawn), _Flash.rgb, _Flash.a);
                half a = own.a * input.color.a;
                return half4(Lit(input, drawn) * a, a);
            }
            ENDHLSL
        }
    }
}
