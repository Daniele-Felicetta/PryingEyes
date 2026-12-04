Shader "PryingEyes/PistaPaint"
{
    // The paint, the leathers and the helmet of the bikes and riders of the track mode: URP's own light (sun and shadows, ambient, reflections, fog) through UniversalFragmentPBR with its CLEAR COAT
    // switched on (a glossy layer over the base one: the paint of a bike, the lacquer of a helmet, the sheen of a leather suit), and the livery DRAWN HERE from where the pixel is on the part, because the
    // bodies are lofted by code and have no texture coordinates to paint on.
    //
    // Which part a mesh is, is in the red channel of its vertex colour (PistaBikeMesh tags every mesh): 0 the paint of the bike, 1 its accent paint, 2 the torso of the suit, 3 the hump and shoulders,
    // 4 a leg, 5 a knee slider, 6 an upper arm, 7 a forearm, 8 the helmet. The tubes (legs and arms) also carry their own coordinates: uv.x round the tube, uv.y along it. The rest is the position of the
    // pixel in the frame of the part, which is a metre of bike, hip or head.
    //   _Pattern, for the bike: 0 two stripes along the top, 1 a two-tone split, 2 a diagonal flash on the sides, 3 a roundel, 4 a nose and a tail cap, 5 plain.
    //   For the suit: 0 plain with seams, 1 stripes down the back and the legs, 2 bands over the shoulders and the arms, 3 stripes across the chest and the thighs, then the same again.
    //   For the helmet: 0 a stripe on the crown, 1 two thin stripes and a chin bar, 2 a band along the side, 3 a ring round the crown, then plain.
    // The models drawn in Blender (modelli/moto: Resources/Moto/*.fbx) have no vertex tags: the part is the material's own (_Part, from the name of the material in the FBX), and the baked occlusion of every
    // vertex is in the green of its colour (_AO = 1; the file writes the same value in the three channels, and the meshes drawn by code, which tag the red, keep the green at 1). The new rider: 20 the torso (the frame of the hips), 21 the hump, 22 a thigh, 23 a shin, 24 an upper arm, 25 a forearm (their uv.x runs round them, uv.y along
    // each part), 26 a knee slider, 27 the leather of a glove or a boot. The helmet keeps 8 (the frame of the head).
    // Part 30 is a plain part of a bike, with optional surface detail and no clear coat
    // (PistaTex.Plain); it is here, and not in the Lit shader, so that the baked occlusion of the model (_AO = 1) darkens the ambient light and the reflections in every crease of the bike.
    // Part 31 adds the circular swept finish in the brake track between _R0 and _R1 metres from the axle.
    // The ground contact deformation is shared by the forward, shadow and depth passes.
    Properties
    {
        _BaseColor ("Colour", Color) = (0.70, 0.10, 0.10, 1)
        _AccentColor ("Accent colour", Color) = (0.95, 0.95, 0.94, 1)
        _Pattern ("Pattern (see above)", Float) = 5
        _Coat ("Clear coat: 0 matt .. 1 gloss", Float) = 1
        _Flake ("Metallic flake: 0 solid .. 1 full", Float) = 0
        _Smooth ("Smoothness of the base layer", Float) = 0.5
        _Metal ("Metallic of a plain part (30) or a disc (31)", Float) = 0
        _R0 ("Inner radius of a drilled disc (31)", Float) = 0.1
        _R1 ("Outer radius of a drilled disc (31)", Float) = 0.16
        _Part ("Part of the livery when the mesh has no tag (-1: read the vertex colour)", Float) = -1
        _AO ("1: vertex green is baked occlusion", Float) = 0
        _Fairing ("1: lower fairing receives the accent paint", Float) = 0
        [NoScaleOffset] _DetailMap ("Linear surface scan", 2D) = "gray" {}
        _DetailScale ("Surface scan repeats per metre", Float) = 0
        _DetailRelief ("Surface scan relief in metres", Float) = 0
        [NoScaleOffset] _SidewallGrain ("Moulded rubber surface scan", 2D) = "gray" {}
        [NoScaleOffset] _SidewallMarks ("Front (red) and rear (green) tyre embossing", 2D) = "black" {}
        [NoScaleOffset] _ChainPath ("Chain centres in the swingarm frame", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        HLSLINCLUDE
        // Per tyre submesh, set after posing the wheel. The plane is expressed in
        // the spinning mesh's frame so the flat spot stays fixed against the road.
        float4 _TyreContactPlane;
        float _TyreContactTravel;
        float4 _BrakeHoseTravel;
        Texture2D<float4> _ChainPath;
        SamplerState sampler_ChainPath;
        float4 _ChainMotion;

        float2 ChainCentre(float travel)
        {
            return _ChainPath.SampleLevel(sampler_ChainPath, float2(travel, 0.5), 0).rg;
        }

        float2 RotateLink(float2 v, float cosine, float sine)
        {
            return float2(v.x * cosine - v.y * sine, v.x * sine + v.y * cosine);
        }

        void MoveChainLink(inout float3 position, inout float3 normalOS, float2 uv)
        {
            if (_ChainMotion.x == 0.0 || _ChainMotion.y == 0.0) return;
            float2 rest = ChainCentre(uv.x);
            float2 next = ChainCentre(uv.x + _ChainMotion.x);
            if (uv.y > 0.5)
            {
                float2 restEnd = ChainCentre(uv.x + _ChainMotion.y);
                float2 nextEnd = ChainCentre(uv.x + _ChainMotion.x + _ChainMotion.y);
                float2 from = normalize(restEnd - rest);
                float2 to = normalize(nextEnd - next);
                float cosine = dot(from, to);
                float sine = from.x * to.y - from.y * to.x;
                position.yz = (next + nextEnd) * 0.5 + RotateLink(position.yz - (rest + restEnd) * 0.5, cosine, sine);
                normalOS.yz = RotateLink(normalOS.yz, cosine, sine);
            }
            else
                position.yz += next - rest;
        }

        float ContactDistance(float3 position)
        {
            return dot(position, _TyreContactPlane.xyz) + _TyreContactPlane.w;
        }

        float3 BikePosition(float3 position, float2 uv)
        {
            float lift = clamp(-ContactDistance(position), 0.0, _TyreContactTravel);
            float3 grounded = position + lift * _TyreContactPlane.xyz;
            if (_BrakeHoseTravel.w == 0.0) return grounded;
            float t = saturate(uv.x);
            float follow = 1.0 - t * t * (3.0 - 2.0 * t);
            float bow = 4.0 * t * (1.0 - t);
            float3 flex = follow * _BrakeHoseTravel.xyz;
            flex.x += sign(position.x) * bow * bow * _BrakeHoseTravel.w;
            return grounded + flex;
        }

        float3 ContactNormal(float3 position, float3 normalOS)
        {
            if (_TyreContactTravel <= 0.0) return normalOS;
            float ground = 1.0 - smoothstep(-0.002, 0.003, ContactDistance(position));
            return normalize(lerp(normalOS, -_TyreContactPlane.xyz, ground));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PaintVertex
            #pragma fragment PaintFragment
            #define _CLEARCOAT 1

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);
            TEXTURE2D(_SidewallGrain);
            SAMPLER(sampler_SidewallGrain);
            TEXTURE2D(_SidewallMarks);
            SAMPLER(sampler_SidewallMarks);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AccentColor;
                float _Pattern;
                float _Coat;
                float _Flake;
                float _Smooth;
                float _Metal;
                float _R0;
                float _R1;
                float _Part;
                float _AO;
                float _Fairing;
                float _DetailScale;
                float _DetailRelief;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float3 positionOffsetWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 posOS      : TEXCOORD3;
                float3 nrmOS      : TEXCOORD4;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half fogFactor : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                float4 tagUV      : TEXCOORD7;      // x: the part (vertex colour red), y: the baked occlusion (vertex colour green), zw: the coordinates of a tube
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD10;
            #endif
                float4 positionCS : SV_POSITION;
            };

            Varyings PaintVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionOS = BikePosition(input.positionOS.xyz, input.uv);
                float3 normalOS = ContactNormal(input.positionOS.xyz, input.normalOS);
                MoveChainLink(positionOS, normalOS, input.uv);
                VertexPositionInputs vertexInput = GetVertexPositionInputs(positionOS);
                VertexNormalInputs normalInput = GetVertexNormalInputs(normalOS);
                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif
                output.normalWS = normalInput.normalWS;
                output.posOS = input.positionOS.xyz;
                output.nrmOS = input.normalOS;
                output.tagUV = float4(input.color.r, input.color.g, input.uv);
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif
                // Keep the offset from the object origin so that neighbouring
                // pixels retain their separation far from the world origin.
                output.positionOffsetWS = mul((float3x3)GetObjectToWorldMatrix(), positionOS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            float H31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 H33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float VNoise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(H31(i), H31(i + float3(1, 0, 0)), f.x), lerp(H31(i + float3(0, 1, 0)), H31(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(H31(i + float3(0, 0, 1)), H31(i + float3(1, 0, 1)), f.x), lerp(H31(i + float3(0, 1, 1)), H31(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            // 1 inside a band of half width 'hw' round d = 0, and 0 outside it, with an edge as soft as one pixel ('aa': how far the position moves for one pixel)
            float Band(float d, float hw, float aa)
            {
                return saturate((hw - abs(d)) / aa + 0.5);
            }

            // 1 where d > 0, 0 where d < 0, soft over one pixel
            float Side(float d, float aa)
            {
                return saturate(d / aa + 0.5);
            }

            // The normal bent by a height field (Mikkelsen's bump mapping of an unparametrised surface): no tangents needed
            float3 BumpNormal(float3 N, float3 positionOffsetWS, float height)
            {
                float3 dpdx = ddx(positionOffsetWS), dpdy = ddy(positionOffsetWS);
                float dhdx = ddx(height), dhdy = ddy(height);
                float3 r1 = cross(dpdy, N);
                float3 r2 = cross(N, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (dhdx * r1 + dhdy * r2);
                float3 v = abs(det) * N - grad;
                float l = length(v);
                return l > 1e-12 ? v / l : N;
            }

            float SurfaceScan(float3 position, float3 normal)
            {
                float3 p = position * _DetailScale;
                float3 weights = abs(normal);
                weights *= weights;
                weights *= weights;
                weights /= dot(weights, float3(1, 1, 1));
                float3 scan = float3(SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy).r,
                                     SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zx).r,
                                     SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy).r);
                return dot(scan, weights) - 0.5;
            }

            void PaintFragment(Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 P = input.positionOffsetWS + TransformObjectToWorld(float3(0, 0, 0));
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(P);
                float3 O = input.posOS;
                float3 NO = normalize(input.nrmOS);
                float2 tuv = input.tagUV.zw;
                int part = (int)(input.tagUV.x * 255.0 + 0.5);
                float ao = 1.0;
                if (_Part >= 0.0) { part = (int)(_Part + 0.5); ao = lerp(1.0, input.tagUV.y, saturate(_AO)); }      // an imported model: the part is the material's, the green of the colour is occlusion (the meshes drawn by code tag the red and keep the green at 1)
                else if (part > 9) part = 1;                                                    // a mesh nobody tagged (no vertex colour reads 255): plain paint
                int pat = (int)(_Pattern + 0.5);
                // how far the position on the part moves for one pixel: the width of the soft edge of a line (derivatives are taken here, outside every branch)
                float3 fw3 = fwidth(O);
                float aa = max(fw3.x, max(fw3.y, fw3.z)) + 1e-5;
                float aau = fwidth(tuv.x) + 1e-4, aav = fwidth(tuv.y) + 1e-4;

                bool isPaint = part <= 1;
                bool isLeather = (part >= 2 && part <= 7 && part != 5) || (part >= 20 && part <= 25) || part == 27;
                bool moulded = part == 35;
                bool isRubber = part == 9 || moulded;

                // ---- the fine relief: the orange peel of the lacquer, the grain of the leather, the pores of the rubber. It fades out when its wavelength gets down to a pixel (far away, or a small picture), where it would only shimmer
                float freq = isLeather ? 230.0 : (isPaint ? 125.0 : (isRubber ? 150.0 : 60.0));
                float relief = saturate(1.0 - aa * freq);
                float hh = VNoise3(O * freq) * 0.65 + VNoise3(O * freq * 2.3 + 7.1) * 0.35;
                float amp = (part >= 30 ? 0.0 : (isLeather ? 0.0008 : (isPaint ? 0.000085 : (isRubber ? 0.0004 : 0.00018)))) * relief;
                float scan = 0.0;
                if (_DetailScale > 0.0)
                    scan = part == 34 ? SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, tuv * _DetailScale).r - 0.5
                                      : SurfaceScan(O, NO);

                // Wrap the alternating shoulder grooves around the axle. Fade before subpixel grooves alias at speed.
                float tread = 0.0;
                float sidewall = 0.0;
                float tyreStamp = 0.0;
                float scanRelief = scan * _DetailRelief;
                if (isRubber)
                {
                    float radius = length(O.yz);
                    float turn = atan2(O.z, O.y) * 0.15915494;
                    float x = abs(O.x);
                    float shoulder = smoothstep(0.010, 0.025, x) * smoothstep(0.268, 0.302, radius);
                    float angle = turn * 20.0 + step(0.0, O.x) * 0.5;
                    float groove = (frac(angle - x * (13.0 + x * 65.0)) - 0.5) * 0.095;
                    tread = moulded ? saturate(tuv.x) : Band(groove, 0.0025, aa) * shoulder * (1.0 - smoothstep(0.003, 0.012, aa));
                    float side = smoothstep(0.44, 0.85, abs(NO.x));
                    if (moulded)
                    {
                        float shoulderFalloff = 1.0 - smoothstep(0.271, 0.293, radius);
                        float sideGrain = SAMPLE_TEXTURE2D(_SidewallGrain, sampler_SidewallGrain, O.yz / 0.09).r - 0.5;
                        scanRelief = lerp(scanRelief, sideGrain * 0.00046, side * shoulderFalloff);
                        float2 face = float2(O.z * (O.x < 0.0 ? -1.0 : 1.0), O.y);
                        float2 stamps = SAMPLE_TEXTURE2D(_SidewallMarks, sampler_SidewallMarks, face / 0.62 + 0.5).rg;
                        tyreStamp = lerp(stamps.r, stamps.g, step(0.068, x)) * side
                                  * (1.0 - smoothstep(0.0015, 0.005, aa));
                        sidewall = side * (Band(radius - 0.233, 0.0007, aa) + Band(radius - 0.274, 0.0005, aa));
                    }
                    else
                        sidewall = side * (Band(radius - 0.251, 0.0007, aa) + Band(radius - 0.255, 0.0005, aa));
                }
                float3 Nb = BumpNormal(N, input.positionOffsetWS, hh * amp + scanRelief - (moulded ? 0.0 : tread * 0.0008)
                                       + sidewall * 0.00025 + tyreStamp * 0.00050);

                float3 baseC = _BaseColor.rgb;
                float3 accC = _AccentColor.rgb;
                float acc = 0.0;            // how much of the accent colour is on this pixel
                float dark = 0.0;           // seams and gaps: how much darker it is
                float coat = _Coat;
                float smo = _Smooth;
                float coatSmo = isPaint ? 0.85 : 0.91;
                float metal = 0.0;
                float flake = 0.0;

                if (part <= 1)
                {
                    // ---- the bike: x to the right, y up, z forward, in metres of bike (the fairing runs from z = -0.03 to 0.86, the tank from 0.44 to -0.22, the tail from -0.46 to -0.96)
                    if (part == 0)
                    {
                        float top = smoothstep(0.10, 0.50, NO.y);
                        float side = smoothstep(0.35, 0.65, abs(NO.x));
                        float ax = abs(O.x);
                        if (pat == 0) acc = Band(ax - 0.055, 0.020, aa) * top;
                        else if (pat == 1) acc = Side(0.735 + 0.12 * saturate(O.z / 0.8) - O.y, aa) * smoothstep(-0.02, 0.05, O.z);
                        else if (pat == 2)
                        {
                            float d = (O.y - 0.74) - 0.45 * (O.z - 0.32);
                            acc = saturate(Band(d, 0.045, aa) + Band(d - 0.12, 0.012, aa)) * side * step(-0.05, O.z);
                        }
                        else if (pat == 3)
                        {
                            float r = length(float2(O.y - 0.74, O.z - 0.34));
                            float r2 = length(float2(O.y - 0.90, O.z + 0.72));
                            acc = max(Side(0.10 - r, aa), Side(0.055 - r2, aa)) * side;
                            acc *= 1.0 - 0.85 * Band(r - 0.075, 0.006, aa) * step(r, 0.12);
                        }
                        else if (pat == 4)
                        {
                            acc = max(Side(O.z - 0.62, aa), Side(-0.80 - O.z, aa));
                            acc = max(acc, max(Band(O.z - 0.55, 0.008, aa), Band(O.z + 0.74, 0.008, aa)));
                        }
                        if (_Fairing > 0.0)
                        {
                            // Two-tone lower fairing, following the joint from the belly to the nose.
                            // Piecewise linear sections match LOWER_SEAM in modelli/moto/bike.py.
                            float joint = 0.477
                                + 0.018 * saturate((O.z - 0.066) / 0.094)
                                + 0.040 * saturate((O.z - 0.160) / 0.140)
                                + 0.065 * saturate((O.z - 0.300) / 0.120)
                                + 0.062 * saturate((O.z - 0.420) / 0.100)
                                + 0.028 * saturate((O.z - 0.520) / 0.080)
                                + 0.043 * saturate((O.z - 0.600) / 0.130)
                                + 0.028 * saturate((O.z - 0.730) / 0.089);
                            float lower = Side(joint - O.y, aa) * smoothstep(-0.25, -0.15, O.z);
                            acc = lerp(acc, 0.88, lower);
                        }
                        // the joints between the panels of the bike drawn by code: the nose cone, the lower edge of the fairing, the tail (the bike of the model has its own shapes)
                        if (_Part < 0.0)
                        {
                            dark = Band(O.z - 0.60, 0.0035, aa) * smoothstep(0.30, 0.55, O.y);
                            dark = max(dark, Band(O.y - 0.70, 0.0035, aa) * smoothstep(0.02, 0.12, O.z) * (1.0 - smoothstep(0.52, 0.60, O.z)));
                            dark = max(dark, Band(O.z + 0.62, 0.003, aa) * step(O.z, -0.30));
                        }
                        // Broad reflections retain the base metal when individual pigment grains cannot be resolved.
                        const float grainsPerMetre = 1150.0;
                        float3 fr = H33(floor(O * grainsPerMetre));
                        float resolved = 1.0 - smoothstep(0.20, 0.78, aa * grainsPerMetre);
                        flake = step(0.90, fr.x) * _Flake * resolved * 0.24;
                        float3 fn = normalize(fr - 0.5 + 1e-4);
                        Nb = normalize(Nb + (fn - dot(fn, Nb) * Nb) * flake * 0.35);
                        metal = _Flake * 0.45;
                    }
                    else
                    {
                        metal = _Flake * 0.30;
                    }
                }
                else if (part == 2)
                {
                    // ---- the torso of the suit: the hip frame with the chest leaning forward (t runs from the hip, 0, up the back to the neck, 0.45)
                    float t = dot(O, float3(0.0, 0.616, 0.788));
                    float back = smoothstep(0.10, 0.60, NO.y);
                    float ax = abs(O.x);
                    if (pat == 1) acc = Band(ax - 0.045, 0.016, aa) * back;
                    else if (pat == 2) acc = Band(t - 0.31, 0.022, aa);
                    else if (pat == 3) acc = saturate(Band(t - 0.20, 0.014, aa) + Band(t - 0.245, 0.014, aa)) * (1.0 - back * 0.4);
                    else if (pat == 4) acc = Band(ax - 0.10, 0.012, aa) * back;
                    dark = Band(t - 0.10, 0.003, aa);
                    dark = max(dark, Band(ax - 0.115, 0.003, aa) * back);
                    smo = _Smooth;
                }
                else if (part == 3)
                {
                    // ---- the hump and the shoulders
                    float top = smoothstep(0.0, 0.5, NO.y);
                    if (pat == 1) acc = Band(abs(O.x) - 0.03, 0.010, aa) * top;
                    dark = Band(abs(O.x) - 0.075, 0.003, aa) * top;
                }
                else if (part == 4)
                {
                    // ---- a leg: the thigh and the shin are tubes, uv.x runs round them and uv.y along them
                    float shin = step(O.y, -0.17);
                    dark = Band(tuv.x - 0.5, 0.012, aau);
                    if (pat == 1) acc = Band(tuv.x - 0.25, 0.045, aau);
                    else if (pat == 2) acc = Band(tuv.y - 0.55, 0.06, aav) * shin;
                    else if (pat == 3) acc = Band(tuv.y - 0.40, 0.05, aav) * (1.0 - shin);
                    else if (pat == 4) acc = Band(tuv.x - 0.75, 0.03, aau);
                }
                else if (isRubber)
                {
                    dark = (moulded ? 0.45 : 0.77) * tread;
                    acc = (moulded ? 0.0 : 0.08) * sidewall;
                    baseC *= (0.92 + 0.16 * hh) * (1.0 + tyreStamp * 0.14);
                    float wear = moulded ? 1.0 - smoothstep(0.15, 0.55, tuv.y) : sidewall;
                    smo = lerp(0.21, 0.33, wear) + tyreStamp * 0.08;
                    coat = 0.0;
                }
                else if (part >= 30 && part <= 34)
                {
                    // ---- a plain part of a model: the colour, the smoothness and the metal of the material, with the occlusion baked in its vertices (above)
                    metal = _Metal;
                    smo = _Smooth;
                    coat = 0.0;
                    if (part == 31)
                    {
                        // Map the horizontal grinding marks into concentric lines around the wheel axle.
                        float band = max(_R1 - _R0, 1e-4);
                        float rr = length(O.yz);
                        float t = (rr - _R0) / band;
                        float wear = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, float2(0.5, saturate(t))).r;
                        float track = smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.88, 1.0, t));
                        smo = lerp(smo, lerp(0.35, 0.51, wear), track);
                        baseC *= lerp(1.0, lerp(0.72, 0.96, wear), track);
                    }
                    else if (part == 32)
                    {
                        // Heat tint follows the drop from the exhaust ports and fades into the under-engine collector.
                        float travel = (0.63 - O.y + max(0.0, 0.17 - O.z) * 0.27) * 2.45;
                        float3 oxide = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, float2(saturate(travel), 0.5)).rgb;
                        baseC = lerp(baseC, oxide, 0.66);
                    }
                    else if (part >= 33)
                    {
                        // The dyed fibres carry most of the colour; the satin resin is a separate lobe.
                        baseC *= 1.0 + scan * 0.42;
                        coat = 0.60;
                        coatSmo = 0.70;
                    }
                }
                else if (part == 5)
                {
                    // ---- a knee slider: a worn puck of plastic, scuffed where it has been dragged
                    // (grey whatever the colours of the suit: mixed with a red accent it came out a dull mauve)
                    float s = VNoise3(O * 260.0) * 0.55 + VNoise3(O * 620.0) * 0.45;
                    float streak = smoothstep(0.62, 0.80, VNoise3(float3(O.x * 90.0, O.y * 700.0, O.z * 90.0)));        // fine streaks where it has been dragged (a coarse noise looked like a ball of felt)
                    baseC = lerp(float3(0.46, 0.46, 0.48), accC, 0.10) * (0.84 + 0.26 * s) * (1.0 - 0.25 * streak);
                    smo = 0.40;
                    coat = 0.0;
                }
                else if (part == 6)
                {
                    // ---- an upper arm
                    dark = Band(tuv.x - 0.5, 0.012, aau);
                    if (pat == 2) acc = Band(tuv.y - 0.72, 0.07, aav);
                    else if (pat == 1) acc = Band(tuv.x - 0.25, 0.045, aau);
                    else if (pat == 3) acc = Band(tuv.y - 0.50, 0.05, aav);
                }
                else if (part == 7)
                {
                    // ---- a forearm: the cuff of the glove at the wrist
                    dark = Band(tuv.x - 0.5, 0.012, aau);
                    acc = Side(tuv.y - 0.88, aav) * (pat == 0 ? 0.0 : 1.0);
                    if (pat == 2) acc = max(acc, Band(tuv.y - 0.35, 0.06, aav));
                    else if (pat == 1) acc = max(acc, Band(tuv.x - 0.25, 0.045, aau));
                }
                else if (part >= 20 && part <= 27)
                {
                    // ---- the rider of modelli/moto (hips frame: x right, y up, z forward; the back leans 28 degrees above the horizontal)
                    const float3 BACK = float3(0.0, 0.469, 0.883);                  // along the back, toward the head
                    const float3 OUT = float3(0.0, 0.883, -0.469);                  // out of the back
                    float shin = part == 23 ? 1.0 : 0.0;
                    if (part == 20)
                    {
                        float t = dot(O, BACK);
                        float back = smoothstep(0.15, 0.70, dot(NO, OUT));
                        float ax = abs(O.x);
                        if (pat == 1) acc = Band(ax - 0.050, 0.018, aa) * back;
                        else if (pat == 2) acc = Band(t - 0.43, 0.026, aa);
                        else if (pat == 3) acc = saturate(Band(t - 0.30, 0.016, aa) + Band(t - 0.352, 0.016, aa)) * (1.0 - back * 0.4);
                        else if (pat == 4) acc = Band(ax - 0.12, 0.014, aa) * back;
                        dark = Band(t - 0.17, 0.0035, aa);
                        dark = max(dark, Band(ax - 0.13, 0.0035, aa) * back);
                    }
                    else if (part == 21)
                    {
                        float top = smoothstep(0.0, 0.5, dot(NO, OUT));
                        if (pat == 1) acc = Band(abs(O.x) - 0.03, 0.010, aa) * top;
                        dark = Band(abs(O.x) - 0.075, 0.003, aa) * top;
                    }
                    else if (part == 22 || part == 23)
                    {
                        dark = Band(tuv.x - 0.5, 0.012, aau);
                        if (pat == 1) acc = Band(tuv.x - 0.25, 0.045, aau);
                        else if (pat == 2) acc = Band(tuv.y - 0.55, 0.06, aav) * shin;
                        else if (pat == 3) acc = Band(tuv.y - 0.40, 0.05, aav) * (1.0 - shin);
                        else if (pat == 4) acc = Band(tuv.x - 0.75, 0.03, aau);
                    }
                    else if (part == 24)
                    {
                        dark = Band(tuv.x - 0.5, 0.012, aau);
                        if (pat == 2) acc = Band(tuv.y - 0.72, 0.07, aav);
                        else if (pat == 1) acc = Band(tuv.x - 0.25, 0.045, aau);
                        else if (pat == 3) acc = Band(tuv.y - 0.50, 0.05, aav);
                    }
                    else if (part == 25)
                    {
                        dark = Band(tuv.x - 0.5, 0.012, aau);
                        acc = Side(tuv.y - 0.88, aav) * (pat == 0 ? 0.0 : 1.0);
                        if (pat == 2) acc = max(acc, Band(tuv.y - 0.35, 0.06, aav));
                        else if (pat == 1) acc = max(acc, Band(tuv.x - 0.25, 0.045, aau));
                    }
                    else if (part == 26)
                    {
                        float sl = VNoise3(O * 260.0) * 0.55 + VNoise3(O * 620.0) * 0.45;
                        float streak = smoothstep(0.62, 0.80, VNoise3(float3(O.x * 90.0, O.y * 700.0, O.z * 90.0)));
                        baseC = lerp(float3(0.46, 0.46, 0.48), accC, 0.10) * (0.84 + 0.26 * sl) * (1.0 - 0.25 * streak);
                        smo = 0.40;
                        coat = 0.0;
                    }
                    else
                    {
                        // a glove or a boot: black leather, a little lacquer
                        smo = _Smooth;
                    }
                }
                else
                {
                    // ---- the helmet: a lacquered shell, in the frame of the head (z to the front, y up)
                    float top = smoothstep(0.0, 0.4, NO.y);
                    float side = smoothstep(0.35, 0.70, abs(NO.x));
                    if (pat == 0) acc = Band(abs(O.x), 0.020, aa) * top;
                    else if (pat == 1)
                    {
                        acc = Band(abs(O.x) - 0.045, 0.012, aa) * top;
                        acc = max(acc, Side(-0.045 - O.y, aa) * smoothstep(0.02, 0.10, O.z));
                    }
                    else if (pat == 2) acc = Band(O.y - 0.02 + 0.12 * O.z, 0.028, aa) * side;
                    else if (pat == 3) acc = Band(O.z - 0.02, 0.024, aa);
                    metal = _Flake * 0.4;
                    smo = _Smooth;
                }

                float3 col = lerp(baseC, accC, saturate(acc));
                col *= (1.0 - 0.72 * saturate(dark)) * (1.0 + scan * 0.38);
                if (isLeather) { col *= 1.0 + (hh - 0.5) * 0.14 * relief; coatSmo = 0.60; }
                smo = saturate(smo * (1.0 - 0.6 * saturate(dark)) + scan * 0.16);
                // Widen subpixel highlights on curved panels instead of sharpening a single sample.
                float3 dnx = ddx(N), dny = ddy(N);
                float normalVariance = min(0.12, 0.35 * (dot(dnx, dnx) + dot(dny, dny)));
                if (isPaint || part == 33 || part == 34)
                {
                    smo = 1.0 - sqrt((1.0 - smo) * (1.0 - smo) + normalVariance);
                    coatSmo = 1.0 - sqrt((1.0 - coatSmo) * (1.0 - coatSmo) + normalVariance);
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col;
                surfaceData.alpha = 1;
                surfaceData.metallic = saturate(metal + flake * 0.3);
                surfaceData.specular = 0;
                surfaceData.smoothness = smo;
                surfaceData.occlusion = ao;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = 0;
                surfaceData.clearCoatMask = saturate(coat);
                surfaceData.clearCoatSmoothness = coatSmo;

                InputData inputData = (InputData)0;
                inputData.positionWS = P;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = Nb;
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
            #if defined(_SCREEN_SPACE_IRRADIANCE)
                inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy, inputData.normalWS);
            #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS,
                                              input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ContactShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings ContactShadowVertex(Attributes input)
            {
                input.normalOS = ContactNormal(input.positionOS.xyz, input.normalOS);
                input.positionOS.xyz = BikePosition(input.positionOS.xyz, input.texcoord);
                MoveChainLink(input.positionOS.xyz, input.normalOS, input.texcoord);
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex ContactDepthVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings ContactDepthVertex(Attributes input)
            {
                input.position.xyz = BikePosition(input.position.xyz, input.texcoord);
                float3 unusedNormal = float3(1, 0, 0);
                MoveChainLink(input.position.xyz, unusedNormal, input.texcoord);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex ContactDepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            Varyings ContactDepthNormalsVertex(Attributes input)
            {
                input.normal = ContactNormal(input.positionOS.xyz, input.normal);
                input.positionOS.xyz = BikePosition(input.positionOS.xyz, input.texcoord);
                MoveChainLink(input.positionOS.xyz, input.normal, input.texcoord);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
