#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly corda: the climbing rope of the flying island as the climber sees it. The island phase (<c>isola</c>) checks that the body stays on the rope; this one looks through the player's
    /// own camera (photographs with -desertshots) and measures what a player would call a glitch: how far the camera jumps from one frame to the next (in the frame of the island, which moves) and
    /// how much of the view the rope takes up. It runs the climb down from the jetty and up from the foot with the island still, and again with twelve men pulling.
    ///
    /// It was written on 30 November 2026 after "si bugga molto quando si sale la corda": the photographs showed a ribbon 0.7 m wide, a hand's breadth from the eye, that covered up to 89 degrees
    /// of the view (the rope was drawn with one width for all its length, taken from the distance of its foot). The same run measures the grab and the step off the jetty with the island going.</summary>
    public sealed partial class DesertTest
    {
        /// <summary>What one climb looked like, frame by frame (the frames in which the test itself drew a photograph are left out).</summary>
        sealed class RopeStats
        {
            public int frames, hangFrames;
            public float maxDt, minToRope = float.MaxValue, maxToRope, maxWidth, maxAngle, minAngle = float.MaxValue;
            /// <summary>The speed of the eye across the rope in the frame of the island, over windows of 50 ms (a very fast machine draws a frame in a millisecond: one frame says nothing): hanging, and while the hands take hold or let go.</summary>
            public float maxSideSpeed, sideAt, sideAge, maxBlendSpeed;
            /// <summary>The state of the hands in the last sample and when the hanging began: a window of 50 ms belongs to one state, so that the end of the grab (the eye still easing into place) is not counted as hanging.</summary>
            public string lastPhase = ""; public float hangStart;
            /// <summary>The longest single step of the eye (m) with the frame it came in.</summary>
            public float maxStep, stepDt, stepAt; public string stepState = "";
            public Vector3 lastLocal; public bool have;
            public Vector2 windowMove; public float windowTime;
        }

        /// <summary>The apparent width of the rope in the climber's view (degrees across) at the height of the camera: the rope is drawn 'width' wide at about 'dist' metres in front of the eye.</summary>
        static float RopeAngle(float width, float dist) => 2f * Mathf.Atan(0.5f * width / Mathf.Max(0.05f, dist)) * Mathf.Rad2Deg;

        void RopeSample(RopeStats st, PlayerController pl, DesertIslandBody isl)
        {
            if (!pl.OnRope || Time.frameCount - renderFrame <= 2) { st.have = false; st.windowMove = Vector2.zero; st.windowTime = 0f; return; }
            float dt = Time.deltaTime;
            string phase = pl.RopeStateName;
            bool hang = phase == "Hang";
            bool changed = phase != st.lastPhase;
            if (changed && hang) st.hangStart = Time.time;
            st.lastPhase = phase;
            Vector3 local = isl.LocalOf(pl.cam.position);
            // the rope at the height of the camera: how far the eye is from it, and how wide it looks
            float depth = isl.RopeTop.y - pl.cam.position.y;
            Vector3 onRope = isl.RopePointAt(depth);
            float toRope = Flat(pl.cam.position, onRope);
            float width = isl.RopeWidthAt(onRope);
            float angle = RopeAngle(width, toRope);
            st.frames++;
            st.maxDt = Mathf.Max(st.maxDt, dt);
            if (hang)
            {
                st.hangFrames++;
                st.minToRope = Mathf.Min(st.minToRope, toRope); st.maxToRope = Mathf.Max(st.maxToRope, toRope);
                st.maxWidth = Mathf.Max(st.maxWidth, width);
                st.maxAngle = Mathf.Max(st.maxAngle, angle); st.minAngle = Mathf.Min(st.minAngle, angle);
            }
            if (st.have && dt > 1e-4f)
            {
                Vector3 d = local - st.lastLocal;
                var flat = new Vector2(d.x, d.z);
                if (flat.magnitude > st.maxStep) { st.maxStep = flat.magnitude; st.stepDt = dt; st.stepAt = depth; st.stepState = phase; }
                if (changed) { st.windowMove = Vector2.zero; st.windowTime = 0f; }          // the frame in which the hands change state is neither the one nor the other
                else
                {
                    st.windowMove += flat; st.windowTime += dt;
                    if (st.windowTime >= 0.05f)
                    {
                        float v = st.windowMove.magnitude / st.windowTime;
                        if (hang) { if (v > st.maxSideSpeed) { st.maxSideSpeed = v; st.sideAt = depth; st.sideAge = Time.time - st.hangStart; } }
                        else st.maxBlendSpeed = Mathf.Max(st.maxBlendSpeed, v);
                        st.windowMove = Vector2.zero; st.windowTime = 0f;
                    }
                }
            }
            else { st.windowMove = Vector2.zero; st.windowTime = 0f; }
            st.lastLocal = local; st.have = true;
        }

        string RopeReport(string name, RopeStats st) =>
            $"{name}: {st.frames} fotogrammi ({st.hangFrames} appesi, il piu' lungo {st.maxDt * 1000f:F0} ms), a mani sulla corda l'occhio sta a {st.minToRope:F2}-{st.maxToRope:F2} m da lei, che e' larga fino a {st.maxWidth:F2} m "
            + $"= {st.minAngle:F0}-{st.maxAngle:F0} gradi della vista; l'occhio si sposta di lato fino a {st.maxSideSpeed:F2} m/s appeso (a {st.sideAt:F0} m dalla puleggia, {st.sideAge:F2} s dopo aver preso la corda) e fino a {st.maxBlendSpeed:F1} m/s mentre prende o lascia la corda; "
            + $"il passo piu' lungo in un fotogramma {st.maxStep:F3} m ({st.stepState}, {st.stepDt * 1000f:F1} ms, a {st.stepAt:F0} m)";

        /// <summary>W (dir 1) or S (-1) on the rope until 'until', a photograph at each depth in 'shotsAt' (metres under the pulley) the first time the hands pass it, the frames measured in 'st'.</summary>
        IEnumerator RopeRun(string tag, float dir, System.Func<bool> until, float timeout, RopeStats st, float[] shotsAt, float yawDeg)
        {
            var pl = Pl; var isl = Isl; float t0 = Time.time; int next = 0;
            while (Time.time - t0 < timeout && pl.OnRope && !until())
            {
                pl.parkourTestDirection = new Vector3(Mathf.Sin(pl.yaw), 0f, Mathf.Cos(pl.yaw)) * dir;
                yield return null;
                RopeSample(st, pl, isl);
                if (shots && shotsAt != null && next < shotsAt.Length && pl.OnRope && (dir > 0f ? pl.RopeDepth <= shotsAt[next] : pl.RopeDepth >= shotsAt[next]))
                {
                    pl.parkourTestDirection = null;
                    yield return new WaitForSeconds(0.25f);
                    pl.pitch = 0.05f;
                    Shot($"corda_{tag}_{shotsAt[next]:000}m");
                    yield return null; yield return null;
                    st.have = false; st.windowMove = Vector2.zero; st.windowTime = 0f;          // the photograph moved the head (pitch) and waited: what comes next is not a step of the climb
                    next++;
                }
            }
            pl.parkourTestDirection = null;
        }

        IEnumerator RopeView()
        {
            var gm = Gm; var pl = Pl; var isl = Isl;
            Check("corda: la partita ha l'isola volante", isl != null && DesertIslandBody.Active, isl == null ? "senza isola" : "");
            if (isl == null) yield break;
            var cc = pl.GetComponent<CharacterController>();
            Time.timeScale = 1f;
            PlayerController.holdLook = true;
            float lowestHands = isl.RopeLowestHands;

            // ---------------------------------------------------------------- down from the jetty, the island still
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo");
            var down = new RopeStats();
            yield return RopeRun("giu", -1f, () => !pl.OnRope, 90f, down, new[] { 3f, 25f, 70f, 120f, Mathf.Max(30f, lowestHands - 12f) }, 180f);
            yield return WaitFor(() => cc.isGrounded, 4f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("giu, isola ferma", down));
            Check("corda: scendendo l'occhio non salta (appeso si sposta di lato meno di 2 m/s)", down.hangFrames > 30 && down.maxSideSpeed < 2f, RopeReport("giu", down));
            Check("corda: scendendo la corda non occupa mai piu' di 12 gradi della vista", down.hangFrames > 30 && down.maxAngle < 12f, RopeReport("giu", down));

            // ---------------------------------------------------------------- up from the foot, the island still
            Vector3 foot = isl.RopeFoot;
            yield return GoTo(foot.x + 0.7f, foot.z + 0.9f, 2f);
            Time.timeScale = 1f;
            yield return UseRope("corda: a terra");
            var up = new RopeStats();
            float len = isl.RopeLength;
            yield return RopeRun("su", 1f, () => !pl.OnRope, 150f, up, new[] { len - 8f, len - 50f, len * 0.5f, 60f, 12f }, 0f);
            yield return WaitFor(() => cc.isGrounded, 4f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("su, isola ferma", up));
            Check("corda: salendo l'occhio non salta (appeso si sposta di lato meno di 2 m/s)", up.hangFrames > 30 && up.maxSideSpeed < 2f, RopeReport("su", up));
            Check("corda: salendo la corda non occupa mai piu' di 12 gradi della vista", up.hangFrames > 30 && up.maxAngle < 12f, RopeReport("su", up));

            // ---------------------------------------------------------------- twelve men: the island goes at 4.4 m/s and the rope trails
            while (isl.Men < DesertIslandBody.Max) isl.AddMan();
            Time.timeScale = 3f;
            yield return WaitFor(() => isl.Speed > DesertIsland.TargetSpeed(DesertIslandBody.Max) - 0.05f, 60f);
            Time.timeScale = 1f;
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo, con l'isola in moto");
            var moving = new RopeStats();
            float d0 = pl.RopeDepth;
            yield return RopeRun("moto", -1f, () => !pl.OnRope || pl.RopeDepth > d0 + 90f, 40f, moving, new[] { d0 + 4f, d0 + 40f, d0 + 80f }, 180f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("giu, isola a 4,4 m/s", moving));
            Check("corda: con l'isola a 4,4 m/s l'occhio non salta (appeso, di lato meno di 2 m/s nel riferimento dell'isola)", moving.hangFrames > 30 && moving.maxSideSpeed < 2f, RopeReport("moto", moving));
            Check("corda: con l'isola in moto la corda non occupa mai piu' di 12 gradi della vista", moving.hangFrames > 30 && moving.maxAngle < 12f, RopeReport("moto", moving));
            Check("corda: prendere la corda con l'isola in moto non strappa l'occhio (al piu' 20 m/s mentre le mani la prendono)", moving.maxBlendSpeed < 20f, RopeReport("moto", moving));
            pl.parkourTestJump = true;
            yield return new WaitForSeconds(0.3f);
            pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            isl.SetHalted(true);
        }
    }
}
#endif
