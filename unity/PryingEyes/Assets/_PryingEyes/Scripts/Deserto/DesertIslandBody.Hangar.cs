using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PryingEyes.Deserto
{
    /// <summary>The hangar and the runway of the flying island: where the bikes and the planes of the players are kept now that the garage is up here (on the sand, with <c>-noisola</c> and in co-op over the
    /// network, it is still DesertGarageSite). A tin roof on steel posts, east of the cathedral, with a bay for every bike (the same bays, the same name boards, the same night lamps as the old garage; the
    /// places are <see cref="DesertIslandYard"/>), and the strip of dark paving along the east edge from which the planes take off over the rim of the rock.
    ///
    /// Everything is a child of the island, so it goes where the island goes; the bikes parked in the bays are carried the same way (<see cref="DesertBike.Reattach"/>).</summary>
    public sealed partial class DesertIslandBody
    {
        static readonly Color HangarSteel = new Color(0.11f, 0.11f, 0.12f), HangarRust = new Color(0.34f, 0.17f, 0.10f), HangarRustLight = new Color(0.42f, 0.24f, 0.14f),
            HangarBoard = new Color(0.07f, 0.06f, 0.055f), HangarSlab = new Color(0.30f, 0.29f, 0.27f), Asphalt = new Color(0.11f, 0.11f, 0.12f), RunwayPaint = new Color(0.80f, 0.78f, 0.68f),
            SignGold = new Color(0.95f, 0.78f, 0.38f);

        Transform hangarRoot;
        readonly List<Text> hangarNames = new List<Text>();
        readonly List<Light> hangarLamps = new List<Light>();
        readonly List<Mesh> hangarMeshes = new List<Mesh>();
        Material bulbMaterial;
        int hangarRows;
        bool hangarLit;
        float hangarT;

        /// <summary>For the tests: the name boards of the bays of the first row, and how many rows the roof covers.</summary>
        public IReadOnlyList<Text> HangarNameBoards => hangarNames;
        public int HangarRows => hangarRows;
        public bool HangarLampsOn => hangarLit;
        public bool HasHangar => hangarRoot != null;

        /// <summary>Builds the hangar for so many rows (one for each seat of a split screen) and the runway. Rebuilt when asked again (the tests do it after filling or emptying a garage).</summary>
        public void BuildHangar(int rows)
        {
            ClearHangar();
            hangarRows = Mathf.Clamp(rows, 1, DesertIslandYard.MaxRows);
            hangarRoot = new GameObject("Hangar e pista").transform;
            hangarRoot.SetParent(transform, false);

            DesertIslandYard.HangarRect(hangarRows, out float x0, out float z0, out float x1, out float z1);
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            const float hN = 3.5f, hS = 2.7f;            // the roof is higher at the north end and falls towards the south, where the bikes come out
            var m = new IslandMesh { surf = IslandMesh.Stone };
            float top = DesertIsland.DeckY;

            // ---- the slab, with the line of every bay (a coat of 1.4 cm over the rock: the wheels of the bikes, which stand on the rock, are not buried in it)
            m.Box(new Vector3(cx, top + 0.007f, cz), new Vector3(w, 0.014f, d), HangarSlab);
            for (int r = 0; r < hangarRows; r++)
                for (int k = 0; k <= DesertIslandYard.Bays; k++)
                {
                    DesertIslandYard.Bay(r, 0, out float bx, out _);
                    float zz = DesertIslandYard.HangarZ0 + DesertIslandYard.BayPitch * (k - 0.5f);
                    m.Box(new Vector3(bx, top + 0.0155f, zz), new Vector3(2.7f, 0.003f, 0.07f), RunwayPaint, true, false);
                }

            // ---- the posts: on the lines between the rows (never in front of the muzzle of a bike), one at each end of every line
            m.surf = IslandMesh.Smooth;
            var postBoxes = new List<(Vector3 centre, Vector3 size)>();
            for (int k = 0; k <= hangarRows; k++)
            {
                float px = HangarPostX(k);
                var north = new Vector3(px, top + hN * 0.5f, z1 - 0.12f);
                var south = new Vector3(px, top + hS * 0.5f, z0 + 0.12f);
                m.Box(north, new Vector3(0.16f, hN, 0.16f), HangarSteel);
                m.Box(south, new Vector3(0.16f, hS, 0.16f), HangarSteel);
                postBoxes.Add((north, new Vector3(0.16f, hN, 0.16f)));
                postBoxes.Add((south, new Vector3(0.16f, hS, 0.16f)));
            }

            // ---- the roof: a corrugated sheet that falls to the south, with the ribs along its slope, and the fascia with the sign at its low edge
            Vector3 roofN = new Vector3(cx, top + hN + 0.08f, z1 + 0.45f), roofS = new Vector3(cx, top + hS + 0.08f, z0 - 0.45f);
            m.Beam(roofN, roofS, w + 0.9f, 0.07f, HangarRust);
            for (float rx = x0 - 0.35f; rx <= x1 + 0.35f; rx += 1.1f)
                m.Beam(new Vector3(rx, roofN.y + 0.06f, roofN.z), new Vector3(rx, roofS.y + 0.06f, roofS.z), 0.09f, 0.05f, HangarRustLight);
            m.Box(new Vector3(cx, top + hS - 0.2f, z0 - 0.5f), new Vector3(w + 0.9f, 0.52f, 0.1f), HangarBoard);
            var body = m.ToMesh("Isola: hangar");
            hangarMeshes.Add(body);
            AttachMesh(hangarRoot, body, ShadowCastingMode.On);

            var solid = new GameObject("Hangar (collisione)").transform;
            solid.SetParent(hangarRoot, false);
            foreach (var (centre, size) in postBoxes) { var bc = solid.gameObject.AddComponent<BoxCollider>(); bc.center = centre; bc.size = size; }

            // ---- the sign on the low fascia, facing south (where the bikes come out and where one arrives from the cathedral)
            var sign = DesertGarageSite.WorldText(hangarRoot, "Insegna", new Vector3(cx, top + hS - 0.2f, z0 - 0.56f), Quaternion.identity, new Vector2(Mathf.Max(5f, w * 0.9f), 0.46f), "HANGAR  ·  BOZZO MOTO", 40, SignGold);
            sign.fontStyle = FontStyle.Bold;

            // ---- the name board of every bay of the first row, on a post at its west side, facing west (the way one comes from the cathedral)
            hangarNames.Clear();
            var steel = HangarMaterial(HangarSteel, 0.55f, 0.45f);
            var board = HangarMaterial(HangarBoard, 0.2f, 0.4f);
            for (int k = 0; k < DesertIslandYard.Bays; k++)
            {
                DesertIslandYard.Bay(0, k, out float bx, out float bz);
                float tx = bx - 1.45f;
                Prim(PrimitiveType.Cube, "Paletto", new Vector3(tx, top + 0.805f, bz), new Vector3(0.06f, 1.61f, 0.06f), steel);
                Prim(PrimitiveType.Cube, "Tabella", new Vector3(tx - 0.0f, top + 1.78f, bz), new Vector3(0.04f, 0.34f, 0.92f), board);
                hangarNames.Add(DesertGarageSite.WorldText(hangarRoot, "Nome " + (k + 1), new Vector3(tx - 0.025f, top + 1.78f, bz), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.88f, 0.30f), "", 26, SignGold));
            }

            // ---- the lamps under the sheet: lit at night
            bulbMaterial = HangarMaterial(new Color(0.05f, 0.05f, 0.05f), 0f, 0.6f);
            bulbMaterial.EnableKeyword("_EMISSION");
            bulbMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            bulbMaterial.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.55f) * 0.15f);
            hangarLamps.Clear();
            for (int i = 0; i < 3; i++)
            {
                float lz = Mathf.Lerp(z0 + 3f, z1 - 3f, i / 2f);
                float ly = top + Mathf.Lerp(hN, hS, Mathf.InverseLerp(z1, z0, lz)) - 0.55f;
                Prim(PrimitiveType.Cube, "Asta", new Vector3(cx, ly + 0.34f, lz), new Vector3(0.025f, 0.55f, 0.025f), steel);
                var bulb = Prim(PrimitiveType.Sphere, "Lampadina", new Vector3(cx, ly - 0.04f, lz), Vector3.one * 0.14f, bulbMaterial);
                var lg = new GameObject("Luce").transform;
                lg.SetParent(hangarRoot, false);
                lg.localPosition = new Vector3(cx, ly - 0.25f, lz);
                var l = lg.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.range = 14f; l.intensity = 2.6f; l.color = new Color(1f, 0.82f, 0.55f); l.shadows = LightShadows.None; l.enabled = false;
                hangarLamps.Add(l);
                bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            BuildRunway();
            hangarLit = false;
            hangarT = 0f;
            DesertGarage.Bought -= OnHangarBought;
            DesertGarage.Bought += OnHangarBought;
            RefreshHangarNames();
        }

        /// <summary>The x of the post line k (the lines between the rows, and the two outer ones).</summary>
        static float HangarPostX(int k) => DesertIslandYard.HangarX0 + DesertIslandYard.RowPitch * (k - 0.5f);

        /// <summary>The strip of dark paving along the east edge with its dashed line, and a windsock at its north end.</summary>
        void BuildRunway()
        {
            float top = DesertIsland.DeckY, rx = DesertIslandYard.RunwayX, hw = DesertIslandYard.RunwayHalfWidth;
            float zN = DesertIslandYard.RunwayNorthZ, zS = DesertIslandYard.PlateauEdgeSouth(rx) + DesertIslandYard.RunwayPaintStop;
            float len = zN - zS, cz = (zN + zS) * 0.5f;
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(rx, top + 0.007f, cz), new Vector3(hw * 2f, 0.014f, len), Asphalt);
            for (float z = zN - 4f; z > zS + 4f; z -= 8f) m.Box(new Vector3(rx, top + 0.0155f, z - 2f), new Vector3(0.22f, 0.003f, 4f), RunwayPaint, true, false);
            m.Box(new Vector3(rx - hw + 0.18f, top + 0.0155f, cz), new Vector3(0.14f, 0.003f, len - 0.4f), RunwayPaint, true, false);
            m.Box(new Vector3(rx + hw - 0.18f, top + 0.0155f, cz), new Vector3(0.14f, 0.003f, len - 0.4f), RunwayPaint, true, false);
            for (int i = -3; i <= 3; i++) m.Box(new Vector3(rx + i * 0.9f, top + 0.0155f, zN - 1.2f), new Vector3(0.45f, 0.003f, 3f), RunwayPaint, true, false);          // the bars at the north end
            // the windsock: a pole and a cone of red and white
            float sx = rx + hw + 1.6f, sz = zN - 6f;
            m.surf = IslandMesh.Smooth;
            m.Frustum(new Vector3(sx, top, sz), new Vector3(sx, top + 5.4f, sz), 0.07f, 0.045f, 8, HangarSteel);
            m.Frustum(new Vector3(sx, top + 5.3f, sz), new Vector3(sx, top + 5.3f, sz - 2.1f), 0.42f, 0.2f, 10, new Color(0.62f, 0.12f, 0.08f), true, false);
            m.Frustum(new Vector3(sx, top + 5.3f, sz - 0.7f), new Vector3(sx, top + 5.3f, sz - 1.4f), 0.34f, 0.27f, 10, new Color(0.85f, 0.83f, 0.78f), false, false);
            var mesh = m.ToMesh("Isola: pista");
            hangarMeshes.Add(mesh);
            AttachMesh(hangarRoot, mesh, ShadowCastingMode.On);
        }

        Material HangarMaterial(Color c, float metal, float smooth)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Isola: hangar" };
            mat.SetColor("_BaseColor", c); mat.SetFloat("_Metallic", metal); mat.SetFloat("_Smoothness", smooth);
            hangarMaterials.Add(mat);
            return mat;
        }

        readonly List<Material> hangarMaterials = new List<Material>();

        GameObject Prim(PrimitiveType t, string name, Vector3 at, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            g.transform.SetParent(hangarRoot, false);
            g.transform.localPosition = at; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            var col = g.GetComponent<Collider>();
            if (col != null) Destroy(col);
            return g;
        }

        void ClearHangar()
        {
            if (hangarRoot != null) Destroy(hangarRoot.gameObject);
            hangarRoot = null;
            hangarNames.Clear();
            hangarLamps.Clear();
            foreach (var mesh in hangarMeshes) if (mesh != null) Destroy(mesh);
            hangarMeshes.Clear();
            foreach (var mat in hangarMaterials) if (mat != null) Destroy(mat);
            hangarMaterials.Clear();
            DesertGarage.Bought -= OnHangarBought;
        }

        void OnHangarBought(int seat, DesertBikeDef d) => RefreshHangarNames();

        /// <summary>Writes the names of the bikes of the first seat on the boards: the bays after the last bike stay dark.</summary>
        public void RefreshHangarNames()
        {
            var owned = DesertGarage.Owned(0);
            owned.RemoveAll(def => def.IsPlane);
            for (int k = 0; k < hangarNames.Count; k++)
            {
                var t = hangarNames[k];
                if (t == null) continue;
                bool has = k < owned.Count;
                t.text = has ? owned[k].name.ToUpperInvariant() : "libera";
                t.color = has ? SignGold : new Color(SignGold.r, SignGold.g, SignGold.b, 0.22f);
            }
        }

        void TickHangar(float dt)
        {
            if (hangarRoot == null) return;
            hangarT -= dt;
            if (hangarT > 0f) return;
            hangarT = 0.5f;
            var sky = DesertSky.I;
            bool dark = sky != null && sky.Night > 0.28f;
            if (dark == hangarLit) return;
            hangarLit = dark;
            foreach (var l in hangarLamps) if (l != null) l.enabled = dark;
            if (bulbMaterial != null) bulbMaterial.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.55f) * (dark ? 2.4f : 0.15f));
        }
    }
}
