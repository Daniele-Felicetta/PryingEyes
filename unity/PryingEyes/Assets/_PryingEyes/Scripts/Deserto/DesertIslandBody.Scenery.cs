using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>What lies on the deck of the flying island and what hangs round it (<see cref="DesertIslandScenery"/> says what and where): dry tufts and pebbles, stones, boulders over the rim, bushes,
    /// dead trees and the old graveyard west of the church, joined into a few meshes by squares of the plan; lumps of rock torn off the island that float beside it and bob; and the sand that pours
    /// off its edge.</summary>
    public sealed partial class DesertIslandBody
    {
        /// <summary>The side of the squares of the plan in which what lies on the deck is joined into one mesh (m).</summary>
        const float SceneryCell = 48f;
        /// <summary>A stone smaller than this (its scale) is walked through.</summary>
        const float StoneSolidFrom = 0.34f;
        /// <summary>The stones and the boulders keep their edges where two faces meet at more than this angle (degrees), see <see cref="Faceted"/>.</summary>
        const float StoneCrease = 36f;
        /// <summary>The height of the shadow of contact of what lies on the deck, as a share of the 40 cm of the desert's props (DesertProp.shader, _Contact, measured from the deck with _Ground): measured from
        /// the origin of the island's frame and 40 cm high, it held the whole of a pebble, and the pebbles looked like smooth dark pellets.</summary>
        const float SceneryContact = 0.2f;

        static readonly Color GraveStone = new Color(0.33f, 0.31f, 0.275f), GraveDark = new Color(0.15f, 0.14f, 0.125f), ColumnStone = new Color(0.42f, 0.38f, 0.31f);

        Material sceneryMaterial, thingsMaterial, looseMaterial, fallMaterial;
        readonly List<Mesh> sceneryMeshes = new List<Mesh>();
        readonly List<Hanging> hanging = new List<Hanging>();

        /// <summary>A lump of rock that floats: its transform, where it rests and how it is turned, and its bobbing.</summary>
        struct Hanging { public Transform t; public Vector3 at; public Quaternion turn; public float phase, bob; }

        /// <summary>The arrays of a mesh that is copied many times into a joined one.</summary>
        sealed class Source { public Vector3[] v, n; public Color32[] c; public Vector2[] uv; public int[] t; }

        static Source Read(Mesh m)
        {
            var s = new Source { v = m.vertices, n = m.normals, c = m.colors32, uv = m.uv, t = m.triangles };
            Destroy(m);
            return s;
        }

        /// <summary>Copies of meshes put together into one, each with its place and its lightness.</summary>
        sealed class Joined
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Color32> c = new List<Color32>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            public int Count => v.Count;

            public void Add(Source s, Matrix4x4 at, float tone)
            {
                int first = v.Count;
                for (int i = 0; i < s.v.Length; i++)
                {
                    v.Add(at.MultiplyPoint3x4(s.v[i]));
                    n.Add(at.MultiplyVector(s.n[i]).normalized);
                    var col = s.c[i];
                    c.Add(new Color32((byte)Mathf.Min(255f, col.r * tone), (byte)Mathf.Min(255f, col.g * tone), (byte)Mathf.Min(255f, col.b * tone), col.a));
                    uv.Add(s.uv[i]);
                }
                for (int i = 0; i < s.t.Length; i++) t.Add(first + s.t[i]);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        /// <summary>What lies in one square of the plan: the small things that are not seen from far (tufts, pebbles), the rest as one sees it near, and the rest with fewer triangles.</summary>
        sealed class Square { public readonly Joined grass = new Joined(), near = new Joined(), far = new Joined(); }

        void BuildScenery()
        {
            sceneryMaterial = DesertScatter.PropMaterial(true);
            sceneryMaterial.SetFloat("_Paving", 0f);
            sceneryMaterial.SetFloat("_FogMul", IslandFogMul);
            sceneryMaterial.SetFloat("_Contact", SceneryContact);
            sceneryMaterial.SetFloat("_Ground", DesertIsland.DeckY);
            RockPhoto(sceneryMaterial, 0.85f, 0.6f);          // on the stone alone: the pebbles and the whitewashed stones, not the grass
            thingsMaterial = new Material(sceneryMaterial) { name = "Isola: cose" };
            thingsMaterial.SetFloat("_Cliff", 0.35f);          // beds and cracks on the sides of the stones, the headstones and the boulders (not on the grass, which would pay for them)
            RockPhoto(thingsMaterial, 0.85f, 1.3f);
            BuildDeckThings();
            BuildLooseRocks();
            BuildSandFalls();
            TellTheShadow();
        }

        // ------------------------------------------------------------------ its shadow far off
        static readonly int FarShadowId = Shader.PropertyToID("_DSIsland"), FarPlateId = Shader.PropertyToID("_DSIslandPlate");

        /// <summary>Tells the shaders of the desert where the island is, for its shadow beyond the reach of the shadow map (IslandShadow.hlsl).</summary>
        void TellTheShadow()
        {
            Shader.SetGlobalVector(FarShadowId, new Vector4(position.x, position.y + DesertIsland.DeckY, position.z, DesertIsland.CornerRadius));
            Shader.SetGlobalVector(FarPlateId, new Vector4(DesertIsland.PlateauX0, DesertIsland.PlateauZ0, DesertIsland.PlateauX1, DesertIsland.PlateauZ1));
        }

        static void ForgetTheShadow() => Shader.SetGlobalVector(FarShadowId, Vector4.zero);

        // ------------------------------------------------------------------ on the deck
        void BuildDeckThings()
        {
            var sources = new Dictionary<int, Source>();
            Source Of(Prop p, bool low)
            {
                int key = (int)p * 2 + (low ? 1 : 0);
                if (!sources.TryGetValue(key, out var s))
                {
                    s = Read(PropMeshes.Readable(p, low));
                    if (p == Prop.RockTan || p == Prop.RockDark) s = Faceted(Roughened(s, 0.045f), StoneCrease);
                    else if (p == Prop.BoulderTan || p == Prop.BoulderRed) s = Faceted(Roughened(s, low ? 0.065f : 0.09f), StoneCrease);
                    sources.Add(key, s);
                }
                return s;
            }
            var carved = new Source[5];          // three shapes of headstone, the cross and the broken column
            Source Carved(int shape) => carved[shape] ??= Read(shape < 3 ? Headstone(shape) : shape == 3 ? GraveCross() : GraveColumn());

            var squares = new Dictionary<Vector2Int, Square>();
            var solid = NewChild("Pianoro (collisione)");
            var furniture = NewChild("Pianoro (arredi)");
            int things = 0;
            foreach (var p in DesertIslandScenery.Scatter(seed))
            {
                var at = new Vector3(p.x, p.y, p.z);
                var turn = Quaternion.Euler(p.tilt, p.yaw, 0f);
                var place = Matrix4x4.TRS(at, turn, Vector3.one * p.scale);
                var key = new Vector2Int(Mathf.FloorToInt(p.x / SceneryCell), Mathf.FloorToInt(p.z / SceneryCell));
                if (!squares.TryGetValue(key, out var square)) squares.Add(key, square = new Square());
                void Both(Source near, Source far, Matrix4x4 m) { square.near.Add(near, m, p.tone); square.far.Add(far, m, p.tone); }
                float s = p.scale;
                things++;
                switch (p.kind)
                {
                    case DesertIslandScenery.Kind.Tuft: square.grass.Add(Of(Prop.Tuft, false), place, p.tone); break;
                    case DesertIslandScenery.Kind.Pebbles: square.grass.Add(Of(Prop.Pebbles, false), place, p.tone); break;
                    case DesertIslandScenery.Kind.Stone:
                    case DesertIslandScenery.Kind.StoneDark:
                    {
                        var stone = Of(p.kind == DesertIslandScenery.Kind.Stone ? Prop.RockTan : Prop.RockDark, true);
                        Both(stone, stone, place);
                        if (s >= StoneSolidFrom) Ball(solid, at + Vector3.up * (0.22f * s), 0.52f * s);
                        break;
                    }
                    case DesertIslandScenery.Kind.Boulder:
                    case DesertIslandScenery.Kind.BoulderRed:
                    {
                        var rock = p.kind == DesertIslandScenery.Kind.Boulder ? Prop.BoulderTan : Prop.BoulderRed;
                        Both(Of(rock, false), Of(rock, true), place);
                        Ball(solid, at + Vector3.up * (0.8f * s), 1.05f * s);
                        break;
                    }
                    case DesertIslandScenery.Kind.Bush: Both(Of(Prop.Bush, false), Of(Prop.Bush, true), place); break;
                    case DesertIslandScenery.Kind.DeadTree:
                        Both(Of(Prop.DeadTree, false), Of(Prop.DeadTree, false), place);
                        Post(solid, at, 0.3f * s, 3.2f * s);
                        break;
                    case DesertIslandScenery.Kind.Headstone:
                    {
                        int shape = Mathf.Abs(Mathf.RoundToInt(p.x * 7.3f + p.z * 3.1f)) % 3;
                        var m = place * Matrix4x4.Translate(new Vector3(0f, -IslandMesh.Lift, 0f));
                        Both(Carved(shape), Carved(shape), m);
                        Slab(solid, at, turn, new Vector3(0f, 0.52f * s, 0f), new Vector3(0.66f, 1.04f, 0.2f) * s);
                        break;
                    }
                    case DesertIslandScenery.Kind.Cross:
                    {
                        var m = place * Matrix4x4.Translate(new Vector3(0f, -IslandMesh.Lift, 0f));
                        Both(Carved(3), Carved(3), m);
                        Slab(solid, at, turn, new Vector3(0f, 0.68f * s, 0f), new Vector3(0.72f, 1.36f, 0.18f) * s);
                        break;
                    }
                    case DesertIslandScenery.Kind.BrokenColumn:
                    {
                        var m = place * Matrix4x4.Translate(new Vector3(0f, -IslandMesh.Lift, 0f));
                        Both(Carved(4), Carved(4), m);
                        Post(solid, at, 0.48f * s, 2f * s);
                        Slab(solid, at, turn, new Vector3(1.3f, 0.4f, 0.32f) * s, new Vector3(0.84f, 0.8f, 0.8f) * s);          // the fallen drum beside it
                        break;
                    }
                    case DesertIslandScenery.Kind.Cairn:
                        Both(Of(Prop.Cairn, false), Of(Prop.Cairn, false), place);
                        Ball(solid, at + Vector3.up * (0.3f * s), 0.42f * s);
                        break;
                    case DesertIslandScenery.Kind.Sarcophagus: Furnish(furniture, "chi_sarcofago", at, p.yaw, s); break;
                    case DesertIslandScenery.Kind.Statue: Furnish(furniture, "chi_statua", at, p.yaw, s); break;
                }
            }

            var root = NewChild("Pianoro");
            foreach (var pair in squares)
            {
                var square = pair.Value;
                string at = $"{pair.Key.x},{pair.Key.y}";
                if (square.near.Count > 0)
                {
                    var go = new GameObject("Cose " + at);
                    go.transform.SetParent(root, false);
                    var near = KeepScenery(square.near.ToMesh("Isola: cose " + at));
                    var far = KeepScenery(square.far.ToMesh("Isola: cose lontane " + at));
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.4f, new Renderer[] { Show(go.transform, "vicine", near, thingsMaterial, ShadowCastingMode.On) }),
                        new LOD(0.002f, new Renderer[] { Show(go.transform, "lontane", far, thingsMaterial, ShadowCastingMode.On) }) });
                    lod.RecalculateBounds();
                }
                if (square.grass.Count > 0)
                {
                    var go = new GameObject("Erba " + at);
                    go.transform.SetParent(root, false);
                    var grass = KeepScenery(square.grass.ToMesh("Isola: erba " + at));
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.09f, new Renderer[] { Show(go.transform, "ciuffi", grass, sceneryMaterial, ShadowCastingMode.Off) }) });          // from a few hundred metres they are not there
                    lod.RecalculateBounds();
                }
            }
            Debug.Log($"[PryingEyes] isola: {things} cose sul pianoro in {squares.Count} riquadri");
        }

        Transform NewChild(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        Mesh KeepScenery(Mesh m) { sceneryMeshes.Add(m); return m; }

        static MeshRenderer Show(Transform parent, string name, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            r.receiveShadows = true;
            return r;
        }

        static void Ball(Transform on, Vector3 centre, float radius)
        {
            var c = on.gameObject.AddComponent<SphereCollider>();
            c.center = centre; c.radius = radius;
        }

        static void Post(Transform on, Vector3 foot, float radius, float height)
        {
            var c = on.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 1; c.center = foot + Vector3.up * (height * 0.5f); c.radius = radius; c.height = height;
        }

        /// <summary>A box collider that is turned and leans with the thing: it needs an object of its own.</summary>
        static void Slab(Transform parent, Vector3 foot, Quaternion turn, Vector3 centre, Vector3 size)
        {
            var go = new GameObject("pietra");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = foot;
            go.transform.localRotation = turn;
            var b = go.AddComponent<BoxCollider>();
            b.center = centre; b.size = size;
        }

        /// <summary>A piece of the cathedral's kit that stands in the open: the statues and the tombs of the graveyard.</summary>
        static void Furnish(Transform parent, string name, Vector3 at, float yaw, float scale)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = at;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = Vector3.one * scale;
            var prefab = ProcKit.Prefab(name);
            if (prefab == null) { Debug.LogWarning("[PryingEyes] isola: nel kit manca " + name); return; }
            var model = Instantiate(prefab, holder);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            var def = PropDefs.Get(name);
            var box = holder.gameObject.AddComponent<BoxCollider>();
            box.center = def.center; box.size = def.size;
        }

        /// <summary>Whitewashed stones set in the ground at these places (island frame): they mark the sides of the runway and the way to the lift. Lifted like the meshes of <see cref="IslandMesh"/>, so that
        /// the shader does not darken them as things half in the shade of the ground: the object that holds them goes <see cref="IslandMesh.Lift"/> lower. The caller owns the mesh.</summary>
        static Mesh MarkStones(string name, IReadOnlyList<Vector3> at, int stoneSeed)
        {
            var stone = Faceted(Roughened(Read(PropMeshes.Readable(Prop.RockWhite, true)), 0.04f), StoneCrease);
            var joined = new Joined();
            var rng = new System.Random(stoneSeed);
            float R() => (float)rng.NextDouble();
            for (int i = 0; i < at.Count; i++)
            {
                float scale = 0.24f + 0.13f * R();
                var place = at[i] + new Vector3((R() - 0.5f) * 0.16f, IslandMesh.Lift - 0.05f, (R() - 0.5f) * 0.45f);
                joined.Add(stone, Matrix4x4.TRS(place, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(scale, scale * 0.85f, scale)), 1.2f + 0.25f * R());
            }
            return joined.ToMesh(name);
        }

        /// <summary>The same shape with a broken surface: every point is moved in or out by up to <paramref name="amount"/> (of the mesh at scale 1) with noise of its place, the copies of a point
        /// alike so that the stone stays closed. The stones of the desert are cut in great flat planes, which from a step away read as folded paper.</summary>
        static Source Roughened(Source s, float amount)
        {
            var out_ = new Dictionary<Vector3Int, Vector3>();
            var keys = new Vector3Int[s.v.Length];
            for (int i = 0; i < s.v.Length; i++)
            {
                keys[i] = Vector3Int.RoundToInt(s.v[i] * 1000f);
                out_[keys[i]] = (out_.TryGetValue(keys[i], out var sum) ? sum : Vector3.zero) + s.n[i];
            }
            var moved = new Vector3[s.v.Length];
            for (int i = 0; i < s.v.Length; i++)
            {
                Vector3 at = (Vector3)keys[i] * 0.001f;
                float h = Lumps(at * 2.9f) * 0.68f + Lumps(at * 6.7f + new Vector3(5.2f, 1.7f, 9.4f)) * 0.32f;
                moved[i] = s.v[i] + out_[keys[i]].normalized * (h * amount);
            }
            return new Source { v = moved, n = s.n, c = s.c, uv = s.uv, t = s.t };
        }

        /// <summary>A noise of a point of space, about -1 to 1.</summary>
        static float Lumps(Vector3 p) => Mathf.PerlinNoise(p.x + p.y * 0.61f + 31.7f, p.z - p.y * 0.37f + 11.3f) + Mathf.PerlinNoise(p.y + 19.3f, p.x * 0.53f + p.z * 0.71f + 47.9f) - 1f;

        /// <summary>The same shape with its edges kept: a normal is the mean of the faces round a point only where they meet at less than <paramref name="degrees"/>, and a point on a sharper edge is doubled, one
        /// copy for each side. The stones of the desert are smooth: on the island, seen from a step away, they read as clay.</summary>
        static Source Faceted(Source s, float degrees)
        {
            int corners = s.t.Length;
            var places = new Dictionary<Vector3Int, int>();
            var place = new int[s.v.Length];
            for (int i = 0; i < s.v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(s.v[i] * 1000f);
                if (!places.TryGetValue(key, out int at)) { at = places.Count; places.Add(key, at); }
                place[i] = at;
            }
            var area = new Vector3[corners / 3];
            var round = new List<int>[places.Count];
            for (int t = 0; t < area.Length; t++)
            {
                Vector3 a = s.v[s.t[t * 3]];
                area[t] = Vector3.Cross(s.v[s.t[t * 3 + 1]] - a, s.v[s.t[t * 3 + 2]] - a);
                for (int k = 0; k < 3; k++) (round[place[s.t[t * 3 + k]]] ??= new List<int>()).Add(t);
            }
            float sharp = Mathf.Cos(degrees * Mathf.Deg2Rad);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var uv = new List<Vector2>();
            var made = new Dictionary<(int, Vector3Int), int>();
            var tris = new int[corners];
            for (int corner = 0; corner < corners; corner++)
            {
                int i = s.t[corner];
                var face = area[corner / 3].normalized;
                var sum = Vector3.zero;
                foreach (int t in round[place[i]]) if (Vector3.Dot(area[t].normalized, face) >= sharp) sum += area[t];
                var normal = sum.sqrMagnitude > 1e-12f ? sum.normalized : s.n[i];
                if (Vector3.Dot(normal, s.n[i]) < 0f) normal = -normal;          // out of the stone, whichever way round its triangles go
                if (Vector3.Dot(normal, s.n[i]) < 0.5f) normal = (normal + s.n[i] * 1.6f).normalized;          // a face folded far from the shape round it was a black slit
                var key = (i, Vector3Int.RoundToInt(normal * 512f));
                if (!made.TryGetValue(key, out int made1)) { made1 = v.Count; made.Add(key, made1); v.Add(s.v[i]); n.Add(normal); c.Add(s.c[i]); uv.Add(s.uv[i]); }
                tris[corner] = made1;
            }
            return new Source { v = v.ToArray(), n = n.ToArray(), c = c.ToArray(), uv = uv.ToArray(), t = tris };
        }

        /// <summary>A broken column of the old graveyard: a square plinth in two steps and a ring, the fluted shaft broken off unevenly, and a drum of it that lies in the dust beside it.</summary>
        static Mesh GraveColumn()
        {
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(0f, 0.08f, 0f), new Vector3(1.02f, 0.2f, 1.02f), ColumnStone * 0.74f);
            m.Box(new Vector3(0f, 0.23f, 0f), new Vector3(0.86f, 0.12f, 0.86f), ColumnStone * 0.86f);
            m.Frustum(new Vector3(0f, 0.29f, 0f), new Vector3(0f, 0.37f, 0f), 0.44f, 0.40f, 20, ColumnStone * 0.95f);
            var top = new float[20];          // broken on a slant, with a bite out of it
            for (int k = 0; k < top.Length; k++) top[k] = 1.22f + 0.2f * Mathf.Sin(k * Mathf.PI / 10f + 0.8f) + 0.025f * Mathf.Sin(k * 2.7f) - (k == 13 || k == 14 ? 0.16f : 0f);
            Fluted(m, new Vector3(0f, 0.37f, 0f), Vector3.up, Vector3.right, Vector3.forward, top, 0.37f, 0.05f, false);
            var lie = new Vector3(1f, -0.05f, 0.12f).normalized;
            var across = Vector3.Cross(Vector3.up, lie).normalized;
            var drum = new Vector3(1.3f, 0.34f, 0.32f);
            var even = new float[20];
            for (int k = 0; k < even.Length; k++) even[k] = 0.8f;
            Fluted(m, drum - lie * 0.4f, lie, across, Vector3.Cross(lie, across), even, 0.37f, 0f, true);
            return m.ToMesh("Isola: colonna spezzata");
        }

        /// <summary>A drum of a fluted column from 'from' along 'axis' ('u' and 'w' span the section): its section a ridge and a hollow in turn, each end at its own distance along the axis
        /// (<paramref name="lengths"/>, one for each edge of the section: uneven, a broken end), the far end closed with a surface hollowed by <paramref name="hollow"/> m and the near one with a flat one
        /// when <paramref name="both"/>.</summary>
        static void Fluted(IslandMesh m, Vector3 from, Vector3 axis, Vector3 u, Vector3 w, float[] lengths, float radius, float hollow, bool both)
        {
            int faces = lengths.Length;
            Vector3 Rim(int k) { float a = k * 2f * Mathf.PI / faces; return (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * (radius * (k % 2 == 0 ? 1f : 0.88f)); }
            float mean = 0f;
            foreach (float l in lengths) mean += l / faces;
            var far = from + axis * (mean - hollow);
            for (int k = 0; k < faces; k++)
            {
                int j = (k + 1) % faces;
                Vector3 a = from + Rim(k), b = from + Rim(j), c = b + axis * lengths[j], d = a + axis * lengths[k];
                m.Quad(a, d, c, b, Rim(k) + Rim(j), ColumnStone * (k % 2 == 0 ? 1f : 0.9f));
                m.Quad(far, d, c, c, axis, ColumnStone * 0.86f);
                if (both) m.Quad(from, a, b, b, -axis, ColumnStone * 0.8f);
            }
        }

        /// <summary>An old headstone that faces +z: a slab with a rounded (0), a pointed (1) or a broken (2) top, on its plinth, with a cross cut proud of its face.</summary>
        static Mesh Headstone(int shape)
        {
            const float half = 0.31f, shoulder = 0.7f, thick = 0.075f;
            var top = new List<Vector2>();          // the line of its top, from left to right
            if (shape == 0)
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * (1f - i / 10f);
                    top.Add(new Vector2(Mathf.Cos(a) * half, shoulder + Mathf.Sin(a) * half));
                }
            else if (shape == 1)
            {
                top.Add(new Vector2(-half, shoulder + 0.02f)); top.Add(new Vector2(-half * 0.72f, shoulder + 0.22f)); top.Add(new Vector2(-half * 0.36f, shoulder + 0.34f));
                top.Add(new Vector2(0f, shoulder + 0.44f)); top.Add(new Vector2(half * 0.36f, shoulder + 0.34f)); top.Add(new Vector2(half * 0.72f, shoulder + 0.22f)); top.Add(new Vector2(half, shoulder + 0.02f));
            }
            else
            {
                top.Add(new Vector2(-half, shoulder + 0.2f)); top.Add(new Vector2(-half * 0.55f, shoulder + 0.28f)); top.Add(new Vector2(-half * 0.18f, shoulder + 0.18f));
                top.Add(new Vector2(half * 0.2f, shoulder + 0.2f)); top.Add(new Vector2(half * 0.45f, shoulder - 0.02f)); top.Add(new Vector2(half, shoulder - 0.13f));
            }
            var m = new IslandMesh { surf = IslandMesh.Stone };
            for (int i = 0; i + 1 < top.Count; i++)
            {
                Vector2 a = top[i], b = top[i + 1];
                m.Quad(new Vector3(a.x, 0f, thick), new Vector3(a.x, a.y, thick), new Vector3(b.x, b.y, thick), new Vector3(b.x, 0f, thick), Vector3.forward, GraveStone);
                m.Quad(new Vector3(a.x, 0f, -thick), new Vector3(a.x, a.y, -thick), new Vector3(b.x, b.y, -thick), new Vector3(b.x, 0f, -thick), Vector3.back, GraveStone);
                m.Quad(new Vector3(a.x, a.y, -thick), new Vector3(a.x, a.y, thick), new Vector3(b.x, b.y, thick), new Vector3(b.x, b.y, -thick), new Vector3(a.y - b.y, b.x - a.x, 0f), GraveStone * 1.08f);
            }
            Vector2 l = top[0], r = top[top.Count - 1];
            m.Quad(new Vector3(-half, 0f, -thick), new Vector3(-half, l.y, -thick), new Vector3(-half, l.y, thick), new Vector3(-half, 0f, thick), Vector3.left, GraveStone * 0.92f);
            m.Quad(new Vector3(half, 0f, -thick), new Vector3(half, r.y, -thick), new Vector3(half, r.y, thick), new Vector3(half, 0f, thick), Vector3.right, GraveStone * 0.92f);
            m.Box(new Vector3(0f, 0.05f, 0f), new Vector3(half * 2f + 0.14f, 0.14f, thick * 2f + 0.12f), GraveStone * 0.82f);
            // the cross on its face, and three lines of what is no longer read
            m.Box(new Vector3(0f, shoulder - 0.02f, thick + 0.008f), new Vector3(0.05f, 0.3f, 0.016f), GraveDark);
            m.Box(new Vector3(0f, shoulder + 0.04f, thick + 0.008f), new Vector3(0.2f, 0.05f, 0.018f), GraveDark);
            for (int k = 0; k < 3; k++) m.Box(new Vector3(0f, 0.42f - k * 0.085f, thick + 0.004f), new Vector3(0.38f - k * 0.07f, 0.022f, 0.008f), GraveDark * 1.4f);
            return m.ToMesh("Isola: lapide " + shape);
        }

        /// <summary>A stone cross on its foot, facing +z.</summary>
        static Mesh GraveCross()
        {
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(0f, 0.07f, 0f), new Vector3(0.42f, 0.18f, 0.34f), GraveStone * 0.82f);
            m.Box(new Vector3(0f, 0.2f, 0f), new Vector3(0.28f, 0.14f, 0.22f), GraveStone * 0.9f);
            m.Beam(new Vector3(0f, 0.24f, 0f), new Vector3(0f, 1.34f, 0f), 0.15f, 0.12f, GraveStone);
            m.Box(new Vector3(0f, 1.0f, 0f), new Vector3(0.72f, 0.15f, 0.128f), GraveStone * 1.04f);
            m.Frustum(new Vector3(0f, 1.0f, -0.05f), new Vector3(0f, 1.0f, 0.075f), 0.15f, 0.15f, 14, GraveStone * 0.96f);          // the disc where the arms cross
            return m.ToMesh("Isola: croce");
        }

        // ------------------------------------------------------------------ the rocks that float beside it
        void BuildLooseRocks()
        {
            looseMaterial = new Material(rockMaterial) { name = "Isola: rocce sospese" };
            looseMaterial.SetFloat("_Paving", 0f);
            looseMaterial.SetFloat("_DetailScale", 0.6f);          // a lump is a few metres across, not a hundred: a stone's grain, stretched a little
            looseMaterial.SetFloat("_Cliff", 0.7f);
            RockPhoto(looseMaterial, 0.7f, 2.2f);
            var shapes = new Mesh[DesertIslandGen.ShardShapes];
            for (int k = 0; k < shapes.Length; k++) shapes[k] = KeepScenery(RockMesh(DesertIslandGen.Shard(seed, k), false));
            var tuft = KeepScenery(PropMeshes.Readable(Prop.Tuft));
            var root = NewChild("Rocce sospese");
            var list = DesertIslandScenery.Floating(seed);
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                var pivot = new GameObject("Roccia sospesa").transform;
                pivot.SetParent(root, false);
                var rest = new Vector3(f.x, f.y, f.z);
                var turn = Quaternion.Euler(f.pitch * 0.45f, f.yaw, f.pitch * 0.2f);
                pivot.localPosition = rest; pivot.localRotation = turn; pivot.localScale = Vector3.one * f.scale;
                Show(pivot, "pietra", shapes[i % shapes.Length], looseMaterial, ShadowCastingMode.On).transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
                if (f.scale > 0.8f)          // the bigger ones took some of the turf with them
                    for (int t = 0; t < 4; t++)
                    {
                        float a = t * 1.9f + f.yaw * 0.1f, d = 0.18f + 0.17f * t;
                        var grass = Show(pivot, "ciuffo", tuft, sceneryMaterial, ShadowCastingMode.Off).transform;
                        grass.localPosition = new Vector3(Mathf.Cos(a) * d, 0.27f, Mathf.Sin(a) * d);
                        grass.localRotation = Quaternion.Euler(0f, a * 57f, 0f);
                        grass.localScale = Vector3.one * Mathf.Min(1.1f / f.scale, 1f);
                    }
                hanging.Add(new Hanging { t = pivot, at = rest, turn = turn, phase = f.phase, bob = f.bob });
            }
        }

        void TickScenery()
        {
            TellTheShadow();
            for (int i = 0; i < hanging.Count; i++)
            {
                var h = hanging[i];
                float a = clock * 0.42f + h.phase;
                h.t.localPosition = h.at + new Vector3(0f, Mathf.Sin(a) * h.bob, 0f);
                h.t.localRotation = h.turn * Quaternion.Euler(Mathf.Sin(a * 0.57f) * 2.5f, Mathf.Sin(a * 0.31f) * 4f, 0f);
            }
        }

        // ------------------------------------------------------------------ the sand that pours off
        void BuildSandFalls()
        {
            var shader = Shader.Find("PryingEyes/IslandSandFall");
            if (shader == null) { Debug.LogWarning("[PryingEyes] isola: manca lo shader della sabbia che cola"); return; }
            fallMaterial = new Material(shader) { name = "Isola: sabbia che cola" };
            fallMaterial.SetFloat("_FogMul", IslandFogMul);
            var root = NewChild("Sabbia che cola");
            var falls = DesertIslandScenery.Falls(seed);
            for (int i = 0; i < falls.Count; i++)
                Show(root, "colata", KeepScenery(FallMesh(falls[i], i)), fallMaterial, ShadowCastingMode.Off).receiveShadows = false;
        }

        /// <summary>A stream of sand: pairs of points down its middle line, which the shader (IslandSandFall.shader) draws apart sideways as the camera sees it. uv0: the side (-1 or 1) and the way down
        /// (0..1); uv1: the width there (m) and the metres fallen, shifted for each stream.</summary>
        static Mesh FallMesh(DesertIslandScenery.Fall f, int k)
        {
            const int Rows = 40;
            var v = new Vector3[(Rows + 1) * 2];
            var uv = new Vector2[v.Length]; var uv2 = new Vector2[v.Length];
            var t = new int[Rows * 6];
            for (int j = 0; j <= Rows; j++)
            {
                float u = j / (float)Rows, down = f.length * Mathf.Pow(u, 1.5f), away = DesertIslandScenery.FallOut(down);
                var p = new Vector3(f.x + f.outX * away, DesertIsland.DeckY + 0.03f - down, f.z + f.outZ * away);
                float wide = f.width * (0.55f + 2.1f * u);
                for (int side = 0; side < 2; side++)
                {
                    int i = j * 2 + side;
                    v[i] = p; uv[i] = new Vector2(side * 2f - 1f, down / f.length); uv2[i] = new Vector2(wide, down + k * 37f);
                }
                if (j == Rows) continue;
                int a = j * 2, o = j * 6;
                t[o] = a; t[o + 1] = a + 2; t[o + 2] = a + 1; t[o + 3] = a + 1; t[o + 4] = a + 2; t[o + 5] = a + 3;
            }
            var m = new Mesh { name = "Isola: sabbia che cola " + k };
            m.vertices = v; m.uv = uv; m.uv2 = uv2; m.triangles = t;
            m.RecalculateBounds();
            var b = m.bounds; b.Expand(f.width * 3f + 2f); m.bounds = b;          // the shader moves the points sideways
            return m;
        }

        void ClearScenery()
        {
            if (I == null) ForgetTheShadow();          // (when a new island has taken its place, the shadow is the new one's)
            foreach (var m in sceneryMeshes) if (m != null) Destroy(m);
            sceneryMeshes.Clear();
            hanging.Clear();
            if (sceneryMaterial != null) Destroy(sceneryMaterial);
            if (thingsMaterial != null) Destroy(thingsMaterial);
            if (looseMaterial != null) Destroy(looseMaterial);
            if (fallMaterial != null) Destroy(fallMaterial);
        }
    }
}
