Shader "PryingEyes/DesertProp"
{
    // Le cose che stanno sulla sabbia (sassi, cactus, cespugli, alberi morti, ossa, colonne): una sola materia per tutte, il colore sta nei vertici (rgb) e la
    // parte che si piega al vento nell'alfa (0 alla base, 1 in punta). Si disegnano a migliaia con l'istanziamento (Graphics.RenderMeshInstanced): ogni copia ha una
    // luminosita' sua, ricavata dalla sua posizione, cosi' due sassi uguali non sono mai uguali. La luce e' quella di URP (sole con le ombre, luci puntuali,
    // ambiente, nebbia): UniversalFragmentPBR come il Lit. Le passate delle ombre e della profondita' sono quelle del Lit (UsePass).
    // Il canale UV0.x dei vertici e' la luce propria: da 0 a 0.5 un bagliore fisso (una lampada), da 0.5 a 1 una fiamma, che vibra e di giorno si ritira nella brace
    // (_DSNight, 0 di giorno e 1 di notte, lo scrive DesertSky). Con _Fixed = 1 la luminosita' non dipende dalla posizione (per le cose che si muovono: uccelli, animali, sterpaglie).
    // Il canale UV0.y e' la materia (PropMeshes.Surf): 0 pietra, 1 organico (legno, piante, tela), 2 liscio. Nel fragment la grana e' tutta procedurale e sta attaccata all'oggetto
    // (posizione nello spazio dell'oggetto, quindi non scivola se la cosa si muove): chiazze larghe e grana fine con il loro gradiente (che muove la normale), strati e polvere sulle
    // facce rivolte in su e alla base per la pietra, venature lungo l'altezza per il legno e le piante, e un'ombra di contatto alla base.
    // Five more properties exist for the rock of the flying island (Scripts/Deserto/DesertIslandBody.Rock.cs) and are inert for everything else (their defaults leave every number as it was):
    // _DetailScale 1 is the grain of a stone; a smaller value stretches the grain (the patches, the fine grain, the layers and the distance at which the fine grain fades) so that a cliff of
    // a hundred metres has patches of a few metres. _Paving 1 turns the vertex alpha from the wind into the amount of paving (1: slabs, 0: bare rock or turf) on the faces that look up.
    // _FogFloor is the least that the low fog keeps of itself high above the camera (0.45 for the things of the desert) and _FogMul multiplies what is left (1): the island, 200 m up, hangs above
    // the dust and takes much less. _Bounce lights the faces that look down with the light of the sand under them (0: none), more those turned to the side of the sun: from under it the island is a black
    // mass otherwise, the sun cannot reach it, and with the same light from every side its shape would not show.
    // _Cliff draws, per pixel, beds a hand to a metre thick (long and thin, bent by noise) and upright cracks on the faces that do not look up: the layers of a cliff stay crisp from far away.
    // _NightGlow above 0 makes the light of its own (uv0.x) shine only at night (_DSNight) and that many times as strong: the glass of a lantern, dull amber by day.
    // _RockPhoto above 0 lays a photograph of solid stone (_RockBase with its relief _RockNormal, _RockTile metres to a repeat) on the three planes of the object, on stone: its lightness round its
    // mean breaks the flat shades and its relief the flat faces, from a step away.
    // _Contact scales the height of the shadow of contact and of the sand at the foot (1: up to 40 cm) and _Ground says at what height of the object the ground is (0: its origin, as the props of
    // the desert are made): what lies on the island is joined in the island's own frame, a few centimetres over its deck, and a whole pebble was inside that shadow.
    Properties
    {
        _Smooth ("Levigatezza", Range(0, 1)) = 0.12
        _Fixed ("Luminosita' fissa", Range(0, 1)) = 0
        _DetailScale ("Scala della grana (1 sassi, meno pareti grandi)", Range(0.02, 1)) = 1
        _Paving ("Lastricato (1: l'alfa dei vertici e' la quantita' di lastre)", Range(0, 1)) = 0
        _FogFloor ("Nebbia minima in quota (0.45 le cose del deserto)", Range(0, 1)) = 0.45
        _FogMul ("Moltiplicatore della nebbia (1 le cose del deserto)", Range(0, 1)) = 1
        _Bounce ("Rimbalzo della sabbia sulle facce rivolte in basso (0 nessuno)", Range(0, 1)) = 0
        _Cliff ("Parete di roccia: strati e fessure disegnati per pixel (la roccia dell'isola)", Range(0, 1)) = 0
        _NightGlow ("Luce propria solo di notte (0: sempre; oltre 0 il suo moltiplicatore di notte)", Range(0, 8)) = 0
        _RockPhoto ("Foto di pietra sulla roccia (0 nessuna)", Range(0, 1)) = 0
        _RockTile ("Foto di pietra: metri per ripetizione", Float) = 1.6
        _Contact ("Altezza dell'ombra di contatto (1: le cose del deserto)", Float) = 1
        _Ground ("Quota del terreno nello spazio dell'oggetto (0: l'origine)", Float) = 0
        [NoScaleOffset] _RockBase ("Foto di pietra", 2D) = "gray" {}
        [NoScaleOffset] _RockNormal ("Foto di pietra: rilievo", 2D) = "bump" {}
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
            #pragma target 3.0
            #pragma vertex PropVertex
            #pragma fragment PropFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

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
            #include "IslandShadow.hlsl"          // the shadow of the flying island beyond the reach of the shadow map

            CBUFFER_START(UnityPerMaterial)
                half _Smooth;
                half _Fixed;
                half _DetailScale;
                half _Paving;
                half _FogFloor;
                half _FogMul;
                half _Bounce;
                half _Cliff;
                half _NightGlow;
                half _RockPhoto;
                float _RockTile;
                half _Contact;
                float _Ground;
            CBUFFER_END

            TEXTURE2D(_RockBase);   SAMPLER(sampler_RockBase);
            TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);

            float _DSWind;      // 0..1: il vento (le raffiche piegano i cespugli); lo scrive DesertSky
            float _DSNight;     // 0 di giorno, 1 di notte (le fiamme dei fuochi si accendono)
            float4 _DSCloudShadow;      // z: quanto l'ombra di una nuvola scurisce le cose al sole (0 di notte e nella tempesta), w: la copertura del cielo; lo scrive DesertSky (come per la sabbia)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half3 albedo      : TEXCOORD3;
                half emit         : TEXCOORD4;
                float4 detail     : TEXCOORD0;      // xyz: posizione nell'oggetto, w: la fase della copia (0..1)
                half surf         : TEXCOORD7;      // la materia (UV0.y dei vertici)
                half pave         : TEXCOORD9;      // the amount of paving (the vertex alpha when _Paving is on), 0 otherwise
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
                UNITY_VERTEX_INPUT_INSTANCE_ID          // the object's matrices in the fragment (the photograph of stone)
                float4 positionCS : SV_POSITION;
            };

            float H21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float VNoise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + float2(1, 1)), f.x), f.y);
            }

            // the distances to the nearest and to the second nearest point of a jittered grid, and a number for the cell of the nearest (as in IslandGround.shader): the blocks of the rock that looks down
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

            // l'ombra delle nuvole: la stessa funzione della sabbia (DesertSand.shader), con le stesse macchie, cosi' un sasso e la sabbia attorno scuriscono insieme (quattro ottave, come la' per avere
            // gli stessi numeri)
            half3 CloudShade(float2 p)
            {
                float2 q = (p + float2(0.82, 0.57) * (_Time.y * 5.5)) / 430.0 + 9.3;
                float nn = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { nn += VNoise2(q) * a; q = q * 2.03 + 17.1; a *= 0.5; }
                float centre = 0.69 - _DSCloudShadow.w * 0.62;
                float dens = smoothstep(centre - 0.07, centre + 0.07, nn);
                return 1.0 - (_DSCloudShadow.z * dens) * half3(1.0, 0.88, 0.62);
            }

            // la nebbia sta in basso (la stessa funzione di DesertSand.shader): la densita' cala con la quota e l'esponente della nebbia di URP si moltiplica per la media di e^(-k*y) lungo il raggio
            float HeightFog(float3 P)
            {
                const float k = 0.015;
                float hc = max(_WorldSpaceCameraPos.y + 2.4, 0.0), hp = max(P.y + 2.4, 0.0);
                float a = exp(-k * hc), b = exp(-k * hp);
                float dh = k * (hp - hc);
                return max(abs(dh) < 0.002 ? a : (a - b) / dh, _FogFloor) * _FogMul;
            }

            // rumore di valore 3D con le derivate analitiche: xyz = gradiente, w = valore (0..1)
            float4 NoiseD(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float3 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
                float a = Hash3(i), b = Hash3(i + float3(1, 0, 0)), c = Hash3(i + float3(0, 1, 0)), d = Hash3(i + float3(1, 1, 0));
                float e = Hash3(i + float3(0, 0, 1)), g = Hash3(i + float3(1, 0, 1)), h = Hash3(i + float3(0, 1, 1)), k = Hash3(i + float3(1, 1, 1));
                float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + h, k6 = a - b - e + g, k7 = -a + b + c - d + e - g - h + k;
                float v = a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z;
                float3 dv = du * float3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y);
                return float4(dv, v);
            }

            // tre ottave (xyz = gradiente rispetto a p, w = valore, in 0..0.875)
            float4 FbmD(float3 p)
            {
                float4 s = 0;
                float a = 0.5, fq = 1.0;
                for (int o = 0; o < 3; o++)
                {
                    float4 n = NoiseD(p * fq + o * 17.3);
                    s += float4(n.xyz * fq, n.w) * a;
                    fq *= 2.03; a *= 0.5;
                }
                return s;
            }

            Varyings PropVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                // ogni copia ha la sua fase e la sua luminosita' (dalla posizione dell'oggetto; fissa per le cose che si muovono)
                float2 origin = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                float h = lerp(H21(origin * 0.37), 0.5, step(0.5, _Fixed));
                // luce propria: una fiamma vibra, si accorcia fino a sparire di giorno; un bagliore resta fisso
                float emitK = input.uv.x;
                float flame = step(0.5, emitK);
                float flick = sin(_Time.y * 13.0 + h * 40.0 + input.positionOS.y * 7.0);
                float3 posOS = input.positionOS.xyz;
                posOS.y *= lerp(1.0, _DSNight * (0.92 + 0.10 * flick), flame);
                posOS.xz *= 1.0 + flame * 0.10 * sin(_Time.y * 9.0 + posOS.y * 11.0 + h * 30.0);
                float3 posWS = TransformObjectToWorld(posOS);
                float pavingOn = step(0.5, _Paving);
                float sway = input.color.a * (1.0 - pavingOn);
                float wind = max(_DSWind, 0.22);
                float w = sin(_Time.y * 1.6 + h * 6.283 + posWS.x * 0.21) * 0.6 + sin(_Time.y * 0.83 + h * 11.0 + posWS.z * 0.17) * 0.4;
                posWS.xz += float2(0.82, 0.57) * (w * sway * sway * 0.11 * wind);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                VertexPositionInputs vertexInput = (VertexPositionInputs)0;
                vertexInput.positionWS = posWS;
                vertexInput.positionVS = TransformWorldToView(posWS);
                vertexInput.positionCS = TransformWorldToHClip(posWS);
                float4 ndc = vertexInput.positionCS * 0.5f;
                vertexInput.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
                vertexInput.positionNDC.zw = vertexInput.positionCS.zw;
                half3 vertexLight = VertexLighting(posWS, normalWS);
                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif
                output.normalWS = normalWS;
                output.albedo = input.color.rgb * (0.80 + 0.40 * h);
                output.detail = float4(input.positionOS.xyz, h);
                output.surf = input.uv.y;
                output.pave = input.color.a * pavingOn;
                output.emit = emitK * lerp(1.0, 2.2 + 0.9 * flick, flame) * lerp(1.0, _DSNight, flame);
                if (_NightGlow > 0.001) output.emit *= _DSNight * _NightGlow * (0.96 + 0.04 * flick);
                OUTPUT_SH4(posWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(posWS), output.vertexSH, output.probeOcclusion);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif
                output.positionWS = posWS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            void PropFragment(Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 P = input.positionWS;
                float3 N = normalize(input.normalWS);
                float dist = distance(P, _WorldSpaceCameraPos);

                // la grana: tutta dal rumore nello spazio dell'oggetto
                float3 q = input.detail.xyz;
                float hh = input.detail.w;
                float s = input.surf;
                float stoneW = 1.0 - step(0.5, s);
                float orgW = step(0.5, s) * (1.0 - step(1.5, s));
                float3 off = float3(hh * 31.7, hh * 17.3, hh * 53.1);
                float ds = _DetailScale;                                   // 1 for everything but the rock of the island
                float fadeNear = saturate(1.0 - dist * ds / 45.0);
                float4 big = FbmD(q * (2.6 * ds) + off);                   // chiazze larghe
                float4 fine = FbmD(q * (9.5 * ds) + off + 7.7);            // grana
                float pixelSize = max(fwidth(q.x), fwidth(q.z));           // metres of the object per pixel (the paving's joints are lost when they get thinner than a pixel)
                float bigV = big.w / 0.875, fineV = fine.w / 0.875;
                float3 base = input.albedo;
                const float3 sandCol = float3(0.58, 0.43, 0.26);

                // pietra: chiazze, strati orizzontali un po' ondulati, polvere di sabbia sulle facce rivolte in su e in basso dove tocca terra, grana che muove la normale
                float strata = sin((q.y + (bigV - 0.5) * (0.45 / ds)) * (24.0 * ds));
                float downward = 1.0 - smoothstep(-0.66, -0.12, N.y);          // 1 on a face that looks down: level layers would draw rings there, like the lines of a map
                float3 stoneAlb = base * lerp(0.70, 1.24, bigV) * lerp(0.86, 1.14, lerp(0.5, fineV, fadeNear));
                stoneAlb *= 1.0 - (0.11 + 0.15 * (1.0 - ds)) * smoothstep(0.5, 1.0, strata) * fadeNear * (1.0 - downward * _Cliff);
                // la polvere copre al piu' un terzo (il resto e' il colore della pietra: con un coprire del 60% tutti i sassi, rossi, scuri o chiari, venivano color crema); la pietra poi e' un poco
                // piu' scura di quel che dicono i vertici (la luce radente la schiarisce molto sulle facce rivolte al sole)
                float dust = smoothstep(0.50, 0.92, saturate(N.y) + (fineV - 0.5) * 0.5 + (bigV - 0.5) * 0.3) * 0.34;
                float foot = (q.y - _Ground) / max(_Contact, 0.05);          // the height over the ground, in units of the shadow of contact
                dust = max(dust, (1.0 - smoothstep(0.08, 0.42, foot + (bigV - 0.5) * 0.2)) * 0.30);
                stoneAlb = lerp(stoneAlb, sandCol * (0.80 + 0.40 * bigV), dust) * 0.82;
                // paving (only where the vertex alpha asks for it and the face looks up): slabs of 1.8 x 1.2 m in courses that break joint, each a little lighter or darker and warmer or cooler than
                // its neighbours, with a dark joint that fades out as soon as it is thinner than a pixel; the slabs stay (at 300 m a slab is still twenty pixels wide)
                if (_Paving > 0.5)          // a uniform branch: the thousands of props of the desert never pay for it
                {
                    float pm = saturate(input.pave) * smoothstep(0.90, 0.98, N.y) * stoneW;
                    const float2 slab = float2(1.8, 1.2);
                    float rowI = floor(q.z / slab.y);
                    float2 pq = float2(q.x / slab.x + 0.5 * fmod(abs(rowI), 2.0), q.z / slab.y);
                    float2 cell = floor(pq);
                    float2 dj = min(frac(pq), 1.0 - frac(pq)) * slab;
                    float jointD = min(dj.x, dj.y);
                    float joint = (1.0 - smoothstep(0.02, 0.05 + pixelSize, jointD)) * saturate(1.0 - pixelSize * 6.0);
                    float slabLum = lerp(0.76, 1.14, H21(cell + float2(rowI * 0.173, 3.1)));
                    float3 slabTint = lerp(float3(0.96, 0.98, 1.04), float3(1.05, 1.00, 0.94), H21(cell.yx * 1.7 + 9.0));
                    stoneAlb *= lerp(float3(1.0, 1.0, 1.0), slabLum * slabTint * (1.0 - 0.55 * joint), pm);
                }
                float3 gS = big.xyz * 0.5 + fine.xyz * 0.16 * fadeNear;
                float3 NS = normalize(N - 0.30 * (gS - dot(gS, N) * N));
                // the cliff of the island: beds that run round it, a few tens of centimetres to a metre thick, and upright cracks; on what does not look up (not on the paved deck and its earth)
                float bedPixel = fwidth(q.y);
                if (_Cliff > 0.001)          // a uniform branch, like the paving
                {
                    float4 bend = FbmD(q * float3(0.09, 0.06, 0.09) + 3.7);
                    float yb = q.y + (bend.w / 0.875 - 0.5) * 3.0;
                    float4 beds = FbmD(float3(q.x * 0.07, yb * 1.15, q.z * 0.07) + 11.3);
                    float keep = saturate(1.5 - bedPixel * 1.6);          // a bed thinner than a pixel would shimmer
                    float bedShade = lerp(0.74, 1.24, smoothstep(0.30, 0.70, beds.w / 0.875));
                    float4 crack = FbmD(float3(q.x * 0.42, yb * 0.06, q.z * 0.42) + 23.1);
                    float crackLine = (1.0 - smoothstep(0.0, 0.034, abs(crack.w / 0.875 - 0.5))) * saturate(1.4 - pixelSize * 1.5);
                    float cliff = (1.0 - smoothstep(0.55, 0.88, N.y)) * (1.0 - 0.85 * downward) * stoneW * _Cliff;
                    stoneAlb *= lerp(1.0, lerp(1.0, bedShade, keep) * (1.0 - 0.45 * crackLine), cliff);
                    float3 gB = float3(beds.x * 0.07, beds.y * 1.15, beds.z * 0.07) * 0.11 * keep * cliff;
                    NS = normalize(NS - (gB - dot(gB, NS) * NS));
                    // what looks down is broken into blocks, with dark joints between them and each lying a little its own way, so that the light of the sand picks them out one from another
                    float under = downward * stoneW * _Cliff;
                    if (under > 0.001)
                    {
                        float freq = 4.3 * ds;          // blocks of about three metres on the rock of the island, smaller on the lumps beside it
                        float2 warp = float2(bend.w, beds.w) - 0.44;
                        float2 at = q.xz * freq + warp * 1.4 + (float2(bigV, fineV) - 0.5) * float2(1.3, 0.55);          // bent at two scales: straight joints and even cells read as scales
                        float cells = pixelSize * freq;          // blocks per pixel: far off, where a block is a few pixels, they fade into their mean
                        float keepB = saturate(1.4 - cells * 3.0);
                        float3 block = Plates(at);
                        float seen = lerp(0.12, 1.0, smoothstep(0.36, 0.62, crack.w / 0.875));          // a joint shows here and fades there
                        float joint = (1.0 - smoothstep(0.012, 0.085 + cells, block.y - block.x)) * keepB * seen;
                        float tone = 1.0 + (block.z - 0.5) * 0.30 * keepB;
                        float2 tilt = (float2(H21(block.z * float2(97.1, 31.7)), H21(block.z * float2(13.3, 71.9))) - 0.5) * keepB;
                        float keepS = saturate(1.4 - cells * 10.0);
                        if (keepS > 0.001)
                        {
                            float3 crumb = Plates(at * 3.3 + warp * 3.0 + 7.3);
                            joint = max(joint, (1.0 - smoothstep(0.02, 0.12 + cells * 3.3, crumb.y - crumb.x)) * keepS * 0.55 * seen);
                            tone *= 1.0 + (crumb.z - 0.5) * 0.22 * keepS;
                            tilt += (float2(H21(crumb.z * float2(57.3, 11.9)), H21(crumb.z * float2(23.7, 83.1))) - 0.5) * 0.45 * keepS;
                        }
                        stoneAlb *= lerp(1.0, tone * (1.0 - 0.42 * joint) * 0.86, under);
                        NS = normalize(NS + float3(tilt.x, 0.0, tilt.y) * (1.05 * under));
                    }
                }

                // a photograph of stone laid on the three planes of the object (the rock of the island and what lies on it)
                if (_RockPhoto > 0.001)          // a uniform branch, like the paving
                {
                    float3 side = pow(abs(normalize(TransformWorldToObjectNormal(N))), 4.0);
                    side /= side.x + side.y + side.z;
                    float3 t = q / _RockTile;
                    float3 photo = SAMPLE_TEXTURE2D(_RockBase, sampler_RockBase, t.zy).rgb * side.x + SAMPLE_TEXTURE2D(_RockBase, sampler_RockBase, t.xz).rgb * side.y
                        + SAMPLE_TEXTURE2D(_RockBase, sampler_RockBase, t.xy).rgb * side.z;
                    stoneAlb *= lerp(1.0, dot(photo, float3(0.2126, 0.7152, 0.0722)) / 0.135, _RockPhoto);          // 0.135: the mean lightness of the stone of the kit
                    float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, t.zy));
                    float3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, t.xz));
                    float3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, t.xy));
                    float3 bumps = side.x * float3(0.0, nx.y, nx.x) + side.y * float3(ny.x, 0.0, ny.y) + side.z * float3(nz.x, nz.y, 0.0);
                    NS = normalize(NS + TransformObjectToWorldDir(bumps, false) * (1.4 * _RockPhoto));
                }

                // organico (legno, piante, tela): venature lungo l'altezza
                float4 streak = FbmD(float3(q.x * 9.0, q.y * 1.5, q.z * 9.0) + off);
                float3 orgAlb = base * lerp(0.66, 1.28, streak.w / 0.875) * lerp(0.90, 1.10, fineV);
                float3 gO = streak.xyz * float3(1.0, 0.15, 1.0) * 0.10;
                float3 NO = normalize(N - 0.30 * (gO - dot(gO, N) * N));

                float3 plainAlb = base * lerp(0.90, 1.10, fineV);
                float3 albedo = lerp(lerp(plainAlb, orgAlb, orgW), stoneAlb, stoneW);
                float3 Nd = normalize(lerp(lerp(N, NO, orgW), NS, stoneW));
                float smoothness = _Smooth * (1.0 - 0.6 * dust * stoneW);
                half3 translucency = 0;
                if (s > 2.5 && s < 3.5)      // outdoor tree bark
                {
                    float3 grainScale = float3(21.0, 1.25, 21.0);
                    float4 bark = FbmD(q * grainScale + off);
                    float fissure = smoothstep(0.42, 0.65, bark.w / 0.875);
                    albedo = base * lerp(0.56, 1.45, fissure) * (0.71 + bigV * 0.54);
                    albedo = lerp(albedo, albedo * half3(0.65, 1.20, 0.68), smoothstep(0.52, 0.75, bigV) * (1.0 - saturate(q.y)));
                    float3 gradient = bark.xyz * float3(1.0, 0.19, 1.0);
                    Nd = normalize(N - 0.24 * (gradient - dot(gradient, N) * N) * fadeNear);
                    smoothness = 0.15;
                }
                if (s > 3.5 && s < 4.5)     // layered glacial ice with snow on weathered ridges
                {
                    float layering = q.y * 19.0 + 3.2 * bigV + q.x * 1.8;
                    float seam = pow(saturate(sin(layering)), 14.0) * fadeNear;
                    float frost = smoothstep(0.30, 0.69, N.y + (fineV - 0.5) * 0.55);
                    albedo = lerp(base * half3(0.48, 0.66, 0.85) + seam * half3(0.044, 0.083, 0.096),
                        half3(0.63, 0.72, 0.77) * (0.68 + fineV * 0.45), frost);
                    smoothness = lerp(0.79, 0.26, frost);
                    Nd = normalize(N - 0.025 * (fine.xyz - dot(fine.xyz, N) * N) * fadeNear);
                    translucency = albedo * half3(0.032, 0.078, 0.096) * (1.0 - _DSNight);
                }
                if (s > 4.5)                // the old iron of the flying island's works (IslandMesh.Rust): rust in patches and in streaks that run down, the paint or the steel left where it holds
                {
                    float4 blot = FbmD(q * 1.6 + off);
                    float4 run = FbmD(float3(q.x * 4.5, q.y * 0.55, q.z * 4.5) + off + 3.1);
                    float rust = smoothstep(0.43, 0.61, blot.w / 0.875 * 0.62 + run.w / 0.875 * 0.38);
                    rust = lerp(0.45, rust, saturate(1.4 - max(pixelSize, fwidth(q.y)) * 1.8));          // from far away the patches are finer than a pixel: their mean
                    float3 rustAlb = lerp(float3(0.14, 0.058, 0.026), float3(0.33, 0.15, 0.055), lerp(0.5, fineV, fadeNear)) * (0.75 + 0.5 * bigV);
                    albedo = lerp(base * (0.80 + 0.40 * bigV), rustAlb, rust * 0.9);
                    albedo = lerp(albedo, sandCol * 0.8, smoothstep(0.75, 0.98, N.y) * smoothstep(0.35, 0.75, fineV) * 0.35);          // the sand that settles on it
                    smoothness = lerp(0.30, 0.06, rust);
                    Nd = normalize(N - 0.20 * (fine.xyz - dot(fine.xyz, N) * N) * fadeNear * (0.3 + rust));
                }
                // l'ombra di contatto: scuro dove la cosa tocca terra (la sabbia vicina la nasconde alla luce del cielo)
                float contact = lerp(0.55, 1.0, smoothstep(0.05, 0.40, foot + (bigV - 0.5) * 0.25));
                albedo *= lerp(1.0, contact, saturate(stoneW + orgW));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.alpha = 1;
                surfaceData.metallic = 0;
                surfaceData.specular = 0;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = lerp(1.0, contact, saturate(stoneW + orgW));
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = input.albedo * input.emit + translucency;

                InputData inputData = (InputData)0;
                inputData.positionWS = P;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = Nd;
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
                float island = IslandShade(P, _MainLightPosition.xyz);
                if (island > 0.001) color.rgb = IslandShaded(color.rgb, island, surfaceData.albedo, inputData.normalWS, GetMainLight(inputData.shadowCoord, P, half4(1, 1, 1, 1)));
                if (_Bounce > 0.001)          // a uniform branch: the light of the sunlit sand, on the faces that look down, more on those turned to the side of the sun
                {
                    Light bounceLight = GetMainLight();
                    float3 fromSand = normalize(float3(bounceLight.direction.x, -0.6, bounceLight.direction.z));
                    color.rgb += albedo * bounceLight.color * (_Bounce * (0.45 * saturate(-Nd.y) + 0.75 * saturate(dot(Nd, fromSand))));
                }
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
