#ifndef PRYINGEYES_ISLAND_SHADOW_INCLUDED
#define PRYINGEYES_ISLAND_SHADOW_INCLUDED

// The shadow of the flying island on the sand, on the towers and on what stands on them (DesertSand.shader, DesertProp.shader). The island casts a real shadow into the shadow map, but the map
// only reaches a couple of hundred metres from the camera: beyond that the island would hang over the desert with no shadow at all, like a picture stuck on the sky. Here its outline (the rounded
// rectangle of the plateau, Rules/Desert/DesertIsland.cs, with a torn edge) is traced towards the sun in two slices of its body. Only the light of the sun that the shadow map still lets
// through is taken away, so where the real shadow is there the two do not add up.
// The globals are written by the island every frame (Scripts/Deserto/DesertIslandBody.Scenery.cs); all zero (w of _DSIsland included) when there is no island.

float4 _DSIsland;          // x: the island's origin x, y: the height of its deck, z: its origin z (world), w: the radius of the corners of its plateau (0: no island)
float4 _DSIslandPlate;     // x0, z0, x1, z1 of the plateau in the island's frame (m)

float IslandShadeHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float IslandShadeNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(IslandShadeHash(i), IslandShadeHash(i + float2(1, 0)), f.x), lerp(IslandShadeHash(i + float2(0, 1)), IslandShadeHash(i + float2(1, 1)), f.x), f.y);
}

// how much of the sun the island takes from the point P (0 none, 1 all of it), the sun being towards L
float IslandShade(float3 P, float3 L)
{
    if (_DSIsland.w <= 0.0 || L.y < 0.04) return 0.0;
    float below = _DSIsland.y - P.y;
    if (below < 20.0) return 0.0;          // only what is well under the deck: what stands on the island is shaded by the shadow map alone
    float2 centre = (_DSIslandPlate.xy + _DSIslandPlate.zw) * 0.5;
    float2 half_ = (_DSIslandPlate.zw - _DSIslandPlate.xy) * 0.5 - _DSIsland.w;
    float shade = 0.0;
    // two slices of the body: just under the deck (the whole outline) and 22 m down (where it has drawn in)
    for (int i = 0; i < 2; i++)
    {
        float depth = i == 0 ? 4.0 : 22.0, drawnIn = i == 0 ? 0.5 : 13.0;
        if (below < depth + 1.0) continue;          // a slice under the point cannot shade it
        float t = (below - depth) / L.y;
        float2 q = P.xz + L.xz * t - _DSIsland.xz;
        float2 d = abs(q - centre) - half_;
        float outline = length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - _DSIsland.w + drawnIn;
        float soft = 0.6 + t * 0.009;          // the edge of a shadow is softer the further it is from what casts it
        if (outline > soft + 3.5) continue;          // far from the outline: no noise to work out (most of the desert)
        outline += (IslandShadeNoise(q * 0.13 + i * 7.3) - 0.5) * 5.0 + (IslandShadeNoise(q * 0.41 + 19.0) - 0.5) * 2.0;
        shade = max(shade, (1.0 - smoothstep(-soft, soft, outline)) * (i == 0 ? 1.0 : 0.92));
    }
    return shade;
}

// a lit colour with the share 'shade' (IslandShade) of the sun taken out of it: only what the shadow map still lets through of it (sun: the main light with its shadow at the point)
half3 IslandShaded(half3 colour, float shade, half3 albedo, float3 N, Light sun)
{
    float taken = 0.95 * shade * sun.shadowAttenuation * sun.distanceAttenuation * saturate(dot(N, sun.direction));
    return max(colour - albedo * sun.color * taken, 0.0);
}

#endif
