Shader "PryingEyes/IslandSandFall"
{
    // The sand that pours off the edge of the flying island (Scripts/Deserto/DesertIslandBody.Scenery.cs, FallMesh). The mesh is only the middle line of a stream, each point given twice: this shader draws
    // the two apart, sideways as the camera sees the stream, so that it has a width from anywhere. The grains are noise that runs down (long streaks and a fine glitter), the stream is dense where
    // it leaves the rock and thins out into dust further down, and it takes the light of the sun and the sky, the cloud shadows and the low fog of the desert.
    // uv0: x the side (-1 or 1), y the way down (0..1). uv1: x the width at that point (m), y the metres fallen (shifted for each stream, so that no two run alike).
    Properties
    {
        _Color ("Sabbia (lineare)", Vector) = (0.55, 0.41, 0.25, 1)
        _FogFloor ("Nebbia minima in quota", Range(0, 1)) = 0.45
        _FogMul ("Moltiplicatore della nebbia", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FallVertex
            #pragma fragment FallFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _FogFloor;
                half _FogMul;
            CBUFFER_END

            float4 _DSCloudShadow;      // z: how much the shadow of a cloud darkens what is in the sun, w: how covered the sky is; written by DesertSky

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float2 shape      : TEXCOORD1;
            };

            struct Varyings
            {
                float3 positionWS : TEXCOORD0;
                float3 uv         : TEXCOORD1;      // x: the side, y: the way down, z: the metres fallen
                float width       : TEXCOORD2;
                half fogFactor    : TEXCOORD3;
                float4 positionCS : SV_POSITION;
            };

            float H21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + float2(1, 1)), f.x), f.y);
            }

            float HeightFog(float3 P)
            {
                const float k = 0.015;
                float hc = max(_WorldSpaceCameraPos.y + 2.4, 0.0), hp = max(P.y + 2.4, 0.0);
                float a = exp(-k * hc), b = exp(-k * hp);
                float dh = k * (hp - hc);
                return max(abs(dh) < 0.002 ? a : (a - b) / dh, _FogFloor) * _FogMul;
            }

            half3 CloudShade(float2 p)
            {
                float2 q = (p + float2(0.82, 0.57) * (_Time.y * 5.5)) / 430.0 + 9.3;
                float nn = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { nn += VNoise(q) * a; q = q * 2.03 + 17.1; a *= 0.5; }
                float centre = 0.69 - _DSCloudShadow.w * 0.62;
                float dens = smoothstep(centre - 0.07, centre + 0.07, nn);
                return 1.0 - (_DSCloudShadow.z * dens) * half3(1.0, 0.88, 0.62);
            }

            Varyings FallVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 view = _WorldSpaceCameraPos - p;
                float3 side = cross(float3(0.0, 1.0, 0.0), view);
                side = dot(side, side) > 1e-6 ? normalize(side) : float3(1.0, 0.0, 0.0);
                // the stream sways a little in the wind, more the further it has fallen
                float sway = (VNoise(float2(input.shape.y * 0.07 - _Time.y * 0.35, 3.7)) - 0.5) * input.uv.y * 1.6;
                p += side * (input.uv.x * input.shape.x * 0.5 + sway);
                output.positionWS = p;
                output.uv = float3(input.uv, input.shape.y);
                output.width = input.shape.x;
                output.positionCS = TransformWorldToHClip(p);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 FallFragment(Varyings input) : SV_Target
            {
                float across = input.uv.x, way = input.uv.y, metres = input.uv.z;
                float t = _Time.y;
                // long ropes of grains that run down at different speeds, and a fine glitter
                float ropes = VNoise(float2(across * input.width * 1.7 + metres * 0.05, metres * 0.22 - t * 2.6));
                float finer = VNoise(float2(across * input.width * 5.5 + 11.0, metres * 0.9 - t * 7.5));
                float grains = VNoise(float2(across * input.width * 19.0, metres * 5.5 - t * 31.0));
                float breaks = VNoise(float2(metres * 0.09 - t * 0.8, 5.0));
                float edge = saturate(1.0 - across * across);
                float body = edge * edge * smoothstep(0.18, 0.78, ropes * 0.62 + finer * 0.38) + edge * 0.10;
                body *= 0.72 + 0.56 * grains;
                body *= lerp(1.0, 0.55 + 0.9 * breaks, saturate(way * 2.0));          // it comes in gusts further down
                float fade = smoothstep(0.0, 0.007, way) * (1.0 - smoothstep(0.38, 1.0, way));
                float alpha = saturate(body * fade * lerp(1.25, 0.55, way));
                clip(alpha - 0.004);

                Light sun = GetMainLight();
                float3 up = float3(0.0, 1.0, 0.0);
                half3 lit = SampleSH(up) + sun.color * (0.35 + 0.65 * saturate(sun.direction.y));
                half3 colour = _Color.rgb * (0.82 + 0.36 * finer) * lit;
                colour *= CloudShade(input.positionWS.xz);
                float fog = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                colour = MixFog(colour, fog * HeightFog(input.positionWS));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
