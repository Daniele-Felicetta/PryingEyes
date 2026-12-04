using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PryingEyes.Deserto
{
    /// <summary>What the lift of the flying island is made of (the rules are <see cref="DesertLift"/>, how it works is <c>DesertIslandBody.Lift.cs</c>): a steel gantry along the east edge of the rock with a
    /// monorail beam over the void, a trolley that runs on it, four cables, and the platform that hangs from them; the paving that leads to it; the call pedestal on the apron and, at the foot of the
    /// climbing rope, the handle that calls the platform down to the sand.
    ///
    /// The platform is a body of its own (a kinematic one: it moves up and down and along the rail, and the island's own body, whose compound of colliders is moved cheaply, does not have to follow). Its gates
    /// are hinged leaves: the west one lies flat as a bridge to the apron when the platform is docked and stands up when it is not; the east one stands up as a barrier, and lies down as the start of a ramp
    /// that rests on the sand, with a telescopic piece after it that is as long as the sand needs (<see cref="DesertLift.Ground"/> says how long). Four legs reach down to the sand under its corners.</summary>
    public sealed partial class DesertIslandBody
    {
        // ------------------------------------------------------------------ the picture (the rules are in DesertLift)
        /// <summary>The height of the monorail beam over the deck (m).</summary>
        const float LiftRailY = 9.2f;
        /// <summary>The posts of the gantry stand on the rock, 2.4 m inside the edge, and hold the beam over the void with an arm at the top (island frame).</summary>
        const float GantryPostX = 78.6f;
        static readonly float[] GantryPostZ = { -12f, 4f, 20f, 36f, 52f, 68f, 82f };
        const float LeafLength = 1.25f, LeafWidth = 4.2f, TailWidth = 3.4f, LegSize = 0.22f;
        /// <summary>Where the call pedestal stands (island frame), on the apron north of the lane to the dock.</summary>
        public static readonly Vector3 LiftCallPosition = new Vector3(77.9f, 0f, DesertLift.DockZ + 5.4f);

        // old iron and old timber: what the island's works were made of has been out in the sand for a very long time (the matter IslandMesh.Rust of DesertProp.shader rusts it)
        static readonly Color LiftSteel = new Color(0.21f, 0.185f, 0.165f), LiftSteelLight = new Color(0.33f, 0.29f, 0.25f), LiftDeck = new Color(0.18f, 0.145f, 0.115f),
            Hazard = new Color(0.80f, 0.62f, 0.08f), LiftHazard = new Color(0.56f, 0.40f, 0.09f), LiftPaint = new Color(0.70f, 0.66f, 0.55f), LiftRed = new Color(1f, 0.22f, 0.10f),
            LiftAsphalt = new Color(0.11f, 0.11f, 0.12f), LiftPlank = new Color(0.27f, 0.18f, 0.11f), LiftUnderPlank = new Color(0.06f, 0.042f, 0.03f);

        Transform liftStaticT, liftPlatformT, liftTrolleyT, liftWestHinge, liftEastHinge, liftTail, liftCableRoot;
        readonly Transform[] liftLegs = new Transform[4];
        BoxCollider liftTailCollider;
        readonly LineRenderer[] liftCables = new LineRenderer[4];
        readonly List<Light> liftLamps = new List<Light>();
        readonly List<Mesh> liftMeshes = new List<Mesh>();
        Material liftCableMaterial;
        IslandPost liftConsolePost, liftConsoleEastPost, liftCallPost, liftBellPost;
        Transform liftBellFollow;
        AudioSource liftHum;

        /// <summary>Where a cable is tied on the trolley and on the platform (their own frames): the corners.</summary>
        static Vector3 TrolleyLug(int i) => new Vector3((i & 1) == 0 ? -(DesertLift.Length * 0.5f - 0.12f) : DesertLift.Length * 0.5f - 0.12f, -1.2f, (i & 2) == 0 ? -(DesertLift.Width * 0.5f - 0.12f) : DesertLift.Width * 0.5f - 0.12f);
        static Vector3 PlatformLug(int i) => new Vector3((i & 1) == 0 ? 0.12f : DesertLift.Length - 0.12f, 1.66f, (i & 2) == 0 ? -(DesertLift.Width * 0.5f - 0.12f) : DesertLift.Width * 0.5f - 0.12f);
        static Vector3 LegAt(int i) => new Vector3((i & 1) == 0 ? 0.5f : DesertLift.Length - 0.5f, -0.3f, (i & 2) == 0 ? -1.8f : 1.8f);

        GameObject LiftObject(string name, Transform parent, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            return go;
        }

        Mesh Keep(Mesh m) { liftMeshes.Add(m); return m; }

        void BuildLift()
        {
            float top = DesertIsland.DeckY, xc = DesertLift.PlatformX0 + DesertLift.Length * 0.5f;
            liftStaticT = LiftObject("Ascensore: portale", transform, Vector3.zero).transform;
            BuildGantry(top, xc);
            BuildPlatform();
            BuildTrolley(top, xc);
            BuildCables();
            BuildLiftCall(top);
            BuildLiftBell();
            PlaceLift();
            DrawCables();
        }

        // ------------------------------------------------------------------ the gantry, the apron and the lane (fixed on the rock)
        void BuildGantry(float top, float xc)
        {
            var m = new IslandMesh { surf = IslandMesh.Rust };
            float z0 = DesertLift.RailZ0 - 6f, z1 = DesertLift.RailZ1 + 6f, zc = (z0 + z1) * 0.5f, len = z1 - z0, by = top + LiftRailY;
            // the beam: an I-section
            m.Box(new Vector3(xc, by + 0.29f, zc), new Vector3(0.9f, 0.08f, len), LiftSteel);
            m.Box(new Vector3(xc, by, zc), new Vector3(0.14f, 0.5f, len), LiftSteel);
            m.Box(new Vector3(xc, by - 0.29f, zc), new Vector3(0.9f, 0.08f, len), LiftSteel);
            var solid = new List<(Vector3 centre, Vector3 size)>();
            foreach (float pz in GantryPostZ)
            {
                // a post on the rock, an arm at its top over the beam, a hanger from the arm to the beam, and a brace that stays over the way of the trolley
                m.Box(new Vector3(GantryPostX, top + 0.05f, pz), new Vector3(0.9f, 0.1f, 0.9f), LiftSteelLight);
                m.Box(new Vector3(GantryPostX, top + (LiftRailY + 1.1f) * 0.5f, pz), new Vector3(0.45f, LiftRailY + 1.1f, 0.45f), LiftSteel);
                solid.Add((new Vector3(GantryPostX, top + (LiftRailY + 1.1f) * 0.5f, pz), new Vector3(0.5f, LiftRailY + 1.1f, 0.5f)));
                m.Beam(new Vector3(GantryPostX, by + 0.95f, pz), new Vector3(xc + 0.2f, by + 0.95f, pz), 0.34f, 0.3f, LiftSteel);
                m.Box(new Vector3(xc, by + 0.62f, pz), new Vector3(0.2f, 0.66f, 0.2f), LiftSteelLight);
                m.Beam(new Vector3(GantryPostX, by - 1.7f, pz), new Vector3(xc - 0.9f, by + 0.8f, pz), 0.16f, 0.16f, LiftSteel);
            }
            // the apron: the old paving along the edge, where the platform docks (the ground draws it, IslandGround.shader: a kerb along it read as a plank lying there), and the lane that leads a bike to
            // the dock from the runway between two lines of whitewashed stones
            float lx0 = DesertIslandYard.RunwayX + DesertIslandYard.RunwayHalfWidth, lx1 = DesertLift.ApronX0, lz = DesertLift.DockZ, lw = DesertLift.Width * 0.5f + 0.4f;
            var marks = new List<Vector3>();
            for (float x = lx0 + 0.55f; x < lx1 - 0.2f; x += 1.15f) { marks.Add(new Vector3(x, top, lz - lw + 0.1f)); marks.Add(new Vector3(x, top, lz + lw - 0.1f)); }
            if (marks.Count > 0) Show(liftStaticT, "Sassi dell'ascensore", Keep(MarkStones("Isola: sassi dell'ascensore", marks, seed + 607)), sceneryMaterial, ShadowCastingMode.Off).transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            // two lamp posts at the end of the lane
            foreach (float sz in new[] { lz - lw - 0.5f, lz + lw + 0.5f })
            {
                m.Frustum(new Vector3(GantryPostX - 0.9f, top, sz), new Vector3(GantryPostX - 0.9f, top + 4.2f, sz), 0.07f, 0.05f, 8, LiftSteel);
                m.Beam(new Vector3(GantryPostX - 0.9f, top + 4.15f, sz), new Vector3(GantryPostX - 0.2f, top + 4.15f, sz), 0.1f, 0.1f, LiftSteel);
                m.Box(new Vector3(GantryPostX - 0.22f, top + 4.07f, sz), new Vector3(0.025f, 0.08f, 0.025f), LiftSteel);
                m.Lantern(new Vector3(GantryPostX - 0.22f, top + 3.72f, sz), 0.28f, 0.3f, LiftSteel, Lamp);
            }
            var mesh = Keep(m.ToMesh("Isola: portale dell'ascensore"));
            AttachMesh(liftStaticT, mesh, ShadowCastingMode.On);
            var posts = LiftObject("Portale (collisione)", liftStaticT, Vector3.zero);
            foreach (var (centre, size) in solid) { var bc = posts.AddComponent<BoxCollider>(); bc.center = centre; bc.size = size; }
        }

        // ------------------------------------------------------------------ the platform
        /// <summary>One of the two consoles of the platform, at 'u' metres from its west end, on the south rail, its face to the deck.</summary>
        IslandPost LiftConsole(string name, float u, Mesh mesh)
        {
            var go = LiftObject(name, liftPlatformT, new Vector3(u, 0.55f, -(DesertLift.Width * 0.5f - 0.32f)));
            AttachMesh(go.transform, mesh, ShadowCastingMode.On);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero; bc.size = new Vector3(0.42f, 1.1f, 0.3f);
            var sign = DesertGarageSite.WorldText(go.transform, "Cartello", new Vector3(0f, 0.12f, 0.169f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.58f, 0.18f), "ASCENSORE", 14, SignGold);
            sign.fontStyle = FontStyle.Bold; sign.resizeTextMinSize = 6;
            var post = go.AddComponent<IslandPost>();
            post.island = this; post.kind = IslandPost.Kind.LiftConsole; post.follow = go.transform; post.local = new Vector3(0f, 0.7f, 0.3f); post.radius = 3.4f;
            return post;
        }

        void BuildPlatform()
        {
            float L = DesertLift.Length, W = DesertLift.Width, hw = W * 0.5f;
            var go = LiftObject("Ascensore: piattaforma", transform, new Vector3(DesertLift.PlatformX0, DesertIsland.DeckY, DesertLift.DockZ));
            liftPlatformT = go.transform;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;

            var m = new IslandMesh { surf = IslandMesh.Organic };
            // the deck: old planks across it, no two of a colour, over a dark floor (so that the gaps between them are shadow, not sky), held by an iron strap along each rail
            m.Box(new Vector3(L * 0.5f, -0.19f, 0f), new Vector3(L, 0.22f, W), LiftUnderPlank);
            int planks = Mathf.Max(1, Mathf.RoundToInt(L / 0.31f));
            for (int i = 0; i < planks; i++)
                m.Box(new Vector3((i + 0.5f) * L / planks, -0.04f, 0f), new Vector3(L / planks - 0.016f, 0.08f, W - 0.01f), LiftPlank * (0.78f + 0.46f * Mathf.Repeat(i * 0.618f + 0.2f, 1f)), true, false);
            m.surf = IslandMesh.Rust;
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(L * 0.5f, 0.004f, s * (hw - 0.42f)), new Vector3(L - 0.1f, 0.008f, 0.12f), LiftSteel, true, false);
            // under it: the beams that carry it
            for (float u = 0.4f; u < L; u += (L - 0.8f) * 0.5f) m.Box(new Vector3(u, -0.42f, 0f), new Vector3(0.22f, 0.26f, W - 0.3f), LiftSteelLight);
            m.Box(new Vector3(L * 0.5f, -0.42f, 0f), new Vector3(L - 0.4f, 0.26f, 0.22f), LiftSteelLight);
            // the rails along the sides: posts, a top bar, a middle bar and a kick plate; at the four corners the posts are taller and carry the eye of a cable and a lamp
            for (int s = -1; s <= 1; s += 2)
            {
                float rz = s * (hw - 0.08f);
                for (float u = 0.05f; u <= L; u += (L - 0.1f) / 4f) m.Box(new Vector3(u, 0.55f, rz), new Vector3(0.1f, 1.1f, 0.1f), LiftSteel);
                m.Box(new Vector3(L * 0.5f, 1.06f, rz), new Vector3(L, 0.07f, 0.09f), LiftSteel);
                m.Box(new Vector3(L * 0.5f, 0.62f, rz), new Vector3(L, 0.05f, 0.06f), LiftSteel);
                m.Box(new Vector3(L * 0.5f, 0.14f, rz), new Vector3(L, 0.26f, 0.04f), LiftHazard);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 lug = PlatformLug(i);
                m.Box(new Vector3(lug.x, 0.85f, lug.z), new Vector3(0.16f, 1.7f, 0.16f), LiftSteel);
                m.Box(new Vector3(lug.x, 1.7f, lug.z), new Vector3(0.24f, 0.07f, 0.24f), LiftSteelLight);
                m.Lantern(new Vector3(lug.x, 1.735f, lug.z), 0.2f, 0.2f, LiftSteel, Lamp);
            }
            AttachMesh(liftPlatformT, Keep(m.ToMesh("Isola: piattaforma")), ShadowCastingMode.On);

            // what it is made of, for the bodies that move on it
            var deck = go.AddComponent<BoxCollider>();
            deck.center = new Vector3(L * 0.5f, -0.15f, 0f); deck.size = new Vector3(L, 0.3f, W);
            for (int s = -1; s <= 1; s += 2)
            {
                var rail = go.AddComponent<BoxCollider>();
                rail.center = new Vector3(L * 0.5f, 0.55f, s * (hw - 0.08f)); rail.size = new Vector3(L, 1.1f, 0.16f);
            }

            // the consoles: a steel box on the south rail with a lever and a sign on its face (F): where the platform is sent down or up. One at each end, so that a rider reaches one without getting off whichever
            // way the bike stands (from the saddle the head turns no further than a hundred degrees: a lever behind the bike was out of reach). They stand outside the corridor of the bikes
            // (DesertLift.DeckSideMargin), so that a bike that is left on the deck is never nearer to the one who looks at it than a console is
            var c = new IslandMesh { surf = IslandMesh.Rust };
            c.Box(Vector3.zero, new Vector3(0.42f, 1.1f, 0.3f), LiftSteel);
            c.Box(new Vector3(0f, 0.57f, 0f), new Vector3(0.5f, 0.05f, 0.36f), LiftSteelLight);
            c.Beam(new Vector3(0f, 0.6f, 0.02f), new Vector3(0f, 1.0f, 0.2f), 0.07f, 0.07f, Hazard);
            c.Knob(new Vector3(0f, 1.04f, 0.22f), 0.075f, LiftRed);
            // the name plate, wider than the box: the word in one piece (on the box it was cut in two)
            c.Box(new Vector3(0f, 0.12f, 0.158f), new Vector3(0.62f, 0.2f, 0.018f), LiftAsphalt);
            c.emit = 0.46f;
            c.Box(new Vector3(0.14f, 0.32f, 0.152f), new Vector3(0.1f, 0.1f, 0.03f), Lamp);
            var consoleMesh = Keep(c.ToMesh("Isola: leva dell'ascensore"));
            liftConsolePost = LiftConsole("Ascensore: leva", 0.7f, consoleMesh);
            liftConsoleEastPost = LiftConsole("Ascensore: leva (est)", L - 0.7f, consoleMesh);

            // the west leaf: a bridge to the apron when it lies flat, a barrier when it stands up
            liftWestHinge = LiftObject("Portello ovest", liftPlatformT, Vector3.zero).transform;
            BuildLeaf(liftWestHinge, -1f);
            // the east leaf: a barrier when it stands up, the top of the ramp when it lies down; after it the telescopic piece that reaches the sand
            liftEastHinge = LiftObject("Portello est", liftPlatformT, new Vector3(L, 0f, 0f)).transform;
            BuildLeaf(liftEastHinge, 1f);
            var tailGo = LiftObject("Rampa", liftEastHinge, new Vector3(LeafLength, 0f, 0f));
            liftTail = tailGo.transform;
            var t = new IslandMesh { surf = IslandMesh.Rust };
            t.Box(new Vector3(0.5f, -0.05f, 0f), new Vector3(1f, 0.1f, TailWidth), LiftDeck);
            for (int s = -1; s <= 1; s += 2)
            {
                t.Box(new Vector3(0.5f, 0.1f, s * (TailWidth * 0.5f - 0.05f)), new Vector3(1f, 0.25f, 0.1f), LiftSteel);
                t.Box(new Vector3(0.5f, 0.006f, s * 1.2f), new Vector3(1f, 0.012f, 0.14f), LiftHazard, true, false);
            }
            AttachMesh(liftTail, Keep(t.ToMesh("Isola: rampa dell'ascensore")), ShadowCastingMode.On);
            liftTailCollider = tailGo.AddComponent<BoxCollider>();
            liftTailCollider.center = new Vector3(0.5f, -0.05f, 0f); liftTailCollider.size = new Vector3(1f, 0.1f, TailWidth);
            liftTailCollider.enabled = false;

            // the four legs that come down to the sand when the platform has landed
            var leg = new IslandMesh { surf = IslandMesh.Rust };
            leg.Box(new Vector3(0f, -0.5f, 0f), new Vector3(LegSize, 1f, LegSize), LiftSteel);
            var legMesh = Keep(leg.ToMesh("Isola: gamba dell'ascensore"));
            for (int i = 0; i < 4; i++)
            {
                liftLegs[i] = LiftObject("Gamba " + (i + 1), liftPlatformT, LegAt(i)).transform;
                AttachMesh(liftLegs[i], legMesh, ShadowCastingMode.On);
                liftLegs[i].localScale = new Vector3(1f, 0.001f, 1f);
            }

            // real lights, lit at night: two at the ends of the deck and one under each of the two lanterns of the posts at the end of the lane (at 2,4 they were hardly seen on the deck)
            liftLamps.Clear();
            for (int s = -1; s <= 1; s += 2) LiftLight(liftPlatformT, new Vector3(L * 0.5f + s * 1.6f, 2.4f, 0f), 9f, 14f);
            float lane = DesertLift.Width * 0.5f + 0.9f;
            for (int s = -1; s <= 1; s += 2) LiftLight(liftStaticT, new Vector3(GantryPostX - 0.22f, DesertIsland.DeckY + 3.6f, DesertLift.DockZ + s * lane), 7f, 12f);
        }

        void LiftLight(Transform parent, Vector3 at, float intensity, float range)
        {
            var l = LiftObject("Luce", parent, at).AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = new Color(1f, 0.82f, 0.55f); l.shadows = LightShadows.None; l.enabled = false;
            Stealth.SetLightLayers(l, 3u);          // also the bodies and the arms on the deck
            liftLamps.Add(l);
        }

        /// <summary>A hinged leaf of the platform: it extends from the hinge along x (dir +1, east) or against it (dir -1, west).</summary>
        void BuildLeaf(Transform hinge, float dir)
        {
            var m = new IslandMesh { surf = IslandMesh.Rust };
            m.Box(new Vector3(dir * LeafLength * 0.5f, -0.05f, 0f), new Vector3(LeafLength, 0.1f, LeafWidth), LiftDeck);
            for (float u = 0.12f; u < LeafLength; u += 0.38f) m.Beam(new Vector3(dir * u, 0.006f, -LeafWidth * 0.5f + 0.1f), new Vector3(dir * (u + 0.16f), 0.006f, LeafWidth * 0.5f - 0.1f), 0.1f, 0.012f, LiftHazard);
            AttachMesh(hinge, Keep(m.ToMesh("Isola: portello dell'ascensore")), ShadowCastingMode.On);
            var bc = hinge.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(dir * LeafLength * 0.5f, -0.05f, 0f); bc.size = new Vector3(LeafLength, 0.1f, LeafWidth);
        }

        // ------------------------------------------------------------------ the trolley and the cables
        void BuildTrolley(float top, float xc)
        {
            var go = LiftObject("Ascensore: carrello", transform, new Vector3(xc, top + LiftRailY, DesertLift.DockZ));
            liftTrolleyT = go.transform;
            var m = new IslandMesh { surf = IslandMesh.Rust };
            m.Box(new Vector3(0f, -0.52f, 0f), new Vector3(1.5f, 0.4f, 1.4f), LiftSteelLight);
            m.Box(new Vector3(0f, -0.84f, 0f), new Vector3(0.2f, 0.3f, 0.2f), LiftSteel);
            m.Box(new Vector3(0f, -1.0f, 0f), new Vector3(DesertLift.Length - 0.2f, 0.22f, 0.3f), LiftSteel);
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(s * (DesertLift.Length * 0.5f - 0.12f), -1.0f, 0f), new Vector3(0.3f, 0.22f, DesertLift.Width - 0.2f), LiftSteel);
            for (int i = 0; i < 4; i++) { Vector3 lug = TrolleyLug(i); m.Box(new Vector3(lug.x, lug.y + 0.06f, lug.z), new Vector3(0.2f, 0.22f, 0.2f), LiftSteelLight); }
            m.emit = 0.46f;
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(s * (DesertLift.Length * 0.5f - 0.12f), -1.22f, 0f), new Vector3(0.22f, 0.14f, 0.22f), LiftRed);
            AttachMesh(liftTrolleyT, Keep(m.ToMesh("Isola: carrello dell'ascensore")), ShadowCastingMode.On);
        }

        void BuildCables()
        {
            var shader = Shader.Find("PryingEyes/IslandRope");
            if (shader != null) { liftCableMaterial = new Material(shader) { name = "Isola: cavi dell'ascensore" }; liftCableMaterial.SetColor("_Color", new Color(0.22f, 0.23f, 0.25f)); }
            else { liftCableMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Isola: cavi dell'ascensore" }; liftCableMaterial.SetColor("_BaseColor", new Color(0.22f, 0.23f, 0.25f)); liftCableMaterial.SetFloat("_Smoothness", 0.4f); }
            liftCableRoot = LiftObject("Ascensore: cavi", transform, Vector3.zero).transform;
            for (int i = 0; i < 4; i++)
            {
                var go = LiftObject("Cavo " + (i + 1), liftCableRoot, Vector3.zero);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = liftCableMaterial;
                lr.useWorldSpace = true;
                lr.positionCount = CablePoints;
                lr.widthMultiplier = 1f;
                lr.textureMode = LineTextureMode.Tile;
                lr.numCapVertices = 2; lr.numCornerVertices = 2;
                lr.generateLightingData = true;
                lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.allowOcclusionWhenDynamic = false;
                liftCables[i] = lr;
            }
        }

        const int CablePoints = 10;
        readonly Vector3[] cablePts = new Vector3[CablePoints];
        readonly Keyframe[] cableKeys = new Keyframe[CablePoints];
        readonly AnimationCurve[] cableWidths = new AnimationCurve[4];

        /// <summary>How wide a steel cable is drawn at a point that is 'eyeDistance' metres from the nearest eye: as wide as the eye can still make out, never less than a finger.</summary>
        public static float CableWidthFor(float eyeDistance) => Mathf.Clamp(eyeDistance * 0.0030f, 0.03f, 0.9f);

        void DrawCables()
        {
            if (liftTrolleyT == null || liftPlatformT == null) return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = liftTrolleyT.TransformPoint(TrolleyLug(i)), b = liftPlatformT.TransformPoint(PlatformLug(i));
                for (int k = 0; k < CablePoints; k++) cablePts[k] = Vector3.Lerp(a, b, k / (float)(CablePoints - 1));
                liftCables[i].SetPositions(cablePts);
                float prev = 0f, prevT = 0f;
                for (int k = 0; k < CablePoints; k++)
                {
                    float w = CableWidthFor(NearestEyeDistance(cablePts[k])), t = k / (float)(CablePoints - 1);
                    float slopeBefore = k > 0 ? (w - prev) / Mathf.Max(1e-4f, t - prevT) : 0f;
                    cableKeys[k] = new Keyframe(t, w, slopeBefore, slopeBefore);
                    prev = w; prevT = t;
                }
                for (int k = 0; k < CablePoints - 1; k++) { float s = (cableKeys[k + 1].value - cableKeys[k].value) / Mathf.Max(1e-4f, cableKeys[k + 1].time - cableKeys[k].time); cableKeys[k].outTangent = s; cableKeys[k + 1].inTangent = s; }
                cableWidths[i] ??= new AnimationCurve();
                cableWidths[i].keys = cableKeys;
                liftCables[i].widthCurve = cableWidths[i];
            }
        }

        // ------------------------------------------------------------------ the call pedestal on the apron, and the handle at the foot of the rope
        void BuildLiftCall(float top)
        {
            var go = LiftObject("Ascensore: richiamo", transform, LiftCallPosition);
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1.0f, 0.7f), PierStone);
            m.Box(new Vector3(0f, 1.03f, 0f), new Vector3(0.84f, 0.08f, 0.84f), PierDark);
            m.surf = IslandMesh.Smooth;
            m.Beam(new Vector3(0f, 1.07f, 0f), new Vector3(-0.1f, 1.62f, 0.14f), 0.08f, 0.08f, Hazard);
            m.Knob(new Vector3(-0.1f, 1.68f, 0.14f), 0.088f, LiftRed);
            m.emit = 0.46f;
            m.Box(new Vector3(-0.36f, 0.78f, 0f), new Vector3(0.03f, 0.1f, 0.1f), Lamp);
            AttachMesh(go.transform, Keep(m.ToMesh("Isola: richiamo dell'ascensore")), ShadowCastingMode.On);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f); bc.size = new Vector3(0.7f, 1.1f, 0.7f);
            var sign = DesertGarageSite.WorldText(go.transform, "Cartello", new Vector3(-0.36f, 0.5f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.66f, 0.4f), "CHIAMA\nASCENSORE", 14, SignGold);
            sign.fontStyle = FontStyle.Bold; sign.resizeTextMinSize = 6;
            liftCallPost = go.AddComponent<IslandPost>();
            liftCallPost.island = this; liftCallPost.kind = IslandPost.Kind.LiftCall; liftCallPost.local = LiftCallPosition + new Vector3(0f, 1.3f, 0f); liftCallPost.radius = 4.0f;
        }

        /// <summary>A bar tied to the climbing rope a little over its foot, and from its west end a chain with a brass handle: the bell-pull that calls the platform down to the sand.</summary>
        void BuildLiftBell()
        {
            if (ropeFootT == null) return;
            var m = new IslandMesh { surf = IslandMesh.Smooth };
            m.Beam(new Vector3(-2.0f, 1.7f, 0f), new Vector3(2.0f, 1.7f, 0f), 0.09f, 0.09f, Iron);
            m.Box(new Vector3(0f, 1.7f, 0f), new Vector3(0.22f, 0.16f, 0.22f), IronLight);
            m.Frustum(new Vector3(-1.9f, 1.66f, 0f), new Vector3(-1.9f, 0.82f, 0f), 0.014f, 0.014f, 6, IronLight);
            var brass = new Color(0.66f, 0.44f, 0.17f);
            m.Box(new Vector3(-1.9f, 0.7f, 0f), new Vector3(0.34f, 0.1f, 0.1f), brass);
            m.Box(new Vector3(-1.9f, 0.82f, 0f), new Vector3(0.06f, 0.14f, 0.06f), brass);
            m.Lantern(new Vector3(2.0f, 1.43f, 0f), 0.18f, 0.24f, Iron, Lamp);          // hanging from the other end
            var go = LiftObject("Ascensore: maniglia", ropeFootT, Vector3.zero);
            AttachMesh(go.transform, Keep(m.ToMesh("Isola: maniglia dell'ascensore")), ShadowCastingMode.Off);
            liftBellFollow = go.transform;
            liftBellPost = go.AddComponent<IslandPost>();
            liftBellPost.island = this; liftBellPost.kind = IslandPost.Kind.LiftBell; liftBellPost.follow = liftBellFollow; liftBellPost.local = new Vector3(-1.9f, 0.75f, 0f); liftBellPost.radius = 3.0f;
        }

        void ClearLift()
        {
            foreach (var mesh in liftMeshes) if (mesh != null) Destroy(mesh);
            liftMeshes.Clear();
            if (liftCableMaterial != null) Destroy(liftCableMaterial);
            DesertTerrain.Pins.Remove(liftPinKey);
        }

        readonly object liftPinKey = new object();
    }
}
