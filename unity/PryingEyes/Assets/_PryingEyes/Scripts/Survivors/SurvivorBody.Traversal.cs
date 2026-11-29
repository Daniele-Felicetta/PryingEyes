using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    public struct MantlePose
    {
        public bool active, vault, rightLeads;
        public float phase;
        public Vector3 edge;
    }

    public sealed partial class SurvivorBody
    {
        float tuckAmt, plantLeft, plantRight, mantleRecovery, slideSide = 1f;
        bool wasMantling, wasSliding;
        Vector3 mantleWristLeft, mantleWristRight;

        bool SlideLead(bool left) => (left ? 1f : -1f) == slideSide;

        void BlendTraversal(SurvivorInput inp, float speed, float dt)
        {
            bool active = inp.alive && !inp.downed && !inp.seated && !inp.swimming && !inp.gliding;
            bool sliding = active && inp.sliding;
            if (sliding && !wasSliding) slideSide = phase < 0.5f ? 1f : -1f;
            wasSliding = sliding;
            float slideSpeed = Mathf.Lerp(0.78f, 1f, Mathf.InverseLerp(2.5f, 5.9f, speed));
            slideAmt = Mathf.Lerp(slideAmt, sliding ? slideSpeed : 0f, K(sliding ? 17f : 11f, dt));
            bool mantling = active && inp.mantle.active;
            if (wasMantling && !mantling && active && inp.grounded)
                mantleRecovery = 1f;
            wasMantling = mantling;
            mantleRecovery *= 1f - K(16f, dt);
            float tuck = mantling ? ParkourPace.MantleTuck(inp.mantle.phase) : 0f;
            tuckAmt = Mathf.Lerp(tuckAmt, tuck, K(28f, dt));
            plantLeft = mantling ? ParkourPace.MantlePlant(inp.mantle.phase, inp.mantle.vault, !inp.mantle.rightLeads) : 0f;
            plantRight = mantling ? ParkourPace.MantlePlant(inp.mantle.phase, inp.mantle.vault, inp.mantle.rightLeads) : 0f;
        }

        Vector3 TraversalFoot(SurvivorInput inp, Vector3 target, bool left, Vector3 travel)
        {
            bool lead = SlideLead(left);
            Vector3 foot = rest[left ? footL : footR].prs;
            Vector3 slideFoot = foot + travel * (lead ? 0.72f : -0.10f) + Vector3.up * (lead ? 0.018f : 0.052f);
            target = Vector3.Lerp(target, slideFoot, slideAmt);
            if (tuckAmt <= 0.001f) return target;
            bool step = left != inp.mantle.rightLeads;
            float hipHeight = transform.InverseTransformPoint(hips.position).y;
            float lift = Mathf.Clamp(hipHeight - foot.y - 0.13f, 0f, step ? 0.30f : 0.19f);
            Vector3 tucked = foot + new Vector3(Mathf.Sign(foot.x) * 0.10f, lift, step ? 0.38f : -0.22f);
            return Vector3.Lerp(target, tucked, tuckAmt);
        }

        void FitMantleReach(MantlePose mantle)
        {
            float leftDrop = PrepareMantleWrist(left: true, mantle.edge, plantLeft, out mantleWristLeft);
            float rightDrop = PrepareMantleWrist(left: false, mantle.edge, plantRight, out mantleWristRight);
            hips.position -= Vector3.up * Mathf.Max(leftDrop, rightDrop);
        }

        float PrepareMantleWrist(bool left, Vector3 edge, float plant, out Vector3 wrist)
        {
            wrist = Vector3.zero;
            Transform shoulder = left ? uarmL : uarmR;
            if (plant <= 0.001f || shoulder == null) return 0f;
            Vector3 contact = ParkourHands.LedgePalm(edge, Out(left));
            wrist = contact + Vector3.up * 0.035f - transform.forward * 0.07f;
            Vector3 separation = shoulder.position - wrist;
            float reach = (armL1 + armL2) * 0.96f;
            float vertical = Mathf.Sqrt(Mathf.Max(0f, reach * reach - separation.x * separation.x - separation.z * separation.z));
            return Mathf.Clamp(separation.y - vertical, 0f, 0.48f) * plant;
        }

        void PoseMantleHand(bool left, float plant)
        {
            if (plant <= 0.001f) return;
            Transform upper = left ? uarmL : uarmR, lower = left ? larmL : larmR, hand = left ? handL : handR;
            if (upper == null || lower == null || hand == null) return;
            Vector3 outward = Out(left);
            Quaternion pose = Quaternion.LookRotation(transform.forward, Vector3.up);
            Vector3 target = left ? mantleWristLeft : mantleWristRight;
            SolveLimb(upper, lower, hand, Vector3.Lerp(hand.position, target, plant),
                outward * 0.60f + Vector3.down - transform.forward * 0.20f, armL1, armL2);
            Quaternion restRotation = hand.rotation;
            AimHand(hand, pose, left ? frameRsL : frameRsR);
            hand.rotation = Quaternion.Slerp(restRotation, hand.rotation, plant);
            var fingers = left ? fingL : fingR;
            var directions = left ? fingDirL : fingDirR;
            for (int finger = 1; finger < 5; finger++)
            {
                Vector3 extended = transform.forward + outward * ((finger - 2.5f) * 0.075f);
                for (int joint = 1; joint < 3; joint++)
                {
                    int index = finger * 3 + joint;
                    var bone = fingers[index];
                    Quaternion straighten = Quaternion.FromToRotation(bone.rotation * directions[index], extended);
                    bone.rotation = Quaternion.Slerp(Quaternion.identity, straighten, plant * 0.85f) * bone.rotation;
                }
            }
        }
    }
}
