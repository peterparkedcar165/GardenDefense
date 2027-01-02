// a body the Poison Shroom's mind works on (Tommy, 2027-01-01, GD - Poison Shroom Confusion Prompt), drawn from the picture it shows
// this frame (BodyPicture.hlsl): the glow round its shape, a copy of it with its rows pushed about and turned purple, which stands in
// for the body itself, and Neurotoxin's veins over its skin (GD - Poison Shroom Mind Effects Prompt), on the copy or on the body. and the
// colours elemental reactions give a body (2027-01-02, GD - Elemental Reactions Prompt), on the copy, or drawn over the body where nothing
// holds it, as does the gold of the Acorn Knight and his buckler (GD - Acorn Knight Effects Prompt) and the green of a Germinate that beats (GD - Germinate Prompt), and a body that chars under Scorch
// (GD - Wood Ant and Bombardier Effects Prompt). the copy and those wear the tint and the red of a hit that the body has on (SpriteHitFlash, SpriteLitTint). lit as the body is.
// Tommy's numbers are in MindLight.hlsl, MindEffects.hlsl, ElementReactions.hlsl, AcornEffects.hlsl, Germinate.hlsl and ShooterInsects.hlsl, and it is set up by BodySpot
Shader "GardenDefense/MindBody"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in game pixels, which of them it is (0 the glow, 1 the copy, 2 only the veins, 3 the body in the
        // colours of its reactions, golden, green or charred), and seconds
        [HideInInspector] _Quad("Quad", Vector) = (84,84,0,0)
        // the pixel the middle of the body is in, from the square's corner, and how strong the glow is
        [HideInInspector] _Middle("Middle", Vector) = (42,42,0,0)
        // how strong his hold is, its seconds, and how purple it makes the body
        [HideInInspector] _Hold("Hold", Vector) = (0,0,0,0)
        // Neurotoxin: its seconds, how much of it is there, the pulse of a tick, and 1 with it
        [HideInInspector] _Skin("Skin", Vector) = (0,0,0,0)
        // the map of the veins, numbers and no picture, and where its middle is in the body's picture and how big a pixel of that is drawn
        [HideInInspector] _Veins("Veins", 2D) = "white" {}
        [HideInInspector] _VeinsFrom("Veins From", Vector) = (32,32,1,1)
        // elemental reactions: half of what is drawn of it, wide and high, its own number, and 1 with any. the cracks are numbers and no
        // picture. then what ReactionBody of ElementReactions.hlsl is told
        [HideInInspector] _React("React", Vector) = (32,32,0,0)
        [HideInInspector] _Cracks("Cracks", 2D) = "black" {}
        [HideInInspector] _ReactIce("React Ice", Vector) = (0,0,0,0)
        [HideInInspector] _ReactCrack("React Crack", Vector) = (0,0,0,0)
        [HideInInspector] _ReactGlass("React Glass", Vector) = (0,0,0,0)
        [HideInInspector] _ReactCoat("React Coat", Vector) = (0,0,0,0)
        [HideInInspector] _ReactLight("React Light", Vector) = (0,0,0,0)
        // how green Germinate makes it
        [HideInInspector] _Green("Green", Float) = 0
        // Scorch: its seconds, how much of it is there, the body's own number, and 1 with it
        [HideInInspector] _Scorch("Scorch", Vector) = (0,0,0,0)
        // golden: how much, where the shine is, and 1 with any. and where its feet are, from the square's corner, and 1 if it faces left, -1 right
        [HideInInspector] _Gold("Gold", Vector) = (0,9999,0,0)
        [HideInInspector] _GoldFrom("Gold From", Vector) = (0,0,1,0)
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
                float4 _Skin;
                float4 _VeinsFrom;
                float4 _React;
                float4 _ReactIce;
                float4 _ReactCrack;
                float4 _ReactGlass;
                float4 _ReactCoat;
                float4 _ReactLight;
                float _Green;
                float4 _Scorch;
                float4 _Gold;
                float4 _GoldFrom;
                BODY_PICTURE
                half4 _SpriteTint;
                float4 _SpriteTintBy;
                half4 _Flash;
            CBUFFER_END

            #include "MindEffects.hlsl"
            #include "SpriteTint.hlsl"

            TEXTURE2D(_Veins);

            // the veins over this pixel of the picture, as a screen colour. the map turns with the picture, its middle on the body's
            float4 Veins(float4 own, float2 here)
            {
                int2 at = clamp(int2(floor((BODY_CELL(here) - _VeinsFrom.xy) * _VeinsFrom.zw)) + 64, 0, 127);
                return NeurotoxinSkin(own, LOAD_TEXTURE2D(_Veins, at).rgb, _Skin.x, _Skin.y, _Skin.z);
            }

            float4 Picture(float2 here) { return BodyPictureAt(BODY_CELL(here), _Cell, _SheetSize.xy); }

            TEXTURE2D(_Cracks);

            // for ElementReactions.hlsl, which counts from the body's middle: whether the picture is there, and the cracks
            float Solid(float2 p) { return Picture(p + _Middle.xy + 0.5).a > 0.157 ? 1.0 : 0.0; }
            float4 Cracks(float2 p)
            {
                float2 at = p + float2(64.0, 63.0);
                return any(at < 0.0) || any(at > 127.0) ? float4(0.0, 0.0, 0.0, 0.0) : LOAD_TEXTURE2D(_Cracks, int2(at));
            }
            #define ER_ALPHA(p) Solid(p)
            #define ER_CRACKS(p) Cracks(p)
            #include "ElementReactions.hlsl"
            #include "AcornEffects.hlsl"
            #include "Germinate.hlsl"
            #define SI_ALPHA(p) Picture((p) + _Middle.xy + 0.5).a
            #include "ShooterInsects.hlsl"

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

                float2 from = here - float2(Pushed(floor(here.y)), 0.0);
                float4 own = Picture(from);
                if (own.a <= 0.0) discard;
                if (_Quad.z > 1.5 && _Quad.z < 2.5)
                {
                    float4 skin = Veins(float4(LinearToSRGB(own.rgb), own.a), from);
                    skin.a *= input.color.a;
                    return half4(Lit(input, SRGBToLinear(skin.rgb)) * skin.a, skin.a);
                }
                own.rgb = SpriteTinted(own.rgb * input.color.rgb, _SpriteTint.rgb, _SpriteTintBy.x, _SpriteTintBy.y);
                float3 plain = LinearToSRGB(own.rgb), drawn = _Hold.z > 0.0 ? MindTint(plain, _Hold.z) : plain;
                if (_Skin.w > 0.5)
                {
                    float4 skin = Veins(float4(plain, own.a), from);
                    drawn = lerp(drawn, skin.rgb, saturate(skin.a / own.a));
                }
                drawn = lerp(SRGBToLinear(drawn), _Flash.rgb, _Flash.a);
                [branch] if (_Scorch.w > 0.5) drawn = SRGBToLinear(ScorchBody(LinearToSRGB(drawn), floor(from) - _Middle.xy, _Scorch.x, _Scorch.y, _Quad.w, _Scorch.z));
                [branch] if (_Green > 0.0) drawn = SRGBToLinear(GerminateBody(LinearToSRGB(drawn), _Green));
                [branch] if (_Gold.w > 0.5)
                {
                    float2 on = floor(from) - _GoldFrom.xy;
                    drawn = SRGBToLinear(AcornBody(LinearToSRGB(drawn), _Gold.x, on.x * _GoldFrom.z - 0.7 * on.y, _Gold.y));
                }
                // last of all, over the red of a hit too
                [branch] if (_React.w > 0.5)
                    drawn = SRGBToLinear(ReactionBody(LinearToSRGB(drawn), floor(from) - _Middle.xy, _React.xy, _Quad.w, _React.z, _ReactIce, _ReactCrack, _ReactGlass, _ReactCoat, _ReactLight));
                half a = own.a * input.color.a;
                return half4(Lit(input, drawn) * a, a);
            }
            ENDHLSL
        }
    }
}
