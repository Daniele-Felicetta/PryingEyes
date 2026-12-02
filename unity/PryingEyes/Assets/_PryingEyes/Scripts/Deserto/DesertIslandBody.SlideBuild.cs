using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>What the slide of the flying island is made of (the rules are <see cref="DesertSlide"/>, how it works is <c>DesertIslandBody.Slide.cs</c>): the lever on the apron, which is always there, and the chute,
    /// which is made when it is let down and thrown away when it goes back.
    ///
    /// The chute is a body of the world (a static one, not a child of the island: it hangs from the rim at the place where the island has stopped, and the island holds still while it is out), made of pieces
    /// laid along its axis one after the other as its head goes out (<see cref="DesertSlide.Sections"/> says where they are cut): each piece has its picture (a deck with an edge line, a dashed middle, two walls with
    /// hazard stripes and lamps, a belly of girders and cross-beams) and its colliders, which are boxes that lie on the straight line between two cross-sections (so that the deck a rider feels is the one he sees, to
    /// a centimetre, and the walls are as high as they look). In front of the first piece there is a pad on the deck, a little over the paving, so that the chute starts inside the rim whichever way it leaves.
    /// At its mouth stand an arch of stone with the name over it and a barrier arm: the arm is down while the chute comes out or goes back and goes up when it is all out.</summary>
    public sealed partial class DesertIslandBody
    {
        /// <summary>Where the lever stands (island frame, on the deck): on the apron, to the north of the mouth and clear of every direction the chute can take.</summary>
        public static readonly Vector3 SlideLeverPosition = new Vector3(79.2f, 0f, DesertSlide.MountZ + 5.6f);
        const float SlideWallThickness = 0.3f;
        static readonly Color SlideDeck = new Color(0.14f, 0.14f, 0.15f);

        IslandPost slideLeverPost;
        Transform slideLeverPivot, slideRoot, slideHeadT, slideGateT, slideArm;
        BoxCollider slideArmCollider;
        MeshRenderer slideHeadRenderer;
        GameObject slideBand;
        AudioSource slideHum;
        readonly List<float> slideSecs = new List<float>();
        readonly List<GameObject> slideChunks = new List<GameObject>();
        readonly List<Mesh> slideMeshes = new List<Mesh>();
        readonly object slidePinKey = new object();
        Vector3 slideClearFrom, slideClearTo;
        /// <summary>For the tests: the strip of sand kept clear at the foot of the chute (world).</summary>
        public Vector3 SlideClearFrom => slideClearFrom;
        public Vector3 SlideClearTo => slideClearTo;

        Mesh SlideKeep(Mesh m) { slideMeshes.Add(m); return m; }

        // ------------------------------------------------------------------ the lever, always there
        void BuildSlidePost()
        {
            var go = new GameObject("Scivolo: leva");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = SlideLeverPosition;
            var m = new IslandMesh { surf = IslandMesh.Stone };
            m.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 1.0f, 0.8f), PierStone);
            m.Box(new Vector3(0f, 1.04f, 0f), new Vector3(0.96f, 0.08f, 0.96f), PierDark);
            m.surf = IslandMesh.Smooth;
            m.Box(new Vector3(0f, 1.1f, 0f), new Vector3(0.16f, 0.05f, 0.62f), Iron);
            m.emit = 0.46f;
            m.Box(new Vector3(-0.41f, 0.86f, 0.28f), new Vector3(0.03f, 0.1f, 0.1f), Lamp);
            m.emit = 0f;
            AttachMesh(go.transform, Keep(m.ToMesh("Isola: leva dello scivolo")), ShadowCastingMode.On);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f); bc.size = new Vector3(0.8f, 1.1f, 0.8f);
            var sign = DesertGarageSite.WorldText(go.transform, "Cartello", new Vector3(-0.41f, 0.5f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.74f, 0.44f), "LEVA\nSCIVOLO", 18, SignGold);
            sign.fontStyle = FontStyle.Bold; sign.resizeTextMinSize = 6;
            slideLeverPivot = new GameObject("Impugnatura").transform;
            slideLeverPivot.SetParent(go.transform, false);
            slideLeverPivot.localPosition = new Vector3(0f, 1.1f, 0f);
            var arm = new IslandMesh { surf = IslandMesh.Organic };
            arm.Beam(Vector3.zero, new Vector3(0f, 1.2f, 0f), 0.1f, 0.1f, Timber);
            arm.surf = IslandMesh.Smooth;
            arm.Knob(new Vector3(0f, 1.26f, 0f), 0.11f, LiftRed);
            AttachMesh(slideLeverPivot, Keep(arm.ToMesh("Isola: leva dello scivolo (impugnatura)")), ShadowCastingMode.On);
            slideLeverPivot.localRotation = Quaternion.Euler(slideLeverAngle, 0f, 0f);
            slideLeverPost = go.AddComponent<IslandPost>();
            slideLeverPost.island = this; slideLeverPost.kind = IslandPost.Kind.SlideLever; slideLeverPost.local = SlideLeverPosition + new Vector3(0f, 1.5f, 0f); slideLeverPost.radius = 3.4f;

            // a band of hazard stripes painted across the rim where the chute leaves (it is hidden while the chute is out: the pad lies over it)
            slideBand = new GameObject("Scivolo: bordo");
            slideBand.transform.SetParent(transform, false);
            slideBand.transform.localPosition = new Vector3(DesertSlide.MountX - 0.55f, DesertIsland.DeckY, DesertSlide.MountZ);
            var b = new IslandMesh { surf = IslandMesh.Smooth };
            float half = DesertSlide.Width * 0.5f;
            for (int k = 0; k < 9; k++) b.Box(new Vector3(0f, 0.015f, -half + 0.25f + k * (2f * half - 0.5f) / 8f), new Vector3(1.0f, 0.02f, (2f * half - 0.5f) / 8f), (k & 1) == 0 ? Hazard : LiftAsphalt, true, false);
            AttachMesh(slideBand.transform, Keep(b.ToMesh("Isola: bordo dello scivolo")), ShadowCastingMode.Off);
        }

        // ------------------------------------------------------------------ the chute: made when it is let down
        /// <summary>The cross-sections are cut, the gate and the head are built, and the sand at the foot is kept ready. The pieces come as the head goes out (<see cref="RevealSlide"/>).</summary>
        void BeginSlide()
        {
            slideRoot = new GameObject("Scivolo").transform;
            DesertSlide.Sections(slideTotal, slideSecs);
            BuildSlideGate();
            BuildSlideHead();
            DesertTerrain.Pins[slidePinKey] = SlideSurfacePoint(slidePlan.length);
            // the sand under the low end of the chute, and ahead of its foot, is kept clear while it is out (KeepSandClear)
            float low = slidePlan.length;
            while (low > 3f) { var q = SlideSurfacePoint(low - 3f); if (q.y - DesertWorld.Height(q.x, q.z) > 9f) break; low -= 3f; }
            slideClearFrom = SlideSurfacePoint(low); slideClearTo = SlideFootWorld + SlideDirection * 22f;
            slideGate = 0f;
            if (slideBand != null) slideBand.SetActive(false);
            RevealSlide(0f);
        }

        /// <summary>Everything of the chute goes: its pieces, its gate, its head, the sand at its foot is let go, and the slide is retracted again.</summary>
        void EndSlide()
        {
            if (slideRoot != null) Destroy(slideRoot.gameObject);
            slideRoot = null; slideHeadT = null; slideGateT = null; slideArm = null; slideArmCollider = null; slideHum = null; slideHeadRenderer = null;
            foreach (var mesh in slideMeshes) if (mesh != null) Destroy(mesh);
            slideMeshes.Clear(); slideChunks.Clear(); slideSecs.Clear();
            DesertTerrain.Pins.Remove(slidePinKey);
            if (slideBand != null) slideBand.SetActive(true);
            slideState = SlideState.Retracted; slideAsked = false; slideRetractAsked = false; slideHead = 0f; slideGate = 0f; slideIdle = 0f;
        }

        void ClearSlide() { EndSlide(); }

        /// <summary>The pieces: the number of them, where each starts and ends (indices of the cross-sections), and the middle of each, where the head has to be for it to appear.</summary>
        int SlideChunkCount => Mathf.Max(0, slideSecs.Count - 11);
        int ChunkFirst(int k) => k == 0 ? 0 : 10 + k;
        int ChunkLast(int k) => 11 + k;
        float ChunkMid(int k) => 0.5f * (slideSecs[ChunkFirst(k)] + slideSecs[ChunkLast(k)]);
        public int SlideBuiltPieces => slideChunks.Count;

        /// <summary>The head is at s metres along the chute: the pieces it has passed are there, the others are not.</summary>
        void RevealSlide(float h)
        {
            int count = SlideChunkCount;
            while (slideChunks.Count < count && h >= ChunkMid(slideChunks.Count)) BuildSlideChunk(slideChunks.Count);
            while (slideChunks.Count > 0 && h < ChunkMid(slideChunks.Count - 1) - 0.01f) DestroySlideChunk(slideChunks.Count - 1);
            if (slideHeadT != null)
            {
                float pitch = Mathf.Atan(-DesertSlide.Slope(Mathf.Max(0f, h))) * Mathf.Rad2Deg;
                slideHeadT.SetPositionAndRotation(SlideSurfacePoint(h), Quaternion.Euler(pitch, slideHeading, 0f));
                if (slideHeadRenderer != null) slideHeadRenderer.enabled = h > 0.01f && h < slideTotal - 0.01f;
            }
        }

        void DestroySlideChunk(int k)
        {
            if (slideChunks[k] != null) Destroy(slideChunks[k]);
            slideChunks.RemoveAt(k);
        }

        void SlideBox(Transform parent, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var g = new GameObject("Blocco");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = centre; g.transform.localRotation = rot;
            var bc = g.AddComponent<BoxCollider>();
            bc.size = size;
        }

        /// <summary>The piece k of the chute: its picture and its colliders, in a frame that lies on the surface at the start of the piece and looks down the chute.</summary>
        void BuildSlideChunk(int k)
        {
            int i0 = ChunkFirst(k), i1 = ChunkLast(k);
            float s0 = slideSecs[i0], s1 = slideSecs[i1], drop0 = DesertSlide.Drop(s0);
            float hw = DesertSlide.Width * 0.5f, ww = SlideWallThickness, wh = DesertSlide.WallHeight, th = DesertSlide.Thickness;
            var go = new GameObject("Scivolo: tratto " + (k + 1));
            go.transform.SetParent(slideRoot, false);
            go.transform.SetPositionAndRotation(SlideSurfacePoint(s0), Quaternion.Euler(0f, slideHeading, 0f));

            var m = new IslandMesh { surf = IslandMesh.Smooth };
            float Zs(int i) => slideSecs[i] - s0;
            float Ys(int i) => DesertSlide.Drop(slideSecs[i]) - drop0;
            Vector3 P(int i, float u, float dy) => new Vector3(u, Ys(i) + dy, Zs(i));
            float ChordY(float s)
            {
                for (int i = i0; i < i1; i++)
                    if (s <= slideSecs[i + 1] || i == i1 - 1)
                    {
                        float a = slideSecs[i], b = slideSecs[i + 1];
                        return Mathf.Lerp(Ys(i), Ys(i + 1), Mathf.Clamp01((s - a) / (b - a)));
                    }
                return 0f;
            }
            Vector3 At(float s, float u, float dy) => new Vector3(u, ChordY(s) + dy, s - s0);
            // a flat strip on the surface from s=sa to s=sb (it is cut where the surface bends, so that it lies on it)
            void Strip(float sa, float sb, float u0, float u1, float dy, Color col)
            {
                sa = Mathf.Max(sa, s0); sb = Mathf.Min(sb, s1);
                for (int i = i0; i < i1 && sa < sb - 1e-4f; i++)
                {
                    float ia = slideSecs[i], ib = slideSecs[i + 1];
                    if (ib <= sa) continue;
                    float a = Mathf.Max(sa, ia), b = Mathf.Min(sb, ib);
                    if (b - a > 1e-4f) m.Quad(At(a, u0, dy), At(a, u1, dy), At(b, u1, dy), At(b, u0, dy), Vector3.up, col);
                    sa = b;
                }
            }

            for (int i = i0; i < i1; i++)
            {
                int j = i + 1;
                bool walls = slideSecs[i] > -1e-3f;
                m.Quad(P(i, -hw, 0f), P(i, hw, 0f), P(j, hw, 0f), P(j, -hw, 0f), Vector3.up, SlideDeck);
                m.Quad(P(i, -hw - ww, -th), P(i, hw + ww, -th), P(j, hw + ww, -th), P(j, -hw - ww, -th), Vector3.down, LiftSteel);
                if (!walls) continue;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    float ui = sg * hw, uo = sg * (hw + ww);
                    m.Quad(P(i, ui, 0f), P(i, ui, wh), P(j, ui, wh), P(j, ui, 0f), new Vector3(-sg, 0f, 0f), LiftSteelLight);
                    m.Quad(P(i, ui, wh), P(i, uo, wh), P(j, uo, wh), P(j, ui, wh), Vector3.up, LiftSteel);
                    m.Quad(P(i, uo, wh), P(i, uo, -th), P(j, uo, -th), P(j, uo, wh), new Vector3(sg, 0f, 0f), LiftSteel);
                    m.Beam(P(i, sg * 1.4f, -th - 0.3f), P(j, sg * 1.4f, -th - 0.3f), 0.3f, 0.6f, LiftSteel);          // the girders under the deck
                }
            }
            // what is painted on it: the dashes down the middle (every 3 m), the line along each wall, the hazard stripes on the wall tops, the lamps
            for (float s = Mathf.Ceil(s0 / 3f) * 3f; s < s1; s += 3f) Strip(s, s + 1.2f, -0.06f, 0.06f, 0.004f, LiftPaint);
            for (int sg = -1; sg <= 1; sg += 2)
            {
                Strip(s0, s1, sg > 0 ? hw - 0.38f : -hw + 0.22f, sg > 0 ? hw - 0.22f : -hw + 0.38f, 0.004f, Hazard);
                float u0 = sg > 0 ? hw : -hw - ww, u1 = sg > 0 ? hw + ww : -hw;
                for (float s = Mathf.Ceil(Mathf.Max(s0, 0f) / 1.5f) * 1.5f; s < s1; s += 1.5f) Strip(s, s + 0.75f, u0, u1, wh + 0.004f, Hazard);
            }
            m.emit = 0.46f;
            for (float s = Mathf.Ceil(Mathf.Max(s0, 0.5f) / 6f) * 6f; s < s1; s += 6f)
            {
                float side = (Mathf.RoundToInt(s / 6f) & 1) == 0 ? 1f : -1f;
                m.Box(new Vector3(side * (hw + ww * 0.5f), ChordY(s) + wh + 0.13f, s - s0), new Vector3(0.2f, 0.22f, 0.2f), Lamp);
            }
            m.emit = 0f;
            // the cross-beams under it, every 4 m
            for (float s = Mathf.Ceil((s0 + 0.5f) / 4f) * 4f; s < s1 - 0.5f; s += 4f)
                m.Beam(new Vector3(-hw - ww - 0.1f, ChordY(s) - th - 0.25f, s - s0), new Vector3(hw + ww + 0.1f, ChordY(s) - th - 0.25f, s - s0), 0.35f, 0.5f, LiftSteel);
            var mesh = SlideKeep(m.ToMesh("Isola: scivolo, tratto " + (k + 1)));
            AttachMesh(go.transform, mesh, ShadowCastingMode.On);

            // the colliders: for each stretch between two cross-sections a slab and, if it has walls, a wall on each side, all of them boxes that lie on the straight line between the two. The wall is as
            // high as the barrier (DesertSlide.RailHeight), not as the wall that is seen: the part over it is invisible, and it is what keeps a rider who leaps off his bike, or a climber, on the chute
            float rail = DesertSlide.RailHeight;
            var colliders = new GameObject("Collisione").transform;
            colliders.SetParent(go.transform, false);
            for (int i = i0; i < i1; i++)
            {
                float za = Zs(i), zb = Zs(i + 1), ya = Ys(i), yb = Ys(i + 1);
                Vector3 a = new Vector3(0f, ya, za), b = new Vector3(0f, yb, zb), mid = (a + b) * 0.5f;
                float chord = (b - a).magnitude, pitch = Mathf.Atan2(ya - yb, zb - za) * Mathf.Rad2Deg, cos = Mathf.Cos(pitch * Mathf.Deg2Rad);
                var rot = Quaternion.Euler(pitch, 0f, 0f);
                Vector3 up = rot * Vector3.up;
                SlideBox(colliders, mid - up * (th * 0.5f), rot, new Vector3(DesertSlide.Width + 2f * ww, th, chord + 0.08f));
                if (slideSecs[i] < -1e-3f) continue;
                for (int sg = -1; sg <= 1; sg += 2)
                    SlideBox(colliders, mid + new Vector3(sg * (hw + ww * 0.5f), 0f, 0f) + up * ((rail * cos - th) * 0.5f), rot, new Vector3(ww, rail * cos + th, chord + 0.08f));
            }
            slideChunks.Add(go);
        }

        /// <summary>The arch at the mouth: two stone posts, a lintel with the name on it on both sides, two lamps, and the barrier arm that is down while the chute comes out or goes back.</summary>
        void BuildSlideGate()
        {
            float hw = DesertSlide.Width * 0.5f, ww = SlideWallThickness, px = hw + ww + 0.55f;
            var go = new GameObject("Scivolo: arco");
            go.transform.SetParent(slideRoot, false);
            go.transform.SetPositionAndRotation(SlideSurfacePoint(-1f), Quaternion.Euler(0f, slideHeading, 0f));
            slideGateT = go.transform;
            var m = new IslandMesh { surf = IslandMesh.Stone };
            for (int sg = -1; sg <= 1; sg += 2)
            {
                m.Box(new Vector3(sg * px, 2.25f, 0f), new Vector3(0.6f, 4.7f, 0.6f), PierStone);
                m.Box(new Vector3(sg * px, 4.65f, 0f), new Vector3(0.78f, 0.1f, 0.78f), PierDark);
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(sg * px, 2.25f, 0f); bc.size = new Vector3(0.6f, 4.7f, 0.6f);
            }
            m.Box(new Vector3(0f, 4.95f, 0f), new Vector3(2f * px + 0.9f, 0.5f, 0.6f), PierDark);
            m.surf = IslandMesh.Smooth;
            m.emit = 0.46f;
            for (int sg = -1; sg <= 1; sg += 2) m.Box(new Vector3(sg * 1.6f, 4.62f, -0.34f), new Vector3(0.32f, 0.12f, 0.12f), Lamp);
            m.emit = 0f;
            AttachMesh(go.transform, SlideKeep(m.ToMesh("Isola: arco dello scivolo")), ShadowCastingMode.On);
            var front = DesertGarageSite.WorldText(go.transform, "Cartello", new Vector3(0f, 4.95f, -0.31f), Quaternion.identity, new Vector2(4.4f, 0.42f), "SCIVOLO", 40, SignGold);
            front.fontStyle = FontStyle.Bold;
            var back = DesertGarageSite.WorldText(go.transform, "Cartello (dietro)", new Vector3(0f, 4.95f, 0.31f), Quaternion.Euler(0f, 180f, 0f), new Vector2(4.4f, 0.42f), "SCIVOLO", 40, SignGold);
            back.fontStyle = FontStyle.Bold;

            float armLen = 2f * (hw + ww + 0.25f);
            var armGo = new GameObject("Sbarra");
            armGo.transform.SetParent(go.transform, false);
            armGo.transform.localPosition = new Vector3(-(hw + ww + 0.25f), 1.0f, 0f);
            slideArm = armGo.transform;
            var am = new IslandMesh { surf = IslandMesh.Smooth };
            for (int i = 0; i < 10; i++) am.Box(new Vector3((i + 0.5f) * armLen / 10f, 0f, 0f), new Vector3(armLen / 10f, 0.14f, 0.14f), (i & 1) == 0 ? Hazard : Iron);
            AttachMesh(slideArm, SlideKeep(am.ToMesh("Isola: sbarra dello scivolo")), ShadowCastingMode.On);
            slideArmCollider = armGo.AddComponent<BoxCollider>();
            slideArmCollider.center = new Vector3(armLen * 0.5f, 0f, 0f); slideArmCollider.size = new Vector3(armLen, 0.2f, 0.2f);
        }

        /// <summary>The head of the chute while it goes out or back: a hazard bar across it on two posts with a red lamp on each, that runs ahead of the pieces; with the sound of its winches.</summary>
        void BuildSlideHead()
        {
            float hw = DesertSlide.Width * 0.5f;
            var go = new GameObject("Scivolo: testa");
            go.transform.SetParent(slideRoot, false);
            slideHeadT = go.transform;
            var m = new IslandMesh { surf = IslandMesh.Smooth };
            m.Beam(new Vector3(-hw - 0.4f, 0.5f, 0f), new Vector3(hw + 0.4f, 0.5f, 0f), 0.3f, 0.3f, Hazard);
            for (int sg = -1; sg <= 1; sg += 2) m.Box(new Vector3(sg * (hw + 0.4f), 0.25f, 0f), new Vector3(0.3f, 0.5f, 0.3f), Iron);
            m.emit = 0.46f;
            for (int sg = -1; sg <= 1; sg += 2) m.Box(new Vector3(sg * (hw + 0.4f), 0.75f, 0f), new Vector3(0.22f, 0.22f, 0.22f), LiftRed);
            AttachMesh(go.transform, SlideKeep(m.ToMesh("Isola: testa dello scivolo")), ShadowCastingMode.Off);
            slideHeadRenderer = go.GetComponentInChildren<MeshRenderer>();
            slideHum = Sfx.Loop(go, SoundBank.LiftRide, 1f, 7f, 140f, 0.8f, 1f);
            if (slideHum != null) slideHum.volume = 0f;
        }
    }
}
