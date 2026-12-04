using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>What the men of the island do besides walking (<see cref="DesertIslandBody"/>.Men moves them and draws their ropes). They heave together on the call; while the island is braked
    /// they let the rope slack on the sand, stand easy, wipe their brows, drink, look up at the island, some sit down; a player who comes near is looked at and waved to; a man just hired
    /// runs out to his post; at night each carries a lit lantern at his belt. Only to be seen: nothing here moves the island.</summary>
    public sealed partial class DesertIslandBody
    {
        /// <summary>A man just hired starts this far behind his post, on the island's side of it, and runs out to it (m).</summary>
        public const float ArriveRun = 34f;
        /// <summary>Which of the three men (<see cref="SurvivorBody.HaulerIds"/>) each of the twelve is.</summary>
        static readonly int[] HaulerLooks = { 1, 2, 0, 2, 1, 0, 2, 0, 1, 0, 1, 2 };

        sealed partial class Hauler
        {
            public System.Random rng;
            public int look;
            public float lag;                                            // how late he takes up the call
            public float ease, sit, stillT, settle, sitAfter;            // the rope let slack and sat down (0..1), how long he has stood, when he lets go and when he sits
            public bool sitter, wasStill;
            public int stops;                                            // how many times he has come to a stand
            public HaulGesture gesture;
            public float gestureShare, gestureLength, nextGesture, waveRest;
            public float gazeT, gazeWeight;                              // what he looks at while he has nothing to do, or a glance while he hauls
            public Vector3 gaze;
            public float arrive;                                         // metres still to run to his post
            public Transform lantern, flask;
            public Light flame;

            public float Range(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        }

        int callsHeard;
        float callHeardAt = -99f;
        Mesh lanternMesh, flaskMesh;

        /// <summary>For the tests: how far man k has let the rope slack (0..1), how far he is sat, what he is doing with his hand and how far he still has to run to his post.</summary>
        public float ManEase(int k) => k >= 0 && k < haulers.Count ? haulers[k].ease : 0f;
        public float ManSit(int k) => k >= 0 && k < haulers.Count ? haulers[k].sit : 0f;
        public HaulGesture ManGesture(int k) => k >= 0 && k < haulers.Count ? haulers[k].gesture : HaulGesture.None;
        public float ManToRun(int k) => k >= 0 && k < haulers.Count ? haulers[k].arrive : 0f;
        public int ManLook(int k) => k >= 0 && k < haulers.Count ? haulers[k].look : -1;
        /// <summary>For the tests: how many lanterns of the men are lit.</summary>
        public int ManLanternsLit { get { int n = 0; foreach (var h in haulers) if (h.lantern != null && h.lantern.gameObject.activeSelf) n++; return n; } }
        /// <summary>For the tests: how many waves to a player have been started.</summary>
        public int ManWaves { get; private set; }

        void InitMind(Hauler h)
        {
            h.look = HaulerLooks[h.k % HaulerLooks.Length];
            h.rng = new System.Random(h.k * 977 + 41);
            h.lag = h.Range(0f, 0.14f);
        }

        /// <summary>The man just assoldato runs out to his post instead of standing there from one frame to the next.</summary>
        void StartArrival(int k)
        {
            if (k < 0 || k >= haulers.Count) return;
            haulers[k].arrive = ArriveRun;
            PlaceMan(haulers[k], 0f, true);
        }

        void ListenForTheCall()
        {
            if (Calls == callsHeard) return;
            callsHeard = Calls;
            callHeardAt = Time.time;
        }

        /// <summary>The crew's heave 't' seconds after the call (SoundGen.HaulCall, "hooo ... HUP"): he gathers himself on the first (down to -1), throws his weight on the rope on the second
        /// (+1) and comes back.</summary>
        public static float HeaveAt(float t)
        {
            if (t <= 0f || t >= 1.55f) return 0f;
            if (t < 0.48f) return -Mathf.SmoothStep(0f, 1f, t / 0.36f);
            if (t < 0.66f) return Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.48f) / 0.18f));
            if (t < 0.92f) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (t - 0.92f) / 0.63f);
        }

        /// <summary>The run of a man just hired: how far he is still behind his post after this frame.</summary>
        static float RunIn(Hauler h, float dt)
        {
            if (h.arrive > 0f && dt > 0f) h.arrive = Mathf.Max(0f, h.arrive - Mathf.Lerp(1.4f, 5.2f, h.arrive / 9f) * dt);
            return h.arrive;
        }

        /// <summary>What he is up to: letting the rope slack and sitting when the island stands braked, a gesture now and then, where he looks.</summary>
        void MindMan(Hauler h, float dt, float near)
        {
            if (dt <= 0f) return;
            float speed = new Vector2(h.vel.x, h.vel.z).magnitude;
            bool still = halted && speed < 0.2f && h.arrive <= 0f;
            if (still && !h.wasStill)
            {
                h.stillT = 0f;
                h.settle = h.Range(0.6f, 2.6f);
                h.sitter = (h.k + h.stops++) % 5 < 2;          // two men in five sit down, others at the next stop
                h.sitAfter = h.Range(7f, 18f);
                h.nextGesture = h.Range(2f, 7f);
            }
            h.wasStill = still;
            h.stillT = still ? h.stillT + dt : 0f;
            bool easy = still && h.stillT > h.settle;
            float sitGoal = easy && h.sitter && h.stillT > h.sitAfter ? 1f : 0f;
            h.sit = Mathf.MoveTowards(h.sit, sitGoal, dt * (sitGoal > h.sit ? 0.75f : 1.1f));
            h.ease = Mathf.MoveTowards(h.ease, easy || h.sit > 0.15f ? 1f : 0f, dt * (easy ? 0.8f : 1.5f));          // he stands up before he takes the rope up again

            if (h.gesture != HaulGesture.None && ((h.gestureShare += dt / h.gestureLength) >= 1f || !still)) h.gesture = HaulGesture.None;
            h.waveRest -= dt;
            if (h.gesture == HaulGesture.None && h.ease > 0.9f)
            {
                if (near < 9f && h.waveRest <= 0f && h.sit < 0.1f) { Gesture(h, HaulGesture.Wave, 2.3f); h.waveRest = h.Range(25f, 45f); ManWaves++; }
                else if ((h.nextGesture -= dt) <= 0f)
                {
                    double roll = h.rng.NextDouble();
                    if (roll < 0.40) Gesture(h, HaulGesture.Wipe, 2.4f);
                    else if (roll < 0.74) Gesture(h, HaulGesture.Drink, 4.0f);
                    h.nextGesture = h.Range(5f, 13f);
                }
            }

            // where he looks: at a player near him (a glance while he hauls, openly at rest), at rest now at the island over him, now along the sand
            h.gazeT -= dt;
            Vector3 eye = default;
            bool beside = near < 14f && TryNearestEye(h.pos + Vector3.up * 1.6f, out eye);
            if (beside && (h.ease > 0.6f || h.gazeWeight > 0f))
            {
                h.gaze = eye;
                if (h.ease > 0.6f) h.gazeWeight = 1f;
                else if (h.gazeT <= 0f) { h.gazeWeight = 0f; h.gazeT = h.Range(3f, 7f); }
            }
            else if (h.gazeT <= 0f)
            {
                if (beside) { h.gaze = eye; h.gazeWeight = 0.8f; h.gazeT = h.Range(1.1f, 2.0f); }
                else if (h.ease > 0.6f)
                {
                    if (h.rng.NextDouble() < 0.35) { h.gaze = position + FairleadTop(h.k); h.gazeWeight = 0.9f; h.gazeT = h.Range(2f, 3.5f); }
                    else
                    {
                        h.gaze = h.pos + Quaternion.Euler(0f, h.yaw + h.Range(-70f, 70f), 0f) * new Vector3(0f, h.Range(0.4f, 2.2f), 8f);
                        h.gazeWeight = 0.75f; h.gazeT = h.Range(2.5f, 6f);
                    }
                }
                else { h.gazeWeight = 0f; h.gazeT = h.Range(0.5f, 2f); }
            }
            else if (!beside && h.ease < 0.6f) h.gazeWeight = 0f;
        }

        static void Gesture(Hauler h, HaulGesture g, float seconds) { h.gesture = g; h.gestureShare = 0f; h.gestureLength = seconds; }

        static bool TryNearestEye(Vector3 from, out Vector3 eye)
        {
            eye = default;
            float best = float.MaxValue;
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++)
            {
                if (!ps[i].alive) continue;
                Vector3 e = ps[i].cam != null ? ps[i].cam.position : ps[i].transform.position + Vector3.up * 1.6f;
                float d = (e - from).sqrMagnitude;
                if (d < best) { best = d; eye = e; }
            }
            return best < float.MaxValue;
        }

        /// <summary>What his body is told at this frame.</summary>
        SurvivorInput HaulerInput(Hauler h)
        {
            var inp = SurvivorInput.Idle;
            inp.velocity = h.vel;
            bool running = h.arrive > 1.2f;
            inp.haul = running ? 0f : 1f;          // standing still, he still holds the weight
            inp.sprint = running;
            inp.pitch = running ? 0f : 0.15f;
            float speed = new Vector2(h.vel.x, h.vel.z).magnitude;
            inp.haulTug = speed > 0.25f ? HeaveAt(Time.time - callHeardAt - h.lag) : 0f;
            inp.haulEase = h.ease;
            inp.haulSit = h.sit;
            inp.haulGesture = h.gesture;
            inp.haulGestureT = h.gestureShare;
            inp.lookAt = h.gaze;
            inp.lookWeight = h.gazeWeight;
            return inp;
        }

        const float SlackLie = 9f, SlackRise = 80f;          // metres behind him: so far a slack rope lies on the sand, and by here it is back on the line it hangs on
        /// <summary>Where the points of a slack rope are over its bend, in metres behind him: close together, or they show as corners from far off (a bend looked at from along the rope seems far
        /// sharper than it is).</summary>
        static readonly float[] SlackBend = { SlackRise, 74f, 68f, 62f, 56f, 50.5f, 45f, 40f, 35f, 30.5f, 26f, 22f, 18f, 14.5f, 11.5f, SlackLie, 6f, 3f, 0f };
        static readonly Vector3[] slackFrom = new Vector3[HaulerCurve + 1];

        /// <summary>A rope let slack lies on the sand for its last metres and rises from there, in an even curve, to the line on which it hangs from the island. 'pts[first - 1]' is the roller,
        /// the 'count' points from 'first' on are the rope as it hangs, the last of them behind the man.</summary>
        static void SlackOnSand(Vector3[] pts, int first, int count, Vector3 behind, float ease)
        {
            if (ease <= 0f) return;
            // the rope as it hangs is kept aside: its points slide along it to where it is going to bend, and go down from there
            System.Array.Copy(pts, first - 1, slackFrom, 0, count + 1);
            float length = BackOf(slackFrom[0], behind);
            int straight = count - SlackBend.Length, at = 0;
            for (int j = 0; j < count; j++)
            {
                float goal = j < straight ? Mathf.Lerp(length, SlackRise, (j + 1f) / (straight + 1f)) : SlackBend[j - straight];
                float d = Mathf.Lerp(BackOf(slackFrom[j + 1], behind), Mathf.Min(goal, length), ease);
                while (at < count - 1 && BackOf(slackFrom[at + 1], behind) > d) at++;
                float a = BackOf(slackFrom[at], behind), b = BackOf(slackFrom[at + 1], behind);
                Vector3 p = Vector3.Lerp(slackFrom[at], slackFrom[at + 1], a - b > 1e-4f ? (a - d) / (a - b) : 1f);
                if (d < SlackRise)
                {
                    float sand = ManGround(p.x, p.z) + 0.035f;
                    float low = Mathf.Min(p.y, Mathf.Lerp(sand, p.y, RiseAt((d - SlackLie) / (SlackRise - SlackLie))));
                    p.y = Mathf.Lerp(p.y, low, ease);
                }
                pts[first + j] = p;
            }
        }

        static float BackOf(Vector3 p, Vector3 behind) => new Vector2(p.x - behind.x, p.z - behind.z).magnitude;

        /// <summary>How much of its height a slack rope has back, 'u' of the way from where it leaves the sand to where it is on its line again: it comes up early, and meets the line without a
        /// corner (flat at both ends, and no bend at all at the upper one).</summary>
        static float RiseAt(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (6f - 8f * u + 3f * u * u);
        }

        /// <summary>Sat down, he has let the rope fall beside him: from where it comes down it runs along the sand past his right side to its end.</summary>
        static void RopeBeside(Transform root, float sit, ref Vector3 behind, ref Vector3 over, ref Vector3 high, ref Vector3 low, ref Vector3 tail)
        {
            if (sit <= 0f) return;
            behind = Vector3.Lerp(behind, Sand(0.42f, -0.85f, 0.05f), sit);
            over = Vector3.Lerp(over, Sand(0.50f, -0.40f, 0.035f), sit);
            high = Vector3.Lerp(high, Sand(0.55f, 0.02f, 0.035f), sit);
            low = Vector3.Lerp(low, Sand(0.52f, 0.40f, 0.035f), sit);
            tail = Vector3.Lerp(tail, Sand(0.66f, 0.66f, 0.03f), sit);

            Vector3 Sand(float x, float z, float up)
            {
                Vector3 w = root.TransformPoint(new Vector3(x, 0f, z));
                w.y = ManGround(w.x, w.z) + up;
                return w;
            }
        }

        // ------------------------------------------------------------------ what they carry
        /// <summary>The lantern at the back of the left hip, lit when it is dark (so that from the island the men are a string of lights), and the water skin in the hand while he drinks.</summary>
        void Carry(Hauler h, bool showBody, float near)
        {
            var sky = DesertSky.I;
            bool dark = sky != null && sky.Night > 0.28f;
            if (dark && h.lantern == null) h.lantern = MakeLantern(h);
            if (h.lantern != null)
            {
                if (h.lantern.gameObject.activeSelf != dark) h.lantern.gameObject.SetActive(dark);
                if (dark)
                {
                    bool body = showBody && h.body != null;
                    Vector3 hip = body ? h.body.Hips.position + h.root.rotation * new Vector3(-0.22f, -0.25f, -0.15f) : h.root.TransformPoint(new Vector3(-0.22f, 0.66f, -0.12f));
                    Vector3 down = h.root.TransformPoint(new Vector3(-0.50f, 0f, 0.05f));
                    down.y = ManGround(down.x, down.z);
                    h.lantern.position = Vector3.Lerp(hip, down, h.sit);          // set down beside him when he sits
                    float swing = new Vector2(h.vel.x, h.vel.z).magnitude > 0.25f ? Mathf.Sin(Time.time * 4.1f + h.k * 1.7f) * 7f : 0f;
                    h.lantern.rotation = h.root.rotation * Quaternion.Euler(swing * (1f - h.sit), 0f, 0f);
                    float eyes = NearestEyeDistance(h.lantern.position);
                    h.lantern.localScale = Vector3.one * Mathf.Clamp(eyes / 55f, 1f, 3.4f);          // far away it is drawn larger, or a flame of ten centimetres is nothing
                    bool lamp = eyes < 40f;
                    if (h.flame.enabled != lamp) h.flame.enabled = lamp;
                }
            }
            bool drinks = showBody && h.body != null && h.gesture == HaulGesture.Drink && h.gestureShare > 0.16f && h.gestureShare < 0.84f && near < 60f;
            if (drinks && h.flask == null) h.flask = MakeFlask(h);
            if (h.flask != null)
            {
                if (h.flask.gameObject.activeSelf != drinks) h.flask.gameObject.SetActive(drinks);
                if (drinks)
                {
                    Vector3 mouth = h.body.Eye.position - Vector3.up * 0.075f + h.root.forward * 0.015f, hand = h.body.LeftHand.position;
                    Vector3 along = (mouth - hand).normalized;
                    h.flask.SetPositionAndRotation(mouth - along * 0.17f, Quaternion.FromToRotation(Vector3.up, along));
                }
            }
        }

        Transform MakeLantern(Hauler h)
        {
            if (lanternMesh == null)
            {
                var m = new IslandMesh { surf = IslandMesh.Smooth };
                m.Lantern(new Vector3(0f, -0.16f, 0f), 0.105f, 0.145f, Iron, Lamp);
                m.Box(new Vector3(0f, 0.008f, 0f), new Vector3(0.014f, 0.028f, 0.045f), Iron);          // the hook it hangs by
                lanternMesh = m.ToMesh("Isola: lanterna di un uomo");
            }
            var t = Thing(h, "Lanterna", lanternMesh);
            var lg = new GameObject("Fiamma");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, -0.09f, -0.12f);
            h.flame = lg.AddComponent<Light>();
            h.flame.type = LightType.Point; h.flame.range = 6.5f; h.flame.intensity = 2.6f; h.flame.color = new Color(1f, 0.66f, 0.32f); h.flame.shadows = LightShadows.None; h.flame.enabled = false;
            Stealth.SetLightLayers(h.flame, 3u);
            return t;
        }

        Transform MakeFlask(Hauler h)
        {
            if (flaskMesh == null)
            {
                var skin = new Color(0.30f, 0.19f, 0.11f);
                var m = new IslandMesh { surf = IslandMesh.Organic };
                m.Frustum(new Vector3(0f, -0.085f, 0f), new Vector3(0f, -0.035f, 0f), 0.030f, 0.055f, 10, skin, true, false);
                m.Frustum(new Vector3(0f, -0.035f, 0f), new Vector3(0f, 0.045f, 0f), 0.055f, 0.026f, 10, skin, false, false);
                m.Frustum(new Vector3(0f, 0.045f, 0f), new Vector3(0f, 0.100f, 0f), 0.016f, 0.012f, 8, skin, false, true);
                flaskMesh = m.ToMesh("Isola: otre alla bocca");
            }
            return Thing(h, "Otre", flaskMesh);
        }

        Transform Thing(Hauler h, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(h.root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = crewMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        void ClearCarried()
        {
            if (lanternMesh != null) Destroy(lanternMesh);
            if (flaskMesh != null) Destroy(flaskMesh);
        }
    }
}
