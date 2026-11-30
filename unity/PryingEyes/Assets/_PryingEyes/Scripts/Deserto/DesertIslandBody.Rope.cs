using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>The climbing rope: it hangs from the pulley at the end of the jetty and always reaches the ground, whatever the ground is under it (the island flies over dunes, lakes and
    /// pits: the rope is let out or taken in so that its end hangs a hand's breadth over the sand, or the water). It sways a little and trails behind when the island goes. The same function
    /// (<see cref="DesertIsland.RopeSway"/>) draws it and holds the climber, so that the hands never leave it.</summary>
    public sealed partial class DesertIslandBody
    {
        LineRenderer ropeLine;
        Material ropeMaterial;
        Transform ropeFootT;
        float ropeLength = 210f;
        const int RopePoints = 30;
        readonly Vector3[] ropePts = new Vector3[RopePoints];

        /// <summary>The distance of the hands over the feet of someone who hangs from the rope (m).</summary>
        public const float HandsAboveFeet = 1.85f;

        public float RopeLength => ropeLength;
        public Vector3 RopeTop => position + new Vector3(DesertIsland.RopeX, DesertIsland.RopeTopHeight, DesertIsland.RopeZ);

        /// <summary>The point of the rope 'depth' metres under the pulley (world).</summary>
        public Vector3 RopePointAt(float depth)
        {
            float d = Mathf.Clamp(depth, 0f, ropeLength);
            DesertIsland.RopeSway(ropeLength > 0.1f ? d / ropeLength : 0f, clock, speed, out float dx, out float dz);
            Vector3 top = RopeTop;
            return new Vector3(top.x + dx, top.y - d, top.z + dz);
        }

        public Vector3 RopeFoot => RopePointAt(ropeLength);

        /// <summary>How deep the hands can go: with the feet on the ground the hands are <see cref="HandsAboveFeet"/> over it, and the end of the rope is a little over the sand.</summary>
        public float RopeLowestHands => Mathf.Max(0.6f, ropeLength - (HandsAboveFeet - 0.12f));
        /// <summary>The depth at which the feet of the climber are level with the deck of the jetty.</summary>
        public static float RopeDeckHands => DesertIsland.RopeTopHeight - HandsAboveFeet - DesertIsland.DeckY;

        /// <summary>The point of the rope nearest to a world point, and how far down it is.</summary>
        public Vector3 NearestRope(Vector3 p, out float depth)
        {
            depth = Mathf.Clamp(RopeTop.y - p.y, 0.6f, Mathf.Max(0.6f, ropeLength - 0.2f));
            return RopePointAt(depth);
        }

        void BuildRope()
        {
            // a line is lit by nothing that suits a rope (against the sun it comes out black): IslandRope.shader gives it a colour of its own and the desert's fog
            var ropeShader = Shader.Find("PryingEyes/IslandRope");
            if (ropeShader != null)
            {
                ropeMaterial = new Material(ropeShader) { name = "Isola: corda" };
                ropeMaterial.SetColor("_Color", new Color(0.46f, 0.38f, 0.27f));
            }
            else
            {
                ropeMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Isola: corda" };
                ropeMaterial.SetColor("_BaseColor", new Color(0.55f, 0.43f, 0.28f));
                ropeMaterial.SetFloat("_Smoothness", 0.08f);
            }
            var go = new GameObject("Corda");
            go.transform.SetParent(transform, false);
            ropeLine = go.AddComponent<LineRenderer>();
            ropeLine.sharedMaterial = ropeMaterial;
            ropeLine.useWorldSpace = true;
            ropeLine.positionCount = RopePoints;
            ropeLine.widthMultiplier = 0.08f;
            ropeLine.numCapVertices = 2;
            ropeLine.numCornerVertices = 2;
            ropeLine.generateLightingData = true;
            ropeLine.shadowCastingMode = ShadowCastingMode.Off;
            ropeLine.receiveShadows = false;
            ropeLine.allowOcclusionWhenDynamic = false;          // a line this long has bounds that would hide it too soon
            ropeLength = DesertIsland.RopeLength(DesertIsland.RopeGround(position.x + DesertIsland.RopeX, position.z + DesertIsland.RopeZ));

            // the weight and the lantern at the lower end: what one looks for from the ground, at night too
            var m = new IslandMesh { surf = IslandMesh.Smooth };
            m.Frustum(new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.06f, 0.15f, 10, new Color(0.16f, 0.16f, 0.17f));
            m.emit = 0.46f;
            m.Box(new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.28f, 0.24f), new Color(1f, 0.74f, 0.32f));
            m.emit = 0f;
            var foot = new GameObject("Capo della corda");
            foot.transform.SetParent(transform, false);
            ropeFootT = foot.transform;
            var visual = new GameObject("Peso e lanterna");
            visual.transform.SetParent(ropeFootT, false);
            visual.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            visual.AddComponent<MeshFilter>().sharedMesh = m.ToMesh("Isola: capo della corda");
            var r = visual.AddComponent<MeshRenderer>();
            r.sharedMaterial = propMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            DrawRope();
        }

        void TickRope(float dt)
        {
            if (ropeLine == null) return;
            // the rope is let out or taken in as the ground changes under it: a dune does not make the end jump
            float g = DesertIsland.RopeGround(position.x + DesertIsland.RopeX, position.z + DesertIsland.RopeZ);
            ropeLength = Mathf.MoveTowards(ropeLength, DesertIsland.RopeLength(g), 18f * dt);
            DrawRope();
        }

        void DrawRope()
        {
            for (int i = 0; i < RopePoints; i++) ropePts[i] = RopePointAt(ropeLength * i / (RopePoints - 1));
            ropeLine.SetPositions(ropePts);
            // a rope as thin as a finger would be no more than a hair from far away: it is as wide as the eye can still make out
            float near = NearestPlayerDistance(ropePts[RopePoints - 1]);
            ropeLine.widthMultiplier = Mathf.Clamp(near * 0.0032f, 0.07f, 1.1f);
            if (ropeFootT != null) ropeFootT.position = ropePts[RopePoints - 1];
        }

        /// <summary>How far the nearest player is from a world point (m); a huge number if there is none.</summary>
        public static float NearestPlayerDistance(Vector3 p)
        {
            float best = float.MaxValue;
            var seats = Seats.All;
            for (int i = 0; i < seats.Count; i++)
            {
                var pl = seats[i].player;
                if (pl != null) best = Mathf.Min(best, Vector3.Distance(pl.transform.position, p));
            }
            if (seats.Count == 0 && GameManager.I != null && GameManager.I.player != null) best = Vector3.Distance(GameManager.I.player.transform.position, p);
            return best;
        }
    }
}
