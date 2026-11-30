using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The men who pull the island. Each walks ahead of it on the ground (<see cref="DesertIsland.ManAt"/>: his own line, round the places) with the rope tied to his belt; the rope goes
    /// up to his cleat on the edge of the island, over the roller of its post. They are only seen (they are far under the island, and nothing can hurt them or be blocked by them): a plain
    /// figure from far away, a true survivor's body (<see cref="SurvivorBody"/>, walking with the island's speed) when a player comes within <see cref="BodyDistance"/> metres.</summary>
    public sealed partial class DesertIslandBody
    {
        Transform crew;
        Material haulerMaterial;
        const float BodyDistance = 130f;
        const int HaulerRopePoints = 12;
        readonly Vector3[] haulerPts = new Vector3[HaulerRopePoints];

        sealed class Hauler
        {
            public int k;
            public Transform root;
            public GameObject figure;
            public SurvivorBody body;
            public LineRenderer rope;
            public Vector3 pos, last, vel;
            public float yaw = 180f, lean;
            public bool placed;
        }

        readonly List<Hauler> haulers = new List<Hauler>();
        float generateT;
        int generateNext;

        public int Haulers => haulers.Count;
        /// <summary>Where man k is (world); zero if he has not been hired.</summary>
        public Vector3 ManPosition(int k) => k >= 0 && k < haulers.Count ? haulers[k].pos : Vector3.zero;
        /// <summary>For the tests: man k has a body (a player came near) or only the plain figure.</summary>
        public bool ManHasBody(int k) => k >= 0 && k < haulers.Count && haulers[k].body != null && haulers[k].body.gameObject.activeSelf;

        void BuildCrew()
        {
            crew = new GameObject("Uomini dell'isola").transform;
            haulerMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Isola: uomini lontani" };
            haulerMaterial.SetColor("_BaseColor", new Color(0.19f, 0.14f, 0.11f));
            haulerMaterial.SetFloat("_Smoothness", 0.1f);
        }

        void SpawnMan(int k)
        {
            var h = new Hauler { k = k };
            var go = new GameObject("Uomo " + (k + 1));
            go.transform.SetParent(crew, false);
            h.root = go.transform;
            h.figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            h.figure.name = "Figura";
            var col = h.figure.GetComponent<Collider>();
            if (col != null) Destroy(col);
            h.figure.transform.SetParent(h.root, false);
            h.figure.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            h.figure.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            var fr = h.figure.GetComponent<MeshRenderer>();
            fr.sharedMaterial = haulerMaterial;
            fr.shadowCastingMode = ShadowCastingMode.Off;
            var rope = new GameObject("Corda").AddComponent<LineRenderer>();
            rope.transform.SetParent(h.root, false);
            rope.sharedMaterial = ropeMaterial;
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
            Vector3 v = Vector3.zero;
            if (!first && dt > 0f && h.placed)
            {
                v = (p - h.last) / dt;
                if (v.magnitude > 25f) v = Vector3.zero;          // a jump of the island (a test, a return) is not a run
                v.y = 0f;
            }
            h.vel = Vector3.Lerp(h.vel, v, dt > 0f ? 1f - Mathf.Exp(-6f * dt) : 1f);
            h.last = p;
            h.pos = p;
            h.placed = true;
            float sp = new Vector2(h.vel.x, h.vel.z).magnitude;
            if (sp > 0.25f) h.yaw = Mathf.LerpAngle(h.yaw, Mathf.Atan2(h.vel.x, h.vel.z) * Mathf.Rad2Deg, dt > 0f ? 1f - Mathf.Exp(-8f * dt) : 1f);
            h.lean = Mathf.MoveTowards(h.lean, sp > 0.25f ? 13f : 0f, 40f * dt);
            h.root.SetPositionAndRotation(p, Quaternion.Euler(h.lean, h.yaw, 0f));

            // a body when a player is near, the plain figure otherwise
            float near = NearestPlayerDistance(p);
            bool wantBody = near < BodyDistance;
            if (wantBody && h.body == null && bodiesMade < 1)
            {
                bodiesMade++;
                h.body = SurvivorBody.Create(h.root, 3, 0, (h.k & 1) == 0 ? "custode" : "reporter");
            }
            bool showBody = wantBody && h.body != null;
            if (h.body != null && h.body.gameObject.activeSelf != showBody) h.body.gameObject.SetActive(showBody);
            if (h.figure != null && h.figure.activeSelf == showBody) h.figure.SetActive(!showBody);
            if (showBody)
            {
                var inp = SurvivorInput.Idle;
                inp.velocity = h.vel;
                inp.sprint = sp > 4.6f;
                h.body.input = inp;
            }

            // the rope: from the cleat, over the roller, to his belt, a little slack in the middle
            Vector3 tie = position + CleatTie(h.k), roller = position + FairleadTop(h.k);
            Vector3 toIsland = new Vector3(tie.x - p.x, 0f, tie.z - p.z);
            toIsland = toIsland.sqrMagnitude > 1e-4f ? toIsland.normalized : Vector3.forward;
            Vector3 belt = p + Vector3.up * 1.05f + toIsland * 0.25f;
            haulerPts[0] = tie;
            haulerPts[1] = roller;
            float len = Vector3.Distance(roller, belt), slack = Mathf.Min(len * 0.012f, 2.4f);
            for (int j = 2; j < HaulerRopePoints; j++)
            {
                float t = (j - 1) / (float)(HaulerRopePoints - 2);
                haulerPts[j] = Vector3.Lerp(roller, belt, t) + Vector3.down * (4f * t * (1f - t) * slack);
            }
            h.rope.SetPositions(haulerPts);
            h.rope.widthMultiplier = Mathf.Clamp(NearestPlayerDistance(Vector3.Lerp(roller, belt, 0.5f)) * 0.0028f, 0.05f, 0.6f);
        }
    }
}
