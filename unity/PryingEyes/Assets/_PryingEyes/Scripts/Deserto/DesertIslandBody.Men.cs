using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The men who pull the island. Each walks ahead of it on the ground (<see cref="DesertIsland.ManAt"/>: his own line, round the places), bent into the rope that passes over his right
    /// shoulder and through his two hands; the rope goes up to his cleat on the edge of the island, over the roller of its post. They are only seen (they are far under the island, and nothing can hurt
    /// them or be blocked by them): a rough figure from far away, one of three true men (<see cref="SurvivorBody.CreateHauler"/>, hauling: <see cref="SurvivorInput.haul"/>) when a player comes
    /// within <see cref="BodyDistance"/> metres. What they do besides walking is in <see cref="DesertIslandBody"/>.Haulers.</summary>
    public sealed partial class DesertIslandBody
    {
        Transform crew;
        Material crewMaterial, haulerRopeMaterial;
        readonly Mesh[] strideMeshes = new Mesh[9];                   // for each of the three men: left leg ahead, right leg ahead, standing easy
        // the men's ropes are old hemp, dark with the sweat of their hands: lighter and a ruler's line against the sky, they looked drawn on the picture
        static readonly Color HaulerRope = new Color(0.30f, 0.24f, 0.17f);
        const float HaulerRopeFar = 0.72f;                            // finer than the climbing rope far away: nobody has to find them
        const float BodyDistance = 160f;
        const int HaulerCurve = 24;                                   // the points of the slack curve from the roller down to the man
        const int HaulerRopePoints = 2 + HaulerCurve + 4;             // the cleat, the roller, the curve, over the shoulder, the two hands, the loose end
        readonly Vector3[] haulerPts = new Vector3[HaulerRopePoints];
        readonly Keyframe[] haulerKeys = new Keyframe[HaulerRopePoints];
        AnimationCurve haulerWidth;

        // where the rope runs on the rough figure (its own frame): behind the right shoulder, over it, in the high hand, in the low hand
        static readonly Vector3 FigureBehind = new Vector3(0.14f, 1.63f, 0.19f), FigureOver = new Vector3(0.14f, 1.50f, 0.31f),
            FigureHigh = new Vector3(0.11f, 1.31f, 0.50f), FigureLow = new Vector3(-0.04f, 1.13f, 0.53f);
        // and on the figure that stands easy
        static readonly Vector3 EasyBehind = new Vector3(0.15f, 1.60f, -0.14f), EasyOver = new Vector3(0.15f, 1.55f, 0.02f),
            EasyHigh = new Vector3(0.18f, 1.40f, 0.15f), EasyLow = new Vector3(0.16f, 0.95f, 0.19f);

        sealed partial class Hauler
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
            for (int look = 0; look < 3; look++)
                for (int pose = 0; pose < 3; pose++) strideMeshes[look * 3 + pose] = HaulerFigure(look, pose);
        }

        void ClearCrew()
        {
            if (crewMaterial != null) Destroy(crewMaterial);
            if (haulerRopeMaterial != null) Destroy(haulerRopeMaterial);
            foreach (var m in strideMeshes) if (m != null) Destroy(m);
            ClearCarried();
        }

        /// <summary>The rough figure of one of the three men (<paramref name="look"/>, as <see cref="SurvivorBody.HaulerIds"/>) seen from far away: bent into the rope on his right shoulder,
        /// the left leg ahead (pose 0) or the right one (pose 1), both hands before his chest; or standing easy (pose 2).</summary>
        static Mesh HaulerFigure(int look, int pose)
        {
            // the old man in his pale tunic and indigo headcloth, the burly one in a leather jerkin with a red band, the young one in blue under a straw hat
            Color coat = look == 0 ? new Color(0.52f, 0.45f, 0.32f) : look == 1 ? new Color(0.27f, 0.18f, 0.11f) : new Color(0.38f, 0.27f, 0.17f);
            Color sleeve = look == 0 ? coat : look == 1 ? new Color(0.29f, 0.31f, 0.24f) : new Color(0.28f, 0.36f, 0.48f);
            Color trousers = look == 0 ? new Color(0.36f, 0.29f, 0.22f) : look == 1 ? new Color(0.19f, 0.21f, 0.25f) : new Color(0.54f, 0.44f, 0.28f);
            Color head = look == 0 ? new Color(0.17f, 0.24f, 0.37f) : look == 1 ? new Color(0.42f, 0.14f, 0.11f) : new Color(0.72f, 0.60f, 0.33f);
            var leather = new Color(0.20f, 0.12f, 0.07f);
            var sash = look == 0 ? new Color(0.46f, 0.23f, 0.18f) : look == 1 ? new Color(0.27f, 0.32f, 0.24f) : new Color(0.29f, 0.35f, 0.40f);
            var skin = new Color(0.52f, 0.35f, 0.25f);
            bool easy = pose == 2;
            var m = new IslandMesh { surf = IslandMesh.Organic };
            for (int s = -1; s <= 1; s += 2)
            {
                bool ahead = (s < 0) == (pose == 0);
                Vector3 hip = new Vector3(s * 0.10f, 0.90f, 0.01f);
                Vector3 knee = easy ? new Vector3(s * 0.12f, 0.49f, 0.04f) : ahead ? new Vector3(s * 0.12f, 0.50f, 0.27f) : new Vector3(s * 0.12f, 0.49f, -0.13f);
                Vector3 ankle = easy ? new Vector3(s * 0.13f, 0.09f, s * 0.06f) : ahead ? new Vector3(s * 0.12f, 0.09f, 0.33f) : new Vector3(s * 0.13f, 0.11f, -0.37f);
                m.Frustum(hip, knee, 0.095f, 0.07f, 6, trousers, true, false);
                m.Frustum(knee, ankle, 0.07f, 0.055f, 6, Shade(look == 2 ? head : coat, look == 2 ? 0.62f : 0.9f), false, false);          // the cloth wound round his shins
                Joint(knee, 0.074f, trousers);
                m.Box(ankle + new Vector3(0f, -0.04f, 0.045f), new Vector3(0.12f, 0.085f, 0.23f), leather);
                Joint(ankle, 0.062f, leather);
            }
            Vector3 waist = new Vector3(0f, 0.88f, 0f), chest = easy ? new Vector3(0f, 1.40f, 0.03f) : new Vector3(0f, 1.34f, 0.28f),
                neck = easy ? new Vector3(0f, 1.54f, 0.04f) : new Vector3(0f, 1.47f, 0.36f);
            m.Frustum(waist, chest, 0.150f, 0.200f, 8, coat);
            m.Frustum(chest, neck, 0.200f, 0.080f, 8, coat, false, false);
            Joint(waist, 0.155f, sash);
            if (look == 0) m.Frustum(new Vector3(0f, 0.58f, 0.0f), waist, 0.20f, 0.15f, 8, coat, false, false);          // the long tunic
            if (look == 2) m.Box(Vector3.Lerp(waist, chest, 0.35f) + new Vector3(0f, 0.02f, -0.21f), new Vector3(0.38f, 0.12f, 0.12f), new Color(0.36f, 0.40f, 0.30f));          // the bedroll
            if (easy)
            {
                Arm(new Vector3(0.21f, 1.41f, 0.04f), new Vector3(0.30f, 1.16f, 0.00f), EasyHigh + new Vector3(0.05f, -0.01f, -0.02f));
                Arm(new Vector3(-0.21f, 1.41f, 0.04f), new Vector3(-0.27f, 1.12f, 0.03f), new Vector3(-0.27f, 0.84f, 0.08f));
            }
            else
            {
                Arm(new Vector3(0.21f, 1.35f, 0.30f), new Vector3(0.30f, 1.12f, 0.31f), FigureHigh + new Vector3(0.05f, -0.01f, -0.02f));
                Arm(new Vector3(-0.21f, 1.35f, 0.30f), new Vector3(-0.28f, 1.07f, 0.37f), FigureLow + new Vector3(-0.05f, -0.01f, -0.02f));
            }
            Vector3 up = new Vector3(0f, 0.095f, easy ? 0f : 0.025f), mid = neck + up + new Vector3(0f, 0.02f, easy ? 0.01f : 0.05f), crown = mid + up;
            m.surf = IslandMesh.Smooth;
            m.Frustum(neck + new Vector3(0f, -0.03f, -0.01f), mid - up * 0.4f, 0.062f, 0.056f, 8, skin, false, false);
            m.Frustum(mid - up * 0.85f, mid, 0.060f, 0.100f, 8, skin, true, false);
            m.Frustum(mid, mid + up * 0.8f, 0.100f, 0.086f, 8, skin, false, true);
            m.surf = IslandMesh.Organic;
            if (look == 2)
            {
                m.Frustum(crown - up * 0.28f, crown - up * 0.12f, 0.215f, 0.195f, 10, head, true, true);          // the brim of the straw hat
                m.Frustum(crown - up * 0.14f, crown + up * 0.42f, 0.108f, 0.070f, 10, head, false, true);
            }
            else
            {
                m.Frustum(crown - up * 0.38f, crown + up * 0.10f, 0.108f, look == 0 ? 0.110f : 0.092f, 10, head, true, false);
                m.Frustum(crown + up * 0.10f, crown + up * (look == 0 ? 0.50f : 0.28f), look == 0 ? 0.110f : 0.092f, 0.050f, 10, head, false, true);
                if (look == 0) m.Frustum(mid - up * 1.1f - Vector3.forward * 0.07f, crown - up * 0.3f - Vector3.forward * 0.05f, 0.085f, 0.075f, 8, head);          // its flap over the neck
            }
            return m.ToMesh($"Isola: uomo {SurvivorBody.HaulerIds[look]}, posa {pose}");

            static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

            // a bead at a joint, so that two cones at an angle leave no slit between them
            void Joint(Vector3 at, float r, Color col)
            {
                m.Frustum(at + Vector3.down * r * 0.8f, at, r * 0.55f, r, 6, col, true, false);
                m.Frustum(at, at + Vector3.up * r * 0.8f, r, r * 0.55f, 6, col, false, true);
            }

            void Arm(Vector3 shoulder, Vector3 elbow, Vector3 hand)
            {
                Joint(shoulder, 0.078f, sleeve);
                m.Frustum(shoulder, elbow, 0.068f, 0.050f, 6, sleeve, false, false);
                m.Frustum(elbow, hand, 0.050f, 0.036f, 6, look == 1 ? skin : sleeve, false, false);
                Joint(elbow, 0.054f, sleeve);
                m.Box(hand, new Vector3(0.075f, 0.075f, 0.085f), leather);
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
            InitMind(h);
            h.shape.sharedMesh = strideMeshes[h.look * 3];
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
            ListenForTheCall();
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
            Vector3 tie = position + CleatTie(h.k), roller = position + FairleadTop(h.k);
            float toRun = RunIn(h, dt);          // a man just hired is still running out to his post, from the island's side of it
            if (toRun > 0f)
            {
                Vector3 back = new Vector3(tie.x - x, 0f, tie.z - z).normalized;
                x += back.x * toRun;
                z += back.z * toRun;
            }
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
            // he faces away from his cleat (the way he pulls), turned a little towards where he goes when the line bends round a place
            float pull = Mathf.Atan2(p.x - tie.x, p.z - tie.z) * Mathf.Rad2Deg;
            float want = moving ? pull + Mathf.Clamp(Mathf.DeltaAngle(pull, Mathf.Atan2(h.vel.x, h.vel.z) * Mathf.Rad2Deg), -25f, 25f) : pull;
            h.yaw = first ? want : Mathf.LerpAngle(h.yaw, want, 1f - Mathf.Exp(-6f * dt));
            h.root.SetPositionAndRotation(p, Quaternion.Euler(0f, h.yaw, 0f));

            float near = NearestPlayerDistance(p);
            float stepLen = (0.60f + 0.16f * Mathf.Min(sp, 6f)) * 0.84f;          // the body's own step when it hauls
            if (moving && !first && dt > 0f && (h.walked += sp * dt) >= stepLen) { h.walked %= stepLen; ManStep(p, near); }
            MindMan(h, dt, near);

            // a body when a player is near, the rough figure otherwise
            bool wantBody = near < BodyDistance && !RoughOnly;
            bool fresh = false;
            if (wantBody && h.body == null && bodiesMade < 1)
            {
                bodiesMade++;
                h.body = SurvivorBody.CreateHauler(h.root, SurvivorBody.HaulerIds[h.look], 0) ?? SurvivorBody.Create(h.root, 3, 0, SurvivorBody.Ids[h.k % SurvivorBody.Ids.Length]);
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
                h.body.input = HaulerInput(h);
                h.body.Step(fresh ? 0f : dt);          // (a new body takes the pose at once, not over the next second)
            }
            if (showBody && h.body.Hauling)
            {
                behind = h.body.HaulBehind; over = h.body.HaulOver; high = h.body.HaulHigh; low = h.body.HaulLow;
            }
            else if (showBody)
            {
                // running out to his post: the end of the rope in his right hand
                Vector3 hand = h.body.RightHand.position;
                behind = hand - h.root.forward * 0.18f + Vector3.up * 0.05f; over = hand; high = hand; low = hand + Vector3.down * 0.06f;
            }
            else
            {
                if (moving) h.stride = (h.stride + dt * sp / (2f * stepLen)) % 1f;
                bool standing = h.ease > 0.5f;
                var mesh = strideMeshes[h.look * 3 + (standing ? 2 : !moving || h.stride < 0.5f ? 0 : 1)];
                if (h.shape.sharedMesh != mesh) h.shape.sharedMesh = mesh;
                behind = h.root.TransformPoint(standing ? EasyBehind : FigureBehind); over = h.root.TransformPoint(standing ? EasyOver : FigureOver);
                high = h.root.TransformPoint(standing ? EasyHigh : FigureHigh); low = h.root.TransformPoint(standing ? EasyLow : FigureLow);
            }
            Vector3 tail = low + h.root.TransformDirection(new Vector3(-0.03f, -0.36f, 0.04f));
            RopeBeside(h.root, h.sit, ref behind, ref over, ref high, ref low, ref tail);
            Carry(h, showBody, near);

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
            SlackOnSand(haulerPts, 2, HaulerCurve, behind, h.ease);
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
