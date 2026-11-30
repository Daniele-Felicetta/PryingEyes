using System;

namespace PryingEyes.Deserto
{
    /// <summary>The body of the flying island (no Unity, checked by <c>tools/desertlab</c>): a flat deck with the outline of <see cref="DesertIsland.RoundedBox"/>, a sheer lip of rock under its
    /// edge and an underside that narrows to a tip <see cref="DesertIsland.Thickness"/> metres under the deck, rough with the noise of the world's seed. Everything is in the island frame
    /// (metres, the church floor at y = 0, the deck at <see cref="DesertIsland.DeckY"/>).
    ///
    /// The mesh is built in rings round the middle of the plateau, from the outline to the tip: the deck (flat, with a few rings to hold the colours of the moss and the paving), the lip (a wall
    /// with hard edges) and the underside. The same arrays are the visible rock and its collider, so that what the eye takes for ground is ground.</summary>
    public static class DesertIslandGen
    {
        /// <summary>The number of segments round the plateau.</summary>
        public const int Around = 128;
        /// <summary>The height of the sheer wall under the edge of the deck (m).</summary>
        public const float Lip = 5f;
        /// <summary>How far the lip tapers in under the deck (a fraction of the outline): the rock does not hang straight down but gathers at once.</summary>
        const float LipTuck = 0.012f;

        /// <summary>The fractions of the way from the middle to the outline at which the deck has a ring of vertices (the middle itself is one more vertex).</summary>
        static readonly float[] DeckU = { 0.38f, 0.62f, 0.80f, 0.91f, 0.965f, 1f };
        /// <summary>The same for the underside, from the outline in to the tip (the tip is one more vertex).</summary>
        static readonly float[] UnderU = { 1f, 0.955f, 0.905f, 0.85f, 0.79f, 0.73f, 0.67f, 0.61f, 0.55f, 0.49f, 0.43f, 0.37f, 0.31f, 0.25f, 0.19f, 0.13f, 0.08f, 0.04f };

        public static int DeckRings => DeckU.Length;
        public static int UnderRings => UnderU.Length;

