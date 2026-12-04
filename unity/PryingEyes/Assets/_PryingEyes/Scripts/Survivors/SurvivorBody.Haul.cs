using UnityEngine;

namespace PryingEyes
{
    /// <summary>What a man who hauls the island does with his free hand while he stands still: nothing, wiping the sweat off his brow, a pull at his water skin, a wave.</summary>
    public enum HaulGesture { None, Wipe, Drink, Wave }

    /// <summary>The men who haul the flying island (<see cref="SurvivorInput.haul"/>): bent into the rope over the right shoulder and heaving with the crew on its call; while the island stands
    /// they let the rope slack, stand easy or sit down on the sand, wipe their brow, drink or wave; and the head turns to whatever the input says.</summary>
    public sealed partial class SurvivorBody
    {
        public static readonly string[] HaulerIds = { "anziano", "robusto", "giovane" };

        /// <summary>The body of a man who hauls the island (Resources/Haulers/&lt;id&gt;), under 'parent' on 'layer', lit like the rest of the world. Null if the model is missing.</summary>
        public static SurvivorBody CreateHauler(Transform parent, string id, int layer)
        {
            var prefab = Resources.Load<GameObject>("Haulers/" + id);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = "Uomo dell'isola " + id;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return Finish(go, 0, id, layer, 1u);
        }

        float easeAmt, sitAmt, tugAmt, gestureAmt, lookAmt, haulSeed;
        HaulGesture gesture;
        float gestureShare;
        Vector3 lookSmooth;

        /// <summary>The pose as it stands (for the tests): how much the rope is let slack, how far he is sat down, the gesture under way.</summary>
        public float Eased => easeAmt;
        public float Sat => sitAmt;
        public HaulGesture Gesture => gestureAmt > 0.05f ? gesture : HaulGesture.None;

        /// <summary>How much of him is in the rope (0 not a hauler or at rest).</summary>
        float Pull => haulAmt * (1f - easeAmt);
        float AtRest => haulAmt * easeAmt;

        void BlendHaul(SurvivorInput inp, float dt)
        {
            bool at = dt <= 0f;                 // a body just made takes the pose at once
            float ease = Mathf.Clamp01(inp.haulEase), sit = Mathf.Clamp01(inp.haulSit);
            easeAmt = at ? ease : Mathf.Lerp(easeAmt, ease, K(6f, dt));
            sitAmt = at ? sit : Mathf.Lerp(sitAmt, sit, K(6f, dt));
            tugAmt = at ? 0f : Mathf.Lerp(tugAmt, Mathf.Clamp(inp.haulTug, -1f, 1f) * (1f - easeAmt), K(16f, dt));
            if (inp.haulGesture != HaulGesture.None) gesture = inp.haulGesture;
            gestureShare = Mathf.Clamp01(inp.haulGestureT);
            float want = inp.haulGesture != HaulGesture.None ? 1f : 0f;
            gestureAmt = at ? want : Mathf.MoveTowards(gestureAmt, want, dt * 4f);
            if (inp.lookWeight > 0f) lookSmooth = at || lookAmt < 0.05f ? inp.lookAt : Vector3.Lerp(lookSmooth, inp.lookAt, K(5f, dt));
            lookAmt = at ? Mathf.Clamp01(inp.lookWeight) : Mathf.Lerp(lookAmt, Mathf.Clamp01(inp.lookWeight), K(3.5f, dt));
        }

        /// <summary>How far into the gesture the hand is: it rises over the first fifth of its time and comes down over the last.</summary>
        float GestureReach => gestureAmt * Mathf.SmoothStep(0f, 1f, gestureShare / 0.22f) * Mathf.SmoothStep(0f, 1f, (1f - gestureShare) / 0.22f);

        /// <summary>Hauls a rope laid over the right shoulder: the right hand grips it high before that shoulder, the left one lower across the chest, the elbows down and out; at rest only the
        /// right hand keeps it where it lies, and sat down neither does. The points of the rope (in the world) are worked out from the shoulders as this pose leaves them and stay in
        /// HaulBehind, HaulOver, HaulHigh and HaulLow for whoever draws it.</summary>
        void PoseHaulArms(SurvivorInput inp)
        {
            SwingArm(true, 0f, inp); SwingArm(false, 0f, inp);
            Vector3 fwd = transform.forward, up = Vector3.up, right = Out(false), shoulder = uarmR.position;
            float tug = Mathf.Max(0f, tugAmt);
            HaulOver = shoulder + up * 0.09f - right * 0.05f;
            HaulBehind = HaulOver - fwd * 0.12f + up * 0.13f;          // the rope comes down from behind and above
            HaulHigh = Vector3.Lerp(HaulOver + fwd * (0.23f - 0.04f * tug) - up * (0.19f + 0.03f * tug) - right * 0.03f,
                HaulOver + fwd * 0.15f - up * 0.10f - right * 0.01f, easeAmt);
            HaulLow = Vector3.Lerp(HaulOver + fwd * (0.27f - 0.05f * tug) - up * (0.38f + 0.04f * tug) - right * 0.18f,
                HaulOver + fwd * 0.19f - up * 0.52f - right * 0.04f, easeAmt);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR, h = left ? handL : handR;
                Quaternion u0 = u.rotation, l0 = l.rotation, h0 = h.rotation;
                Vector3 wrist = (left ? HaulLow : HaulHigh) + Out(left) * 0.055f - fwd * 0.02f;
                SolveLimb(u, l, h, wrist, Out(left) * 0.8f + Vector3.down * 0.9f - fwd * 0.25f, armL1, armL2);
                AimHand(h, Quaternion.LookRotation((fwd * 0.25f - Out(left)).normalized, (fwd + up * 0.35f).normalized), left ? frameRsL : frameRsR);
                float grip = left ? haulAmt * (1f - easeAmt) : haulAmt;          // at rest the left hand lets go
                u.rotation = Quaternion.Slerp(u0, u.rotation, grip);
                l.rotation = Quaternion.Slerp(l0, l.rotation, grip);
                h.rotation = Quaternion.Slerp(h0, h.rotation, grip);
            }
            if (sitAmt > 0.01f) HandsOnKnees();
            float reach = GestureReach;
            if (reach > 0.01f) PoseGesture(reach);
            AimFingers(fingR, fingDirR, handR, curlAxisR, null, null, null, null, 1.5f * haulAmt * (1f - 0.7f * sitAmt));
            float soft = Mathf.Lerp(1.5f, 0.45f, easeAmt);
            if (gesture == HaulGesture.Wave) soft = Mathf.Lerp(soft, 0.1f, reach);
            else if (gesture == HaulGesture.Drink) soft = Mathf.Lerp(soft, 0.9f, reach);
            AimFingers(fingL, fingDirL, handL, curlAxisL, null, null, null, null, soft * haulAmt);
        }

