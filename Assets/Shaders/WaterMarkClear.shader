// takes the water's mark (stencil bit 64, WaterSurface) off again once everything that shows in the water is drawn: Unity's sprite
// masks, drawn later, read all the bits (the Aloe Vera's puddles over the pots). draws nothing itself
Shader "GardenDefense/WaterMarkClear"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        ColorMask 0
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Zero
            }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex ClearVertex
            #pragma fragment ClearFragment

            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS   : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            float4 ClearVertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS);
            }

            half4 ClearFragment() : SV_Target
            {
                return half4(0, 0, 0, 0);
            }
            ENDHLSL
        }
    }
}
