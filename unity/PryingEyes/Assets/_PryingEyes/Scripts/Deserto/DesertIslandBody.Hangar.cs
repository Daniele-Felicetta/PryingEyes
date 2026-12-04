using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PryingEyes.Deserto
{
    /// <summary>The hangar and the runway of the flying island: where the bikes and the planes of the players are kept now that the garage is up here (on the sand, with <c>-noisola</c> and in co-op over the
    /// network, it is still DesertGarageSite). A tin roof on steel posts, east of the cathedral, with the bikes side by side under it, noses to the open front (one shelter for every row, that is for every
    /// seat of a split screen; the places are <see cref="DesertIslandYard"/>), a strip of translucent sheet in every span that lets the day in, the same name boards and night lamps as the old garage, and
    /// the strip along the east edge from which the planes take off.
    ///
    /// Everything is a child of the island, so it goes where the island goes; the bikes parked in the bays are carried the same way (<see cref="DesertBike.Reattach"/>).</summary>
    public sealed partial class DesertIslandBody
    {
        static readonly Color HangarSteel = new Color(0.11f, 0.11f, 0.12f), HangarRust = new Color(0.34f, 0.17f, 0.10f),
            HangarBoard = new Color(0.07f, 0.06f, 0.055f), HangarTin = new Color(0.30f, 0.29f, 0.275f), HangarTinUnder = new Color(0.33f, 0.31f, 0.28f),
            SignGold = new Color(0.95f, 0.78f, 0.38f), SkylightTop = new Color(0.52f, 0.50f, 0.41f), SkylightGlow = new Color(1f, 0.93f, 0.77f);
        /// <summary>The light that comes down from a strip of translucent sheet at noon (a spot with no shadows).</summary>
        const float SkylightFill = 4.2f;

        Transform hangarRoot;
        readonly List<Text> hangarNames = new List<Text>();
        readonly List<Light> hangarLamps = new List<Light>();
        readonly List<Light> hangarSkylights = new List<Light>();
        Material skylightMaterial;
        float skylightDay;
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
        /// <summary>The height of the middle of the name boards over the deck: the tops of the bikes are far under it and one walks under them.</summary>
        public const float NameBoardHeight = 2.45f;
        /// <summary>The roof of a shelter is high at the front, where the bikes come out and the sign is, and falls towards the back (the heights of the posts).</summary>
        const float ShelterFrontHigh = 3.45f, ShelterBackHigh = 2.75f;
        /// <summary>Where the bell that calls the vehicles home stands (island frame): just off the south-west corner of the first shelter, on the way one comes from the cathedral, clear of the way out of the first bay.</summary>
        public static readonly Vector3 RecallPosition = new Vector3(48.6f, 0f, 6.4f);
        IslandPost recallPost;
        public IslandPost RecallSpot => recallPost;
        /// <summary>For the tests: the x of the posts of the shelters (all the shelters have them at the same x).</summary>
        public IReadOnlyList<float> HangarPostXs => hangarPostXs;
        readonly List<float> hangarPostXs = new List<float>();

        /// <summary>Builds the hangar for so many rows (one for each seat of a split screen) and the runway. Rebuilt when asked again (the tests do it after filling or emptying a garage).</summary>
        public void BuildHangar(int rows)
        {
            ClearHangar();
            hangarRows = Mathf.Clamp(rows, 1, DesertIslandYard.MaxRows);
            hangarRoot = new GameObject("Hangar e pista").transform;
            hangarRoot.SetParent(transform, false);

            var steel = HangarMaterial(HangarSteel, 0.55f, 0.45f);
            bulbMaterial = HangarMaterial(new Color(0.05f, 0.05f, 0.05f), 0f, 0.6f);
            bulbMaterial.EnableKeyword("_EMISSION");
            bulbMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            bulbMaterial.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.55f) * 0.15f);
            hangarLamps.Clear();
            hangarSkylights.Clear();
            skylightMaterial = HangarMaterial(new Color(0.50f, 0.47f, 0.38f), 0f, 0.35f);
            skylightMaterial.SetTexture("_BaseMap", SkylightSheet());
            skylightMaterial.EnableKeyword("_EMISSION");
            skylightMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            skylightMaterial.SetTexture("_EmissionMap", SkylightSheet());
            hangarPostXs.Clear();
            var postBoxes = new List<(Vector3 centre, Vector3 size)>();
            for (int r = 0; r < hangarRows; r++) BuildShelter(r, steel, postBoxes);
            var solid = new GameObject("Hangar (collisione)").transform;
            solid.SetParent(hangarRoot, false);
            foreach (var (centre, size) in postBoxes) { var bc = solid.gameObject.AddComponent<BoxCollider>(); bc.center = centre; bc.size = size; }

            // ---- the sign on the front fascia of the first shelter, facing south (where the bikes come out and where one arrives from the cathedral)
            DesertIslandYard.ShelterRect(0, out float x0, out float z0, out float x1, out _);
            var sign = DesertGarageSite.WorldText(hangarRoot, "Insegna", new Vector3((x0 + x1) * 0.5f, DesertIsland.DeckY + ShelterFrontHigh - 0.2f, z0 - 0.56f), Quaternion.identity, new Vector2(12f, 0.46f), "HANGAR  ·  BOZZO MOTO", 40, SignGold);
            sign.fontStyle = FontStyle.Bold;
            BuildNameBoards(steel);

            BuildRunway();
            BuildRecall();
            hangarLit = false;
            hangarT = 0f;
            skylightDay = -1f;
            LightSkylights();
            DesertGarage.Bought -= OnHangarBought;
            DesertGarage.Bought += OnHangarBought;
            RefreshHangarNames();
        }

        /// <summary>The height of the underside of the roof of the shelter of a row over the point z.</summary>
        static float ShelterUnderside(int row, float z)
        {
            DesertIslandYard.ShelterRect(row, out _, out float z0, out _, out float z1);
            return DesertIsland.DeckY + 0.045f + Mathf.Lerp(ShelterFrontHigh, ShelterBackHigh, Mathf.InverseLerp(z0 - 0.45f, z1 + 0.45f, z));
        }

        /// <summary>One shelter: the iron strips between the bays, the posts between the bays (never in front of a muzzle), the corrugated roof that falls to the back with its front fascia, and the lamps.</summary>
        void BuildShelter(int row, Material steel, List<(Vector3 centre, Vector3 size)> postBoxes)
        {
            DesertIslandYard.ShelterRect(row, out float x0, out float z0, out float x1, out float z1);
            DesertIslandYard.Bay(row, 0, out _, out float bz);
            float cx = (x0 + x1) * 0.5f, w = x1 - x0;
            var m = new IslandMesh { surf = IslandMesh.Stone };
            float top = DesertIsland.DeckY;

            // ---- the floor is the old paving of the deck (IslandGround.shader); the bays are marked by strips of iron set into it
            m.surf = IslandMesh.Rust;
            for (int k = 0; k <= DesertIslandYard.Bays; k++)
                m.Box(new Vector3(LineX(k), top + 0.008f, bz), new Vector3(0.07f, 0.016f, 2.7f), HangarRust, true, false);

            // ---- the posts, on one line in two between the bays (the outer ones too), at the front and at the back
            for (int k = 0; k <= DesertIslandYard.Bays; k += 2)
            {
                float px = LineX(k);
                var front = new Vector3(px, top + ShelterFrontHigh * 0.5f, z0 + 0.12f);
                var back = new Vector3(px, top + ShelterBackHigh * 0.5f, z1 - 0.12f);
                m.Box(front, new Vector3(0.16f, ShelterFrontHigh, 0.16f), HangarSteel);
                m.Box(back, new Vector3(0.16f, ShelterBackHigh, 0.16f), HangarSteel);
                postBoxes.Add((front, new Vector3(0.16f, ShelterFrontHigh, 0.16f)));
                postBoxes.Add((back, new Vector3(0.16f, ShelterBackHigh, 0.16f)));
                if (row == 0) hangarPostXs.Add(px);
            }

            // ---- the roof: old corrugated tin that falls to the back, its ridges seen from above and from below, on rafters over the posts and three purlins across them; and the fascia at its high front edge
            Vector3 roofS = new Vector3(cx, top + ShelterFrontHigh + 0.08f, z0 - 0.45f), roofN = new Vector3(cx, top + ShelterBackHigh + 0.08f, z1 + 0.45f);
            m.Beam(roofS, roofN, w + 0.9f, 0.07f, HangarTin);
            void Along(float rx, float rise, float wide, float high, Color col) => m.Beam(new Vector3(rx, roofS.y + rise, roofS.z), new Vector3(rx, roofN.y + rise, roofN.z), wide, high, col);
            for (float rx = x0 - 0.35f; rx <= x1 + 0.35f; rx += 0.42f)
            {
                Along(rx, 0.05f, 0.12f, 0.04f, HangarTin * 1.12f);
                Along(rx + 0.21f, -0.048f, 0.12f, 0.03f, HangarTinUnder);
            }
            for (int k = 0; k <= DesertIslandYard.Bays; k += 2) Along(LineX(k), -0.12f, 0.1f, 0.12f, HangarRust * 0.8f);
            foreach (float pz in new[] { z0 + 0.12f, bz, z1 - 0.12f })
                m.Box(new Vector3(cx, ShelterUnderside(row, pz) - 0.085f, pz), new Vector3(w + 0.5f, 0.07f, 0.08f), HangarRust * 0.7f);
            // ---- a strip of translucent corrugated sheet in every span between two rafters: pale from above, and from below the day coming through it
            m.surf = IslandMesh.Smooth;
            float za = z0 + 0.35f, zb = z1 - 0.45f;
            float RoofAt(float z) => Mathf.Lerp(roofS.y, roofN.y, Mathf.InverseLerp(roofS.z, roofN.z, z));
            for (int k = 0; k + 2 <= DesertIslandYard.Bays; k += 2)
            {
                float sx = (LineX(k) + LineX(k + 2)) * 0.5f;
                m.Beam(new Vector3(sx, RoofAt(za) + 0.072f, za), new Vector3(sx, RoofAt(zb) + 0.072f, zb), 0.86f, 0.012f, SkylightTop);
                Skylight(new Vector3(sx, RoofAt(za) - 0.074f, za), new Vector3(sx, RoofAt(zb) - 0.074f, zb), 0.84f);
            }
            m.Box(new Vector3(cx, top + ShelterFrontHigh - 0.2f, z0 - 0.5f), new Vector3(w + 0.9f, 0.52f, 0.1f), HangarBoard);
            var body = m.ToMesh("Isola: hangar, fila " + (row + 1));
            hangarMeshes.Add(body);
            AttachMesh(hangarRoot, body, ShadowCastingMode.On);

            // ---- the lamps under the sheet: lit at night (three over the first row, two over the others: a split screen draws them once for every view)
            int lamps = row == 0 ? 3 : 2;
            for (int i = 0; i < lamps; i++)
            {
                float lx = Mathf.Lerp(x0 + 3f, x1 - 3f, i / (float)(lamps - 1));
                float lz = bz + 0.5f;
                float ly = ShelterUnderside(row, lz) - 0.6f;
                Prim(PrimitiveType.Cube, "Asta", new Vector3(lx, ly + 0.34f, lz), new Vector3(0.025f, 0.55f, 0.025f), steel);
                var bulb = Prim(PrimitiveType.Sphere, "Lampadina", new Vector3(lx, ly - 0.04f, lz), Vector3.one * 0.14f, bulbMaterial);
                var lg = new GameObject("Luce").transform;
                lg.SetParent(hangarRoot, false);
                lg.localPosition = new Vector3(lx, ly - 0.25f, lz);
                var l = lg.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.range = 11f; l.intensity = 2.6f; l.color = new Color(1f, 0.82f, 0.55f); l.shadows = LightShadows.None; l.enabled = false;
                Stealth.SetLightLayers(l, 3u);          // the bodies and the arms too
                hangarLamps.Add(l);
                bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>One strip of translucent sheet seen from below, from 'a' to 'b' along the slope of the roof, and the light that comes down from it by day.</summary>
        void Skylight(Vector3 a, Vector3 b, float wide)
        {
            var half = new Vector3(wide * 0.5f, 0f, 0f);
            float laps = (b - a).magnitude / 1.15f;
            var mesh = new Mesh { name = "Isola: lucernario" };
            mesh.SetVertices(new List<Vector3> { a - half, a + half, b + half, b - half });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, laps), new Vector2(0f, laps) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);          // facing down
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            hangarMeshes.Add(mesh);
            Show(hangarRoot, "Lucernario", mesh, skylightMaterial, ShadowCastingMode.Off);
            var lg = new GameObject("Luce del lucernario").transform;
            lg.SetParent(hangarRoot, false);
            lg.localPosition = (a + b) * 0.5f + new Vector3(0f, -0.16f, 0f);
            lg.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = lg.gameObject.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 152f; l.innerSpotAngle = 70f; l.range = 8f; l.color = new Color(1f, 0.94f, 0.83f); l.shadows = LightShadows.None; l.enabled = false;
            Stealth.SetLightLayers(l, 3u);
            hangarSkylights.Add(l);
        }

        static Texture2D skylightSheet;

        /// <summary>The translucent sheet: eight corrugations across, yellowed unevenly, with the grime of years in the troughs and the dark lap where one length lies over the next.</summary>
        static Texture2D SkylightSheet()
        {
            if (skylightSheet != null) return skylightSheet;
            const int W = 128, H = 128;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float wave = 0.5f + 0.5f * Mathf.Cos(x / (float)W * 16f * Mathf.PI);
                    float stain = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.032f + 7.7f) * 0.65f + Mathf.PerlinNoise(x * 0.23f, y * 0.17f) * 0.35f;
                    float k = Mathf.Lerp(0.66f, 1f, wave) * Mathf.Lerp(0.62f, 1.08f, stain);
                    if (y < 4) k *= 0.45f;
                    k = Mathf.Clamp01(k);
                    px[y * W + x] = new Color(k, k * Mathf.Lerp(0.88f, 0.98f, stain), k * Mathf.Lerp(0.66f, 0.90f, stain));
                }
            skylightSheet = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Isola: lastra traslucida", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            skylightSheet.SetPixels(px);
            skylightSheet.Apply(true, true);
            return skylightSheet;
        }

        /// <summary>The strips glow, and light what is under them, as much as the day outside: the sun high or low, a storm of sand, nothing at night.</summary>
        void LightSkylights()
        {
            var sky = DesertSky.I;
            float day = sky != null ? Mathf.Clamp01(sky.State.daylight * sky.Weather.sunMul * (1f - sky.Night)) : 1f;
            if (Mathf.Abs(day - skylightDay) < 0.01f) return;
            skylightDay = day;
            foreach (var l in hangarSkylights) if (l != null) { l.intensity = SkylightFill * day; l.enabled = day > 0.02f; }
            if (skylightMaterial != null) skylightMaterial.SetColor("_EmissionColor", SkylightGlow * (0.02f + 1.05f * day));
        }

        /// <summary>The name board of every bay of the first row, hung from the sheet on two thin rods over the nose of its bike, facing south: one reads it from where one comes up to the bikes.</summary>
        void BuildNameBoards(Material steel)
        {
            hangarNames.Clear();
            var board = HangarMaterial(HangarBoard, 0.2f, 0.4f);
            float top = DesertIsland.DeckY;
            for (int k = 0; k < DesertIslandYard.Bays; k++)
            {
                DesertIslandYard.Bay(0, k, out float bx, out float bz);
                float tz = bz - 1.05f, hung = top + NameBoardHeight, under = ShelterUnderside(0, tz);
                for (int s = -1; s <= 1; s += 2)
                    Prim(PrimitiveType.Cube, "Tirante", new Vector3(bx + s * 0.5f, (under + hung + 0.22f) * 0.5f, tz), new Vector3(0.018f, under - hung - 0.22f, 0.018f), steel);
                Prim(PrimitiveType.Cube, "Tabella", new Vector3(bx, hung, tz), new Vector3(1.3f, 0.44f, 0.04f), board);
                hangarNames.Add(DesertGarageSite.WorldText(hangarRoot, "Nome " + (k + 1), new Vector3(bx, hung, tz - 0.025f), Quaternion.identity, new Vector2(1.24f, 0.40f), "", 26, SignGold));
            }
        }

        /// <summary>The x of the line k between the bays (0 is west of the first bay, <see cref="DesertIslandYard.Bays"/> east of the last).</summary>
        static float LineX(int k) => DesertIslandYard.HangarX0 + DesertIslandYard.BayPitch * (k - 0.5f);

        /// <summary>The strip of hard earth along the east edge, from which the planes take off (its ruts are drawn by the ground, IslandGround.shader): whitewashed stones mark its sides and its north end,
        /// and a windsock stands there.</summary>
        void BuildRunway()
        {
            float top = DesertIsland.DeckY, rx = DesertIslandYard.RunwayX, hw = DesertIslandYard.RunwayHalfWidth;
            float zN = DesertIslandYard.RunwayNorthZ, zS = DesertIslandYard.PlateauEdgeSouth(rx) + DesertIslandYard.RunwayPaintStop;
            var marks = new List<Vector3>();
            for (float z = zN; z > zS; z -= 3.3f) { marks.Add(new Vector3(rx - hw - 0.15f, top, z)); marks.Add(new Vector3(rx + hw + 0.15f, top, z)); }
            for (float x = rx - hw + 0.7f; x < rx + hw - 0.4f; x += 0.95f) marks.Add(new Vector3(x, top, zN + 0.25f));
            var stones = MarkStones("Isola: sassi della pista", marks, seed + 601);
            hangarMeshes.Add(stones);
            Show(hangarRoot, "Sassi della pista", stones, sceneryMaterial, ShadowCastingMode.Off).transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            // the windsock: a pole and a cone of red and white
            var m = new IslandMesh { surf = IslandMesh.Smooth };
            float sx = rx + hw + 1.6f, sz = zN - 6f;
            m.Frustum(new Vector3(sx, top, sz), new Vector3(sx, top + 5.4f, sz), 0.07f, 0.045f, 8, HangarSteel);
            m.Frustum(new Vector3(sx, top + 5.3f, sz), new Vector3(sx, top + 5.3f, sz - 2.1f), 0.42f, 0.2f, 10, new Color(0.62f, 0.12f, 0.08f), true, false);
            m.Frustum(new Vector3(sx, top + 5.3f, sz - 0.7f), new Vector3(sx, top + 5.3f, sz - 1.4f), 0.34f, 0.27f, 10, new Color(0.85f, 0.83f, 0.78f), false, false);
            var mesh = m.ToMesh("Isola: manica a vento");
            hangarMeshes.Add(mesh);
            AttachMesh(hangarRoot, mesh, ShadowCastingMode.On);
        }

        // ------------------------------------------------------------------ the bell that calls the vehicles home
        /// <summary>A stone post with a big brass counter bell and a lantern on a rod behind it: F (from the saddle too) brings home every vehicle of the player that was left away from its place, on the sand
        /// as well, which the island may by now have left far behind.</summary>
        void BuildRecall()
        {
            var go = new GameObject("Campanello del richiamo").transform;
            go.SetParent(hangarRoot, false);
            go.localPosition = RecallPosition;
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.56f, 0.9f, 0.56f), PierStone);
            m.Box(new Vector3(0f, 0.94f, 0f), new Vector3(0.7f, 0.08f, 0.7f), PierDark);
            m.surf = IslandMesh.Smooth;
            var brass = new Color(0.66f, 0.44f, 0.17f);
            m.Frustum(new Vector3(0f, 0.98f, 0f), new Vector3(0f, 1.02f, 0f), 0.24f, 0.24f, 20, Iron);          // the plate
            m.Frustum(new Vector3(0f, 1.02f, 0f), new Vector3(0f, 1.09f, 0f), 0.21f, 0.195f, 20, brass, false, false);          // the dome, in rings
            m.Frustum(new Vector3(0f, 1.09f, 0f), new Vector3(0f, 1.15f, 0f), 0.195f, 0.145f, 20, brass, false, false);
            m.Frustum(new Vector3(0f, 1.15f, 0f), new Vector3(0f, 1.185f, 0f), 0.145f, 0.05f, 20, brass, false, true);
            m.Frustum(new Vector3(0f, 1.185f, 0f), new Vector3(0f, 1.23f, 0f), 0.016f, 0.016f, 8, Iron);          // the button
            m.Frustum(new Vector3(0f, 1.23f, 0f), new Vector3(0f, 1.255f, 0f), 0.042f, 0.03f, 10, brass);
            m.Beam(new Vector3(0.24f, 0.98f, 0.24f), new Vector3(0.24f, 1.72f, 0.24f), 0.04f, 0.04f, Iron);          // the rod of the lantern, behind
            m.Lantern(new Vector3(0.24f, 1.72f, 0.24f), 0.18f, 0.22f, Iron, Lamp);
            var mesh = m.ToMesh("Isola: campanello del richiamo");
            hangarMeshes.Add(mesh);
            AttachMesh(go, mesh, ShadowCastingMode.On);
            var bc = go.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.5f, 0f); bc.size = new Vector3(0.56f, 1.0f, 0.56f);
            // what it is for, on the two faces one comes upon: the south one (from the forecourt) and the west one (from the cathedral)
            for (int face = 0; face < 2; face++)
            {
                var at = face == 0 ? new Vector3(-0.285f, 0.52f, 0f) : new Vector3(0f, 0.52f, -0.285f);
                var sign = DesertGarageSite.WorldText(go, "Cartello", at, Quaternion.Euler(0f, face == 0 ? 90f : 0f, 0f), new Vector2(0.52f, 0.36f), "RICHIAMA\nI MEZZI", 14, SignGold);
                sign.fontStyle = FontStyle.Bold; sign.resizeTextMinSize = 6;
            }
            var lg = new GameObject("Luce").transform;
            lg.SetParent(go, false);
            lg.localPosition = new Vector3(0.24f, 1.84f, 0.07f);
            var l = lg.gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.range = 8f; l.intensity = 3f; l.color = new Color(1f, 0.82f, 0.55f); l.shadows = LightShadows.None; l.enabled = false;
            Stealth.SetLightLayers(l, 3u);
            hangarLamps.Add(l);
            recallPost = go.gameObject.AddComponent<IslandPost>();
            recallPost.island = this; recallPost.kind = IslandPost.Kind.Recall; recallPost.local = RecallPosition + new Vector3(0f, 1.2f, 0f); recallPost.radius = 2.8f;
        }

        /// <summary>"2 MOTO E L'AEREO": what the bell would call home for this player (null when everything is where it belongs); 'n' is how many.</summary>
        static string Strays(PlayerController p, out int n)
        {
            DesertBikes.CountStrayed(p, out int bikes, out int planes);
            n = bikes + planes;
            if (n == 0) return null;
            string moto = bikes == 0 ? null : bikes == 1 ? "1 MOTO" : bikes + " MOTO";
            string aerei = planes == 0 ? null : planes == 1 ? "L'AEREO" : planes + " AEREI";
            return moto == null ? aerei : aerei == null ? moto : moto + " E " + aerei;
        }

        public string RecallPrompt(PlayerController p)
        {
            string what = Strays(p, out _);
            return what == null ? "CAMPANELLO DEI MEZZI: SONO TUTTI AL LORO POSTO" : $"SUONA IL CAMPANELLO: RICHIAMA {what}\nCiò che hai lasciato in giro, anche giù sulla sabbia, torna al suo posto";
        }

        public void RecallUse(PlayerController p)
        {
            string what = Strays(p, out int n);
            if (what == null) { Refuse("I tuoi mezzi sono tutti al loro posto: non c'è niente da richiamare."); return; }
            DesertBikes.ReturnHome(p);
            Sfx.At(SoundBank.Bell, WorldOf(RecallPosition + new Vector3(0f, 1.2f, 0f)), 1f, 0.85f, 4f, 60f);
            DesertGarageSite.Delivered(WorldOf(new Vector3(DesertIslandYard.HangarX0, DesertIsland.DeckY, DesertIslandYard.HangarZ0)));          // the thud and the dust of something put down in the hangar
            Say($"Un colpo di campanello: {what.ToLowerInvariant()} {(n == 1 ? "torna al suo posto" : "tornano al loro posto")}.");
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
            recallPost = null;
            hangarNames.Clear();
            hangarLamps.Clear();
            hangarSkylights.Clear();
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
            LightSkylights();
            var sky = DesertSky.I;
            bool dark = sky != null && sky.Night > 0.28f;
            if (dark == hangarLit) return;
            hangarLit = dark;
            foreach (var l in hangarLamps) if (l != null) l.enabled = dark;
            if (bulbMaterial != null) bulbMaterial.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.55f) * (dark ? 2.4f : 0.15f));
        }
    }
}
