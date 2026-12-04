using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>A small mesh builder for what stands on the flying island (the jetty, the davit, the cleats, the bell, the lever): boxes, beams and cones with a colour in every vertex, for the
    /// shader of the things of the desert (DesertProp.shader: rgb the colour, alpha the sway in the wind, uv.x the light of its own, uv.y the matter).
    ///
    /// Every position is moved up by <see cref="Lift"/>, and the object that holds the mesh is put that much lower: the shader darkens what is near the bottom of an object (it takes it for
    /// something that touches the ground), and the whole island hangs far from any ground.</summary>
    internal sealed class IslandMesh
    {
        public const float Lift = 80f;
        /// <summary>The matters of DesertProp.shader (uv.y of the vertices). Rust is the old iron of the island's works: patches of rust and streaks of it running down.</summary>
        public const float Stone = 0f, Organic = 1f, Smooth = 2f, Rust = 5f;

        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        /// <summary>The matter (uv.y) and the light of its own (uv.x: up to 0.48 a steady glow; from 0.5 a flame) of the vertices that are added from now on.</summary>
        public float surf = Stone, emit;
        /// <summary>The amount of paving (the alpha of the vertices, when the material has _Paving on) of the vertices that are added from now on: 1 where the top of a box is a paved floor.</summary>
        public float pave;

        public int Count => v.Count;

        public int Vert(Vector3 p, Vector3 normal, Color col)
        {
            col.a = pave;
            v.Add(new Vector3(p.x, p.y + Lift, p.z));
            n.Add(normal);
            c.Add(col);
            uv.Add(new Vector2(emit, surf));
            return v.Count - 1;
        }

        public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

        /// <summary>A flat quad, whichever way round its corners are given, with its front towards 'facing'.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 facing, Color col)
        {
            Vector3 nrm = Vector3.Cross(b - a, cc - a);
            if (nrm.sqrMagnitude < 1e-12f) nrm = Vector3.Cross(cc - a, d - a);
            if (nrm.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(nrm, facing) < 0f) { var tmp = b; b = d; d = tmp; nrm = -nrm; }
            nrm.Normalize();
            int i = Vert(a, nrm, col);
            Vert(b, nrm, col); Vert(cc, nrm, col); Vert(d, nrm, col);
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }

        /// <summary>A quad with a normal for every corner (the side of a cone): the corners are given in the order that faces outwards, or the other one (it is turned if needed).</summary>
        void QuadSmooth(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color col)
        {
            Vector3 flat = Vector3.Cross(b - a, cc - a);
            if (flat.sqrMagnitude < 1e-12f) flat = Vector3.Cross(cc - a, d - a);
            if (flat.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(flat, na + nb + nc + nd) < 0f) { var tp = b; b = d; d = tp; var tn = nb; nb = nd; nd = tn; }
            int i = Vert(a, na, col);
            Vert(b, nb, col); Vert(cc, nc, col); Vert(d, nd, col);
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }

        /// <summary>A box with its sides along the axes.</summary>
        public void Box(Vector3 centre, Vector3 size, Color col, bool top = true, bool bottom = true)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float sx, float sy, float sz) => centre + new Vector3(sx * h.x, sy * h.y, sz * h.z);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), Vector3.right, col);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), Vector3.left, col);
            if (top) Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.up, col);
            if (bottom) Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), Vector3.down, col);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward, col);
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), Vector3.back, col);
        }

        /// <summary>A square-section beam from a to b ('wide' across the horizontal, 'high' across the other).</summary>
        public void Beam(Vector3 a, Vector3 b, float wide, float high, Color col)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            d /= len;
            Vector3 side = Vector3.Cross(Vector3.up, d);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(Vector3.right, d);
            side.Normalize();
            Vector3 up = Vector3.Cross(d, side).normalized;
            Vector3 sw = side * (wide * 0.5f), uh = up * (high * 0.5f);
            Vector3 a0 = a - sw - uh, a1 = a + sw - uh, a2 = a + sw + uh, a3 = a - sw + uh;
            Vector3 b0 = b - sw - uh, b1 = b + sw - uh, b2 = b + sw + uh, b3 = b - sw + uh;
            Quad(a0, a1, b1, b0, -up, col);
            Quad(a3, a2, b2, b3, up, col);
            Quad(a0, a3, b3, b0, -side, col);
            Quad(a1, a2, b2, b1, side, col);
            Quad(a0, a1, a2, a3, -d, col);
            Quad(b0, b1, b2, b3, d, col);
        }

        /// <summary>A cone with its ends cut (a cylinder when the radii are equal) from the centre of one end to the centre of the other, round and smooth.</summary>
        public void Frustum(Vector3 a, Vector3 b, float ra, float rb, int segs, Color col, bool capA = true, bool capB = true, bool inward = false)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-4f || segs < 3) return;
            axis /= len;
            Vector3 u = Mathf.Abs(axis.y) < 0.9f ? Vector3.Cross(axis, Vector3.up).normalized : Vector3.Cross(axis, Vector3.right).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            float slope = (ra - rb) / len;
            Vector3 Radial(int k) { float th = k * 2f * Mathf.PI / segs; return u * Mathf.Cos(th) + w * Mathf.Sin(th); }
            for (int k = 0; k < segs; k++)
            {
                Vector3 r0 = Radial(k), r1 = Radial(k + 1);
                Vector3 n0 = (r0 + axis * slope).normalized, n1 = (r1 + axis * slope).normalized;
                if (inward) { n0 = -n0; n1 = -n1; }          // the wall seen from the inside (a hollow shape: culling hides the inside of an outward wall)
                QuadSmooth(a + r0 * ra, b + r0 * rb, b + r1 * rb, a + r1 * ra, n0, n0, n1, n1, col);
            }
            if (capA && ra > 0f) Cap(a, -axis, ra, u, w, segs, col);
            if (capB && rb > 0f) Cap(b, axis, rb, u, w, segs, col);
        }

        void Cap(Vector3 centre, Vector3 outward, float r, Vector3 u, Vector3 w, int segs, Color col)
        {
            int cc = Vert(centre, outward, col);
            int first = v.Count;
            for (int k = 0; k < segs; k++)
            {
                float th = k * 2f * Mathf.PI / segs;
                Vert(centre + (u * Mathf.Cos(th) + w * Mathf.Sin(th)) * r, outward, col);
            }
            for (int k = 0; k < segs; k++)
            {
                int p = first + k, q = first + (k + 1) % segs;
                Vector3 flat = Vector3.Cross(v[p] - v[cc], v[q] - v[cc]);
                if (Vector3.Dot(flat, outward) > 0f) Tri(cc, p, q); else Tri(cc, q, p);
            }
        }

        /// <summary>The round grip at the end of a lever, with its middle at 'at' and a radius 'r' (a cylinder with its edges taken off): a box there looked like a toy brick.</summary>
        public void Knob(Vector3 at, float r, Color col)
        {
            float wasSurf = surf;
            surf = Smooth;
            Vector3 low = at - Vector3.up * (r * 0.45f), high = at + Vector3.up * (r * 0.45f);
            Frustum(at - Vector3.up * r, low, r * 0.5f, r, 10, col, true, false);
            Frustum(low, high, r, r, 10, col, false, false);
            Frustum(high, at + Vector3.up * r, r, r * 0.5f, 10, col, false, true);
            surf = wasSurf;
        }

        /// <summary>A lantern that stands with its floor at 'at' (or hangs with it there): an iron floor and four corner bars, the glass between them that shines with its own light, a hipped iron roof and a
        /// knob on top. 'w' is the width of the floor and 'h' the height of the box under the roof's top (the knob rises 7% above it).</summary>
        public void Lantern(Vector3 at, float w, float h, Color iron, Color glass)
        {
            float wasEmit = emit, wasSurf = surf;
            surf = Smooth;
            emit = 0f;
            Box(at + new Vector3(0f, h * 0.05f, 0f), new Vector3(w, h * 0.1f, w), iron);
            float bar = w * 0.11f, off = (w - bar) * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(at + new Vector3(sx * off, h * 0.41f, sz * off), new Vector3(bar, h * 0.62f, bar), iron);
            emit = 0.46f;
            float pane = w - bar * 1.3f;
            Box(at + new Vector3(0f, h * 0.41f, 0f), new Vector3(pane, h * 0.62f, pane), glass, false, false);
            emit = 0f;
            Box(at + new Vector3(0f, h * 0.745f, 0f), new Vector3(w, h * 0.05f, w), iron);
            Frustum(at + new Vector3(0f, h * 0.77f, 0f), at + new Vector3(0f, h * 0.97f, 0f), w * 0.70f, w * 0.17f, 8, iron);
            Box(at + new Vector3(0f, h * 1.01f, 0f), new Vector3(w * 0.15f, h * 0.12f, w * 0.15f), iron);
            emit = wasEmit; surf = wasSurf;
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
