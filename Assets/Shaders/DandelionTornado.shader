// the Dandelion's tornado (Tommy, 2027-01-01, GD - Dandelion Tornado Prompt), all of it particles: one mesh of small squares, and the vertex
// shader works out from a square's number and the time which particle it is and where (DandelionTornado.hlsl, his numbers). every one is
// on the game's pixels. with the blend and the lights of SpriteGlow, for a MeshRenderer (DandelionTornado.cs): its numbers come with the
// renderer, its place too, so what its object is turned or scaled by never reaches it
Shader "GardenDefense/DandelionTornado"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}

        // its particles, as plain numbers
        [NoScaleOffset] _Bits("Bits", 2D) = "black" {}
        // where it stands in the world, in game pixels
        [HideInInspector] _Place("Place", Vector) = (0,0,0,0)
        // which half (-1 the far one, 1 the near one), its seconds, how far it has formed and how far it has gone, 0 to 1
        [HideInInspector] _Turn("Turn", Vector) = (1,0,1,0)
        // the radius it drags insects in from, in game pixels, its size, and which particles and how many of them
        [HideInInspector] _Size("Size", Vector) = (112,1,0,1)
        // white or an element's colour, a screen colour
        [HideInInspector] _Tint("Tint", Vector) = (1,1,1,1)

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

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Place;
                float4 _Turn;
                float4 _Size;
                float4 _Tint;
            CBUFFER_END

            TEXTURE2D(_Bits);

            #include "DandelionTornado.hlsl"

            // a corner: the number of its square in x, and which corner it is in y and z, 0 or 1 across and up
            Varyings LightVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TornadoBitOut b = TornadoBit((int)(input.positionOS.x + 0.5), _Turn.x, _Turn.y, _Turn.z, _Turn.w, _Size.x, _Size.y, _Size.z, _Size.w);
                // nothing to draw: all of its corners in one place
                if (b.solid <= 0.0) return o;
                float2 corner = input.positionOS.yz * b.size;
                o.positionCS = TransformWorldToHClip(float3((_Place.xy + b.corner + corner) / 64.0, _Place.z));
                o.lightingUV = half2(ComputeScreenPos(o.positionCS / o.positionCS.w).xy);
                o.uv = b.cell + corner;
                o.color = half4(1.0, 1.0, 1.0, b.solid);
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
                float4 bit = LOAD_TEXTURE2D(_Bits, int2(floor(input.uv)));
                if (bit.a <= 0.0) discard;
                float4 drawn = TornadoPixel(bit, input.color.a, _Tint.rgb);
                return half4(Lit(input, drawn.rgb), drawn.a);
            }
            ENDHLSL
        }
    }
}
