// the thin line round every plant and insect (FriendFoeOutlines; Tommy, 2026-12-27, GD - Friend and Foe Outlines Prompt: "should
// all my plants have a sort of mini outline to show the player that they are friendly, and the insects have a red outline?").
// drawn on a square a little bigger than the body's frame, a hair behind the body. it finds the line itself, at every pixel of the
// screen: one that isn't body and has body next to it, left, right, over or under it. so it is as wide round every body, whatever
// the size of its art, and always whole pixels of the screen, with no blur and none left out. only what is nearly solid counts as
// body, so a shadow drawn into the art gets no line. one flat colour, lit like the body
Shader "GardenDefense/FriendFoeOutline"
{
    Properties
    {
        _MainTex("Square", 2D) = "white" {}
        _BodyTex("Body", 2D) = "black" {}
        _Frame("Its Frame In There", Vector) = (0, 0, 1, 1)
        _Quad("The Square's Lower Left And Upper Right Corner In There", Vector) = (0, 0, 1, 1)
        _BodyAlpha("Least Alpha Of A Body", Range(0, 1)) = 0.78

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

            #pragma vertex LineVertex
            #pragma fragment LineFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            // the editor would draw plain cyan squares while it compiles
            #pragma editor_sync_compilation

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
                float4 _Frame;
                float4 _Quad;
                float4 _BodyTex_TexelSize;
                float _BodyAlpha;
            CBUFFER_END

            // the body's own sheet, or a painted one's mask (OutlineMask)
            TEXTURE2D(_BodyTex);
            SAMPLER(sampler_BodyTex);

            // set for all lines by FriendFoeOutlines: how many pixels of the screen they are wide, and 1 when that is more than one
            // of the map's, which has corners to round
            float4 _OutlineLine;

            Varyings LineVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.uv = lerp(_Quad.xy, _Quad.zw, input.uv);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            // 1 where the body is drawn. next to its frame in the sheet lies another one, whose first pixel isn't read at the very edge
            float Body(float2 uv)
            {
                float2 inside = step(_Frame.xy, uv) * step(uv, _Frame.zw), edge = _BodyTex_TexelSize.xy * 0.002;
                float alpha = SAMPLE_TEXTURE2D_LOD(_BodyTex, sampler_BodyTex, clamp(uv, _Frame.xy + edge, _Frame.zw - edge), 0).a;
                return inside.x * inside.y * step(_BodyAlpha, alpha);
            }

            // the same at four places round one
            float4 BodyRound(float2 uv, float2 one, float2 other)
            {
                return float4(Body(uv + one), Body(uv - one), Body(uv + other), Body(uv - other));
            }

            // a graphics card places the corners of what it draws on 256ths of a pixel, so the body and this square can be that far
            // apart: enough for an edge of the body to lie a whole pixel off, and its line under the body or beside a gap
            #define HAIR 0.004

            half4 LineFragment(Varyings input) : SV_Target
            {
                // a pixel of the screen to the side, and one up
                float2 side = ddx(input.uv), up = ddy(input.uv);
                int wide = (int)clamp(_OutlineLine.x, 1, 16);
                float near = 0;
                [loop] for (int i = 1; i < wide; i++) near += dot(BodyRound(input.uv, side * i, up * i), 1);
                // the furthest ones a hair to both sides
                float2 hair = (side + up) * HAIR;
                near += dot(BodyRound(input.uv + hair, side * wide, up * wide), 1);
                near += dot(BodyRound(input.uv - hair, side * wide, up * wide), 1);
                if (_OutlineLine.y > 0.5)
                {
                    [loop] for (int j = 1; j <= wide; j++) near += dot(BodyRound(input.uv, (side + up) * (j * 0.7071), (side - up) * (j * 0.7071)), 1);
                }
                // next to the body, and one pixel in under its edge
                float shown = Body(input.uv) > 0.5 ? 4 - dot(BodyRound(input.uv, side, up), 1) : near;
                clip(shown - 0.5);

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(input.color.rgb, input.color.a, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }
    }
}
