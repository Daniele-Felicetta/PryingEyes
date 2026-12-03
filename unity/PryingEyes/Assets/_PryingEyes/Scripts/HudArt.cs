using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>The pictures of the HUD, painted by code (no file), in the way of <see cref="PerkIcons"/> and <see cref="GrimoireIcons"/>: every shape is a signed distance (negative inside) sampled
    /// on a square of pixels with a one-pixel soft edge. They are white masks, or white-and-brass when the metal is part of the picture, so the HUD gives the colour with Image.color. Each is
    /// made once, on the first request, and kept: the HUD of every seat shares them.
    /// <list type="bullet">
    /// <item><see cref="Ring"/>: an annulus, for the arcs of the health and of the shield (Image.Type.Filled, radial).</item>
    /// <item><see cref="Medallion"/>: the brass-rimmed dark disc that holds the health: a drop shadow, the body, the groove the arc runs in, the rim lit from the top left and four rivets.</item>
    /// <item><see cref="Shade"/>: a soft dark corner (an elliptical fall-off from a corner), what makes the figures readable on bright sand without a black outline on every letter.</item>
    /// <item><see cref="PlateFill"/> and <see cref="PlateEdge"/>: a rounded plate in two layers (the fill, and its thin edge), both nine-sliced.</item>
    /// <item><see cref="Rule"/>: a hairline that fades at both ends, with a small diamond at its middle (under a title).</item>
    /// <item><see cref="Icon"/>: the small glyphs (holy water, bell, mine, sun, moon, dawn, flame, diamond).</item>
    /// <item><see cref="PadDown"/>: the d-pad with its lower arm lit, the controller button of the carillon and of the mine.</item>
    /// </list></summary>
    public static class HudArt
    {
        public enum Glyph { Holy, Bell, Mine, Sun, Moon, Dawn, Flame, Diamond, Cross }

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Make(string key, int w, int h, System.Func<int, int, Color> pixel, Vector2? pivot = null, Vector4? border = null, float ppu = 100f)
        {
            if (cache.TryGetValue(key, out var hit) && hit != null) return hit;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Hud" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x, y);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = border.HasValue
                ? Sprite.Create(tex, new Rect(0, 0, w, h), pivot ?? new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border.Value)
                : Sprite.Create(tex, new Rect(0, 0, w, h), pivot ?? new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            return cache[key] = sprite;
        }

        /// <summary>Coverage of a pixel from the signed distance to the edge, in pixels (negative inside): one pixel of soft edge.</summary>
        static float Cov(float d) => Mathf.Clamp01(0.5f - d);

        /// <summary>The smooth step between two edges (0 below the first, 1 above the second). Not Mathf.SmoothStep, which takes the two ends of the output and a position from 0 to 1.</summary>
        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static Color32 C(float r, float g, float b, float a) =>
            new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));

        /// <summary>Paints a colour (straight alpha) over the pixel built so far.</summary>
        static void Over(ref Vector4 acc, float r, float g, float b, float a)
        {
            a = Mathf.Clamp01(a);
            if (a <= 0f) return;
            float oa = a + acc.w * (1f - a);
            if (oa <= 0f) return;
            acc.x = (r * a + acc.x * acc.w * (1f - a)) / oa;
            acc.y = (g * a + acc.y * acc.w * (1f - a)) / oa;
            acc.z = (b * a + acc.z * acc.w * (1f - a)) / oa;
            acc.w = oa;
        }

        static Color32 Out(Vector4 v) => C(v.x, v.y, v.z, v.w);

        // ------------------------------------------------------------------ the arcs of the health
        /// <summary>A white annulus between two radii given as fractions of the half side (1 = the edge of the square).</summary>
        public static Sprite Ring(float inner, float outer, int n = 256)
        {
            return Make($"Ring{inner:F3}_{outer:F3}_{n}", n, n, (x, y) =>
            {
                float half = n * 0.5f;
                float r = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                float d = Mathf.Max(r - outer * half, inner * half - r);
                return C(1f, 1f, 1f, Cov(d));
            });
        }

        /// <summary>The body of the health: a dark disc with a brass rim (lit from the top left), a groove for the arc, four rivets and a soft shadow around. The groove runs between 0.54 and 0.80 of the half side.</summary>
        public static Sprite Medallion(int n = 256)
        {
            return Make("Medallion" + n, n, n, (x, y) =>
            {
                float half = n * 0.5f, px = 1f / half;
                float dx = x + 0.5f - half, dy = y + 0.5f - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / half;
                Vector2 dir = r > 0.0001f ? new Vector2(dx, dy) / (r * half) : Vector2.up;
                var acc = new Vector4(0, 0, 0, 0);
                // shadow
                if (r > 0.88f) Over(ref acc, 0f, 0f, 0f, 0.55f * (1f - Smooth(0.88f, 1f, r)));
                // body
                float body = Cov((r - 0.90f) / px);
                float k = Smooth(0f, 0.9f, r);
                Over(ref acc, Mathf.Lerp(0.115f, 0.035f, k), Mathf.Lerp(0.098f, 0.030f, k), Mathf.Lerp(0.088f, 0.028f, k), 0.88f * body);
                // the groove the arc runs in
                float groove = Cov(Mathf.Max(r - 0.80f, 0.54f - r) / px);
                Over(ref acc, 0.018f, 0.014f, 0.014f, 0.72f * groove);
                // a fine brass line at both edges of the groove
                float lineA = Cov((Mathf.Abs(r - 0.545f) - 0.006f) / px), lineB = Cov((Mathf.Abs(r - 0.795f) - 0.006f) / px);
                Over(ref acc, 0.62f, 0.48f, 0.24f, 0.30f * Mathf.Max(lineA, lineB));
                // the rim: brass, lit from the top left
                float rim = Cov(Mathf.Max(r - 0.935f, 0.845f - r) / px);
                float light = 0.5f + 0.5f * Vector2.Dot(dir, new Vector2(-0.55f, 0.84f));
                float shade = Mathf.Lerp(0.40f, 1.12f, Mathf.SmoothStep(0f, 1f, light));
                Over(ref acc, 0.80f * shade, 0.63f * shade, 0.33f * shade, rim);
                // the edges of the rim: dark inside, a bright hairline outside
                Over(ref acc, 0.04f, 0.03f, 0.02f, 0.75f * Cov((Mathf.Abs(r - 0.845f) - 0.006f) / px));
                Over(ref acc, 1f, 0.90f, 0.62f, 0.55f * light * Cov((Mathf.Abs(r - 0.933f) - 0.005f) / px));
                // four rivets on the rim
                for (int i = 0; i < 4; i++)
                {
                    float a = (45f + 90f * i) * Mathf.Deg2Rad;
                    Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.89f;
                    float d = (new Vector2(dx, dy) / half - c).magnitude;
                    Over(ref acc, 0.98f, 0.86f, 0.55f, 0.95f * Cov((d - 0.028f) / px));
                    Over(ref acc, 0.25f, 0.17f, 0.07f, 0.55f * Cov((d - 0.012f) / px));
                }
                return Out(acc);
            });
        }

        // ------------------------------------------------------------------ the shade of a corner
        /// <summary>A soft dark corner: the alpha is largest at the bottom left corner of the picture and falls to nothing along an ellipse that touches the other two sides (flip the Image to put it in another corner).
        /// The colour is almost black with a little warmth; the alpha is given by Image.color.</summary>
        public static Sprite Shade()
        {
            return Make("Shade", 128, 64, (x, y) =>
            {
                float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 64f;
                float d = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Pow(1f - Smooth(0.30f, 1f, d), 1.1f);      // full for the first third, then it fades out to the far edges
                return C(0.02f, 0.016f, 0.014f, a);
            }, new Vector2(0f, 0f));
        }

        /// <summary>A soft dark band to put behind writing: full along most of its length and soft at its top and bottom. With <paramref name="fromEdge"/> it starts full at its left end
        /// (the edge of the screen), fades out to the right and is flat for more of its height (it backs a block of two lines); without it, it fades out at both ends (behind a centred title).
        /// Same colour as <see cref="Shade"/>; the alpha is given by Image.color.</summary>
        public static Sprite Band(bool fromEdge)
        {
            return Make(fromEdge ? "BandEdge" : "BandMid", 128, 64, (x, y) =>
            {
                float u = (x + 0.5f) / 128f, v = Mathf.Abs((y + 0.5f) / 64f * 2f - 1f);
                float along = fromEdge ? 1f - Smooth(BandFull, 1f, u) : 1f - Smooth(0.46f, 1f, Mathf.Abs(u * 2f - 1f));
                return C(0.02f, 0.016f, 0.014f, along * (1f - Smooth(fromEdge ? 0.55f : 0.40f, 1f, v)));
            });
        }

        /// <summary>The part of an edge band (from its left end) that is at full strength: a writing that is to be backed ends before it.</summary>
        public const float BandFull = 0.72f;

        // ------------------------------------------------------------------ plates
        const int PlateN = 64, PlateR = 14;

        static float PlateD(int x, int y, float inset)
        {
            float half = PlateN * 0.5f - inset;
            float qx = Mathf.Abs(x + 0.5f - PlateN * 0.5f) - (half - PlateR), qy = Mathf.Abs(y + 0.5f - PlateN * 0.5f) - (half - PlateR);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - PlateR;
        }

        /// <summary>A white rounded plate to be tinted and nine-sliced (Image.Type.Sliced).</summary>
        public static Sprite PlateFill() =>
            Make("PlateFill", PlateN, PlateN, (x, y) => C(1f, 1f, 1f, Cov(PlateD(x, y, 0.5f))), null, new Vector4(PlateR + 2, PlateR + 2, PlateR + 2, PlateR + 2));

        /// <summary>The thin edge of the same plate (1.5 px), to be tinted brass.</summary>
        public static Sprite PlateEdge() =>
            Make("PlateEdge", PlateN, PlateN, (x, y) => C(1f, 1f, 1f, Cov(Mathf.Abs(PlateD(x, y, 0.8f)) - 0.75f)), null, new Vector4(PlateR + 2, PlateR + 2, PlateR + 2, PlateR + 2));

        // ------------------------------------------------------------------ the hairline
        /// <summary>A hairline that fades towards both ends, with a small diamond at the middle. 256 x 8.</summary>
        public static Sprite Rule() =>
            Make("Rule", 256, 8, (x, y) =>
            {
                float u = (x + 0.5f) / 256f * 2f - 1f;
                float line = Cov(Mathf.Abs(y + 0.5f - 4f) - 0.7f) * Mathf.Pow(1f - Mathf.Abs(u), 0.9f);
                float dia = Cov(Mathf.Abs(x + 0.5f - 128f) + Mathf.Abs(y + 0.5f - 4f) - 3.4f);
                return C(1f, 1f, 1f, Mathf.Max(line, dia));
            });

        /// <summary>A hairline that is full at the left and fades to the right (under the chip of the top left). 256 x 4.</summary>
        public static Sprite RuleFade() =>
            Make("RuleFade", 256, 4, (x, y) =>
            {
                float u = (x + 0.5f) / 256f;
                return C(1f, 1f, 1f, Cov(Mathf.Abs(y + 0.5f - 2f) - 0.6f) * Mathf.Pow(1f - u, 1.2f));
            });

        /// <summary>A row of 'count' segments with a small gap between them (the magazine, as rounds). White, 256 x 4: the bar is stretched to its width and its fill cuts it at a gap.</summary>
        public static Sprite Segments(int count)
        {
            count = Mathf.Clamp(count, 1, 64);
            return Make("Segments" + count, 256, 4, (x, y) =>
            {
                float seg = 256f / count, pos = Mathf.Repeat(x + 0.5f, seg);
                float gap = count > 1 ? Mathf.Clamp(seg * 0.22f, 1f, 3f) : 0f;
                float d = Mathf.Max(gap * 0.5f - pos, pos - (seg - gap * 0.5f));
                return C(1f, 1f, 1f, Cov(d));
            });
        }

        // ------------------------------------------------------------------ the glyphs
        const int GlyphN = 64;

        static float Circle(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;
        static float Seg(Vector2 p, float ax, float ay, float bx, float by, float r)
        {
            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by), pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }
        static float Box(Vector2 p, float x, float y, float hx, float hy, float rr = 0f)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - x) - hx + rr, Mathf.Abs(p.y - y) - hy + rr);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - rr;
        }
        static float Ellipse(Vector2 p, float x, float y, float rx, float ry)
        {
            Vector2 q = new Vector2((p.x - x) / rx, (p.y - y) / ry);
            return (q.magnitude - 1f) * Mathf.Min(rx, ry);
        }
        static float Poly(Vector2 p, params float[] xy)
        {
            int n = xy.Length / 2;
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 vi = new Vector2(xy[i * 2], xy[i * 2 + 1]), vj = new Vector2(xy[j * 2], xy[j * 2 + 1]);
                Vector2 e = vj - vi, w = p - vi;
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, Vector2.Dot(e, e)));
                d = Mathf.Min(d, b.sqrMagnitude);
                if ((vi.y > p.y) != (vj.y > p.y) && p.x < (vj.x - vi.x) * (p.y - vi.y) / (vj.y - vi.y) + vi.x) inside = !inside;
            }
            return (inside ? -1f : 1f) * Mathf.Sqrt(d);
        }
        static float U(float a, float b) => Mathf.Min(a, b);
        static float U(float a, float b, float c) => Mathf.Min(a, Mathf.Min(b, c));
        static float Sub(float a, float b) => Mathf.Max(a, -b);
        static Vector2 Rot(Vector2 p, float deg) { float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad); return new Vector2(c * p.x + s * p.y, -s * p.x + c * p.y); }

        static float Shape(Glyph g, Vector2 p)
        {
            switch (g)
            {
                case Glyph.Holy:
                {
                    float body = Box(p, 0f, -0.22f, 0.46f, 0.46f, 0.24f);
                    float neck = Box(p, 0f, 0.36f, 0.17f, 0.22f);
                    float lip = Box(p, 0f, 0.56f, 0.26f, 0.06f, 0.03f);
                    float cork = Box(p, 0f, 0.72f, 0.14f, 0.10f, 0.04f);
                    float cross = U(Seg(p, 0f, -0.46f, 0f, 0.04f, 0.06f), Seg(p, -0.21f, -0.17f, 0.21f, -0.17f, 0.06f));
                    return Sub(U(body, U(neck, lip), cork), cross);
                }
                case Glyph.Bell:
                {
                    float dome = Mathf.Max(Ellipse(p, 0f, 0.04f, 0.44f, 0.52f), 0.04f - p.y);
                    float skirt = Poly(p, -0.44f, 0.04f, 0.44f, 0.04f, 0.60f, -0.38f, -0.60f, -0.38f);
                    float lip = Box(p, 0f, -0.43f, 0.66f, 0.055f, 0.02f);
                    float clapper = Circle(p, 0f, -0.60f, 0.12f);
                    float loop = Mathf.Abs(Circle(p, 0f, 0.66f, 0.12f)) - 0.045f;
                    return U(U(dome, skirt), U(lip, clapper), loop);
                }
                case Glyph.Mine:
                {
                    float ring = Mathf.Abs(Circle(p, 0f, 0f, 0.42f)) - 0.11f;
                    float hub = Circle(p, 0f, 0f, 0.17f);
                    float spikes = float.MaxValue;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        spikes = Mathf.Min(spikes, Seg(p, Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, Mathf.Cos(a) * 0.84f, Mathf.Sin(a) * 0.84f, 0.075f));
                    }
                    return U(U(ring, hub), spikes);
                }
                case Glyph.Sun:
                {
                    float d = Circle(p, 0f, 0f, 0.30f);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        d = Mathf.Min(d, Seg(p, Mathf.Cos(a) * 0.48f, Mathf.Sin(a) * 0.48f, Mathf.Cos(a) * 0.80f, Mathf.Sin(a) * 0.80f, 0.07f));
                    }
                    return d;
                }
                case Glyph.Moon:
                    return Sub(Circle(p, -0.04f, 0f, 0.62f), Circle(p, 0.30f, 0.16f, 0.52f));
                case Glyph.Dawn:
                {
                    float half = Mathf.Max(Circle(p, 0f, -0.10f, 0.40f), -(p.y + 0.10f));
                    float d = half;
                    for (int k = 0; k <= 4; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        d = Mathf.Min(d, Seg(p, Mathf.Cos(a) * 0.56f, -0.10f + Mathf.Sin(a) * 0.56f, Mathf.Cos(a) * 0.86f, -0.10f + Mathf.Sin(a) * 0.86f, 0.07f));
                    }
                    return U(d, Box(p, 0f, -0.24f, 0.82f, 0.05f, 0.02f));
                }
                case Glyph.Flame:
                {
                    float outer = U(Circle(p, 0f, -0.28f, 0.42f), Poly(p, -0.40f, -0.14f, 0.02f, 0.86f, 0.40f, -0.14f));
                    return Sub(outer, Circle(p, 0f, -0.36f, 0.17f));
                }
                case Glyph.Cross:
                    return U(Seg(p, 0f, -0.7f, 0f, 0.7f, 0.12f), Seg(p, -0.45f, 0.25f, 0.45f, 0.25f, 0.12f));
                default:        // Diamond
                    return Poly(p, 0f, 0.82f, 0.6f, 0f, 0f, -0.82f, -0.6f, 0f);
            }
        }

        /// <summary>A white glyph on a 64 x 64 square (y up, -1..1).</summary>
        public static Sprite Icon(Glyph g) =>
            Make("Glyph" + g, GlyphN, GlyphN, (x, y) =>
            {
                var p = new Vector2((x + 0.5f) / GlyphN * 2f - 1f, (y + 0.5f) / GlyphN * 2f - 1f);
                return C(1f, 1f, 1f, Cov(Shape(g, p) * GlyphN * 0.5f));
            });

        /// <summary>The d-pad of a controller with its lower arm lit: the cross faint, the arm to press in full. White, 64 x 64, as the glyphs.</summary>
        public static Sprite PadDown() =>
            Make("PadDown", GlyphN, GlyphN, (x, y) =>
            {
                var p = new Vector2((x + 0.5f) / GlyphN * 2f - 1f, (y + 0.5f) / GlyphN * 2f - 1f);
                float cross = U(Box(p, 0f, 0f, 0.94f, 0.33f, 0.10f), Box(p, 0f, 0f, 0.33f, 0.94f, 0.10f));
                float arm = Mathf.Max(cross, p.y + 0.31f);                    // what of the cross is under its middle
                return C(1f, 1f, 1f, Mathf.Max(0.40f * Cov(cross * GlyphN * 0.5f), Cov(arm * GlyphN * 0.5f)));
            });

        /// <summary>A plain white square (bars, ticks, fills).</summary>
        public static Sprite White() => PerkIcons.White();
    }
}