        /// <summary>Sat on the sand: the forearms rest on the raised knees, the hands hanging between them.</summary>
        void HandsOnKnees()
        {
            Vector3 fwd = transform.forward;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR, h = left ? handL : handR, knee = left ? shinL : shinR;
                Quaternion u0 = u.rotation, l0 = l.rotation, h0 = h.rotation;
                Vector3 wrist = knee.position + Vector3.up * 0.075f + fwd * 0.075f - Out(left) * 0.055f;
                SolveLimb(u, l, h, wrist, Out(left) * 0.9f + Vector3.down * 0.5f - fwd * 0.4f, armL1, armL2);
                AimHand(h, Quaternion.LookRotation((fwd * 0.5f + Vector3.down * 0.8f - Out(left) * 0.2f).normalized, (fwd + Vector3.up * 0.6f).normalized), left ? frameRsL : frameRsR);
                u.rotation = Quaternion.Slerp(u0, u.rotation, sitAmt);
                l.rotation = Quaternion.Slerp(l0, l.rotation, sitAmt);
                h.rotation = Quaternion.Slerp(h0, h.rotation, sitAmt);
            }
        }

        /// <summary>The left hand at the brow, at the mouth with the water skin, or up in a wave.</summary>
        void PoseGesture(float reach)
        {
            Vector3 fwd = transform.forward, up = Vector3.up, outL = Out(true), wrist, pole;
            Quaternion hold;
            switch (gesture)
            {
                case HaulGesture.Wipe:          // the back of the forearm drawn across the forehead
                    float across = Mathf.SmoothStep(0f, 1f, (gestureShare - 0.30f) / 0.40f);
                    wrist = head.position + up * 0.105f + fwd * 0.135f + outL * Mathf.Lerp(0.13f, -0.03f, across);
                    pole = outL + up * 0.15f;
                    hold = Quaternion.LookRotation((-outL + up * 0.15f).normalized, (fwd + up * 0.2f).normalized);
                    break;
                case HaulGesture.Drink:
                    wrist = head.position + up * 0.005f + fwd * 0.19f + outL * 0.075f;
                    pole = outL * 0.8f - up * 0.8f;
                    hold = Quaternion.LookRotation((-outL * 0.6f + up * 0.7f).normalized, (fwd * 0.8f + outL * 0.3f).normalized);
                    break;
                case HaulGesture.Wave:
                    float swing = Mathf.Sin(gestureShare * 34f);
                    wrist = uarmL.position + outL * (0.22f + 0.095f * swing) + up * 0.33f + fwd * 0.09f;
                    pole = outL * 0.8f - up * 0.6f;
                    hold = Quaternion.LookRotation((up + outL * 0.22f * swing).normalized, -fwd);
                    break;
                default:
                    return;
            }
            Quaternion u0 = uarmL.rotation, l0 = larmL.rotation, h0 = handL.rotation;
            SolveLimb(uarmL, larmL, handL, wrist, pole, armL1, armL2);
            AimHand(handL, hold, frameRsL);
            uarmL.rotation = Quaternion.Slerp(u0, uarmL.rotation, reach);
            larmL.rotation = Quaternion.Slerp(l0, larmL.rotation, reach);
            handL.rotation = Quaternion.Slerp(h0, handL.rotation, reach);
        }

        /// <summary>Turns neck and head towards the point of the input (no further than a neck turns), and tips the head back to drink.</summary>
        void PoseHaulHead()
        {
            if (lookAmt > 0.01f && neck != null)
            {
                Vector3 to = Quaternion.Inverse(transform.rotation) * (lookSmooth - head.position);
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float weight = lookAmt * Mathf.InverseLerp(150f, 95f, Mathf.Abs(yaw));          // what is behind him he does not wring his neck for
                float pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                Vector3 want = transform.rotation * (Quaternion.Euler(-Mathf.Clamp(pitch, -28f, 42f), Mathf.Clamp(yaw, -72f, 72f), 0f) * Vector3.forward);
                TurnTowards(neck, want, 0.4f * weight);
                TurnTowards(head, want, weight);
            }
            if (gesture == HaulGesture.Drink) Bend(head, -24f * GestureReach, Right);
        }

        void TurnTowards(Transform bone, Vector3 want, float share)
        {
            Vector3 gaze = head.rotation * Quaternion.Inverse(transform.rotation * rest[head].rs) * transform.forward;
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(gaze, want), share) * bone.rotation;
        }
    }
}
