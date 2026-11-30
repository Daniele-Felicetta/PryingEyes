using UnityEngine;
using UnityEngine.Rendering;
using PryingEyes.Deserto;

namespace PryingEyes
{
    /// <summary>The gunplay gloves and sleeve IK, with alternating contacts on the surface in world space.</summary>
    sealed class ParkourHands
    {
        static readonly HandPose StoneGrip = HandPose.Fingers(12f, 42f, 0.58f, 0.51f).Thumb(7f, 18f, 14f, 12f);
        readonly Transform root;
        readonly Light fill;
        readonly Transform[] wrists = new Transform[2];
        readonly HandRig[] gloves = new HandRig[2];
        readonly ArmRig[] arms = new ArmRig[2];
        readonly WingsuitFabric[] wings = new WingsuitFabric[2];

        ParkourHands(Transform root)
        {
            this.root = root;
            fill = Weapon.CreateViewmodelFill(root);
        }

        public static ParkourHands Build(Transform camera, int layer)
        {
            var glovePrefab = Resources.Load<GameObject>("ManoLibera");
            var sleevePrefab = Resources.Load<GameObject>("ManicaLibera");
            if (glovePrefab == null || sleevePrefab == null) return null;
            var model = new GameObject("Parkour hands");
            model.transform.SetParent(camera, false);
            var rig = new ParkourHands(model.transform);
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 1;
                var wrist = new GameObject(right ? "Right wrist" : "Left wrist").transform;
                wrist.SetParent(rig.root, false);
                var glove = Object.Instantiate(glovePrefab, wrist).transform;
                var sleeve = Object.Instantiate(sleevePrefab, rig.root).transform;
                if (right) { HandMirror.Mirror(glove); HandMirror.Mirror(sleeve); }
                foreach (var t in rig.root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

                var fingers = HandRig.Build(glove, null, null);
                if (fingers == null) { Object.Destroy(model); return null; }
                // The target transform represents the palm frame at the actual wrist joint.
                glove.localRotation = Quaternion.Inverse(fingers.Palm.localRotation);
                glove.localPosition = -(glove.localRotation * fingers.Palm.localPosition);
                var arm = ArmRig.Build(rig.root, wrist, right ? "d" : "s", freeSleeve: sleeve);
                if (arm != null)
                {
                    arm.Free = 1f;
                    arm.PoleHint = new Vector3(right ? 0.48f : -0.48f, -1f, -0.16f);
                    arm.ThumbLocal = Vector3.right * fingers.ThumbSign;
                    arm.FingersLocal = Vector3.forward;
                    arm.AnchorTo(rig.root, Vector3.zero);
                }
                rig.wrists[i] = wrist;
                rig.gloves[i] = fingers;
                rig.arms[i] = arm;
            }
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.renderingLayerMask = Weapon.ViewLayer;
            }
            rig.Hide();
            return rig;
        }

        public void Hide() => root.gameObject.SetActive(false);

        // The shoulders of the view, in the frame of the camera (before it follows the pitch of the head). The real ones (BodyShoulder: 19 cm out, 24 down, 3 behind the eye) would
        // take the hands out of the picture for half of every stroke, under the chest or beside the hip, so they are put forward and low: still well under the lower edge of the
        // picture (the end of the sleeve must never show), but the hands then stay in view for nine tenths of the stroke, one arm or the other, and the depth of the stroke is shortened
        // (SwimDepth, SwimLift) with the water crossing kept where the splash is timed.
        const float SwimDepth = 0.5f, SwimLift = 0.04f, SwimWide = 0.92f, DiveDepth = 0.6f, DiveLift = 0.30f;
        static Vector3 SwimShoulderSurface(float side, float waterline) => new Vector3(side * 0.19f, waterline - 0.03f, 0.22f);
        static Vector3 SwimShoulderDive(float side) => new Vector3(side * 0.18f, -0.33f, 0.22f);

