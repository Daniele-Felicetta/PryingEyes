using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The rock of the flying island and what is fixed on it: the deck with its edge and the long tapering body under it (<see cref="DesertIslandGen"/> makes the shape, here it
    /// becomes a mesh that is both seen and walked on), the stone jetty that leaves the south edge, the davit at its end that holds the pulley of the climbing rope, and the twelve cleats on
    /// the edge where the men's ropes are tied (each with its small post over which the rope turns, so that it clears the edge).</summary>
    public sealed partial class DesertIslandBody
    {
        Material propMaterial, rockMaterial;
        Mesh rockMesh, fixturesMesh;

        /// <summary>The grain of the rock, relative to that of a stone (DesertProp.shader, _DetailScale): the patches are a few metres across, the layers a few metres thick.</summary>
        const float RockDetailScale = 0.07f;
        /// <summary>What is left of the low fog (DesertProp.shader, _FogMul) for what hangs 200 m up: the dust is a layer on the ground, and the standard fog would turn a dark rock into a pale cut-out.</summary>
        const float IslandFogMul = 0.4f;

        static readonly Color Paving = new Color(0.38f, 0.34f, 0.29f), PierStone = new Color(0.44f, 0.39f, 0.32f), PierDark = new Color(0.33f, 0.29f, 0.25f),
            Timber = new Color(0.30f, 0.20f, 0.12f), Iron = new Color(0.16f, 0.16f, 0.17f), IronLight = new Color(0.30f, 0.29f, 0.28f), Lamp = new Color(1f, 0.74f, 0.32f);

        /// <summary>Where the rope of man k leaves the post at the edge (island frame): over the small roller, the highest point of its way over the edge.</summary>
        public static Vector3 FairleadTop(int k) => new Vector3(DesertIsland.AnchorX(k), 0.98f, DesertIsland.PlateauZ0 + 0.02f);
        /// <summary>Where the rope of man k is tied to its cleat (island frame).</summary>
        public static Vector3 CleatTie(int k) { DesertIsland.AnchorPoint(k, out float x, out float y, out float z); return new Vector3(x, y, z); }

        void BuildRock()
        {
            // two materials of the same shader: the rock (a big grain, and the slabs of the deck) and the things fixed on it (the grain of a stone; the top of the jetty is paved like the deck)
            propMaterial = DesertScatter.PropMaterial(true);
            propMaterial.SetFloat("_Paving", 1f);
            propMaterial.SetFloat("_FogMul", IslandFogMul);
            propMaterial.SetFloat("_Bounce", 0.4f);
            rockMaterial = DesertScatter.PropMaterial(true);
            rockMaterial.SetFloat("_Paving", 1f);
            rockMaterial.SetFloat("_DetailScale", RockDetailScale);
            rockMaterial.SetFloat("_FogMul", IslandFogMul);          // 200 m up it is over the dust: the island keeps its colours (and its shading) from far away
            rockMaterial.SetFloat("_Bounce", 0.55f);          // the sun cannot reach what looks down: the sand lights it from below
            rockMaterial.SetFloat("_Smooth", 0f);          // a wall seen at a glance reflects the whole sky when it has the least shine (Fresnel): rough rock, a hundred metres of it, came out the colour of the haze
            var body = DesertIslandGen.Build(seed);
            rockMesh = RockMesh(body);
            var go = new GameObject("Roccia");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = rockMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            go.AddComponent<MeshCollider>().sharedMesh = rockMesh;      // the deck is what the eye takes for ground, and it is ground
        }

        /// <summary>The body as a Unity mesh: the colours of the shape, a normal for every vertex from the faces round it (the edge between the deck and the lip stays hard, because they do not
        /// share vertices), the lip and the underside joined where they meet.</summary>
        static Mesh RockMesh(DesertIslandGen.Body b)
        {
            int nv = b.VertexCount;
            var pos = new Vector3[nv];
            var col = new Color32[nv];
            var uv = new Vector2[nv];
            var nrm = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                pos[i] = new Vector3(b.x[i], b.y[i] + IslandMesh.Lift, b.z[i]);
                col[i] = new Color(b.r[i], b.g[i], b.b[i], b.a[i]);          // linear colours, like the stones of the desert (PropMeshes): the generator picks them in that range; alpha is the amount of paving
                uv[i] = new Vector2(0f, IslandMesh.Stone);
            }
            var tri = b.tris;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 fn = Vector3.Cross(pos[tri[i + 1]] - pos[tri[i]], pos[tri[i + 2]] - pos[tri[i]]);
                nrm[tri[i]] += fn; nrm[tri[i + 1]] += fn; nrm[tri[i + 2]] += fn;
            }
            int around = DesertIslandGen.Around, lipTop = 1 + DesertIslandGen.DeckRings * around, lipBottom = lipTop + around, under = lipBottom + around;
            for (int i = 0; i < around; i++)
            {
                Vector3 sum = nrm[lipBottom + i] + nrm[under + i];
                nrm[lipBottom + i] = sum; nrm[under + i] = sum;
            }
            for (int i = 0; i < nv; i++) nrm[i] = nrm[i].sqrMagnitude > 1e-12f ? nrm[i].normalized : Vector3.up;
            var mesh = new Mesh { name = "Isola: roccia" };
            if (nv > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void BuildJetty()
        {
            var m = new IslandMesh();
            float top = DesertIsland.DeckY, x0 = DesertIsland.JettyX, hw = DesertIsland.JettyHalfWidth;
            float z0 = DesertIsland.PlateauZ0, z1 = DesertIsland.JettyEndZ, len = DesertIsland.JettyLength, zc = (z0 + z1) * 0.5f;

            // the pier: three steps that taper under the deck, so that it reads as rock cut into a pier and not as a plank
            m.surf = IslandMesh.Stone;
            m.pave = 1f;
            m.Box(new Vector3(x0, top - 1.5f, zc), new Vector3(hw * 2f, 3.0f, len), Paving);
            m.pave = 0f;
            m.Box(new Vector3(x0, top - 3.7f, zc - 0.4f), new Vector3(hw * 2f - 1.0f, 1.5f, len - 2.6f), PierStone);
            m.Box(new Vector3(x0, top - 5.1f, zc - 0.8f), new Vector3(hw * 2f - 2.0f, 1.4f, len - 5.4f), PierDark);
            // the low walls on both sides, and the two pillars at the end
            float wallZ = zc - 0.2f, wallLen = len - 1.2f;
            m.Box(new Vector3(x0 - (hw - 0.2f), top + 0.45f, wallZ), new Vector3(0.4f, 0.9f, wallLen), PierStone);
            m.Box(new Vector3(x0 + (hw - 0.2f), top + 0.45f, wallZ), new Vector3(0.4f, 0.9f, wallLen), PierStone);
            float pz = z1 + 0.5f, pillarX = hw - 0.35f;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(x0 + s * pillarX, top + 2.6f, pz), new Vector3(0.6f, 5.2f, 0.6f), PierStone);
                m.Box(new Vector3(x0 + s * pillarX, top + 5.3f, pz), new Vector3(0.82f, 0.22f, 0.82f), PierDark);
            }

            // the davit: a timber across the pillars, an arm that reaches past the end, and the pulley (its wheel's lowest point is where the climbing rope hangs from)
            m.surf = IslandMesh.Organic;
            float beamY = top + 5.5f, ropeZ = DesertIsland.RopeZ, wheelY = DesertIsland.RopeTopHeight + 0.25f;
            m.Beam(new Vector3(x0 - pillarX - 0.3f, beamY, pz), new Vector3(x0 + pillarX + 0.3f, beamY, pz), 0.3f, 0.34f, Timber);
            m.Beam(new Vector3(x0, beamY, pz), new Vector3(x0, beamY, ropeZ - 0.25f), 0.24f, 0.28f, Timber);
            m.Beam(new Vector3(x0, beamY - 0.1f, pz + 0.55f), new Vector3(x0, beamY - 0.1f, ropeZ + 0.1f), 0.16f, 0.16f, Timber);
            m.surf = IslandMesh.Smooth;
            m.Frustum(new Vector3(x0 - 0.1f, wheelY, ropeZ), new Vector3(x0 + 0.1f, wheelY, ropeZ), 0.25f, 0.25f, 16, IronLight);
            m.Frustum(new Vector3(x0 - 0.26f, wheelY, ropeZ), new Vector3(x0 + 0.26f, wheelY, ropeZ), 0.04f, 0.04f, 8, Iron);
            m.Box(new Vector3(x0 - 0.17f, (beamY + wheelY) * 0.5f, ropeZ), new Vector3(0.04f, beamY - wheelY + 0.1f, 0.14f), Iron);
            m.Box(new Vector3(x0 + 0.17f, (beamY + wheelY) * 0.5f, ropeZ), new Vector3(0.04f, beamY - wheelY + 0.1f, 0.14f), Iron);
            // a lantern on each pillar: it is what one finds at night from far down
            m.emit = 0.46f;
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(x0 + s * pillarX, top + 5.62f, pz), new Vector3(0.3f, 0.36f, 0.3f), Lamp);
            m.emit = 0f;

            // the twelve cleats on the south edge and the post of each, where its rope turns over the edge
            for (int k = 0; k < DesertIsland.MaxMen; k++)
            {
                float x = DesertIsland.AnchorX(k), cz = DesertIsland.AnchorZ;
                // a mooring cleat, not a mushroom: a stone foot, an iron collar, a slim post and a bar across its top that runs the way the rope goes (the tie is on the bar, DesertIsland.AnchorHeight)
                m.surf = IslandMesh.Stone;
                m.Frustum(new Vector3(x, top, cz), new Vector3(x, 0.42f, cz), 0.38f, 0.30f, 10, PierStone, false, true);
                m.surf = IslandMesh.Smooth;
                m.Frustum(new Vector3(x, 0.42f, cz), new Vector3(x, 0.52f, cz), 0.35f, 0.35f, 10, IronLight);
                m.Frustum(new Vector3(x, 0.52f, cz), new Vector3(x, 1.02f, cz), 0.15f, 0.11f, 8, Iron);
                m.Box(new Vector3(x, 1.08f, cz), new Vector3(0.16f, 0.14f, 0.84f), IronLight);
                m.Box(new Vector3(x, 1.12f, cz - 0.4f), new Vector3(0.2f, 0.2f, 0.12f), Iron);
                m.Box(new Vector3(x, 1.12f, cz + 0.4f), new Vector3(0.2f, 0.2f, 0.12f), Iron);
                Vector3 f = FairleadTop(k);
                m.Box(new Vector3(x, 0.42f, f.z), new Vector3(0.16f, 0.88f, 0.16f), Iron);
                m.Frustum(new Vector3(x - 0.22f, 0.91f, f.z), new Vector3(x + 0.22f, 0.91f, f.z), 0.07f, 0.07f, 8, IronLight);
            }

            fixturesMesh = m.ToMesh("Isola: molo e attrezzi");
            var go = new GameObject("Molo e attrezzi");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = fixturesMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = propMaterial;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;

            // what is touched: the pier, its walls, the pillars and the cleats (no more than boxes)
            var solid = new GameObject("Molo (collisione)").transform;
            solid.SetParent(transform, false);
            void Block(Vector3 centre, Vector3 size) { var bc = solid.gameObject.AddComponent<BoxCollider>(); bc.center = centre; bc.size = size; }
            Block(new Vector3(x0, top - 1.5f, zc), new Vector3(hw * 2f, 3.0f, len));
            Block(new Vector3(x0 - (hw - 0.2f), top + 0.45f, wallZ), new Vector3(0.4f, 0.9f, wallLen));
            Block(new Vector3(x0 + (hw - 0.2f), top + 0.45f, wallZ), new Vector3(0.4f, 0.9f, wallLen));
            for (int s = -1; s <= 1; s += 2) Block(new Vector3(x0 + s * pillarX, top + 2.6f, pz), new Vector3(0.6f, 5.2f, 0.6f));
            for (int k = 0; k < DesertIsland.MaxMen; k++) Block(new Vector3(DesertIsland.AnchorX(k), 0.58f, DesertIsland.AnchorZ), new Vector3(0.6f, 1.2f, 0.6f));
        }
    }
}
