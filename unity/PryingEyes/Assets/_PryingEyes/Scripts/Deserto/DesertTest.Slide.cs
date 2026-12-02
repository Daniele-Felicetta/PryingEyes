#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly scivolo: the slide of the flying island (Scripts/Deserto/DesertIslandBody.Slide.cs and .SlideBuild.cs, Rules/Desert/DesertSlide.cs), played as a player would play it. The island is going (three
    /// men) when the lever is pulled: it stops, the chute is planned from the sand under it and comes out piece by piece with the barrier down, the lift is blocked meanwhile, and when it is all out the barrier goes
    /// up. Then the chute itself, with rays: the deck is where it looks, to a few centimetres, along the whole length; the walls are as high and as near as they look; the foot runs into the sand. A bike is ridden
    /// at it at 79 km/h and brought down to the limit before the rim; it rides the whole chute at the limit with no crash, never off the deck and never in the air, and arrives on the sand; a person walks down it.
    /// Somebody on it stops it from going back; with nobody it goes back by itself (a bike left on it is taken to the sand first), and goes out again if somebody gets on while it goes back. With
    /// <c>-desertshots</c> the photos.</summary>
    public sealed partial class DesertTest
    {
        sealed class ChuteRide { public float speedAtRim, maxSpeedOnChute, maxLateral, time, air, sMax, endGap; public int crashes; }

        /// <summary>Rides down the chute from where the bike stands: holds the throttle (and the turbo), steers to keep to the axis, and records what happens. 'speed0' puts the bike at that speed first, as if it
        /// had been ridden up to it (the strip before the rim is too short to reach 79 km/h).</summary>
        IEnumerator RideDown(ChuteRide r, float speed0, bool boost, float timeout)
        {
            var pl = Pl; var isl = Isl;
            float t0 = Time.time, prevCool = 0f, total = 0f; bool rimSeen = false;
            if (speed0 > 0f) pl.RideTestSpeed(speed0);
            while (pl.Riding && Time.time - t0 < timeout)
            {
                isl.SlideFrame(pl.transform.position, out float s, out float t);
                Vector3 want = isl.SlideSurfacePoint(Mathf.Min(s + 18f, isl.SlideTotal + 40f), 0f) - pl.transform.position; want.y = 0f;
                float diff = Mathf.DeltaAngle(pl.RideHeading * Mathf.Rad2Deg, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg);
                DesertBike.botSteer = Mathf.Clamp(diff / 25f, -1f, 1f); DesertBike.botThrottle = 1f; DesertBike.botBoost = boost;
                yield return null;
                isl.SlideFrame(pl.transform.position, out s, out t);
                float v = pl.RideSpeed;
                if (!rimSeen && s >= 0f) { rimSeen = true; r.speedAtRim = v; }
                if (s >= 0f && s <= isl.SlidePlan.length) { r.maxSpeedOnChute = Mathf.Max(r.maxSpeedOnChute, v); r.maxLateral = Mathf.Max(r.maxLateral, Mathf.Abs(t)); }
                r.sMax = Mathf.Max(r.sMax, s);
                float cool = pl.RideCrashCooldown;
                if (cool > 0.7f && prevCool <= 0.7f) r.crashes++;
                prevCool = cool;
                total += Time.deltaTime;
                if (!pl.RideGrounded) r.air += Time.deltaTime;
                if (s > isl.SlideTotal + 25f) break;
            }
            r.time = Time.time - t0;
            r.air = total > 0f ? r.air / total : 0f;
            Vector3 p = pl.transform.position;
            r.endGap = p.y - DesertWorld.Height(p.x, p.z);
            DesertBike.BotReset();
        }

        IEnumerator SlideCheck()
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero; DesertBike.BotReset();
            Time.timeScale = 1f;
            var cc = pl.GetComponent<CharacterController>();
            var lever = isl != null ? isl.SlideLeverSpot : null;
            Check("scivolo: l'isola ha la leva dello scivolo, lo scivolo e' ritirato e l'ascensore e' al molo", lever != null && isl.SlideStateNow == DesertIslandBody.SlideState.Retracted && !isl.SlideOut && isl.LiftState == DesertLift.State.Docked && !isl.HoldIsland,
                lever == null ? "senza isola o senza leva" : $"stato {isl.SlideStateNow}, ascensore {isl.LiftState}, isola trattenuta {isl.HoldIsland}");
            if (lever == null) yield break;

            // ---------------------------------------------------------------- the lever
            Vector3 stand = DesertIslandBody.SlideLeverPosition + new Vector3(-1.6f, 0.06f, 0f);
            pl.Teleport(isl.WorldOf(stand));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(lever.Point); yield return new WaitForSeconds(0.2f); Face(lever.Point); yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)lever;
            string prompt = chosen ? lever.Prompt : "";
            Check("scivolo: sull'apron, alla leva, F sceglie la leva e dice cosa fa e che l'isola si ferma", chosen && prompt.StartsWith("CALA LO SCIVOLO") && prompt.Contains("L'isola si ferma"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}");

            // ---------------------------------------------------------------- the island goes; the lever stops it and the chute comes out
            for (int i = 0; i < 3; i++) isl.AddMan();
            yield return WaitFor(() => isl.Speed > 0.8f, 60f);
            float speedAtLever = isl.Speed, pathAtLever = isl.Path;
            pl.Teleport(isl.WorldOf(stand));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(lever.Point); yield return new WaitForSeconds(0.1f); Face(lever.Point); yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)lever;
            if (chosen) Interact.TryUse();
            yield return null;
            Check("scivolo: tirata la leva l'isola e' frenata subito (e lo scivolo aspetta che sia ferma)", chosen && isl.SlideAsked && isl.HoldIsland && isl.SlideStateNow == DesertIslandBody.SlideState.Retracted,
                $"F ha scelto la leva {chosen}, richiesta {isl.SlideAsked}, isola trattenuta {isl.HoldIsland}, stato {isl.SlideStateNow}, {speedAtLever:F2} m/s");
            yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Deploying, 60f);
            Check("scivolo: lo scivolo parte solo a isola ferma, pianificato dalla sabbia di sotto, e la sabbia in fondo e' tenuta pronta", isl.SlideStateNow == DesertIslandBody.SlideState.Deploying && isl.Speed < 0.005f && isl.SlidePlan.ok && DesertTerrain.Pins.Count > 0,
                $"stato {isl.SlideStateNow}, {isl.Speed:F3} m/s (andava a {speedAtLever:F2}, frenata in {isl.Path - pathAtLever:F1} m), piano ok {isl.SlidePlan.ok} ({isl.SlidePlan.why}), direzione {isl.SlidePlan.yaw:F0} gradi, lungo {isl.SlidePlan.length:F0} m, punti tenuti {DesertTerrain.Pins.Count}");
            float tOut = Time.time;
            string liftNo = isl.LiftRequestDescent();
            Check("scivolo: finche' si cala la sbarra e' abbassata e l'ascensore e' bloccato", isl.SlideGate < 0.05f && liftNo != null && liftNo.Contains("scivolo") && isl.LiftState == DesertLift.State.Docked && !isl.LiftAsked, $"sbarra {isl.SlideGate:F2}, risposta dell'ascensore '{liftNo}'");
            yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Out, 40f);
            yield return WaitFor(() => isl.SlideReady, 5f);
            float outTime = Time.time - tOut;
            Check("scivolo: esce in meno di 20 s, tratto dopo tratto fino alla sabbia, e la sbarra si alza", isl.SlideReady && outTime < 20f && isl.SlideBuiltPieces == Mathf.Max(0, isl.SlideBuiltPieces) && isl.SlideBuiltPieces > 8 && Mathf.Abs(isl.SlideHead - isl.SlideTotal) < 0.01f,
                $"stato {isl.SlideStateNow}, {outTime:F1} s, {isl.SlideBuiltPieces} tratti, testa a {isl.SlideHead:F0} di {isl.SlideTotal:F0} m, sbarra {isl.SlideGate:F2}");
            if (!isl.SlideReady) yield break;

            // ---------------------------------------------------------------- the chute: where it looks to be, with rays
            float total = isl.SlideTotal, len = isl.SlidePlan.length, hw = DesertSlide.Width * 0.5f;
            Vector3 dir = isl.SlideDirection, left = new Vector3(-dir.z, 0f, dir.x);
            int rays = 0, misses = 0; float worstDeck = 0f, worstDeckAt = 0f;
            for (float s = -2f; s <= len - 3f; s += 1f)
                foreach (float u in new[] { -1.8f, 0f, 1.8f })
                {
                    Vector3 p = isl.SlideSurfacePoint(s, u);
                    rays++;
                    if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 4f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) { misses++; continue; }
                    float err = Mathf.Abs(h.point.y - isl.SlideSurfaceY(s));
                    if (err > worstDeck) { worstDeck = err; worstDeckAt = s; }
                }
            Check("scivolo: il ponte c'e' dove si vede, per tutta la lunghezza, a pochi centimetri (nessun buco, nessun gradino)", misses == 0 && worstDeck < 0.04f, $"{rays} raggi, {misses} a vuoto, scarto massimo {worstDeck * 100f:F1} cm (a {worstDeckAt:F0} m)");
            int wallRays = 0, wallMiss = 0; float worstWallIn = 0f, worstWallTop = 0f;
            for (float s = 2f; s <= len - 6f; s += 7f)
                foreach (float sg in new[] { -1f, 1f })
                {
                    Vector3 mid = isl.SlideSurfacePoint(s, 0f) + Vector3.up * 0.6f;
                    wallRays++;
                    if (!Physics.Raycast(mid, left * sg, out var h, 3.5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) { wallMiss++; continue; }
                    worstWallIn = Mathf.Max(worstWallIn, Mathf.Abs(h.distance - hw));
                    Vector3 top = isl.SlideSurfacePoint(s, sg * (hw + 0.15f)) + Vector3.up * (DesertSlide.RailHeight + 2f);
                    if (Physics.Raycast(top, Vector3.down, out var th, DesertSlide.RailHeight + 4f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) worstWallTop = Mathf.Max(worstWallTop, Mathf.Abs(th.point.y - (isl.SlideSurfaceY(s) + DesertSlide.RailHeight)));
                    else wallMiss++;
                }
            Check("scivolo: i muri ci sono, a destra e a sinistra, vicini come sembrano, e sopra il muro che si vede la barriera continua (invisibile) fino a 4,5 m", wallMiss == 0 && worstWallIn < 0.06f && worstWallTop < 0.08f && DesertSlide.RailHeight > DesertSlide.WallHeight + 3f,
                $"{wallRays} muri provati, {wallMiss} mancati, la faccia interna scarta {worstWallIn * 100f:F1} cm, la cima della barriera {worstWallTop * 100f:F1} cm da {DesertSlide.RailHeight:F1} m (il muro che si vede e' {DesertSlide.WallHeight:F2} m)");
            Vector3 foot = isl.SlideSurfacePoint(len, 0f), beyond = isl.SlideSurfacePoint(len + 4f, 0f);
            float sandAtFoot = DesertWorld.Height(foot.x, foot.z), sandBeyond = DesertWorld.Height(beyond.x, beyond.z);
            bool hitFoot = Physics.Raycast(foot + Vector3.up * 3f, Vector3.down, out var hf, 6f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
            bool hitBeyond = Physics.Raycast(beyond + Vector3.up * 3f, Vector3.down, out var hb, 6f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
            Check("scivolo: in fondo il ponte entra nella sabbia senza stacco (e la sabbia sotto e' costruita, con il suo collider)", hitFoot && hitBeyond && Mathf.Abs(hf.point.y - Mathf.Max(foot.y, sandAtFoot)) < 0.3f && Mathf.Abs(hb.point.y - sandBeyond) < 0.35f && isl.SlideSurfaceY(len + 4f) < sandBeyond - 0.4f && foot.y - sandAtFoot < DesertSlide.Clearance + 0.1f,
                $"al contatto il ponte e' {foot.y - sandAtFoot:F2} m sopra la sabbia (raggio {(hitFoot ? hf.point.y - foot.y : float.NaN):F2}), 4 m oltre e' {sandBeyond - isl.SlideSurfaceY(len + 4f):F2} m sotto (raggio sulla sabbia {(hitBeyond ? hb.point.y - sandBeyond : float.NaN):F2}), la sabbia sale di {isl.SlidePlan.endRise:F0} gradi");
            if (shots) yield return SlideShots();

            // ---------------------------------------------------------------- somebody on it: it does not go back
            pl.Teleport(isl.SlideSurfacePoint(80f, 0f) + Vector3.up * 0.1f);
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            string noRetract = isl.SlideRequestRetract(), onPrompt = lever.Prompt;
            Check("scivolo: con qualcuno sullo scivolo non si ritira, e la leva lo dice", noRetract != null && noRetract.Contains("qualcuno") && onPrompt.StartsWith("LO SCIVOLO È IN USO") && isl.SlideStateNow == DesertIslandBody.SlideState.Out && cc.isGrounded,
                $"risposta '{noRetract}', leva '{onPrompt.Replace("\n", " / ")}', stato {isl.SlideStateNow}, a terra {cc.isGrounded}");

            // ---------------------------------------------------------------- a person walks down it
            yield return null;
            pl.Teleport(isl.SlideSurfacePoint(20f, 0f) + Vector3.up * 0.1f);
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            PlayerController.holdLook = false; PlayerController.botDir = dir;
            float s00 = SlideS(pl.transform.position), tFoot0 = Time.time, groundedFrames = 0, frames = 0, worstOff = 0f, worstLat = 0f;
            while (Time.time - tFoot0 < 4f)
            {
                yield return null;
                frames++; if (cc.isGrounded) groundedFrames++;
                Vector3 p = pl.transform.position;
                isl.SlideFrame(p, out float s, out float t);
                worstOff = Mathf.Max(worstOff, Mathf.Abs(p.y - isl.SlideSurfaceY(s)));
                worstLat = Mathf.Max(worstLat, Mathf.Abs(t));
            }
            float walked = SlideS(pl.transform.position) - s00;
            PlayerController.botDir = Vector3.zero; PlayerController.holdLook = true;
            Check("scivolo: a piedi si scende per lo scivolo, sempre a terra e sempre in mezzo ai muri", walked > 14f && groundedFrames / Mathf.Max(1f, frames) > 0.9f && worstOff < 0.7f && worstLat < hw,
                $"in 4 s {walked:F1} m giu', a terra nel {groundedFrames / Mathf.Max(1f, frames) * 100f:F0}% dei fotogrammi, mai a piu' di {worstOff * 100f:F0} cm dal ponte, mai a piu' di {worstLat:F2} m dal centro (i muri sono a {hw:F1})");

            // ---------------------------------------------------------------- a person walks at the wall, on both sides: the wall holds the body (it is solid for the controller and not only for the rays)
            {
                float farthest = 0f; bool reachedBoth = true; string how = "";
                foreach (float side in new[] { 1f, -1f })
                {
                    pl.Teleport(isl.SlideSurfacePoint(100f, 0f) + Vector3.up * 0.1f);
                    yield return null;
                    yield return WaitFor(() => cc.isGrounded, 3f);
                    PlayerController.holdLook = false; PlayerController.botDir = left * side;
                    float tw = Time.time, far = 0f;
                    while (Time.time - tw < 2.5f) { yield return null; isl.SlideFrame(pl.transform.position, out _, out float tt); far = Mathf.Max(far, Mathf.Abs(tt)); }
                    PlayerController.botDir = Vector3.zero; PlayerController.holdLook = true;
                    farthest = Mathf.Max(farthest, far); reachedBoth &= far > hw - 0.7f; how += $" {(side > 0 ? "a sinistra" : "a destra")} {far:F2} m;";
                }
                Check("scivolo: a piedi contro il muro, da una parte e dall'altra, ci si ferma (il muro regge il corpo, non solo i raggi)", reachedBoth && farthest < hw, $"fin dove si arriva:{how} i muri sono a {hw:F1}");
            }

            // ---------------------------------------------------------------- a bike at 79 km/h: brought down before the rim, held to the limit on the chute
            Vector3 pastFoot = Vector3.zero;
            ResetGarage();
            SetPoints(0);
            yield return Frames(3);
            yield return WaitFor(() => FirstBike() != null && FirstBike().Settled, 5f);
            var bike = FirstBike();
            float heading = Mathf.Atan2(dir.x, dir.z);
            Vector3 startLocal = isl.LocalOf(isl.SlideSurfacePoint(-30f, 0f));
            bike.Park(isl.WorldOf(new Vector3(startLocal.x, 0.05f, startLocal.z)), heading);
            bike.Reattach();
            yield return Frames(2);
            bool mounted = false;
            yield return MountByUse(bike, "scivolo: la moto prima dell'arco", ok => mounted = ok);
            Check("scivolo: si sale in sella alla moto, sull'apron davanti allo scivolo", mounted && pl.RideGrounded && isl.Carries(pl.transform.position), $"in sella {pl.Riding}");
            if (mounted)
            {
                var ride = new ChuteRide();
                yield return RideDown(ride, 22f, true, 70f);
                float limit = DesertSlide.HorizontalLimit;
                Check("scivolo: la moto arriva al bordo a 79 km/h e viene frenata prima dell'arco: al bordo va al limite, sullo scivolo non lo supera", ride.speedAtRim > 0f && ride.speedAtRim <= limit + 0.5f && ride.maxSpeedOnChute <= limit + 0.5f && ride.maxSpeedOnChute > limit - 3f,
                    $"al bordo {ride.speedAtRim:F1} m/s ({ride.speedAtRim * 3.6f:F0} km/h), sullo scivolo al massimo {ride.maxSpeedOnChute:F1} m/s (il limite e' {limit:F1} m/s = {limit * 3.6f:F0} km/h in orizzontale, {DesertSlide.SpeedLimit:F0} m/s lungo la pendenza)");
                Check("scivolo: tutto lo scivolo in sella, senza urti e senza staccarsi dal ponte, sempre dentro i muri", ride.crashes == 0 && ride.air < 0.03f && ride.maxLateral < hw - 0.2f && ride.sMax > total, $"{ride.crashes} urti, in aria il {ride.air * 100f:F1}%, mai a piu' di {ride.maxLateral:F2} m dal centro (i muri sono a {hw:F1}), arrivato a {ride.sMax:F0} di {total:F0} m in {ride.time:F1} s");
                Check("scivolo: in fondo la moto passa sulla sabbia senza fermarsi e senza staccarsi", pl.Riding && pl.RideGrounded && ride.endGap < 0.6f && Mathf.Abs(pl.RideSpeed) > 4f, $"in sella {pl.Riding}, a terra {pl.RideGrounded}, {ride.endGap:F2} m sopra la sabbia, {pl.RideSpeed:F1} m/s");
                var swept = DesertScatter.I.StandingOn(isl.SlideClearFrom, isl.SlideClearTo, DesertSlide.Width * 0.5f + 1f);
                Check("scivolo: al piede dello scivolo e davanti, niente della sabbia da urtare o che lo attraversi (sassi, cespugli, alberi)", swept.drawn == 0 && swept.solid == 0, $"li' ci sono {swept.grow} cose della sabbia, se ne disegnano {swept.drawn}, se ne urtano {swept.solid}");
                // a world where nothing grows at the foot proves nothing above: the strip itself is looked at too, on the foot and 20 m past it, where the bike goes on
                pastFoot = isl.SlideFootWorld + isl.SlideDirection * 20f;
                Check("scivolo: la striscia tenuta sgombra copre il piede e 20 m oltre", DesertScatter.I.KeptClear(isl.SlideFootWorld) && DesertScatter.I.KeptClear(pastFoot),
                    $"al piede {DesertScatter.I.KeptClear(isl.SlideFootWorld)}, 20 m oltre {DesertScatter.I.KeptClear(pastFoot)}, da {isl.SlideClearFrom:F0} a {isl.SlideClearTo:F0}");
                yield return StopAndDismount();
            }
            else yield break;

            // ---------------------------------------------------------------- Use on a moving bike (the leap of BikeJump) is refused up here: the bike brakes and the rider steps off when it is slow
            {
                // At 49 km/h the leap goes 1.5 m up with the speed of the bike, and the chute drops away under it (24 degrees): over it the arc is up to 5 m over the deck, higher than any wall (in the first version of this
                // test, with a barrier of 4.5 m, a rider thrown at the wall at 35 degrees went over it in one run in two). So the leap is not made on the island, on the lift or on the slide: eight tries, from each side,
                // along the chute and at an angle to the walls, at several places along it
                float[] tryS = { 60f, 69f, 78f, 87f, 96f, 105f, 114f, 123f };
                float[] tryLat = { 0f, -1.5f, 1.5f, -1.0f, 1.0f, -1.7f, 1.7f, 0f };
                float[] tryAngle = { 0f, 35f, -35f, 20f, -20f, 42f, -42f, 10f };
                int stayed = 0; string summary = "", wrong = "";
                for (int k = 0; k < tryS.Length; k++)
                {
                    var r = new LeapResult();
                    yield return UseOnChute(tryS[k], tryLat[k], tryAngle[k], r);
                    if (r.ok) stayed++; else wrong += " " + r.text;
                    summary += $" [{r.summary}]";
                }
                Check("scivolo: Usa in sella sullo scivolo a 49 km/h, dritti o di sbieco verso i muri, non fa saltare: la moto frena, il pilota scende quando e' lenta e resta sul ponte, dentro i muri", stayed == tryS.Length,
                    $"{stayed} prove su {tryS.Length} come devono; (da, angolo: quanto in alto sul ponte al massimo, fin dove dal centro, in quanti secondi e' sceso):{summary}{(wrong.Length > 0 ? " -- andate male:" + wrong : "")}");
            }

            // ---------------------------------------------------------------- nobody on it: it goes back by itself (after a bike that was left on it has been taken to the sand)
            bike.Park(isl.SlideSurfacePoint(100f, 0f) + Vector3.up * 0.05f, heading);
            bike.Reattach();
            Vector3 away = isl.SlideSurfacePoint(len + 40f, 0f);
            pl.Teleport(new Vector3(away.x, DesertWorld.Height(away.x, away.z) + 0.1f, away.z));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 6f);
            float tAway = Time.time;
            yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Retracting || isl.SlideStateNow == DesertIslandBody.SlideState.Retracted, 60f);
            float waited = Time.time - tAway;
            Check("scivolo: se nessuno e' sopra o vicino lo scivolo si ritira da solo dopo il tempo giusto, e la sbarra si abbassa prima", isl.SlideStateNow == DesertIslandBody.SlideState.Retracting && waited > DesertSlide.Piece && waited < 40f && isl.SlideGate < 0.05f,
                $"stato {isl.SlideStateNow}, dopo {waited:F1} s, sbarra {isl.SlideGate:F2}");
            Vector3 bikeAt = bike.transform.position;
            float bikeGap = bikeAt.y - DesertWorld.Height(bikeAt.x, bikeAt.z);
            Check("scivolo: la moto lasciata sullo scivolo e' stata portata sulla sabbia in fondo, prima che si ritirasse", !isl.OnSlide(bikeAt, 3f, 5f) && bikeGap < 1.0f && Flat(bikeAt, isl.SlideFootWorld) < 40f && !bike.InUse,
                $"la moto e' a {bikeGap:F2} m dalla sabbia, a {Flat(bikeAt, isl.SlideFootWorld):F0} m dal piede, sullo scivolo {isl.OnSlide(bikeAt, 3f, 5f)}");

            // somebody gets on while it goes back: it goes out again
            yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Retracting && isl.SlideHead < total - 40f, 30f);
            pl.Teleport(isl.SlideSurfacePoint(30f, 0f) + Vector3.up * 0.1f);
            yield return null;
            yield return WaitFor(() => isl.SlideStateNow != DesertIslandBody.SlideState.Retracting, 2f);
            Check("scivolo: se qualcuno sale mentre si ritira, lo scivolo torna fuori (non lo lascia a metz'aria)", isl.SlideStateNow == DesertIslandBody.SlideState.Deploying || isl.SlideStateNow == DesertIslandBody.SlideState.Out, $"stato {isl.SlideStateNow}, testa a {isl.SlideHead:F0} di {total:F0} m");
            yield return WaitFor(() => isl.SlideReady, 20f);
            Check("scivolo: e quando e' di nuovo tutto fuori la sbarra si rialza", isl.SlideReady, $"stato {isl.SlideStateNow}, sbarra {isl.SlideGate:F2}");

            // the lever takes it back now (the player is on the island again)
            Vector3 leverStand2 = isl.WorldOf(stand);
            pl.Teleport(leverStand2);
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(lever.Point); yield return new WaitForSeconds(0.2f); Face(lever.Point); yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)lever;
            prompt = chosen ? lever.Prompt : "";
            Check("scivolo: sull'isola, con lo scivolo libero, la leva dice che lo ritira e che l'isola riparte", chosen && prompt.StartsWith("RITIRA LO SCIVOLO") && prompt.Contains("L'isola riparte"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}");
            if (chosen) Interact.TryUse();
            yield return null;
            Check("scivolo: tirata la leva si abbassa la sbarra e lo scivolo comincia a ritirarsi", isl.SlideStateNow == DesertIslandBody.SlideState.Out && isl.SlideOut, $"stato {isl.SlideStateNow}");
            // a bike left on the pad in front of the rim, before the barrier is down and the bikes on the chute are taken away
            bike.Park(isl.SlideSurfacePoint(-1.2f, 0f) + Vector3.up * 0.05f, heading);
            Vector3 padLocal = isl.LocalOf(bike.transform.position);
            yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Retracted, 60f);
            yield return Frames(3);
            bool anyLeft = GameObject.Find("Scivolo") != null;
            float pathNow = isl.Path;
            yield return WaitFor(() => isl.Speed > 0.3f, 15f);
            Check("scivolo: ritirato, non resta niente, la sabbia in fondo e' lasciata andare e l'isola riparte", isl.SlideStateNow == DesertIslandBody.SlideState.Retracted && !anyLeft && !isl.SlideOut && DesertTerrain.Pins.Count == 0 && !isl.HoldIsland && isl.Speed > 0.3f && isl.Path > pathNow,
                $"stato {isl.SlideStateNow}, resti {anyLeft}, punti tenuti {DesertTerrain.Pins.Count}, isola trattenuta {isl.HoldIsland}, {isl.Speed:F2} m/s ({isl.Path - pathNow:F1} m dopo)");
            Check("scivolo: ritirato, la sabbia davanti al piede torna com'era", pastFoot != Vector3.zero && !DesertScatter.I.KeptClear(pastFoot), $"20 m oltre il piede di prima ancora tenuta sgombra: {DesertScatter.I.KeptClear(pastFoot)}");
            Vector3 padNow = isl.LocalOf(bike.transform.position);
            Check("scivolo: la moto lasciata sul pianerottolo davanti al bordo resta sull'isola, posata sul suolo (non e' portata sulla sabbia con quelle sullo scivolo)", isl.Carries(bike.transform.position) && Mathf.Abs(padNow.y - DesertIsland.DeckY) < 0.4f && Mathf.Abs(padNow.x - padLocal.x) < 0.5f && Mathf.Abs(padNow.z - padLocal.z) < 0.5f,
                $"nel riferimento dell'isola era a {padLocal:F2}, ora e' a {padNow:F2} (sull'isola {isl.Carries(bike.transform.position)})");
            string liftOk = isl.SlideLeverPrompt();
            Check("scivolo: ritirato, la leva torna a offrire lo scivolo e l'ascensore e' di nuovo libero", liftOk != null && liftOk.StartsWith("CALA LO SCIVOLO") && isl.LiftState == DesertLift.State.Docked && !isl.SlideOut, $"leva '{liftOk?.Replace("\n", " / ")}'");
            DesertBike.BotReset();
        }

        static float SlideS(Vector3 world) { Isl.SlideFrame(world, out float s, out _); return s; }

        sealed class LeapResult { public bool ok; public string summary, text; }

        /// <summary>One try of the Use key on a bike that goes down the chute at its speed limit: the bike is put on the deck at 's0' metres from the rim and 'lateral' metres from the axis (negative: right), turned 'angleDeg'
        /// degrees to the left (negative: to the right), the player mounts it and presses Use (<see cref="PlayerController.Dismount"/> with the leap, as the key does at 14 km/h or more). Up to eight seconds are watched: there must
        /// be no leap (the rider never more than 70 cm over the deck, <see cref="PlayerController.LeapCount"/> the same), he must not get further from the axis than the walls, and he must step off, on foot, on the deck.</summary>
        IEnumerator UseOnChute(float s0, float lateral, float angleDeg, LeapResult r)
        {
            var pl = Pl; var isl = Isl; var bike = FirstBike(); var cc = pl.GetComponent<CharacterController>();
            float hw = DesertSlide.Width * 0.5f, heading = Mathf.Atan2(isl.SlideDirection.x, isl.SlideDirection.z);
            bike.Park(isl.SlideSurfacePoint(s0, lateral) + Vector3.up * 0.05f, heading - angleDeg * Mathf.Deg2Rad);
            bike.Reattach();
            yield return Frames(2);
            pl.Mount(bike);
            yield return null;
            pl.RideTestSpeed(DesertSlide.HorizontalLimit - 0.4f);
            yield return null;
            bool riding = pl.Riding && pl.RideGrounded;
            int leapsBefore = pl.LeapCount;
            pl.Dismount(true);
            bool braking = pl.Riding;                          // the key did not throw him: he is still in the saddle, and the bike brakes
            float maxT = 0f, maxH = float.MinValue, t0 = Time.time, stepOff = -1f, maxDt = 0f;
            var trail = new System.Text.StringBuilder();
            int fr = 0;
            while (Time.time - t0 < 8f)
            {
                yield return null;
                Vector3 p = pl.transform.position;
                isl.SlideFrame(p, out float s, out float t);
                float h = p.y - isl.SlideSurfaceY(s);
                maxT = Mathf.Max(maxT, Mathf.Abs(t)); maxH = Mathf.Max(maxH, h); maxDt = Mathf.Max(maxDt, Time.deltaTime);
                if (stepOff < 0f && !pl.Riding) stepOff = Time.time - t0;
                if (fr++ % 20 == 0) trail.Append($" [{Time.time - t0:F2}s s {s:F0} lat {t:F2} alto {h:F2} {pl.RideSpeed:F1} m/s in sella {pl.Riding}]");
                if (stepOff >= 0f && Time.time - t0 > stepOff + 1f) break;
            }
            Vector3 pe = pl.transform.position;
            isl.SlideFrame(pe, out float sEnd, out float tEnd);
            float hEnd = pe.y - isl.SlideSurfaceY(sEnd);
            r.ok = riding && braking && pl.LeapCount == leapsBefore && maxH < 0.7f && maxT < hw && stepOff >= 0f && !pl.Riding && Mathf.Abs(tEnd) < hw && Mathf.Abs(hEnd) < 0.6f;
            r.summary = $"{lateral:F1}, {angleDeg:F0}: {maxH:F2} m, {maxT:F2} m, {stepOff:F1} s";
            r.text = $"(da {lateral:F1} m a {angleDeg:F0} gradi, s {s0:F0}: in sella {riding}, resta in sella dopo il tasto {braking}, salti {pl.LeapCount - leapsBefore}, al massimo {maxH:F2} m sul ponte e {maxT:F2} m dal centro, sceso dopo {stepOff:F1} s, alla fine a {tEnd:F2} m dal centro e {hEnd:F2} m sul ponte, fotogramma piu' lungo {maxDt * 1000f:F0} ms, traiettoria:{trail})";
            pl.Teleport(isl.SlideSurfacePoint(40f, 0f) + Vector3.up * 0.1f);
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
        }

        IEnumerator SlideShots()
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            var cc = pl.GetComponent<CharacterController>();
            Vector3 dir = isl.SlideDirection;
            float len = isl.SlidePlan.length;
            pl.Teleport(isl.SlideSurfacePoint(-14f, 0f) + Vector3.up * 0.06f);
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("scivolo_arco", 15.5f, isl.SlideSurfacePoint(2f, 0f) + Vector3.up * 3.5f, 0.9f);
            pl.Teleport(isl.SlideSurfacePoint(4f, 0f) + Vector3.up * 0.06f);
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("scivolo_discesa", 15.5f, isl.SlideSurfacePoint(160f, 0f), 0.9f);
            Vector3 down = isl.SlideSurfacePoint(len + 35f, 0f);
            pl.Teleport(new Vector3(down.x, DesertWorld.Height(down.x, down.z) + 0.1f, down.z));
            yield return WaitFor(() => cc.isGrounded, 6f);
            yield return Snap("scivolo_piede", 15.5f, isl.SlideSurfacePoint(len - 70f, 0f), 0.9f);
            yield return Snap("scivolo_sera", 21.8f, isl.SlideSurfacePoint(len - 70f, 0f), 1.4f);
        }
    }
}
#endif