        static Vector3 FromSwim(float side, SwimVec v) => new Vector3(side * v.Out, v.Up, v.Forward);

        /// <summary>The palm frame (fingers forward, the back of the hand up) of a swimmer's hand: the fingers go on from the forearm, bent a little toward the palm
        /// (<paramref name="flex"/>, 0 straight, 0.35 about 20 degrees), and the palm faces <paramref name="normal"/> as far as the forearm allows.</summary>
        internal static Quaternion SwimHand(Vector3 forearm, Vector3 normal, float flex)
        {
            Vector3 fingers = (forearm + normal * flex).normalized;
            Vector3 dorsal = -Vector3.ProjectOnPlane(normal, fingers);
            return Quaternion.LookRotation(fingers, dorsal.sqrMagnitude > 1e-6f ? dorsal.normalized : Vector3.up);
        }

        public void Swim(float phase, float effort, float blend, float surface, float pitch, float submerged, float dt)
        {
            root.gameObject.SetActive(true);
            fill.intensity = Mathf.Lerp(0.92f, 0.65f, submerged);
            float waterline = Mathf.Clamp(surface - root.position.y, -0.38f, -0.17f);
            var headSpace = Quaternion.Euler(-Mathf.Clamp(pitch * Mathf.Rad2Deg, -46f, 46f) * 0.56f, 0f, 0f);
            float stroking = SwimStroke.Stroking(effort);
            SwimArm pull = SwimStroke.Pull(phase);
            for (int i = 0; i < 2; i++)
            {
                wings[i]?.Hide();
                float side = i == 0 ? -1f : 1f;
                float armPhase = SwimStroke.ArmPhase(phase, i);
                SwimArm top = SwimArm.Lerp(SwimStroke.Tread(armPhase), SwimStroke.Crawl(armPhase), stroking);
                float air = top.Air * (1f - submerged);
                Vector3 shoulderTop = SwimShoulderSurface(side, waterline);
                Vector3 shoulderDive = SwimShoulderDive(side);
                // At the surface the wrist is measured from the water and the shoulder; under it, from the shoulder alone.
                Vector3 wristTop = new Vector3(shoulderTop.x + side * top.Wrist.Out * SwimWide, waterline + SwimLift + top.Wrist.Up * SwimDepth, shoulderTop.z + top.Wrist.Forward);
                Vector3 wristDive = shoulderDive + new Vector3(side * pull.Wrist.Out, DiveLift + pull.Wrist.Up * DiveDepth, pull.Wrist.Forward);
                var wrist = wrists[i];
                wrist.localPosition = Vector3.Lerp(new Vector3(side * 0.33f, -0.63f, 0.33f),
                    headSpace * Vector3.Lerp(wristTop, wristDive, submerged), blend);
                Vector3 normal = (headSpace * Vector3.Lerp(FromSwim(side, top.Palm), FromSwim(side, pull.Palm), submerged)).normalized;
                var arm = arms[i];
                Vector3 defaultPole = default;
                Vector3 shoulder = headSpace * Vector3.Lerp(shoulderTop, shoulderDive, submerged);
                Vector3 forearm = wrist.localPosition - shoulder;
                if (arm != null)
                {
                    defaultPole = arm.PoleHint;
                    arm.ExactPole = true;
                    arm.PoleHint = headSpace * Vector3.Lerp(FromSwim(side, top.Elbow), FromSwim(side, pull.Elbow), submerged);
                    arm.ShoulderOffset = shoulder - ArmRig.BodyShoulder(side, arm.Stance);
                    // The elbow does not depend on the hand, so one solve tells where the forearm will lie and the hand can follow it.
                    arm.Solve(0f, 0f);
                    forearm = root.InverseTransformDirection(arm.LastForearmDirW);
                }
                Quaternion palm = SwimHand(forearm.normalized, normal, Mathf.Lerp(0.10f, 0.35f, air));
                wrist.localRotation = Quaternion.Slerp(Quaternion.Euler(-35f, side * 12f, side * 12f), palm, blend);
                PoseArm(i, HandPose.Lerp(HandPoses.Flat, HandPoses.Relaxed, 0.12f + 0.58f * air), dt);
                if (arm != null)
                {
                    arm.ExactPole = false;
                    arm.ShoulderOffset = Vector3.zero;
                    arm.PoleHint = defaultPole;
                }
            }
        }

