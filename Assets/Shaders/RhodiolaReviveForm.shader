// a plant forming out of light as Rhodiola revives it (Tommy, 2027-01-01, GD - Rhodiola Revive Prompt): a copy of its body on a flat
// quad (RhodiolaRevive), worked out for every pixel of its picture (RhodiolaReviveForm in RhodiolaReviveLight.hlsl). its light stays
// bright at night; its own colours are lit as the body is, more and more as the light goes, so at night nothing jumps when the body
// takes over again (Claude's addition)
Shader "GardenDefense/RhodiolaReviveForm"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // across and up in pixels of the picture, 2 more on every side, 1 when it is mirrored, and the seconds since the cast
        [HideInInspector] _Quad("Quad", Vector) = (68,68,0,0)
        // the sheet of its picture, and the picture's own cell in it: its bottom left pixel, and how wide and high it is
        [HideInInspector] _Sheet("Sheet", 2D) = "black" {}
        [HideInInspector] _Cell("Cell", Vector) = (0,0,64,64)
        // where its bottom left pixel is counted from the plant's, for what the plant holds, and how high the plant's picture is
        [HideInInspector] _From("From", Vector) = (0,0,64,0)

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #pragma vertex FormVertex
            #pragma fragment FormFragment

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
                float4 _Cell;
                float4 _From;
            CBUFFER_END

            TEXTURE2D(_Sheet);

            #include "RhodiolaReviveLight.hlsl"

            // a pixel of its picture, and nothing outside its own cell of the sheet
            float4 Picture(int2 at)
            {
                if (at.x < 0 || at.y < 0 || at.x >= (int)_Cell.z || at.y >= (int)_Cell.w) return float4(0.0, 0.0, 0.0, 0.0);
                return LOAD_TEXTURE2D(_Sheet, int2(_Cell.xy) + at);
            }

            // 1 when it is there this many pixels left, right, up or down of here
            float Beside(int2 at, int far)
            {
                float most = max(max(Picture(at + int2(far, 0)).a, Picture(at - int2(far, 0)).a), max(Picture(at + int2(0, far)).a, Picture(at - int2(0, far)).a));
                return most > 0.157 ? 1.0 : 0.0;
            }

            Varyings FormVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 FormFragment(Varyings input) : SV_Target
            {
                int2 shown = int2(floor(input.uv * _Quad.xy)) - 2;
                int2 at = int2(_Quad.z > 0.5 ? (int)_Cell.z - 1 - shown.x : shown.x, shown.y);
                float4 own = Picture(at);
                own.rgb = LinearToSRGB(own.rgb);
                float4 drawn = RhodiolaReviveForm(own, Beside(at, 1), Beside(at, 2), float2(shown) + _From.xy, _From.z, _Quad.w);
                if (drawn.a <= 0.0) discard;
                half3 bright = SRGBToLinear(drawn.rgb) * input.color.rgb;

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(bright, 1, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half3 lit = CombinedShapeLightShared(surfaceData, inputData).rgb;
                // as its light goes (the same as in RhodiolaReviveForm)
                float itself = RvEase((_Quad.w - RV_FORM_WAITS - RV_FORM_GROWS * 0.75) / RV_FORM_STAYS_LIGHT);
                return half4(lerp(bright, lit, itself), drawn.a * input.color.a);
            }
            ENDHLSL
        }
    }
}
