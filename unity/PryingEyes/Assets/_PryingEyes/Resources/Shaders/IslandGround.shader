Shader "PryingEyes/IslandGround"
{
    // The deck of the flying island (Scripts/Deserto/DesertIslandBody.Rock.cs): what it is made of at each point comes from a map that the rules paint from the seed of the world
    // (Rules/Desert/DesertIslandScenery.cs, Map: r old paving, g earth trodden hard, b bare rock, a dry grass; what is none of them is dry earth with gravel), and the shader draws it with the
    // flagstones of the churchyard (the textures of the cathedral's kit), the gravel and the grass of the desert's ground atlas, and noise: borders are chipped and ragged, sand drifts over the slabs,
    // the runway has its two wheel ruts. Positions are those of the object (the island frame in x and z), so that everything stays put while the island moves. Light, cloud shadows and fog
    // are those of the rock beside it (DesertProp.shader).
    Properties
    {
        _Zone ("Mappa del suolo (r lastre, g battuta, b roccia, a erba)", 2D) = "black" {}
        _ZoneRect ("Mappa: x0, z0, 1/larghezza, 1/altezza (m)", Vector) = (-36, -36, 0.00833, 0.00704)
        _SlabBase ("Lastre: colore", 2D) = "gray" {}
        [Normal] _SlabNormal ("Lastre: normali", 2D) = "bump" {}
        _SlabMask ("Lastre: maschera (g occlusione, a levigatezza)", 2D) = "white" {}
        _SlabTile ("Lastre: metri per ripetizione", Float) = 4.8
        _BiomeGround ("Atlante del terreno", 2D) = "gray" {}
        _SandGrain ("Grana della sabbia", 2D) = "gray" {}
        _Runway ("Pista: x centrale, mezza larghezza, z nord", Vector) = (72, 3.6, 92, 0)
        _FogFloor ("Nebbia minima in quota", Range(0, 1)) = 0.45
        _FogMul ("Moltiplicatore della nebbia", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GroundVertex
            #pragma fragment GroundFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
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

            CBUFFER_START(UnityPerMaterial)
                float4 _ZoneRect;
                float4 _Runway;
                float _SlabTile;
                half _FogFloor;
                half _FogMul;
            CBUFFER_END
            TEXTURE2D(_Zone);
            SAMPLER(sampler_Zone);
            TEXTURE2D(_SlabBase);
            SAMPLER(sampler_SlabBase);
            TEXTURE2D(_SlabNormal);
            SAMPLER(sampler_SlabNormal);
            TEXTURE2D(_SlabMask);
            SAMPLER(sampler_SlabMask);
            TEXTURE2D(_BiomeGround);
            SAMPLER(sampler_BiomeGround);
            TEXTURE2D(_SandGrain);
            SAMPLER(sampler_SandGrain);

            float4 _DSCloudShadow;      // z: how much the shadow of a cloud darkens what is in the sun, w: how covered the sky is; written by DesertSky

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 plan       : TEXCOORD0;      // x, z of the object: the island frame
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

            float Fbm3(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 3; k++) { s += VNoise(p) * a; p = p * 2.03 + 17.1; a *= 0.5; }
                return s * 1.143;
            }

            // the distances to the nearest and to the second nearest point of a jittered grid, and a number for the cell of the nearest: where the two are equal are the joints of broken rock
            // (the lines where a noise takes one value read as worms, not as cracks)
            float3 Plates(float2 p)
            {
                float2 n = floor(p), f = p - n;
                float f1 = 8.0, f2 = 8.0, id = 0.0;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j), c = n + g;
                        float2 r = g + 0.1 + 0.8 * float2(H21(c + 0.37), H21(c + 19.7)) - f;
                        float d = dot(r, r);
                        if (d < f1) { f2 = f1; f1 = d; id = H21(c + 41.3); }
                        else if (d < f2) f2 = d;
                    }
                return float3(sqrt(f1), sqrt(f2), id);
            }

            // a quadrant of the atlas, repeated mirrored so that it stays continuous (as the sand of the desert does)
            half3 AtlasTile(float2 uv, float2 dx, float2 dy, float2 quadrant)
            {
                float2 tile = frac(uv * 0.5) * 2.0;
                float2 direction = 1.0 - step(1.0, tile) * 2.0;
                float2 within = 1.0 - abs(tile - 1.0);
                return SAMPLE_TEXTURE2D_GRAD(_BiomeGround, sampler_BiomeGround, quadrant + 0.016 + within * 0.468, dx * direction * 0.468, dy * direction * 0.468).rgb;
            }

            // two scales of it, one turned, so that the repetition does not show
            half3 Atlas(float2 p, float2 dx, float2 dy, float2 quadrant, float repeat)
            {
                float2x2 turn = float2x2(0.78, -0.625, 0.625, 0.78);
                half3 fine = AtlasTile(p * repeat, dx * repeat, dy * repeat, quadrant);
                half3 coarse = AtlasTile(mul(turn, p) * (repeat * 0.61) + 8.337, mul(turn, dx) * (repeat * 0.61), mul(turn, dy) * (repeat * 0.61), quadrant);
                return lerp(fine, coarse, smoothstep(0.3, 0.7, VNoise(p * 0.37 + 9.6)));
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

            Varyings GroundVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);
                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif
                output.plan = input.positionOS.xz;
                output.normalWS = normalInput.normalWS;
                output.positionWS = vertexInput.positionWS;
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            void GroundFragment(Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 P = input.positionWS;
                float2 p = input.plan;
                float3 N = normalize(input.normalWS);
                float dist = distance(P, _WorldSpaceCameraPos);
                float2 dx = ddx(p), dy = ddy(p);
                float nearK = saturate(1.0 - dist / 28.0);

                // the map, read a little off its place: its borders then bend and chip
                float2 bend = (float2(VNoise(p * 0.83 + 3.1), VNoise(p * 0.83 + 17.9)) - 0.5) * 0.9 + (float2(VNoise(p * 2.6 + 5.7), VNoise(p * 2.6 + 29.3)) - 0.5) * 0.34;
                half4 zone = SAMPLE_TEXTURE2D(_Zone, sampler_Zone, (p + bend - _ZoneRect.xy) * _ZoneRect.zw);

                float macro = Fbm3(p * 0.063 + 4.1), middle = Fbm3(p * 0.39 + 9.3);
                float grain = SAMPLE_TEXTURE2D_GRAD(_SandGrain, sampler_SandGrain, p * 0.71, dx * 0.71, dy * 0.71).r - 0.5;
                float relief = 0.0;

                // dry earth: two browns by great patches, sand that the wind has blown up here, and the gravel of the desert's atlas
                half3 earth = lerp(half3(0.150, 0.100, 0.058), half3(0.285, 0.200, 0.118), smoothstep(0.30, 0.70, macro)) * (0.80 + 0.40 * middle);
                float drift = smoothstep(0.52, 0.74, Fbm3(p * float2(0.11, 0.17) + 31.0));
                half3 blown = half3(0.43, 0.31, 0.175) * (0.90 + 0.20 * middle);
                half3 gravel = Atlas(p, dx, dy, float2(0.5, 0.0), 0.62);
                float gLum = dot(gravel, half3(0.23, 0.66, 0.11));
                float stony = smoothstep(0.32, 0.68, VNoise(p * 0.23 + 11.0));
                half3 ground = lerp(earth * (0.45 + gLum * 8.5), gravel * half3(3.3, 2.55, 1.8), stony * 0.55);
                ground = lerp(ground, blown * (0.85 + gLum * 2.2), drift * 0.75);
                relief += gLum * 0.075 * (1.0 - drift * 0.7);

                // bare rock: shades of the stone the island is made of, broken into plates that lie each a little its own way, with narrow joints, sand blown into some of them
                float rockK = smoothstep(0.34, 0.66, zone.b + (Fbm3(p * 0.77 + 2.0) - 0.5) * 0.65);
                float2 plateTilt = 0.0;
                if (rockK > 0.001)
                {
                    float rn = Fbm3(p * 0.21 + 5.0);
                    half3 rock = lerp(half3(0.200, 0.132, 0.086), half3(0.355, 0.265, 0.180), smoothstep(0.30, 0.70, rn));
                    rock = lerp(rock, half3(0.29, 0.17, 0.11), smoothstep(0.55, 0.75, VNoise(p * 0.12 + 77.0)) * 0.75);
                    float2 warp = float2(VNoise(p * 1.3 + 1.3), VNoise(p * 1.3 + 8.9)) - 0.5;
                    float2 chip = float2(VNoise(p * 4.3 + 3.7), VNoise(p * 4.3 + 21.1)) - 0.5;
                    float pixel = max(length(dx), length(dy));          // metres per pixel: a joint thinner than that fades instead of shimmering
                    float2 grit = (float2(VNoise(p * 12.7 + 9.2), VNoise(p * 12.7 + 4.4)) - 0.5) * saturate(1.0 - pixel * 14.0);          // the edges of a crack are jagged
                    float3 wide = Plates(p * 0.74 + warp * 0.34 + chip * 0.14 + grit * 0.065);
                    // thin cracks, wider here than there, broken off and filled with sand in places. A dark line and nearly no relief: a groove with its sides lit read as a raised tube,
                    // and sand drawn along the joints as a vein
                    float gape = 0.008 + 0.034 * VNoise(p * 1.9 + 71.0) * VNoise(p * 0.7 + 13.0);
                    float filled = smoothstep(0.52, 0.70, VNoise(p * 0.45 + 61.0));
                    float joint = (1.0 - smoothstep(gape * 0.35, gape + pixel * 0.74, wide.y - wide.x)) * saturate(1.5 - pixel * 5.0)
                        * smoothstep(0.36, 0.62, VNoise(p * 0.58 + 33.0)) * (1.0 - filled);          // all of them drawn alike read as a net
                    float tone = 0.88 + 0.22 * wide.z, crumbs = 0.0;
                    if (nearK > 0.001)
                    {
                        float3 fine = Plates(p * 2.3 + warp * 1.4 + chip * 0.55 + grit * 0.17);
                        crumbs = (1.0 - smoothstep(0.008, 0.045 + pixel * 2.3, fine.y - fine.x)) * nearK * smoothstep(0.48, 0.74, VNoise(p * 0.9 + 47.0));
                        tone *= lerp(1.0, 0.93 + 0.14 * fine.z, nearK);
                    }
                    rock *= tone * (0.86 + 0.28 * VNoise(p * 3.7 + 1.0)) * (1.0 + grain * 0.55);
                    rock *= lerp(1.0, 0.42 + gLum * 8.6, 0.6);          // grit and small stones on it, from the desert's ground: noise alone was smooth as cloth from a step away
                    rock = lerp(rock, blown * 0.66, filled * smoothstep(0.30, 0.75, VNoise(p * 1.6 + 5.0)) * 0.45);          // the sand lies in soft patches there
                    rock *= (1.0 - 0.50 * joint) * (1.0 - 0.24 * crumbs);
                    ground = lerp(ground, rock, rockK);
                    plateTilt = (float2(H21(wide.z * float2(91.7, 37.1)), H21(wide.z * float2(47.3, 11.9))) - 0.5) * (0.18 * rockK);
                    relief = lerp(relief, Fbm3(p * 0.9 + 12.0) * 0.08 + VNoise(p * 5.1 + 2.0) * 0.018 + gLum * 0.055 - joint * 0.0025, rockK);
                }

                // dry grass: the turf of the atlas, bleached to straw, thinner at its edges
                float grassK = smoothstep(0.22, 0.72, zone.a + (Fbm3(p * 1.25 + 40.0) - 0.5) * 0.95);
                if (grassK > 0.001)
                {
                    half3 turf = Atlas(p, dx, dy, float2(0.5, 0.5), 0.74);
                    float tLum = dot(turf, half3(0.22, 0.72, 0.06));
                    half3 straw = half3(0.40, 0.31, 0.13) * (0.30 + tLum * 6.2);
                    half3 olive = turf * half3(1.55, 1.30, 0.95);
                    half3 dry = lerp(olive, straw, smoothstep(0.36, 0.62, VNoise(p * 0.29 + 7.0)));
                    ground = lerp(ground, dry, grassK * 0.9);
                    relief = lerp(relief, tLum * 0.09, grassK);
                }

                // dead leaves under the trees of the graveyard and the north
                float leaves = smoothstep(0.56, 0.74, Fbm3(p * 0.16 + 63.0)) * saturate((-p.x - 1.0) * 0.5 + (p.y - 68.0) * 0.5) * (1.0 - rockK);
                if (leaves > 0.001)
                {
                    half3 litter = Atlas(p, dx, dy, float2(0.0, 0.5), 0.8);
                    ground = lerp(ground, litter * half3(2.1, 1.75, 1.35), leaves * 0.7);
                }

                // earth trodden hard: smoother, paler, with the stones pressed in; the runway has the two ruts of the wheels
                float trodK = smoothstep(0.22, 0.78, zone.g + (VNoise(p * 1.7 + 51.0) - 0.5) * 0.45 + (VNoise(p * 5.3) - 0.5) * 0.18);
                if (trodK > 0.001)
                {
                    half3 path = lerp(half3(0.262, 0.186, 0.112), half3(0.356, 0.262, 0.163), smoothstep(0.3, 0.7, Fbm3(p * 0.25 + 19.0))) * (0.74 + gLum * 3.6) * (1.0 + grain * 0.22);
                    float side = abs(p.x - _Runway.x);
                    float onRunway = step(side, _Runway.y + 0.6) * step(p.y, _Runway.z);
                    float across = (side - 1.35 + (VNoise(float2(p.y * 0.21, 3.0)) - 0.5) * 0.5) / 0.27;
                    float rut = exp(-across * across) * onRunway;
                    rut *= 0.55 + 0.45 * VNoise(float2(p.x * 1.1, p.y * 0.14) + 8.0);
                    path *= 1.0 - 0.34 * rut;
                    path = lerp(path, blown, onRunway * smoothstep(0.62, 0.8, VNoise(p * float2(0.45, 0.07) + 12.0)) * 0.5);          // sand lies in long tongues along it
                    ground = lerp(ground, path, trodK * 0.94);
                    relief = lerp(relief, gLum * 0.03 - rut * 0.035, trodK);
                }

                // chips of stone lying on the earth, seen from close: each cut by five straight edges, in a shade of what it lies on, with a flat top and slanting sides (a few, and not on the rock:
                // many round smooth ones read as bubbles)
                float3 Np = N;
                Np.xz += plateTilt;
                float loose = nearK * (1.0 - trodK * 0.6) * (1.0 - rockK * 0.8);
                if (loose > 0.01)
                {
                    float2 g = p * 5.2, gi = floor(g), gf = g - gi;
                    if (H21(gi + 5.3) > 0.80)
                    {
                        float2 d = gf - (float2(H21(gi + 1.7), H21(gi + 9.1)) * 0.36 + 0.32);
                        float rad = lerp(0.07, 0.17, H21(gi + 3.9)), turn = H21(gi + 11.3) * 6.283;
                        float reach = -1.0;
                        float2 side = 0.0;
                        for (int k = 0; k < 5; k++)
                        {
                            float a = turn + k * 1.2566 + (H21(gi + 13.1 + k * 2.7) - 0.5) * 0.7;
                            float2 way = float2(cos(a), sin(a));
                            float v = dot(d, way) * (0.8 + 0.55 * H21(gi + 23.7 + k * 3.1));
                            if (v > reach) { reach = v; side = way; }
                        }
                        float body = (1.0 - smoothstep(rad * 0.82, rad * 0.98, reach)) * loose;
                        half3 shard = lerp(ground, dot(ground, half3(0.3, 0.6, 0.1)) * half3(1.0, 0.98, 0.95), 0.35) * lerp(0.62, 1.45, H21(gi + 7.7));
                        ground *= 1.0 - 0.28 * loose * (1.0 - body) * (1.0 - smoothstep(rad * 0.98, rad * 1.45, reach));
                        ground = lerp(ground, shard, body);
                        Np.xz += side * (smoothstep(rad * 0.4, rad * 0.9, reach) * 0.5 * body);
                    }
                }

                // the old flagstones: those of the churchyard, each patch a little warmer or colder, dirt and cracks over them, sand in the joints
                float pave = smoothstep(0.36, 0.64, zone.r + (VNoise(p * 2.3 + 3.0) - 0.5) * 0.52 + (VNoise(p * 7.9 + 21.0) - 0.5) * 0.2);
                float smoothness = 0.05;
                float occlusion = 1.0;
                if (pave > 0.001)
                {
                    float2 suv = p / _SlabTile, sdx = dx / _SlabTile, sdy = dy / _SlabTile;
                    half3 slab = SAMPLE_TEXTURE2D_GRAD(_SlabBase, sampler_SlabBase, suv, sdx, sdy).rgb;
                    half4 mask = SAMPLE_TEXTURE2D_GRAD(_SlabMask, sampler_SlabMask, suv, sdx, sdy);
                    float3 tn = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_SlabNormal, sampler_SlabNormal, suv, sdx, sdy));
                    slab *= lerp(half3(0.78, 0.80, 0.86), half3(1.22, 1.10, 0.94), smoothstep(0.28, 0.72, Fbm3(p * 0.085 + 3.0)));
                    slab *= 0.86 + 0.30 * VNoise(p * 0.55 + 15.0);
                    float dirt = smoothstep(0.48, 0.74, Fbm3(p * 0.29 + 8.0));
                    slab = lerp(slab, earth * 0.85, dirt * 0.45);
                    float joint = saturate((0.86 - mask.g) * 3.2);
                    slab = lerp(slab, blown * 0.62, joint * smoothstep(0.35, 0.65, VNoise(p * 0.9 + 33.0)) * 0.7);
                    // here and there a thin jagged crack across the stones, broken off (the lines where a noise takes one value drew rings and loops, like the contour lines of a map)
                    float split = smoothstep(0.62, 0.74, VNoise(p * 0.33 + 13.0)) * smoothstep(0.34, 0.60, VNoise(p * 0.8 + 91.0));
                    if (split > 0.001)
                    {
                        float step1 = max(length(dx), length(dy));          // metres per pixel: thinner than that it fades
                        float2 sway = float2(VNoise(p * 1.7 + 2.2), VNoise(p * 1.7 + 13.4)) - 0.5;
                        float2 jag = float2(VNoise(p * 6.1 + 5.5), VNoise(p * 6.1 + 31.7)) - 0.5;
                        float2 tooth = (float2(VNoise(p * 15.0 + 1.1), VNoise(p * 15.0 + 7.9)) - 0.5) * saturate(1.0 - step1 * 17.0);
                        float3 shards = Plates(p * 0.9 + sway * 0.5 + jag * 0.16 + tooth * 0.07);
                        split *= (1.0 - smoothstep(0.004, 0.012 + step1 * 0.8, shards.y - shards.x)) * saturate(1.5 - step1 * 6.0);
                        slab *= 1.0 - 0.5 * split;
                    }
                    slab = lerp(slab, blown * (0.9 + grain * 0.3), saturate(drift * 0.55 + (1.0 - zone.r) * 0.8) * smoothstep(0.4, 0.7, VNoise(p * 1.4 + 71.0)) * 0.8);          // sand drifted over them, more at the edge
                    ground = lerp(ground, slab * 1.06, pave);
                    relief = lerp(relief, 0.0, pave);
                    float3 slabN = normalize(float3(tn.x * 1.25, max(tn.z, 0.2), tn.y * 1.25));
                    Np = normalize(lerp(Np, slabN, pave));
                    smoothness = lerp(smoothness, mask.a * 0.32 * (1.0 - dirt), pave);
                    occlusion = lerp(1.0, mask.g, pave * 0.8);
                }
                ground *= 1.0 + grain * 0.34 * saturate(1.0 - dist / 16.0);

                // the relief of everything that is not a flagstone, from its own light and dark
                float3 dpX = ddx(P), dpY = ddy(P);
                float3 axisX = cross(dpY, N), axisY = cross(N, dpX);
                float volume = dot(dpX, axisX);
                float3 bump = (ddx(relief) * axisX + ddy(relief) * axisY) * sign(volume) / max(abs(volume), 1e-8);
                Np = normalize(Np - clamp(bump, -0.7, 0.7) * saturate(1.0 - dist / 90.0));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = ground;
                surfaceData.alpha = 1;
                surfaceData.metallic = 0;
                surfaceData.specular = 0;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = occlusion;
                surfaceData.normalTS = half3(0, 0, 1);

                InputData inputData = (InputData)0;
                inputData.positionWS = P;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = Np;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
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
                color.rgb *= CloudShade(P.xz);
                color.rgb = MixFog(color.rgb, inputData.fogCoord * HeightFog(P));
                color.a = 1;
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
