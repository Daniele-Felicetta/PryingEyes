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
        readonly Keyframe[] ropeKeys = new Keyframe[RopePoints];
        AnimationCurve ropeWidth;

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

        /// <summary>How wide a rope is drawn at a point that is 'eyeDistance' metres from the nearest eye: as wide as the eye can still make out (0.32 % of the distance, about three pixels), but
        /// never less than a real rope (5 cm) and never so wide that it is a wall. The old rope had one width for all its length, taken from the distance of its foot: 0.7 m at the top, which
        /// is what the climber saw in front of his face, a ribbon that covered up to 89 degrees of the view (the photographs of 30 November).</summary>
        public static float RopeWidthFor(float eyeDistance) => Mathf.Clamp(eyeDistance * 0.0032f, RopeMinWidth, 1.1f);
        public const float RopeMinWidth = 0.05f;

        /// <summary>How wide the rope is drawn at a point of it (m): for the tests, that say how much of the climber's view it takes.</summary>
        public float RopeWidthAt(Vector3 onRope) => RopeWidthFor(NearestEyeDistance(onRope));

        /// <summary>How deep the hands can go: with the feet on the ground the hands are <see cref="HandsAboveFeet"/> over it, and the end of the rope is a little over the sand.</summary>
        public float RopeLowestHands => Mathf.Max(0.6f, ropeLength - (HandsAboveFeet - 0.12f));
        /// <summary>The depth at which the feet of the climber are level with the deck of the jetty.</summary>
        public static float RopeDeckHands => DesertIsland.RopeTopHeight - HandsAboveFeet - DesertIsland.DeckY;

        /// <summary>The point of the rope nearest to a world point, and how far down it is.</summary>
        public Vector3 NearestRope(Vector3 p, out float depth)
        {
            depth = DepthAt(p.y);
            return RopePointAt(depth);
        }

        float DepthAt(float y) => Mathf.Clamp(RopeTop.y - y, 0.6f, Mathf.Max(0.6f, ropeLength - 0.2f));

        /// <summary>Is someone whose feet are here up on the island (not on the platform of the lift down on the sand)? The rope takes him down; anyone else it takes up.</summary>
        public bool OnTopOf(Vector3 feet) => Carries(feet) && LocalOf(feet).y > DesertIsland.DeckY - 1.5f;

        /// <summary>The point of the rope that a line of sight passes nearest to: the rope is a line from the sand to the pulley, and one looks up or down along it. 'depth' is how far down.</summary>
        Vector3 RopeAlong(Vector3 eye, Vector3 look, float range, out float depth)
        {
            depth = DepthAt(eye.y);
            var flat = new Vector2(look.x, look.z);
            if (flat.sqrMagnitude < 1e-4f) return RopePointAt(depth);          // straight up or down: the rope at the height of the eye
            for (int i = 0; i < 4; i++)                                          // the rope sways: the point of it at the height where the sight passes it is looked for again
            {
                Vector3 r = RopePointAt(depth);
                float t = Mathf.Clamp(Vector2.Dot(new Vector2(r.x - eye.x, r.z - eye.z), flat) / flat.sqrMagnitude, 0f, range);
                depth = DepthAt(eye.y + look.y * t);
            }
            return RopePointAt(depth);
        }

        /// <summary>What F takes: the point of the rope that one who looks from 'eye' along 'look' sees, kept within 'reach' of the eye (and, for one up on the island, above its deck).</summary>
        public Vector3 RopeInSight(Vector3 eye, Vector3 look, float reach, bool onTop, out float depth)
        {
            Vector3 seen = RopeAlong(eye, look, reach * 4f, out depth);
            float flat = new Vector2(seen.x - eye.x, seen.z - eye.z).magnitude;
            float rise = flat < reach ? Mathf.Sqrt(reach * reach - flat * flat) * 0.96f : 0f;
            float y = Mathf.Clamp(seen.y, eye.y - rise, eye.y + rise);
            if (onTop) y = Mathf.Max(y, position.y + DesertIsland.DeckY + 0.4f);
            depth = DepthAt(y);
            return RopePointAt(depth);
        }

        /// <summary>Is the sight on the rope, within 'range' (the grapple's key aimed at it)? Within half a metre of it near by, a little wider far away.</summary>
        public bool RopeAimed(Ray aim, float range, out float depth, out Vector3 point)
        {
            point = RopeAlong(aim.origin, aim.direction, range, out depth);
            Vector3 to = point - aim.origin;
            float ahead = Vector3.Dot(to, aim.direction);
            if (ahead <= 0f || to.magnitude > range) return false;
            return (to - aim.direction * ahead).magnitude <= Mathf.Max(0.5f, to.magnitude * 0.025f);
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
            ropeLine.textureMode = LineTextureMode.Tile;          // the strands of the rope (IslandRope.shader) are counted in metres along it
            ropeLine.numCapVertices = 2;
            ropeLine.numCornerVertices = 2;
            ropeLine.generateLightingData = true;
            ropeLine.shadowCastingMode = ShadowCastingMode.Off;
            ropeLine.receiveShadows = false;
            ropeLine.allowOcclusionWhenDynamic = false;          // a line this long has bounds that would hide it too soon
            ropeLength = DesertIsland.RopeLength(DesertIsland.RopeGround(position.x + DesertIsland.RopeX, position.z + DesertIsland.RopeZ));

            // the weight and the lantern at the lower end: what one looks for from the ground, at night too
            var m = new IslandMesh { surf = IslandMesh.Smooth };
            m.Frustum(new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0f, 0f), 0.06f, 0.15f, 10, Iron);
            m.Lantern(Vector3.zero, 0.24f, 0.32f, Iron, Lamp);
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
            // a rope as thin as a finger would be no more than a hair from far away: every point of it is as wide as the eye can still make out, from the eye that is nearest to that point
            // (so the part that the climber holds is a rope of 5 cm, and the part 150 m below him is half a metre across and still a thread of three pixels)
            ropeWidth ??= new AnimationCurve();
            WidthByEye(ropeLine, ropePts, ropeKeys, ropeWidth);
            if (ropeFootT != null) ropeFootT.position = ropePts[RopePoints - 1];
        }

        /// <summary>A rope drawn through the points 'pts' gets its width point by point (<see cref="RopeWidthFor"/> of the eye nearest to each), straight between them. A line renderer reads its curve along the
        /// length of the line, so the time of a key is the share of the length up to its point (the points need not be evenly spaced).</summary>
        static void WidthByEye(LineRenderer line, Vector3[] pts, Keyframe[] keys, AnimationCurve curve)
        {
            int n = pts.Length;
            float total = 0f, run = 0f;
            for (int i = 1; i < n; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) run += Vector3.Distance(pts[i - 1], pts[i]);
                keys[i] = new Keyframe(total > 0.01f ? run / total : i / (float)(n - 1), RopeWidthFor(NearestEyeDistance(pts[i])));
            }
            for (int i = 0; i < n - 1; i++)
            {
                float slope = (keys[i + 1].value - keys[i].value) / Mathf.Max(1e-5f, keys[i + 1].time - keys[i].time);
                keys[i].outTangent = slope; keys[i + 1].inTangent = slope;
            }
            curve.keys = keys;
            line.widthMultiplier = 1f;
            line.widthCurve = curve;
        }

        /// <summary>How far the nearest eye (the camera of a player, one for each seat of a split screen) is from a world point (m); a huge number if there is none.</summary>
        public static float NearestEyeDistance(Vector3 p)
        {
            float best = float.MaxValue;
            var seats = Seats.All;
            for (int i = 0; i < seats.Count; i++)
            {
                var pl = seats[i].player;
                if (pl != null) best = Mathf.Min(best, Vector3.Distance(EyeOf(pl), p));
            }
            if (seats.Count == 0 && GameManager.I != null && GameManager.I.player != null) best = Vector3.Distance(EyeOf(GameManager.I.player), p);
            return best;
        }

        static Vector3 EyeOf(PlayerController pl) => pl.cam != null ? pl.cam.position : pl.transform.position + Vector3.up * 1.6f;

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