        public void Glide(float amount, float bank, float dt)
        {
            root.gameObject.SetActive(true);
            fill.intensity = 0.82f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var wrist = wrists[i];
                Vector3 folded = new Vector3(side * 0.24f, -0.42f, 0.38f);
                Vector3 open = new Vector3(side * 0.55f, -0.21f - side * bank * 0.003f, 0.64f);
                wrist.localPosition = Vector3.Lerp(folded, open, amount);
                wrist.localRotation = Quaternion.LookRotation(new Vector3(side * 0.82f, -0.16f, 0.52f), Vector3.up);
                PoseArm(i, HandPose.Lerp(HandPoses.Relaxed, HandPoses.Open, amount * 0.65f), dt);
                wings[i] ??= WingsuitFabric.Build(root, wrist.gameObject.layer, Weapon.ViewLayer, false);
                // Keep the inner seam near the lower edge of the viewmodel, so the panel reads as fabric in flight.
                Vector3 seam = Vector3.Lerp(new Vector3(side * 0.21f, -0.43f, 0.35f), new Vector3(side * 0.13f, -0.60f, 0.79f), amount);
                wings[i].Pose(root.TransformPoint(new Vector3(side * 0.18f, -0.29f, 0.35f)), wrist.position - wrist.forward * 0.035f,
                    root.TransformPoint(seam), root.up, i * 1.4f);
            }
        }

        public void Leap(bool rightLeads, float t, float dt)
        {
            root.gameObject.SetActive(true);
            fill.intensity = 0.9f;
            for (int i = 0; i < 2; i++)
            {
                wings[i]?.Hide();
                float side = i == 0 ? -1f : 1f;
                bool lead = (i == 1) == rightLeads;
                float push = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, 0.36f, t));
                float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lead ? 0.12f : 0.30f, lead ? 0.55f : 0.85f, t));
                Vector3 start = new Vector3(side * (0.23f + push * 0.07f), -0.32f - push * 0.10f, 0.43f - push * 0.05f);
                Vector3 end = new Vector3(side * (lead ? 0.26f : 0.32f), lead ? 0.06f : -0.13f, 0.63f);
                wrists[i].localPosition = Vector3.Lerp(start, end, reach);
                wrists[i].localRotation = Quaternion.Euler(Mathf.Lerp(-37f, -65f, reach), -side * 8f, side * 10f);
                PoseArm(i, HandPose.Lerp(HandPoses.Thrust, HandPoses.Open, reach), dt);
            }
        }

        void PoseArm(int index, HandPose pose, float dt)
        {
            gloves[index].Apply(pose, dt);
            arms[index]?.Solve(0f, dt);
            gloves[index].UpdateCuff(arms[index] != null ? arms[index].LastForearmDirW : wrists[index].forward);
        }

        public void Vault(Vector3 edge, Vector3 direction, float leadSide, float progress, bool vault, float dt)
        {
            root.gameObject.SetActive(true);
            fill.intensity = 0.9f;
            Vector3 across = Vector3.Cross(Vector3.up, direction);
            for (int i = 0; i < 2; i++)
            {
                wings[i]?.Hide();
                float side = i == 0 ? -1f : 1f;
                bool lead = side == leadSide;
                float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lead ? 0.03f : 0.12f, 0.31f, progress));
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(vault ? 0.47f : 0.53f, 0.82f, progress));
                Vector3 rest = root.TransformPoint(new Vector3(side * 0.25f, -0.54f, 0.30f));
                if (vault && !lead)
                {
                    wrists[i].SetPositionAndRotation(rest + root.up * (0.18f * reach * (1f - release)),
                        root.rotation * Quaternion.Euler(-38f, side * 21f, side * 10f));
                    PoseArm(i, HandPoses.Open, dt);
                    continue;
                }
                Vector3 palm = LedgePalm(edge, across * side);
                var rotation = Quaternion.LookRotation(direction, Vector3.up);
                Vector3 target = palm + Vector3.up * 0.027f - rotation * gloves[i].PalmCenter;
                float plant = ParkourPace.MantlePlant(progress, vault, lead);
                wrists[i].SetPositionAndRotation(Vector3.Lerp(rest, target, plant),
                    Quaternion.Slerp(root.rotation * Quaternion.Euler(-30f, 0f, side * 10f), rotation, plant));
                PoseArm(i, HandPose.Lerp(HandPoses.Relaxed, HandPoses.Flat, plant), dt);
            }
        }

        internal static Vector3 LedgePalm(Vector3 edge, Vector3 outward)
        {
            Vector3 palm = edge + outward * 0.17f;
            return Physics.Raycast(palm + Vector3.up * 0.16f, Vector3.down, out var top,
                0.24f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) && top.normal.y > 0.75f ? top.point : edge;
        }

        public void Tick(Vector3 previous, Vector3 hold, Vector3 previousNormal, Vector3 wallNormal,
                         bool rightLeads, bool transfer, float progress, bool attached, float weight, float dt)
        {
            root.gameObject.SetActive(weight > 0.02f);
            if (!root.gameObject.activeSelf) return;
            fill.intensity = 0.95f * weight;
            for (int i = 0; i < 2; i++)
            {
                wings[i]?.Hide();
                float side = i == 0 ? -1f : 1f;
                bool lead = (i == 1) == rightLeads;
                float start = lead ? 0f : 0.20f;
                float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, lead ? 0.70f : 0.96f, progress));
                float curl = transfer ? 1f - Mathf.Sin(reach * Mathf.PI) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.92f, reach));
                if (!attached) curl *= weight;
                Vector3 normal = transfer ? Vector3.Slerp(previousNormal, wallNormal, reach) : wallNormal;
                Vector3 course = transfer ? Vector3.Lerp(previous, hold, reach) : hold;
                Vector3 contact = course + Vector3.Cross(normal, Vector3.up) * (side * 0.21f);
                if (Physics.Raycast(contact + normal * 0.16f, -normal, out var stone, 0.27f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) &&
                    Vector3.Dot(stone.normal, normal) > 0.6f && Surfaces.Of(stone) != Surface.Glass) contact = stone.point;
                else contact = course + Vector3.Cross(normal, Vector3.up) * (side * 0.095f);
                contact += normal * 0.044f - Vector3.up * 0.056f;
                if (transfer) contact += normal * (0.12f * Mathf.Sin(reach * Mathf.PI));

                var rotation = Quaternion.LookRotation(Vector3.up - normal * 0.42f, normal);
                var hand = gloves[i];
                // Set the palm just outside the stone, letting the fingertips curl into the course.
                Vector3 target = contact - rotation * (hand.PalmCenter - Vector3.up * 0.012f);
                Vector3 rest = root.TransformPoint(new Vector3(side * 0.29f, -0.42f, 0.32f));
                float approach = weight * (transfer || !attached ? 1f : reach);
                wrists[i].SetPositionAndRotation(Vector3.Lerp(rest, target, approach),
                    Quaternion.Slerp(root.rotation * Quaternion.Euler(-37f, side * -12f, side * 13f), rotation, approach));
                PoseArm(i, HandPose.Lerp(HandPoses.Open, StoneGrip, curl), dt);
            }
        }
    }
}
