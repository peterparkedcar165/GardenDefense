// a body's reflection in the water (WaterReflections; Tommy, 2026-12-27, GD - Water Reflections Prompt): its sprite upside down
// under the line its feet stand on. half see through and partly the water's own colour, weaker in four even steps further down,
// lit by the light that falls on the body itself, and only where the water marked itself as flat (WaterSurface, stencil bit 64)
// and lies as high as the ground the body stands on
Shader "GardenDefense/WaterReflection"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _LineY("Mirror Line", Float) = 0
        _FadePixels("Fade Length", Float) = 66
        _AlphaCut("Least Alpha", Range(0, 1)) = 0
        _Ground("Height Of The Ground It Stands On, One Up", Float) = 1
        _TintColor("Tint Color", Color) = (1, 1, 1, 1)
        _TintAmount("Tint Strength", Range(0, 1)) = 0
        _TintLift("Tint On Black", Range(0, 0.1)) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        // what goes out already holds its strength (OverWater)
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 0
                Comp Equal
            }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex MirrorVertex
            #pragma fragment MirrorFragment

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
                // where the light on the body itself is read, and where in the world this lies
                float4 body        : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "SpriteTint.hlsl"
            #include "WaterMix.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _TintColor;
                half _TintAmount;
                half _TintLift;
                half _AlphaCut;
                float _LineY;
                float _FadePixels;
                float _Ground;
            CBUFFER_END

            // set for all reflections by WaterReflections: how strong they are and how much of the water's colour is in them, and
            // the four steps of the fade
            half4 _WaterMirror;
            half4 _WaterMirrorSteps;
            // how high the water lies, a pixel for each tile (its ground's height, one up), and the corner of the map's first tile
            TEXTURE2D(_WaterGround);
            float4 _WaterCorner;

            Varyings MirrorVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                // the body is as far over the line as this is under it
                float3 world = TransformObjectToWorld(input.positionOS);
                float4 upright = TransformWorldToHClip(float3(world.x, 2 * _LineY - world.y, world.z));
                o.body = float4(ComputeScreenPos(upright / upright.w).xy, world.xy);
                return o;
            }

            half4 MirrorFragment(Varyings input) : SV_Target
            {
                float ground = LOAD_TEXTURE2D(_WaterGround, int2(floor(input.body.zw - _WaterCorner.xy))).r * 255;
                clip(0.5 - abs(ground - _Ground));
                half4 drawn = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 own = input.color * drawn;
                // an obstacle's own shadow is drawn into its sprite, see through: it isn't reflected
                clip(min(drawn.a - _AlphaCut, own.a - 0.002));
                own.rgb = SpriteTinted(own.rgb, _TintColor.rgb, _TintAmount, _TintLift);

                // how many whole pixels of the map under the line, and which of the four steps that is
                float row = floor((_LineY - input.body.w) * 64) + 0.5;
                int part = (int)clamp(row * 4 / _FadePixels, 0, 3);
                half strength = _WaterMirror.x * _WaterMirrorSteps[part] * own.a;

                half3 water = WaterLit(_WaterMain.rgb, input.lightingUV);
                half3 body = WaterLit(own.rgb, input.body.xy);
                return OverWater(water, lerp(LinearToSRGB(body), LinearToSRGB(water), _WaterMirror.y), strength);
            }
            ENDHLSL
        }
    }
}
