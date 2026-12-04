using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The rock of the flying island and what is fixed on it: the deck with its edge and the long tapering body under it (<see cref="DesertIslandGen"/> makes the shape, here it
    /// becomes a mesh that is both seen and walked on), the stone jetty that leaves the south edge, the davit at its end that holds the pulley of the climbing rope, and the twelve cleats on
    /// the edge where the men's ropes are tied (each with its small post over which the rope turns, so that it clears the edge).</summary>
    public sealed partial class DesertIslandBody
    {
        Material propMaterial, rockMaterial, groundMaterial;
        Texture2D groundMap;
        Mesh rockMesh, slabMesh, chipMesh, ledgeMesh, bulgeMesh, fixturesMesh;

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
            rockMaterial.SetFloat("_Bounce", 0.42f);          // the sun cannot reach what looks down: the sand lights it from below (more, and the underside lost its relief)
            rockMaterial.SetFloat("_Smooth", 0f);          // a wall seen at a glance reflects the whole sky when it has the least shine (Fresnel): rough rock, a hundred metres of it, came out the colour of the haze
            rockMaterial.SetFloat("_Cliff", 1f);          // beds and cracks drawn per pixel on the faces that do not look up
            RockPhoto(rockMaterial, 0.7f, 6.5f);
            groundMaterial = GroundMaterial();
            var body = DesertIslandGen.Build(seed);
            rockMesh = RockMesh(body, groundMaterial != null);
            RockPiece("Roccia", rockMesh, groundMaterial != null ? new[] { rockMaterial, groundMaterial } : new[] { rockMaterial }, true);      // the deck is what the eye takes for ground, and it is ground
            // the torn rim: the slabs of the lip, whose tops are ground like the deck they go on from, ledges just under it (ground too: one can drop onto them and jump back) and rock lower down that is only seen;
            // where nothing may jut, the ground is only chipped (a few centimetres past the edge, only seen)
            var rim = DesertIslandGen.Rim(seed);
            chipMesh = RockMesh(rim.chips, groundMaterial != null);
            RockPiece("Selciato scheggiato", chipMesh, groundMaterial != null ? new[] { rockMaterial, groundMaterial } : new[] { rockMaterial }, false);
            slabMesh = RockMesh(rim.slabs, groundMaterial != null);
            RockPiece("Lastre del ciglio", slabMesh, groundMaterial != null ? new[] { rockMaterial, groundMaterial } : new[] { rockMaterial }, true);
            ledgeMesh = RockMesh(rim.ledges, false);
            RockPiece("Cornicioni", ledgeMesh, new[] { rockMaterial }, true);
            bulgeMesh = RockMesh(rim.bulges, false);
            RockPiece("Contrafforti", bulgeMesh, new[] { rockMaterial }, false);
        }

        /// <summary>Lays on a material of the shader of the things the photograph of solid stone of the cathedral's kit (DesertProp.shader, _RockPhoto): from near, the rock is stone and not a flat colour.</summary>
        static void RockPhoto(Material m, float amount, float tile)
        {
            if (!ProcKit.HasMat("cornice_pietra")) { Debug.LogWarning("[PryingEyes] isola: nel kit manca la foto di pietra"); return; }
            var stone = ProcKit.Mat("cornice_pietra");
            Texture photo = stone.GetTexture("_BaseMap"), relief = stone.GetTexture("_BumpMap");
            if (photo == null || relief == null) return;
            m.SetTexture("_RockBase", photo); m.SetTexture("_RockNormal", relief);
            m.SetFloat("_RockPhoto", amount); m.SetFloat("_RockTile", tile);
        }

        void RockPiece(string name, Mesh mesh, Material[] materials, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = ShadowCastingMode.On;          // the island shades the sand under it, the towers and whoever walks there (far off, the shaders of the desert do it: IslandShadow.hlsl)
            r.receiveShadows = true;
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>The material of the deck (IslandGround.shader): the map of the ground from the seed, the flagstones of the churchyard from the cathedral's kit, the desert's ground atlas. Null if the
        /// shader is not there: the deck then keeps the colours of its vertices.</summary>
        Material GroundMaterial()
        {
            var shader = Shader.Find("PryingEyes/IslandGround");
            if (shader == null) { Debug.LogWarning("[PryingEyes] isola: manca lo shader del suolo"); return null; }
            var m = new Material(shader) { name = "Isola: suolo" };
            groundMap = new Texture2D(DesertIslandScenery.MapWidth, DesertIslandScenery.MapHeight, TextureFormat.RGBA32, true, true)
                { name = "Isola: mappa del suolo", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            groundMap.SetPixelData(DesertIslandScenery.Map(seed), 0);
            groundMap.Apply(true, true);
            m.SetTexture("_Zone", groundMap);
            m.SetVector("_ZoneRect", new Vector4(DesertIslandScenery.MapX0, DesertIslandScenery.MapZ0,
                1f / (DesertIslandScenery.MapX1 - DesertIslandScenery.MapX0), 1f / (DesertIslandScenery.MapZ1 - DesertIslandScenery.MapZ0)));
            if (ProcKit.HasMat("pav_lastre"))
            {
                var slabs = ProcKit.Mat("pav_lastre");
                m.SetTexture("_SlabBase", slabs.GetTexture("_BaseMap"));
                var normal = slabs.GetTexture("_BumpMap"); if (normal != null) m.SetTexture("_SlabNormal", normal);
                var mask = slabs.GetTexture("_MetallicGlossMap"); if (mask != null) m.SetTexture("_SlabMask", mask);
            }
            else Debug.LogWarning("[PryingEyes] isola: le lastre del sagrato non sono nel kit");
            m.SetFloat("_SlabTile", 4.8f);
            m.SetTexture("_BiomeGround", Resources.Load<Texture2D>("Deserto/BiomeGround"));
            m.SetTexture("_SandGrain", Resources.Load<Texture2D>("Deserto/SandGrain"));
            m.SetVector("_Runway", new Vector4(DesertIslandYard.RunwayX, DesertIslandYard.RunwayHalfWidth, DesertIslandYard.RunwayNorthZ, 0f));
            m.SetFloat("_FogMul", IslandFogMul);
            return m;
        }

        /// <summary>Two faces of the rock that meet at more than this angle (degrees) have a sharp edge between them (the ledges, the spurs, the lip); under it their normals are averaged.</summary>
        const float CreaseDegrees = 30f;

        /// <summary>The body as a Unity mesh: the colours of the shape, and normals that are smooth where the rock bends and sharp where it breaks (<see cref="CreaseDegrees"/>): a vertex is copied for each
        /// side of a sharp edge. Vertices at the same place count as one (the deck and the lip, the lip and the underside). With <paramref name="deckApart"/> the deck (the triangles before the lip) is a
        /// second submesh, for the material of the ground.</summary>
        static Mesh RockMesh(DesertIslandGen.Body b, bool deckApart)
        {
            int nv = b.VertexCount, nt = b.TriangleCount;
            var tri = b.tris;
            var at = new Vector3[nv];
            var places = new Dictionary<Vector3Int, int>(nv);
            var place = new int[nv];
            for (int i = 0; i < nv; i++)
            {
                at[i] = new Vector3(b.x[i], b.y[i] + IslandMesh.Lift, b.z[i]);
                var key = new Vector3Int(Mathf.RoundToInt(at[i].x * 1000f), Mathf.RoundToInt(at[i].y * 1000f), Mathf.RoundToInt(at[i].z * 1000f));
                if (!places.TryGetValue(key, out int p)) { p = places.Count; places.Add(key, p); }
                place[i] = p;
            }
            // the faces and, for every place, the corners of the faces round it (a list per place)
            var area = new Vector3[nt];
            var face = new Vector3[nt];
            var first = new int[places.Count];
            for (int p = 0; p < first.Length; p++) first[p] = -1;
            var next = new int[nt * 3];
            for (int t = 0; t < nt; t++)
            {
                area[t] = Vector3.Cross(at[tri[t * 3 + 1]] - at[tri[t * 3]], at[tri[t * 3 + 2]] - at[tri[t * 3]]);
                face[t] = area[t].normalized;
                for (int c = 0; c < 3; c++) { int corner = t * 3 + c, p = place[tri[corner]]; next[corner] = first[p]; first[p] = corner; }
            }
            float sharp = Mathf.Cos(CreaseDegrees * Mathf.Deg2Rad);
            var pos = new List<Vector3>(nv * 2); var nrm = new List<Vector3>(nv * 2); var col = new List<Color32>(nv * 2); var uv = new List<Vector2>(nv * 2);
            var made = new Dictionary<(int, Vector3Int), int>(nv * 2);
            var idx = new int[nt * 3];
            for (int corner = 0; corner < idx.Length; corner++)
            {
                int t = corner / 3, v = tri[corner];
                Vector3 sum = Vector3.zero;
                for (int o = first[place[v]]; o >= 0; o = next[o]) if (Vector3.Dot(face[o / 3], face[t]) >= sharp) sum += area[o / 3];
                Vector3 n = sum.sqrMagnitude > 1e-12f ? sum.normalized : face[t].sqrMagnitude > 0.5f ? face[t] : Vector3.up;
                var key = (v, new Vector3Int(Mathf.RoundToInt(n.x * 512f), Mathf.RoundToInt(n.y * 512f), Mathf.RoundToInt(n.z * 512f)));
                if (!made.TryGetValue(key, out int i))
                {
                    i = pos.Count; made.Add(key, i);
                    pos.Add(at[v]); nrm.Add(n);
                    col.Add(new Color(b.r[v], b.g[v], b.b[v], b.a[v]));          // linear colours, like the stones of the desert (PropMeshes): the generator picks them in that range; alpha is the amount of paving
                    uv.Add(new Vector2(0f, IslandMesh.Stone));
                }
                idx[corner] = i;
            }
            var mesh = new Mesh { name = "Isola: roccia" };
            if (pos.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            if (deckApart && b.lipFirst > 0)
            {
                int deck = b.lipFirst * 3;
                mesh.subMeshCount = 2;
                var rest = new int[idx.Length - deck]; System.Array.Copy(idx, deck, rest, 0, rest.Length);
                var top = new int[deck]; System.Array.Copy(idx, 0, top, 0, deck);
                mesh.SetTriangles(rest, 0);
                mesh.SetTriangles(top, 1);
            }
            else mesh.SetTriangles(idx, 0);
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
            // a lantern on each pillar, on top of the timber (at the pillar's own height it was buried inside it): it is what one finds at night from far down
            for (int s = -1; s <= 1; s += 2) m.Lantern(new Vector3(x0 + s * pillarX, beamY + 0.17f, pz), 0.34f, 0.42f, Iron, Lamp);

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
