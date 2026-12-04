Shader "PryingEyes/PistaDash"
{
    Properties
    {
        _DashReading ("Speed in km/h, gear", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DashReading;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float Rectangle(float2 p, float2 center, float2 halfExtent, float aa)
            {
                float2 d = abs(p - center) - halfExtent;
                return 1.0 - smoothstep(-aa, aa, max(d.x, d.y));
            }

            static const uint DigitSegments[10] = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
            static const float2 SegmentCenters[7] = {
                float2(0, 0.44), float2(0.39, 0.24), float2(0.39, -0.24), float2(0, -0.44),
                float2(-0.39, -0.24), float2(-0.39, 0.24), float2(0, 0)
            };

            float Digit(float2 uv, float2 center, float2 size, uint mask, float pixel)
            {
                float2 p = (uv - center) / size;
                float aa = max(pixel / size.x, 0.015);
                float ink = 0;
                [unroll] for (uint i = 0; i < 7; i++)
                {
                    float2 extent = (i == 0 || i == 3 || i == 6) ? float2(0.32, 0.042) : float2(0.05, 0.17);
                    ink = max(ink, Rectangle(p, SegmentCenters[i], extent, aa) * float((mask >> i) & 1u));
                }
                return ink;
            }

            // Three-by-five dot matrix for KM/H and GEAR. Bits run from the top left.
            static const uint Legend[8] = { 23469, 24557, 4772, 23533, 14699, 31143, 11245, 27565 };

            float Label(float2 uv, float2 origin, float cell, uint offset, float pixel)
            {
                float2 grid = (uv - origin) / float2(cell, cell * 1.5);
                if (any(grid < 0) || grid.x >= 15 || grid.y >= 5) return 0;
                uint x = (uint)grid.x, y = (uint)grid.y;
                if ((x & 3u) == 3u) return 0;
                uint bit = y * 3u + 2u - (x & 3u);
                float dotInk = Rectangle(frac(grid), float2(0.5, 0.5), float2(0.43, 0.43), 0.10);
                return float((Legend[offset + x / 4u] >> bit) & 1u) * dotInk * (1.0 - smoothstep(cell * 0.5, cell, pixel));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 footprint = fwidth(uv);
                float pixel = max(footprint.x, footprint.y);
                uint speed = (uint)_DashReading.x;
                uint gear = (uint)_DashReading.y;
                float ink = Digit(uv, float2(0.574, 0.59), float2(0.161, 0.49), DigitSegments[speed % 10], pixel);
                if (speed >= 10)
                    ink = max(ink, Digit(uv, float2(0.390, 0.59), float2(0.161, 0.49), DigitSegments[(speed / 10) % 10], pixel));
                if (speed >= 100)
                    ink = max(ink, Digit(uv, float2(0.206, 0.59), float2(0.161, 0.49), DigitSegments[speed / 100], pixel));
                // A lower-case n fits on a seven-segment display.
                ink = max(ink, Digit(uv, float2(0.827, 0.59), float2(0.112, 0.36), gear == 0 ? 84u : DigitSegments[gear], pixel) * 0.83);
                ink = max(ink, Label(uv, float2(0.446, 0.13), 0.0105, 0, pixel) * 0.65);
                ink = max(ink, Label(uv, float2(0.751, 0.13), 0.0105, 4, pixel) * 0.65);

                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndv = saturate(dot(n, v));
                half fresnel = 0.035h + 0.21h * Pow4(1.0h - ndv);
                half3 reflected = GlossyEnvironmentReflection(reflect(-v, n), input.positionWS, 0.20h, 1.0h,
                    GetNormalizedScreenSpaceUV(input.positionCS));
                half contrast = smoothstep(0.02h, 0.42h, ndv);
                half3 color = half3(0.031h, 0.047h, 0.040h) + half3(0.34h, 0.50h, 0.40h) * ink * contrast + reflected * fresnel;
                return half4(MixFog(color, input.fog), 1.0h);
            }
            ENDHLSL
        }
    }
}
