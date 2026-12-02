#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly corda: the rope of the flying island as the one who rides it sees it. The island phase (<c>isola</c>) checks that the body stays on the rope; this one looks through the player's
    /// own camera (photographs with -desertshots) and measures what a player would call a glitch: how far the camera jumps from one frame to the next (in the frame of the island, which moves),
    /// how much of the view the rope takes up, whether the body swings round the rope when one looks about, and what the keys do.
    ///
    /// It was written on 30 November 2026 after "si bugga molto quando si sale la corda" (the photographs showed a ribbon 0.7 m wide, a hand's breadth from the eye, that covered up to 89 degrees
    /// of the view) and rewritten on 2 December after "sulla corda devo fare parkour buggato": the rope was climbed with the hands of the parkour, that changed their hold ten to twenty-nine times
    /// a second; the body swung round the rope with the look; and Space let go and, in the same frame, jumped again in the air. Since then the rope is a line the player hooks onto, as with the
    /// grappling hook: it pulls him up or lets him down by itself, with the weapon in his hands.</summary>
    public sealed partial class DesertTest
    {
        /// <summary>What one ride looked like, frame by frame (the frames in which the test itself drew a photograph are left out).</summary>
        sealed class RopeStats
        {
            public int frames, hangFrames;
            public float maxDt, minToRope = float.MaxValue, maxToRope, maxWidth, maxAngle, minAngle = float.MaxValue;
            /// <summary>The speed of the eye across the rope in the frame of the island, over windows of 50 ms (a very fast machine draws a frame in a millisecond: one frame says nothing): riding, and while the player takes hold or lets go.</summary>
            public float maxSideSpeed, sideAt, sideAge, maxBlendSpeed;
            /// <summary>The state in the last sample and when the ride began: a window of 50 ms belongs to one state, so that the end of the grab (the eye still easing into place) is not counted as riding.</summary>
            public string lastPhase = ""; public float hangStart;
            /// <summary>The longest single step of the eye (m) with the frame it came in.</summary>
            public float maxStep, stepDt, stepAt; public string stepState = "";
            public Vector3 lastLocal; public bool have;
            public Vector2 windowMove; public float windowTime;
            /// <summary>Where the body stays beside the rope (island frame, metres from the point of the rope at its depth) and how far that moved while the player looked about; the weapon lowered.</summary>
            public Vector2 beside; public bool haveBeside; public float besideDrift, maxStow;
            public float topSpeed, seconds;
        }

        /// <summary>The apparent width of the rope in the rider's view (degrees across) at the height of the camera: the rope is drawn 'width' wide at about 'dist' metres in front of the eye.</summary>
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
                st.topSpeed = Mathf.Max(st.topSpeed, Mathf.Abs(pl.RopeClimbSpeed));
                st.maxStow = Mathf.Max(st.maxStow, pl.weapon.ParkourStow);
                Vector3 b = isl.LocalOf(pl.transform.position) - isl.LocalOf(isl.RopePointAt(pl.RopeDepth));
                var beside = new Vector2(b.x, b.z);
                if (!st.haveBeside) { st.beside = beside; st.haveBeside = true; }
                else st.besideDrift = Mathf.Max(st.besideDrift, (beside - st.beside).magnitude);
            }
            if (st.have && dt > 1e-4f)
            {
                Vector3 d = local - st.lastLocal;
                var flat = new Vector2(d.x, d.z);
                if (flat.magnitude > st.maxStep) { st.maxStep = flat.magnitude; st.stepDt = dt; st.stepAt = depth; st.stepState = phase; }
                if (changed) { st.windowMove = Vector2.zero; st.windowTime = 0f; }          // the frame in which the state changes is neither the one nor the other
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
            $"{name}: {st.frames} fotogrammi ({st.hangFrames} appesi, il piu' lungo {st.maxDt * 1000f:F0} ms) in {st.seconds:F1} s, al massimo {st.topSpeed:F1} m/s; appeso l'occhio sta a {st.minToRope:F2}-{st.maxToRope:F2} m dalla corda, che e' larga fino a {st.maxWidth:F2} m "
            + $"= {st.minAngle:F0}-{st.maxAngle:F0} gradi della vista; l'occhio si sposta di lato fino a {st.maxSideSpeed:F2} m/s (a {st.sideAt:F0} m dalla puleggia, {st.sideAge:F2} s dopo aver preso la corda) e fino a {st.maxBlendSpeed:F1} m/s mentre la prende o la lascia; "
            + $"il passo piu' lungo in un fotogramma {st.maxStep:F3} m ({st.stepState}, {st.stepDt * 1000f:F1} ms, a {st.stepAt:F0} m); guardandosi attorno il corpo si sposta di {st.besideDrift:F2} m rispetto alla corda, arma abbassata {st.maxStow:F2}";

        /// <summary>Lets the line carry the player until 'until' or the end of the ride, with the keys left alone ('dir' 0) or W (1) / S (-1) held, looking round at 'lookRate' rad/s, a
        /// photograph at each depth in 'shotsAt' (metres under the pulley) the first time the player passes it going 'goingUp' (the line is held with C for it).</summary>
        IEnumerator RopeRun(string tag, float dir, System.Func<bool> until, float timeout, RopeStats st, float[] shotsAt, bool goingUp, float lookRate = 0f)
        {
            var pl = Pl; var isl = Isl; float t0 = Time.time; int next = 0;
            while (Time.time - t0 < timeout && pl.OnRope && !until())
            {
                pl.parkourTestDirection = dir != 0f ? new Vector3(Mathf.Sin(pl.yaw), 0f, Mathf.Cos(pl.yaw)) * dir : (Vector3?)null;
                if (pl.RopeStateName == "Hang") pl.yaw += lookRate * Time.deltaTime;
                yield return null;
                RopeSample(st, pl, isl);
                if (shots && shotsAt != null && next < shotsAt.Length && pl.OnRope && (goingUp ? pl.RopeDepth <= shotsAt[next] : pl.RopeDepth >= shotsAt[next]))
                {
                    pl.parkourTestDirection = null;
                    PlayerController.botCrouch = true;          // held for the photograph
                    yield return new WaitForSeconds(0.6f);
                    yield return RopeAlbum($"corda_{tag}_{shotsAt[next]:000}m");
                    PlayerController.botCrouch = false;
                    yield return null; yield return null;
                    st.have = false; st.windowMove = Vector2.zero; st.windowTime = 0f;          // the photograph moved the head and waited: what comes next is not a step of the ride
                    next++;
                }
            }
            pl.parkourTestDirection = null;
            st.seconds = Time.time - t0;
        }

        /// <summary>What one sees hanging on the rope: towards it, up it, down at the winch, past it to the side, and the same from behind in the third person.</summary>
        IEnumerator RopeAlbum(string name)
        {
            var pl = Pl; var isl = Isl;
            float yaw = pl.yaw; int view = GameSettings.thirdPersonOverride;
            GameSettings.thirdPersonOverride = 0;
            pl.ParkourPrompt();                       // the line of the keys, as in a game (the test's own F checks leave theirs on the screen)
            Face(isl.RopePointAt(pl.RopeDepth));
            float toRope = pl.yaw;
            foreach (var (suffix, turn, pitch) in new[] { ("", 0f, 0.05f), ("_su", 0f, -0.9f), ("_giu", 0f, 0.8f), ("_lato", 1.1f, 0.25f) })
            {
                pl.yaw = toRope + turn; pl.pitch = pitch;
                yield return new WaitForSeconds(0.15f);
                Shot(name + suffix);
            }
            GameSettings.thirdPersonOverride = 1;
            pl.yaw = toRope - 0.9f; pl.pitch = 0.1f;
            yield return new WaitForSeconds(0.6f);
            Shot(name + "_terza");
            GameSettings.thirdPersonOverride = view;
            pl.yaw = yaw; pl.pitch = 0.05f;
            yield return null;
        }

        /// <summary>F chooses the rope when the player looks at it from where he stands, also up or down along it ('pitch', radians: negative looks up).</summary>
        IEnumerator RopeChosenLooking(string what, float pitch)
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            Face(isl.NearestRope(pl.cam.position, out _));
            yield return new WaitForSeconds(0.2f);
            Face(isl.NearestRope(pl.cam.position, out _));
            pl.pitch = pitch;
            yield return null; yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current is IslandPost post && post.kind == IslandPost.Kind.Rope;
            Check(what, chosen, chosen ? "" : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}; l'occhio sta a {Vector3.Distance(isl.NearestRope(pl.cam.position, out _), pl.cam.position):F1} m dalla corda alla sua altezza");
        }

        IEnumerator RopeView()
        {
            var gm = Gm; var pl = Pl; var isl = Isl;
            Check("corda: la partita ha l'isola volante", isl != null && DesertIslandBody.Active, isl == null ? "senza isola" : "");
            if (isl == null) yield break;
            var cc = pl.GetComponent<CharacterController>();
            Time.timeScale = 1f;
            PlayerController.holdLook = true;
            PlayerController.botCrouch = false;
            float lowestHands = isl.RopeLowestHands;

            // ---------------------------------------------------------------- F wherever one looks along the rope
            yield return PutAtRopeTop(isl);
            yield return RopeChosenLooking("corda: sul molo F aggancia anche guardando in su lungo la corda", -1.05f);
            yield return RopeChosenLooking("corda: sul molo F aggancia anche guardando in giu' lungo la corda", 0.75f);

            // ---------------------------------------------------------------- down from the jetty: the line does it, with the keys left alone, while one looks about
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo");
            var down = new RopeStats();
            yield return RopeRun("giu", 0f, () => false, 30f, down, new[] { 25f, 90f }, false, 2.5f);
            yield return WaitFor(() => cc.isGrounded, 4f);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("giu, isola ferma", down));
            Check("corda: agganciati dal molo la corda cala da sola fino a terra, senza premere nulla, in meno di 20 s", !pl.OnRope && down.seconds < 20f && cc.isGrounded && down.topSpeed > 15f, RopeReport("giu", down));
            Check("corda: arrivati a terra si e' in piedi, non accovacciati", !pl.OnRope && !pl.IsCrouching, $"accovacciato {pl.IsCrouching}, sulla corda {pl.OnRope}");
            Check("corda: scendendo l'occhio non salta (appeso si sposta di lato meno di 2 m/s)", down.hangFrames > 30 && down.maxSideSpeed < 2f, RopeReport("giu", down));
            Check("corda: scendendo la corda non occupa mai piu' di 12 gradi della vista", down.hangFrames > 30 && down.maxAngle < 12f, RopeReport("giu", down));
            Check("corda: guardandosi attorno il corpo non gira attorno alla corda", down.haveBeside && down.besideDrift < 0.1f, RopeReport("giu", down));
            Check("corda: appesi si tiene l'arma in mano", down.hangFrames > 30 && down.maxStow < 0.05f, RopeReport("giu", down));

            // ---------------------------------------------------------------- up from the foot, looking up at the island as one would
            Vector3 foot = isl.RopeFoot;
            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            yield return GoTo(foot.x + 0.7f, foot.z + 0.9f, 2f);
            Time.timeScale = 1f;
            yield return RopeChosenLooking("corda: a terra F aggancia anche guardando in su verso l'isola", -1.15f);
            yield return UseRope("corda: a terra");
            var up = new RopeStats();
            float len = isl.RopeLength;
            yield return RopeRun("su", 0f, () => false, 30f, up, new[] { len - 20f, len * 0.5f }, true);
            yield return WaitFor(() => cc.isGrounded, 4f);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("su, isola ferma", up));
            var landed = isl.LocalOf(pl.transform.position);
            Check("corda: agganciati da terra la corda tira su da sola fino al molo in meno di 20 s, oltre i 15 m/s", !pl.OnRope && up.seconds < 20f && up.topSpeed > 15f && isl.Carries(pl.transform.position), RopeReport("su", up));
            Check("corda: in cima si posa sul molo, in piedi", !pl.OnRope && cc.isGrounded && !pl.IsCrouching && Mathf.Abs(landed.y - DesertIsland.DeckY) < 0.4f && Flat(landed, new Vector3(DesertIsland.RopeX, 0f, DesertIsland.LandingZ)) < 1.6f,
                $"accovacciato {pl.IsCrouching}, a {landed:F1}");
            Check("corda: salendo l'occhio non salta (appeso si sposta di lato meno di 2 m/s)", up.hangFrames > 30 && up.maxSideSpeed < 2f, RopeReport("su", up));
            Check("corda: salendo la corda non occupa mai piu' di 12 gradi della vista", up.hangFrames > 30 && up.maxAngle < 12f, RopeReport("su", up));

            // ---------------------------------------------------------------- the keys: C holds still, W and S choose the way, Space and the hook key let go
            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo, per provare i tasti");
            yield return new WaitForSeconds(2f);
            pl.ParkourPrompt();
            Shot("corda_presa");                      // what one sees going down, the head left where it was when F was pressed
            PlayerController.botCrouch = true;
            yield return new WaitForSeconds(0.8f);
            float held0 = pl.RopeDepth;
            yield return new WaitForSeconds(1.5f);
            float held1 = pl.RopeDepth;
            PlayerController.botCrouch = false;
            Check("corda: tenendo C ci si ferma appesi", pl.OnRope && held0 > 8f && Mathf.Abs(held1 - held0) < 0.2f, $"sulla corda {pl.OnRope}, a {held0:F1} e poi {held1:F1} m dalla puleggia, {pl.RopeClimbSpeed:F1} m/s");
            var tap = new RopeStats();
            yield return RopeRun("tasti_su", 1f, () => false, 0.4f, tap, null, true);
            float after = pl.RopeDepth;
            yield return new WaitForSeconds(0.4f);
            Check("corda: un tocco di W inverte e la corda continua a salire da sola", pl.OnRope && pl.RopeDepth < after - 3f, $"dopo il tocco a {after:F1} m, poi a {pl.RopeDepth:F1} m dalla puleggia");
            yield return RopeRun("tasti_giu", -1f, () => false, 1.2f, tap, null, false);
            Check("corda: S fa tornare a scendere", pl.OnRope && pl.RopeClimbSpeed < -5f, $"a {pl.RopeDepth:F1} m dalla puleggia, {pl.RopeClimbSpeed:F1} m/s");
            pl.parkourTestJump = true;
            yield return null; yield return null;
            Check("corda: Spazio sgancia con un saltino e basta: nello stesso colpo niente secondo salto in aria e niente tuta alare", !pl.OnRope && !pl.AirJumpUsed && !pl.Gliding,
                $"sulla corda {pl.OnRope}, secondo salto usato {pl.AirJumpUsed}, planata {pl.Gliding}");

            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo, per il tasto del rampino");
            yield return new WaitForSeconds(1.2f);
            pl.grappleTestPressed = true;
            yield return null; yield return null; yield return null;
            Check("corda: il tasto del rampino sgancia dalla corda, senza lanciare un altro rampino", !pl.OnRope && !pl.GrappleVisible, $"sulla corda {pl.OnRope}, rampino fuori {pl.GrappleVisible}");

            // ---------------------------------------------------------------- the grappling hook aimed at the rope, from the sand
            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            foot = isl.RopeFoot;
            yield return GoTo(foot.x + 12f, foot.z + 5f, 2f);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
            float aimDepth = isl.RopeLength - 10f;
            Face(isl.RopePointAt(aimDepth));
            yield return null;
            Face(isl.RopePointAt(aimDepth));
            yield return null;
            pl.grappleTestPressed = true;
            yield return WaitFor(() => pl.OnRope, 3f);
            bool hooked = pl.OnRope;
            float from = pl.RopeDepth;
            yield return new WaitForSeconds(0.35f);
            pl.ParkourPrompt();
            Shot("corda_rampino");
            yield return new WaitForSeconds(0.85f);
            Check("corda: il rampino puntato sulla corda da 13 m ci porta sulla corda, che poi tira su", hooked && pl.OnRope && pl.RopeDepth < from - 8f, hooked ? $"agganciati a {from:F0} m dalla puleggia, dopo 1,2 s a {pl.RopeDepth:F0} m" : $"non agganciati; rampino fuori {pl.GrappleVisible}");
            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));

            // ---------------------------------------------------------------- the same from the deck, far from the jetty: first to the rope, and only there down
            pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.PlateauZ0 + 14f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return new WaitForSeconds(0.5f);
            float far = Flat(pl.transform.position, isl.RopeTop);
            Face(isl.RopePointAt(1.5f));
            yield return null;
            Face(isl.RopePointAt(1.5f));
            yield return null;
            pl.grappleTestPressed = true;
            yield return WaitFor(() => pl.OnRope, 3f);
            bool fromDeck = pl.OnRope;
            var pull = new RopeStats();
            float lowestFeet = float.MaxValue, t1 = Time.time;
            bool pictured = false;
            while (pl.OnRope && pl.RopeStateName == "Grab" && Time.time - t1 < 6f)
            {
                lowestFeet = Mathf.Min(lowestFeet, isl.LocalOf(pl.transform.position).y);
                yield return null;
                RopeSample(pull, pl, isl);
                if (!pictured && Time.time - t1 > 1.2f) { pictured = true; pl.ParkourPrompt(); Shot("corda_piazzale"); }          // half way along the jetty, pulled by the cable
            }
            float took = Time.time - t1;
            yield return new WaitForSeconds(0.8f);
            Check("corda: dal piazzale il rampino porta fino alla corda senza passare sotto il molo, a meno di 20 m/s, e solo li' comincia a scendere",
                fromDeck && far > 25f && lowestFeet > DesertIsland.DeckY - 1f && pull.maxBlendSpeed < 20f && pl.OnRope && pl.RopeClimbSpeed < -5f,
                fromDeck ? $"da {far:F0} m, {took:F1} s per arrivare, i piedi al piu' basso a {lowestFeet:F1} m dal piano, {pull.maxBlendSpeed:F1} m/s, poi {pl.RopeClimbSpeed:F1} m/s sulla corda" : $"non agganciati da {far:F0} m; rampino fuori {pl.GrappleVisible}");
            if (pl.OnRope) pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));

            // ---------------------------------------------------------------- twelve men: the island goes at 4.4 m/s and the rope trails
            while (isl.Men < DesertIslandBody.Max) isl.AddMan();
            Time.timeScale = 3f;
            yield return WaitFor(() => isl.Speed > DesertIsland.TargetSpeed(DesertIslandBody.Max) - 0.05f, 60f);
            Time.timeScale = 1f;
            yield return PutAtRopeTop(isl);
            yield return UseRope("corda: sul molo, con l'isola in moto");
            var moving = new RopeStats();
            float d0 = pl.RopeDepth;
            yield return RopeRun("moto", 0f, () => !pl.OnRope || pl.RopeDepth > d0 + 90f, 20f, moving, new[] { d0 + 40f }, false, 1.5f);
            Debug.Log("[PryingEyes] desertotest corda: " + RopeReport("giu, isola a 4,4 m/s", moving));
            Check("corda: con l'isola a 4,4 m/s l'occhio non salta (appeso, di lato meno di 2 m/s nel riferimento dell'isola)", moving.hangFrames > 30 && moving.maxSideSpeed < 2f, RopeReport("moto", moving));
            Check("corda: con l'isola in moto la corda non occupa mai piu' di 12 gradi della vista", moving.hangFrames > 30 && moving.maxAngle < 12f, RopeReport("moto", moving));
            Check("corda: prendere la corda con l'isola in moto non strappa l'occhio (al piu' 20 m/s mentre la si prende)", moving.maxBlendSpeed < 20f, RopeReport("moto", moving));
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