        // ------------------------------------------------------------------ the shape as a function of the plan
        /// <summary>The distance from the middle of the plateau to its outline along the angle theta (m).</summary>
        public static float EdgeRadius(float theta)
        {
            float dx = (float)Math.Cos(theta), dz = (float)Math.Sin(theta);
            float cx = DesertIsland.PlateauCentreX, cz = DesertIsland.PlateauCentreZ;
            float lo = 0f, hi = 400f;
            for (int i = 0; i < 34; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (DesertIsland.RoundedBox(cx + dx * mid, cz + dz * mid) <= 0f) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>How far under the deck the rock reaches at the point (x, z) of the plateau (m, positive): the lip at the outline, the full thickness at the tip, between them a bowl
        /// that is rough with noise (and smooth at both ends, so that the tip is exactly the lowest point and the lip is clean).</summary>
        public static float Depth(float x, float z, int seed)
        {
            float cx = DesertIsland.PlateauCentreX, cz = DesertIsland.PlateauCentreZ;
            float dx = x - cx, dz = z - cz;
            float r = (float)Math.Sqrt(dx * dx + dz * dz);
            if (r < 0.001f) return DesertIsland.Thickness;
            float edge = EdgeRadius((float)Math.Atan2(dz, dx));
            return Depth(x, z, Math.Min(1f, r / edge), seed);
        }

        /// <summary>The same for a point given by its fraction u of the way to the outline (0 the tip, 1 the outline).</summary>
        public static float Depth(float x, float z, float u, int seed)
        {
            float t = 1f - Math.Max(0f, Math.Min(1f, u));
            float body = (DesertIsland.Thickness - Lip) * (float)Math.Pow(t, 0.78);
            float rough = (DesertNoise.Fbm(x * 0.055f + 11f, z * 0.055f - 7f, seed + 5, 4) - 0.5f) * 2f;      // -1..1
            float ridges = (DesertNoise.Fbm(x * 0.17f - 3f, z * 0.17f + 19f, seed + 9, 2) - 0.5f) * 2f;
            // a few long tongues of rock that hang lower than the bowl round them: from far away they are what makes the underside look like rock and not like a dish
            float spur = Math.Max(0f, DesertNoise.Fbm(x * 0.038f + 31f, z * 0.038f - 17f, seed + 13, 3) - 0.54f);
            float window = 4f * t * (1f - t);                                                                   // 0 at the lip and at the tip, 1 half way
            // a tongue never reaches further than 60% of what is left between the bowl and the full thickness: the tip stays the one lowest point of the rock, and the rock beside it keeps
            // its distance from whatever stands under the island (the same margin that ISLAND_FLIES_OVER_EVERYTHING measures)
            // (the relief was drawn for a rock 74 m thick: it scales with the thickness, so that a lower island is as lumpy as the first one)
            float scale = DesertIsland.Thickness / 74f;
            float extra = Math.Min(window * scale * (rough * 17f + ridges * 5.5f + spur * spur * 600f), 0.6f * (DesertIsland.Thickness - Lip - body));
            float d = Lip + body + extra;
            return Math.Max(Lip, Math.Min(DesertIsland.Thickness, d));
        }

        /// <summary>How much the rock is drawn in at the angle theta and the fraction u of the way to the outline (1: not at all; never less than 0.88). It changes slowly round the island and from one ring
        /// to the next (so that the rings never cross), and it is 1 at the lip and at the tip: the outline of the island is a rounded rectangle, the rock under it is lumpy.</summary>
        static float Tuck(float theta, float u, int seed)
        {
            float t = 1f - Math.Max(0f, Math.Min(1f, u));
            float window = 4f * t * (1f - t);
            float n = DesertNoise.Fbm((float)Math.Cos(theta) * 1.7f + u * 2.9f + 7f, (float)Math.Sin(theta) * 1.7f - u * 2.1f - 3f, seed + 41, 3);
            return 1f - 0.12f * window * Math.Max(0f, Math.Min(1f, (n - 0.25f) * 1.8f));
        }

        /// <summary>The y of the underside of the island at a point of the plan (island frame, m): the deck minus <see cref="Depth(float, float, int)"/>. The top of the rock at the point of the
        /// outline is the deck itself.</summary>
        public static float UndersideY(float x, float z, int seed) => DesertIsland.DeckY - Depth(x, z, seed);

        // ------------------------------------------------------------------ the mesh
        /// <summary>The body as flat arrays (so that this file needs no Unity): positions in metres, a colour for every vertex, and the triangles (front faces are clockwise, as in Unity).</summary>
        public sealed class Body
        {
            public float[] x, y, z;
            public float[] r, g, b;
            /// <summary>The amount of paving at every vertex (0 bare rock or turf, 1 paving): the shader draws slabs where it is above one half and the face looks up.</summary>
            public float[] a;
            public int[] tris;
            /// <summary>The first triangle of the lip and of the underside (the deck comes first).</summary>
            public int lipFirst, underFirst;
            public int VertexCount => x.Length;
            public int TriangleCount => tris.Length / 3;
            /// <summary>The lowest point of the body (m, island frame).</summary>
            public float LowestY { get { float m = float.MaxValue; for (int i = 0; i < y.Length; i++) m = Math.Min(m, y[i]); return m; } }
        }

        public static Body Build(int seed)
        {
            int A = Around, nd = DeckU.Length, nu = UnderU.Length;
            // vertices: deck middle, deck rings, lip top ring, lip bottom ring, underside rings, tip
            int vDeckMid = 0, vDeck = 1, vLipTop = vDeck + nd * A, vLipBot = vLipTop + A, vUnder = vLipBot + A, vTip = vUnder + nu * A, total = vTip + 1;
            var b = new Body { x = new float[total], y = new float[total], z = new float[total], r = new float[total], g = new float[total], b = new float[total], a = new float[total] };
            float cx = DesertIsland.PlateauCentreX, cz = DesertIsland.PlateauCentreZ;
            var edge = new float[A];
            for (int i = 0; i < A; i++) edge[i] = EdgeRadius(i * 2f * (float)Math.PI / A);

            void Put(int v, float x, float y, float z, float cr, float cg, float cb, float pave = 0f) { b.x[v] = x; b.y[v] = y; b.z[v] = z; b.r[v] = cr; b.g[v] = cg; b.b[v] = cb; b.a[v] = pave; }
            float deckY = DesertIsland.DeckY;

            // the deck: paving round the cathedral, moss and turf towards the edge
            Put(vDeckMid, cx, deckY, cz, 0.36f, 0.33f, 0.28f, 1f);
            for (int j = 0; j < nd; j++)
                for (int i = 0; i < A; i++)
                {
                    float th = i * 2f * (float)Math.PI / A, u = DeckU[j];
                    float x = cx + (float)Math.Cos(th) * edge[i] * u, z = cz + (float)Math.Sin(th) * edge[i] * u;
                    DeckColour(x, z, u, seed, out float cr, out float cg, out float cb, out float pv);
                    Put(vDeck + j * A + i, x, deckY, z, cr, cg, cb, pv);
                }
            // the lip: a wall that tucks in a little as it goes down
            for (int i = 0; i < A; i++)
            {
                float th = i * 2f * (float)Math.PI / A;
                float xo = cx + (float)Math.Cos(th) * edge[i], zo = cz + (float)Math.Sin(th) * edge[i];
                float xi = cx + (float)Math.Cos(th) * edge[i] * (1f - LipTuck), zi = cz + (float)Math.Sin(th) * edge[i] * (1f - LipTuck);
                RockColour(xo, zo, 1f, 0f, seed, out float cr, out float cg, out float cb);
                Put(vLipTop + i, xo, deckY, zo, cr * 1.08f, cg * 1.08f, cb * 1.08f);
                Put(vLipBot + i, xi, deckY - Lip, zi, cr, cg, cb);
            }
            // the underside: the rings of rock down to the tip
            for (int j = 0; j < nu; j++)
                for (int i = 0; i < A; i++)
                {
                    float th = i * 2f * (float)Math.PI / A, u = UnderU[j], tuck = j == 0 ? 1f : Tuck(th, u, seed);
                    float x = cx + (float)Math.Cos(th) * edge[i] * u * tuck, z = cz + (float)Math.Sin(th) * edge[i] * u * tuck;
                    float depth = j == 0 ? Lip : Depth(x, z, u, seed);
                    if (j == 0) { x = b.x[vLipBot + i]; z = b.z[vLipBot + i]; }
                    RockColour(x, z, u, depth, seed, out float cr, out float cg, out float cb);
                    Put(vUnder + j * A + i, x, deckY - depth, z, cr, cg, cb);
                }
            RockColour(cx, cz, 0f, DesertIsland.Thickness, seed, out float tr, out float tg, out float tb);
            Put(vTip, cx, deckY - DesertIsland.Thickness, cz, tr, tg, tb);

            // the triangles
            var t = new System.Collections.Generic.List<int>(total * 6);
            void Tri(int p, int q, int s) { t.Add(p); t.Add(q); t.Add(s); }
            // deck, seen from above: inner_i, inner_i+1, outer_i+1 and inner_i, outer_i+1, outer_i
            for (int i = 0; i < A; i++)
            {
                int n = (i + 1) % A;
                Tri(vDeckMid, vDeck + n, vDeck + i);                       // the middle fan
            }
            for (int j = 0; j + 1 < nd; j++)
                for (int i = 0; i < A; i++)
                {
                    int n = (i + 1) % A, a = vDeck + j * A + i, bb = vDeck + j * A + n, c = vDeck + (j + 1) * A + n, d = vDeck + (j + 1) * A + i;
                    Tri(a, bb, c); Tri(a, c, d);
                }
            b.lipFirst = t.Count / 3;
            // the lip, seen from outside; its top ring is a separate set of vertices from the last ring of the deck, so that the edge between them is hard
            for (int i = 0; i < A; i++)
            {
                int n = (i + 1) % A;
                Tri(vLipTop + i, vLipTop + n, vLipBot + n); Tri(vLipTop + i, vLipBot + n, vLipBot + i);
            }
            b.underFirst = t.Count / 3;
            // the underside, seen from below: here the first ring of a quad is the outer one (the opposite of the deck), so the same order faces down
            for (int j = 0; j + 1 < nu; j++)
                for (int i = 0; i < A; i++)
                {
                    int n = (i + 1) % A, a = vUnder + j * A + i, bb = vUnder + j * A + n, c = vUnder + (j + 1) * A + n, d = vUnder + (j + 1) * A + i;
                    Tri(a, bb, c); Tri(a, c, d);
                }
            for (int i = 0; i < A; i++)
            {
                int n = (i + 1) % A;
                Tri(vUnder + (nu - 1) * A + i, vUnder + (nu - 1) * A + n, vTip);   // the fan round the tip
            }
            b.tris = t.ToArray();
            return b;
        }

        /// <summary>The colour of the deck at a point (a fraction u of the way to the edge): old paving round the cathedral and the churchyard, and towards the edge dry turf with patches of bare earth.
        /// (Linear colours, like those of the stones of the desert: a sandstone is 0.27 to 0.52 here.)</summary>
        static void DeckColour(float x, float z, float u, int seed, out float r, out float g, out float b, out float pave)
        {
            float n = DesertNoise.Fbm(x * 0.09f + 3f, z * 0.09f - 5f, seed + 21, 3);
            float patch = DesertNoise.Fbm(x * 0.035f - 9f, z * 0.035f + 4f, seed + 25, 3);
            float turfAt = DesertNoise.Smooth(0.80f, 1.0f, u + (n - 0.5f) * 0.30f);
            float turf = DesertNoise.Smooth(0.38f, 0.62f, patch);
            float paving = 0.80f + 0.34f * n;
            float er = DesertNoise.Lerp(0.30f, 0.15f, turf), eg = DesertNoise.Lerp(0.24f, 0.27f, turf), eb = DesertNoise.Lerp(0.14f, 0.07f, turf);
            r = DesertNoise.Lerp(0.36f * paving, er, turfAt);
            g = DesertNoise.Lerp(0.33f * paving, eg, turfAt);
            b = DesertNoise.Lerp(0.28f * paving, eb, turfAt);
            pave = 1f - turfAt;          // slabs where the deck is paved, none on the turf and the bare earth of the edge
        }

        /// <summary>How much the rock hangs lower here than the bowl round it (-1 a hollow, 1 a bulge): the same noise that moves the underside (<see cref="Depth(float, float, float, int)"/>), so that
        /// the colour can darken the hollows (where the light does not reach) and let the bulges catch it.</summary>
        static float Relief(float x, float z, float u, int seed)
        {
            float t = 1f - Math.Max(0f, Math.Min(1f, u));
            float window = 4f * t * (1f - t);
            float rough = (DesertNoise.Fbm(x * 0.055f + 11f, z * 0.055f - 7f, seed + 5, 4) - 0.5f) * 2f;
            float ridges = (DesertNoise.Fbm(x * 0.17f - 3f, z * 0.17f + 19f, seed + 9, 2) - 0.5f) * 2f;
            float spur = Math.Max(0f, DesertNoise.Fbm(x * 0.038f + 31f, z * 0.038f - 17f, seed + 13, 3) - 0.54f);
            return window * Math.Max(-1f, Math.Min(1f, rough * 0.6f + ridges * 0.25f + spur * 4f));
        }

        /// <summary>The colour of the rock: warm sandstone under the lip, terracotta red-brown in the middle, a dark grey-brown towards the tip; thick strata with thin ones inside them, patches,
        /// streaks that run down the rock (they depend on the place on the plan and not on the depth), darker hollows and lighter bulges, and dark olive moss under the edge of the deck.</summary>
        static void RockColour(float x, float z, float u, float depth, int seed, out float r, out float g, out float b)
        {
            float n = DesertNoise.Fbm(x * 0.07f + 5f, z * 0.07f + depth * 0.05f, seed + 33, 3);
            float streak = DesertNoise.Fbm(x * 0.30f + 9f, z * 0.30f - 4f, seed + 37, 2);
            float k = DesertNoise.Smooth(0f, DesertIsland.Thickness, depth);
            float band = 0.5f + 0.5f * (float)Math.Sin(depth * 0.50f + n * 5.5f);
            float fine = 0.5f + 0.5f * (float)Math.Sin(depth * 2.1f + streak * 6f);
            float hollow = 0.88f + 0.22f * Relief(x, z, u, seed);
            float s = (0.80f + 0.30f * n + 0.36f * (band - 0.5f) + 0.16f * (fine - 0.5f) + 0.22f * (streak - 0.5f)) * hollow;
            float mid = 4f * k * (1f - k);
            float r0 = DesertNoise.Lerp(0.44f, 0.12f, k) + 0.05f * mid, g0 = DesertNoise.Lerp(0.27f, 0.09f, k) - 0.015f * mid, b0 = DesertNoise.Lerp(0.15f, 0.08f, k) - 0.04f * mid;
            float moss = (1f - DesertNoise.Smooth(0.5f, 7.5f, depth)) * DesertNoise.Smooth(0.30f, 0.62f, streak + (n - 0.5f) * 0.4f);
            r = DesertNoise.Lerp(r0 * s, 0.13f, moss * 0.85f);
            g = DesertNoise.Lerp(g0 * s, 0.17f, moss * 0.85f);
            b = DesertNoise.Lerp(b0 * s, 0.07f, moss * 0.85f);
        }
    }
}
