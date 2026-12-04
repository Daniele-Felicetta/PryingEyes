using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The men who pull the island. Each walks ahead of it on the ground (<see cref="DesertIsland.ManAt"/>: his own line, round the places), bent into the rope that passes over his right
    /// shoulder and through his two hands; the rope goes up to his cleat on the edge of the island, over the roller of its post. They are only seen (they are far under the island, and nothing can hurt
    /// them or be blocked by them): a rough bent figure from far away, a true survivor's body (<see cref="SurvivorBody"/>, hauling: <see cref="SurvivorInput.haul"/>) when a player comes within
    /// <see cref="BodyDistance"/> metres.</summary>
    public sealed partial class DesertIslandBody
    {
        Transform crew;
        Material crewMaterial, haulerRopeMaterial;
        readonly Mesh[] strideMeshes = new Mesh[2];
        // the men's ropes are old hemp, dark with the sweat of their hands: lighter and a ruler's line against the sky, they looked drawn on the picture
        static readonly Color HaulerRope = new Color(0.30f, 0.24f, 0.17f);
        const float HaulerRopeFar = 0.72f;                            // finer than the climbing rope far away: nobody has to find them
        const float BodyDistance = 130f;
        const int HaulerCurve = 16;                                   // the points of the slack curve from the roller down to the man
        const int HaulerRopePoints = 2 + HaulerCurve + 4;             // the cleat, the roller, the curve, over the shoulder, the two hands, the loose end
        readonly Vector3[] haulerPts = new Vector3[HaulerRopePoints];
        readonly Keyframe[] haulerKeys = new Keyframe[HaulerRopePoints];
        AnimationCurve haulerWidth;

        // where the rope runs on the rough figure (its own frame): behind the right shoulder, over it, in the high hand, in the low hand
        static readonly Vector3 FigureBehind = new Vector3(0.14f, 1.63f, 0.19f), FigureOver = new Vector3(0.14f, 1.50f, 0.31f),
            FigureHigh = new Vector3(0.11f, 1.31f, 0.50f), FigureLow = new Vector3(-0.04f, 1.13f, 0.53f);

        sealed class Hauler
        {
            public int k;
            public Transform root;
            public GameObject figure;
            public MeshFilter shape;
            public SurvivorBody body;
            public LineRenderer rope;
            public Vector3 pos, last, vel;
            public float yaw = 180f, stride, walked;          // walked: metres since the last step that was heard
            public bool placed;
        }

        readonly List<Hauler> haulers = new List<Hauler>();
        float generateT;
        int generateNext;

        public int Haulers => haulers.Count;
        /// <summary>The root of the men and their ropes (a body of the world, not of the island): the cost test switches it off.</summary>
        public Transform CrewRoot => crew;
#if !PE_DISTRIBUTION_BUILD
        /// <summary>For the photographs: every man is shown as the rough figure, however near (to judge it close up, as through a telescopic sight).</summary>
        public static bool testRoughMen;
        static bool RoughOnly => testRoughMen;
#else
        static bool RoughOnly => false;
#endif

        /// <summary>Where man k is (world); zero if he has not been hired.</summary>
        public Vector3 ManPosition(int k) => k >= 0 && k < haulers.Count ? haulers[k].pos : Vector3.zero;
        /// <summary>For the tests: man k has a body (a player came near) or only the rough figure.</summary>
        public bool ManHasBody(int k) => k >= 0 && k < haulers.Count && haulers[k].body != null && haulers[k].body.gameObject.activeSelf;
        /// <summary>For the tests: the body of man k, if it is shown.</summary>
        public SurvivorBody ManBody(int k) => ManHasBody(k) ? haulers[k].body : null;
        /// <summary>For the tests: the line of man k's rope; its last three points are the high hand, the low hand and the loose end.</summary>
        public LineRenderer ManRope(int k) => k >= 0 && k < haulers.Count ? haulers[k].rope : null;

        void BuildCrew()
        {
            crew = new GameObject("Uomini dell'isola").transform;
            crewMaterial = DesertScatter.PropMaterial(true);          // things that move: one brightness, wherever they are
            haulerRopeMaterial = new Material(ropeMaterial) { name = "Isola: corde degli uomini" };          // (the climbing rope's, made before: BuildRope)
            haulerRopeMaterial.SetColor("_Color", HaulerRope);          // IslandRope.shader
            haulerRopeMaterial.SetColor("_BaseColor", HaulerRope);          // the lit fallback
            strideMeshes[0] = HaulerFigure(true);
            strideMeshes[1] = HaulerFigure(false);
        }

        void ClearCrew()
        {
            if (crewMaterial != null) Destroy(crewMaterial);
            if (haulerRopeMaterial != null) Destroy(haulerRopeMaterial);
            foreach (var m in strideMeshes) if (m != null) Destroy(m);
        }

        /// <summary>The rough figure of a man seen from far away, in the middle of a stride: bent into the rope on his right shoulder, one leg ahead (the left one, or the right one), both hands in
        /// front of his chest.</summary>
        static Mesh HaulerFigure(bool leftAhead)
        {
            var coat = new Color(0.36f, 0.24f, 0.15f);
            var trousers = new Color(0.22f, 0.19f, 0.17f);
            var leather = new Color(0.12f, 0.085f, 0.06f);
            var skin = new Color(0.58f, 0.39f, 0.27f);
            var cap = new Color(0.40f, 0.30f, 0.18f);
            var m = new IslandMesh { surf = IslandMesh.Organic };
            for (int s = -1; s <= 1; s += 2)
            {
                bool ahead = (s < 0) == leftAhead;
                Vector3 hip = new Vector3(s * 0.10f, 0.90f, 0.01f);
                Vector3 knee = ahead ? new Vector3(s * 0.12f, 0.50f, 0.27f) : new Vector3(s * 0.12f, 0.49f, -0.13f);
                Vector3 ankle = ahead ? new Vector3(s * 0.12f, 0.09f, 0.33f) : new Vector3(s * 0.13f, 0.11f, -0.37f);
                m.Frustum(hip, knee, 0.095f, 0.07f, 6, trousers, true, false);
                m.Frustum(knee, ankle, 0.07f, 0.055f, 6, trousers, false, false);
                Joint(knee, 0.074f, trousers);
                m.Box(ankle + new Vector3(0f, -0.04f, 0.045f), new Vector3(0.12f, 0.085f, 0.23f), leather);
                Joint(ankle, 0.062f, leather);
            }
            Vector3 waist = new Vector3(0f, 0.85f, 0f), chest = new Vector3(0f, 1.34f, 0.28f), neck = new Vector3(0f, 1.47f, 0.36f);
            m.Frustum(waist, chest, 0.155f, 0.205f, 8, coat);
            m.Frustum(chest, neck, 0.205f, 0.085f, 8, coat, false, false);
            Joint(waist, 0.15f, trousers);
            Arm(new Vector3(0.21f, 1.35f, 0.30f), new Vector3(0.30f, 1.12f, 0.31f), FigureHigh + new Vector3(0.05f, -0.01f, -0.02f));
            Arm(new Vector3(-0.21f, 1.35f, 0.30f), new Vector3(-0.28f, 1.07f, 0.37f), FigureLow + new Vector3(-0.05f, -0.01f, -0.02f));
            m.Frustum(new Vector3(0f, 1.65f, 0.445f), new Vector3(0f, 1.74f, 0.465f), 0.115f, 0.065f, 8, cap);
            m.Box(new Vector3(0f, 1.655f, 0.56f), new Vector3(0.13f, 0.018f, 0.075f), cap);          // the peak
            m.surf = IslandMesh.Smooth;
            m.Frustum(neck + new Vector3(0f, -0.03f, -0.02f), new Vector3(0f, 1.55f, 0.415f), 0.065f, 0.058f, 8, skin, false, false);
            m.Frustum(new Vector3(0f, 1.50f, 0.41f), new Vector3(0f, 1.585f, 0.43f), 0.062f, 0.102f, 8, skin, true, false);
            m.Frustum(new Vector3(0f, 1.585f, 0.43f), new Vector3(0f, 1.67f, 0.448f), 0.102f, 0.088f, 8, skin, false, true);
            return m.ToMesh(leftAhead ? "Isola: uomo che tira, sinistro avanti" : "Isola: uomo che tira, destro avanti");

            // a bead at a joint, so that two cones at an angle leave no slit between them
            void Joint(Vector3 at, float r, Color col)
            {
                m.Frustum(at + Vector3.down * r * 0.8f, at, r * 0.55f, r, 6, col, true, false);
                m.Frustum(at, at + Vector3.up * r * 0.8f, r, r * 0.55f, 6, col, false, true);
            }

            void Arm(Vector3 shoulder, Vector3 elbow, Vector3 hand)
            {
                Joint(shoulder, 0.08f, coat);
                m.Frustum(shoulder, elbow, 0.07f, 0.052f, 6, coat, false, false);
                m.Frustum(elbow, hand, 0.052f, 0.04f, 6, coat, false, false);
                Joint(elbow, 0.056f, coat);
                m.Box(hand, new Vector3(0.075f, 0.075f, 0.085f), skin);
            }
        }

        void SpawnMan(int k)
        {
            var h = new Hauler { k = k, stride = k * 0.37f % 1f, walked = k * 0.43f % 1f };
            var go = new GameObject("Uomo " + (k + 1));
            go.transform.SetParent(crew, false);
            h.root = go.transform;
            h.figure = new GameObject("Figura");
            h.figure.transform.SetParent(h.root, false);
            h.figure.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);          // (the root only turns about the vertical, so the offset stays vertical)
            h.shape = h.figure.AddComponent<MeshFilter>();
            h.shape.sharedMesh = strideMeshes[0];
            var fr = h.figure.AddComponent<MeshRenderer>();
            fr.sharedMaterial = crewMaterial;
            fr.shadowCastingMode = ShadowCastingMode.On;
            var rope = new GameObject("Corda").AddComponent<LineRenderer>();
            rope.transform.SetParent(h.root, false);
            rope.sharedMaterial = haulerRopeMaterial;
            rope.useWorldSpace = true;
            rope.positionCount = HaulerRopePoints;
            rope.widthMultiplier = 0.06f;
            rope.textureMode = LineTextureMode.Tile;
            rope.numCapVertices = 2;
            rope.generateLightingData = true;
            rope.shadowCastingMode = ShadowCastingMode.Off;
            rope.receiveShadows = false;
            rope.allowOcclusionWhenDynamic = false;
            h.rope = rope;
            // the first place of the man: the world is asked for every place round him, so that he starts clear of them
            DesertIsland.ManAt(k, path, out float x, out float z, true);
            h.pos = new Vector3(x, ManGround(x, z), z);
            h.last = h.pos;
            h.root.position = h.pos;
            haulers.Add(h);
            PlaceMan(h, 0f, true);
        }

        /// <summary>The height his feet stand at: the sand, or in a lake the water to his waist.</summary>
        static float ManGround(float x, float z)
        {
            float g = DesertWorld.Height(x, z);
            return DesertWorld.LakeAt(x, z, out var lake, out _) ? Mathf.Max(g, lake.Surface - 1.0f) : g;
        }

        void TickMen(float dt)
        {
            if (haulers.Count == 0) return;
            // one man at a time asks the world for the places round him, so that the line bends round a ruin well before a player sees it
            generateT -= dt;
            if (generateT <= 0f)
            {
                generateT = 0.3f;
                generateNext = (generateNext + 1) % haulers.Count;
                DesertIsland.ManAt(haulers[generateNext].k, path, out _, out _, true);
            }
            int bodiesMade = 0;
            for (int i = 0; i < haulers.Count; i++) PlaceMan(haulers[i], dt, false, ref bodiesMade);
        }

        void PlaceMan(Hauler h, float dt, bool first) { int made = 0; PlaceMan(h, dt, first, ref made); }

        void PlaceMan(Hauler h, float dt, bool first, ref int bodiesMade)
        {
            DesertIsland.ManAt(h.k, path, out float x, out float z);
            Vector3 p = h.pos;
            p.z = z;
            p.x = first || dt <= 0f ? x : Mathf.MoveTowards(p.x, x, 7f * dt);        // a place found late bends the line gently
            p.y = ManGround(p.x, p.z);
            if (!first && dt > 0f && h.placed)          // (a paused game keeps the pace it had)
            {
                Vector3 v = (p - h.last) / dt;
                if (v.magnitude > 25f) v = Vector3.zero;          // a jump of the island (a test, a return) is not a run
                v.y = 0f;
                h.vel = Vector3.Lerp(h.vel, v, 1f - Mathf.Exp(-6f * dt));
            }
            h.last = p;
            h.pos = p;
            h.placed = true;
            float sp = new Vector2(h.vel.x, h.vel.z).magnitude;
            bool moving = sp > 0.25f;
            Vector3 tie = position + CleatTie(h.k), roller = position + FairleadTop(h.k);
            // he faces away from his cleat (the way he pulls), turned a little towards where he goes when the line bends round a place
            float pull = Mathf.Atan2(p.x - tie.x, p.z - tie.z) * Mathf.Rad2Deg;
            float want = moving ? pull + Mathf.Clamp(Mathf.DeltaAngle(pull, Mathf.Atan2(h.vel.x, h.vel.z) * Mathf.Rad2Deg), -25f, 25f) : pull;
            h.yaw = first ? want : Mathf.LerpAngle(h.yaw, want, 1f - Mathf.Exp(-6f * dt));
            h.root.SetPositionAndRotation(p, Quaternion.Euler(0f, h.yaw, 0f));

            float near = NearestPlayerDistance(p);
            float stepLen = (0.60f + 0.16f * Mathf.Min(sp, 6f)) * 0.84f;          // the body's own step when it hauls
            if (moving && !first && dt > 0f && (h.walked += sp * dt) >= stepLen) { h.walked %= stepLen; ManStep(p, near); }

            // a body when a player is near, the rough figure otherwise
            bool wantBody = near < BodyDistance && !RoughOnly;
            bool fresh = false;
            if (wantBody && h.body == null && bodiesMade < 1)
            {
                bodiesMade++;
                h.body = SurvivorBody.Create(h.root, 3, 0, SurvivorBody.Ids[h.k % SurvivorBody.Ids.Length]);
                if (h.body != null)
                {
                    h.body.autoStep = false;          // posed here: the rope is drawn through its hands in the same frame
                    h.body.Stagger(h.k * 0.37f);          // not all on the same foot
                    fresh = true;
                }
            }
            bool showBody = wantBody && h.body != null;
            if (h.body != null && h.body.gameObject.activeSelf != showBody) h.body.gameObject.SetActive(showBody);
            if (h.figure != null && h.figure.activeSelf == showBody) h.figure.SetActive(!showBody);
            Vector3 behind, over, high, low;
            if (showBody)
            {
                var inp = SurvivorInput.Idle;
                inp.velocity = h.vel;
                inp.haul = 1f;          // standing still, he still holds the weight
                inp.pitch = 0.15f;
                h.body.input = inp;
                h.body.Step(fresh ? 0f : dt);          // (a new body takes the pose at once, not over the next second)
            }
            if (showBody && h.body.Hauling)
            {
                behind = h.body.HaulBehind; over = h.body.HaulOver; high = h.body.HaulHigh; low = h.body.HaulLow;
            }
            else
            {
                if (moving) h.stride = (h.stride + dt * sp / (2f * stepLen)) % 1f;
                var mesh = strideMeshes[!moving || h.stride < 0.5f ? 0 : 1];
                if (h.shape.sharedMesh != mesh) h.shape.sharedMesh = mesh;
                behind = h.root.TransformPoint(FigureBehind); over = h.root.TransformPoint(FigureOver);
                high = h.root.TransformPoint(FigureHigh); low = h.root.TransformPoint(FigureLow);
            }
            Vector3 tail = low + h.root.TransformDirection(new Vector3(-0.03f, -0.36f, 0.04f));

            // the rope: from the cleat, over the roller, a long slack curve down to the man, over his right shoulder, through his hands, and its end hanging
            haulerPts[0] = tie;
            haulerPts[1] = roller;
            // two hundred metres of rope hang in a belly, each man's a little differently, and it breathes slowly with the pull
            float len = Vector3.Distance(roller, behind), slack = Mathf.Min(len * 0.035f, 7.5f) * (0.78f + 0.44f * Mathf.Repeat(h.k * 0.618f, 1f) + 0.07f * Mathf.Sin(clock * 0.8f + h.k * 2.1f));
            for (int j = 0; j < HaulerCurve; j++)
            {
                // the points are closer together at the man's end, where one who stands on the sand sees the rope from near
                float s = (j + 1) / (float)HaulerCurve, t = 1f - Mathf.Pow(1f - s, 2.2f);
                haulerPts[2 + j] = Vector3.Lerp(roller, behind, t) + Vector3.down * (4f * t * (1f - t) * slack);
            }
            haulerPts[HaulerRopePoints - 4] = over;
            haulerPts[HaulerRopePoints - 3] = high;
            haulerPts[HaulerRopePoints - 2] = low;
            haulerPts[HaulerRopePoints - 1] = tail;
            h.rope.SetPositions(haulerPts);
            haulerWidth ??= new AnimationCurve();
            WidthByEye(h.rope, haulerPts, haulerKeys, haulerWidth, HaulerRopeFar);          // one width for the whole rope, taken at its middle, made a beam of its near end (the photographs of 2 December)
        }
    }
}
