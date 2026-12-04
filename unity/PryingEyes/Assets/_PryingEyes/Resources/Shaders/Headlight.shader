Shader "PryingEyes/Headlight"
{
    // The headlamps of the bikes of the desert (DesertBikeMesh): a glass lens over a chrome reflector. Switched off it has to read as glass and metal, not as a white sticker. Outdoors URP has no
    // reflection probe, so what the lens shows of the sky and of the sand is built from the ambient light of the sky (the trilight ambient, SampleSH): once in the glass (more towards the edge, a
    // Fresnel rise) and once, upside down and darker, in the concave reflector behind it, with the fine upright flutes of an old lamp. The sun's glint and the lamps come from URP's own light.
    // _EmissionColor is the lamp itself, black when it is off: DesertBike writes it.
    Properties
    {
        _BaseColor ("Tint of the reflector", Color) = (0.68, 0.70, 0.73, 1)
        [HDR] _EmissionColor ("The lamp, when lit", Color) = (0, 0, 0, 1)
        _Smooth ("Smoothness of the glass", Range(0, 1)) = 0.93
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LensVertex
            #pragma fragment LensFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                float _Smooth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half fogFactor : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD10;
            #endif
                float4 positionCS : SV_POSITION;
            };

            Varyings LensVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);
                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif
                output.normalWS = normalInput.normalWS;
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif
                output.positionOS = input.positionOS.xyz;
                output.positionWS = vertexInput.positionWS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            // what a mirror sees in a direction, outdoors: the sky above (brighter near the horizon), the sand below
            half3 SkyOrSand(float3 d)
            {
                half3 side = SampleSH(normalize(float3(d.x, 0.001, d.z)));
                if (d.y >= 0) return lerp(side * 1.7, SampleSH(float3(0, 1, 0)) * 1.2, saturate(d.y * 2.5));
                return lerp(side * 0.85, SampleSH(float3(0, -1, 0)) * 0.85, saturate(-d.y * 3.0));
            }

            half4 LensFragment(Varyings input) : SV_Target
            {
                float3 P = input.positionWS;
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(P);
                float ndv = saturate(dot(N, V));

                InputData inputData = (InputData)0;
                inputData.positionWS = P;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS,
                                              input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                // under a roof (or in any shadow) the lens shows less of the sky
                float open = lerp(0.55, 1.0, GetMainLight(inputData.shadowCoord).shadowAttenuation);

                // the flutes of the glass: upright ridges one every 11 mm, faded out where they would be thinner than the pixels
                float x = input.positionOS.x;
                float flute = sin(x * 571.0) * saturate(1.0 - fwidth(x) / 0.004);
                float3 Nf = normalize(N + TransformObjectToWorldDir(float3(1, 0, 0)) * flute * 0.20);

                // the reflector behind the glass is concave: it shows the world upside down, and darker where one looks straight into it
                float3 inside = reflect(-V, Nf);
                inside.y = -inside.y;
                half3 bowl = SkyOrSand(inside) * _BaseColor.rgb * lerp(0.52, 1.05, saturate((1.0 - ndv) * 2.2)) * (1.0 + 0.22 * flute);
                // the glass in front of it: what it reflects grows towards the edge
                half3 glass = SkyOrSand(reflect(-V, N)) * (0.09 + 0.91 * pow(1.0 - ndv, 5.0));
                // the lamp, when it is lit: hottest in the middle
                half3 lamp = _EmissionColor.rgb * (0.3 + 0.7 * ndv * ndv * ndv) * (1.0 + 0.18 * flute);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _BaseColor.rgb * 0.06;
                surfaceData.alpha = 1;
                surfaceData.smoothness = _Smooth;
                surfaceData.occlusion = 1;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = (bowl + glass) * open + lamp;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        // shadows and depth: the same as the Lit shader of the pipeline
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
