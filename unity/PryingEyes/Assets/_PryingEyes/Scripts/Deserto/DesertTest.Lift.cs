#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly ascensore: the lift of the flying island (Scripts/Deserto/DesertIslandBody.Lift.cs, Rules/Desert/DesertLift.cs), played as a player would play it. A bike is ridden along the lane onto the
    /// platform (and stopped softly before the gate), its rider gets off, the island is going when the lever is pulled: it stops, the platform runs along its rail and goes down, with the rider and the bike
    /// on it, and lands on the sand with its legs and its ramp. The bike is ridden down the ramp and back up onto the deck; the platform goes up again and the island goes on. Then the safety: the platform
    /// hovers over somebody who stands where it comes down, does not rise with somebody on its ramp, is called down from the sand with the handle at the foot of the rope and up from the apron with the pedestal,
    /// and goes back to its lane when nobody is near. With <c>-desertshots</c> the photos.</summary>
    public sealed partial class DesertTest
    {
        static Vector3 DeckAt(float u, float v, float up = 0.06f) => Isl.LiftPlatform.TransformPoint(new Vector3(u, up, v));

        /// <summary>The place on the platform's deck (u east of its west end, v north of its centre line) of a world point.</summary>
        static Vector2 DeckUV(Vector3 world) { Vector3 l = Isl.LocalOf(world); return new Vector2(l.x - DesertLift.PlatformX0, l.z - Isl.LiftRailZ); }

        /// <summary>Why F does not choose a thing: the aim, the first thing the ray meets, and where everything stands on the deck.</summary>
        static string WhyNot(IslandPost post)
        {
            var pl = Pl;
            Vector3 to = post.Point - pl.cam.position; float dist = to.magnitude;
            bool hit = Physics.Raycast(pl.cam.position, to / dist, out var h, dist, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
            string bikes = "";
            foreach (var b in DesertBike.All) if (b != null && !b.puppet) bikes += $" moto a {DeckUV(b.transform.position):F2} (muso {b.transform.eulerAngles.y:F0})";
            return $"; mira {Vector3.Dot(pl.cam.forward, to / dist):F2}, prompt '{post.Prompt}', raggio: {(hit ? h.collider.name + " (di " + (h.collider.transform.parent != null ? h.collider.transform.parent.name : "-") + ") a " + h.distance.ToString("F2") + " m su " + dist.ToString("F2") : "libero")}, giocatore sul ponte a {DeckUV(pl.transform.position):F2}, occhio a {DeckUV(pl.cam.position):F2} y {pl.cam.position.y - Isl.LiftDeckWorld.y:F2},{bikes}";
        }

        /// <summary>Gets on a parked bike from where the player stands (F chooses it, and sits him on it).</summary>
        IEnumerator MountFrom(DesertBike b, Vector3 from, string what, Action<bool> done)
        {
            var pl = Pl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            pl.Teleport(from);
            yield return null;
            yield return WaitFor(() => pl.GetComponent<CharacterController>().isGrounded, 3f);
            Face(b.Point);
            yield return new WaitForSeconds(0.2f);
            Face(b.Point);
            yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)b;
            Check(what + ": F sceglie la moto", chosen, chosen ? "" : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}, la moto e' a {Vector3.Distance(pl.cam.position, b.Point):F1} m dall'occhio");
            if (chosen) Interact.TryUse();
            yield return null;
            done(pl.Riding && pl.Bike == b);
        }

        /// <summary>Rides towards a place of the island's frame (it is where the island is, which is still while the lift is out and moves otherwise) until 'done' or the time is out; counts the crashes.</summary>
        IEnumerator RideLocal(Vector3 aimLocal, float speed, Func<bool> done, float timeout, Action<int, float> result)
        {
            var pl = Pl; var isl = Isl;
            int crashes = 0; float prevCool = 0f, air = 0f, t0 = Time.time, total = 0f;
            while (pl.Riding && Time.time - t0 < timeout)
            {
                Vector3 want = isl.WorldOf(aimLocal) - pl.transform.position; want.y = 0f;
                float diff = Mathf.DeltaAngle(pl.RideHeading * Mathf.Rad2Deg, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg);
                DesertBike.botSteer = Mathf.Clamp(diff / 25f, -1f, 1f);
                DesertBike.botThrottle = pl.RideSpeed < speed ? 1f : (pl.RideSpeed > speed + 2f ? -0.3f : 0f);
                yield return null;
                float cool = pl.RideCrashCooldown;
                if (cool > 0.7f && prevCool <= 0.7f) crashes++;
                prevCool = cool;
                total += Time.deltaTime;
                if (!pl.RideGrounded) air += Time.deltaTime;
                if (done()) break;
            }
            DesertBike.BotReset();
            result(crashes, total > 0f ? air / total : 0f);
        }

        /// <summary>Brakes to a stop and gets off, where the bike stands (it stays there: it is not sent home).</summary>
        IEnumerator StopAndDismount()
        {
            var pl = Pl;
            DesertBike.BotReset();
            if (pl.Riding)
            {
                DesertBike.botThrottle = -1f;
                yield return WaitFor(() => Mathf.Abs(pl.RideSpeed) < 0.5f, 6f);
                DesertBike.BotReset();
                pl.Dismount();
            }
            yield return null;
        }

        /// <summary>The way a player takes the vehicle down and up without ever getting off: the bike stands on the deck where it stops after riding on, and the console at that end is pulled from the saddle,
        /// twice (down, then up). The rider and the bike go with the platform all the way.</summary>
        IEnumerator LiftFromTheSaddle(DesertBike bike)
        {
            var pl = Pl; var isl = Isl;
            var east = isl.LiftConsoleEastSpot;
            yield return WaitFor(() => isl.LiftState == DesertLift.State.Docked && !isl.RailBusy && isl.LiftWestOpen, 10f);
            bike.Park(DeckAt(4.6f, 0f), Mathf.PI * 0.5f);          // where a bike ridden onto the platform comes to a stop, facing east
            bike.Reattach();
            yield return WaitFor(() => bike.Settled, 3f);
            bool sat = false;
            yield return MountFrom(bike, DeckAt(4.6f, 1.2f, 0.08f), "ascensore: la moto ferma sul ponte, per la leva dalla sella", ok => sat = ok);
            if (!sat) yield break;
            yield return new WaitForSeconds(0.4f);
            for (int way = 0; way < 2; way++)
            {
                Face(east.Point);
                yield return null;
                yield return null;
                string word = way == 0 ? "SCENDI CON L'ASCENSORE" : "SALI CON L'ASCENSORE";
                bool aimed = Interact.Tick(pl.cam, DesertIslandBody.UsableFromSaddle, 0.9f) && Interact.Current == (IInteract)east && east.Prompt.StartsWith(word);
                string why = aimed ? "" : WhyNot(east);
                pl.RideTestUse();
                yield return null;
                yield return null;
                bool asked = way == 0 ? isl.LiftAsked : isl.RaiseAsked;
                Check(way == 0 ? "ascensore: in sella, ferma sul ponte, la leva all'estremita' est si sceglie guardandola e F avvia la discesa senza scendere dalla moto"
                    : "ascensore: giu', dalla stessa sella, la leva dice che porta su e F avvia la risalita", aimed && asked && pl.Riding && pl.Bike == bike, $"scelta {aimed}, richiesta {asked}, in sella {pl.Riding}{why}");
                var goal = way == 0 ? DesertLift.State.Grounded : DesertLift.State.Docked;
                var moving = way == 0 ? DesertLift.State.Lowering : DesertLift.State.Raising;
                Vector3 rel0 = Vector3.zero; bool have = false; float worst = 0f, flying = 0f, frames = 0f, t0 = Time.time;
                while (isl.LiftState != goal && Time.time - t0 < 120f)
                {
                    yield return null;
                    if (isl.LiftState != moving) continue;
                    Vector3 rel = isl.LiftPlatform.InverseTransformPoint(pl.transform.position);
                    if (!have) { rel0 = rel; have = true; }
                    worst = Mathf.Max(worst, (rel - rel0).magnitude);
                    frames++; if (!pl.RideGrounded) flying++;
                }
                yield return WaitFor(() => way == 0 ? isl.LiftEastOpen : isl.LiftWestOpen, 4f);
                bool carried = isl.LiftState == goal && have && pl.Riding && pl.RideGrounded && worst < 0.3f && flying / Mathf.Max(1f, frames) < 0.08f && isl.OnLiftDeck(pl.transform.position, 0.3f);
                Check(way == 0 ? "ascensore: la moto col pilota in sella scende con la piattaforma, appoggiata sul ponte per tutta la discesa" : "ascensore: e risale allo stesso modo, fino al molo", carried,
                    $"stato {isl.LiftState}, scarto massimo rispetto al ponte {worst:F3} m, staccata dal ponte nel {flying / Mathf.Max(1f, frames) * 100f:F1}% dei fotogrammi, sul ponte {isl.OnLiftDeck(pl.transform.position, 0.3f)}, in sella {pl.Riding}");
                if (!carried) break;
            }
            yield return StopAndDismount();
        }

        IEnumerator LiftCheck()
        {
            var pl = Pl; var gm = Gm; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero; DesertBike.BotReset();
            Time.timeScale = 1f;
            var cc = pl.GetComponent<CharacterController>();
            bool has = isl != null && isl.LiftPlatform != null;
            Check("ascensore: l'isola ha l'ascensore, con la piattaforma ferma al molo di casa", has && isl.LiftState == DesertLift.State.Docked && Mathf.Abs(isl.LiftRailZ - DesertLift.DockZ) < 0.01f && isl.Men == 0 && isl.Path == 0f,
                has ? $"stato {isl.LiftState}, sul binario a {isl.LiftRailZ:F1}" : "senza isola o senza ascensore");
            if (!has) yield break;
            yield return WaitFor(() => isl.LiftWestOpen, 3f);
            float deckY = isl.Position.y + DesertIsland.DeckY;
            Check("ascensore: il ponte della piattaforma e' a livello del ponte dell'isola e il portello ovest e' abbassato (un ponte verso la banchina)", isl.LiftWestOpen && Mathf.Abs(isl.LiftDeckWorld.y - deckY) < 0.01f && Mathf.Abs(DesertLift.PlatformX0 - DesertIsland.PlateauX1) < 0.5f && !isl.LiftEastOpen,
                $"ponte a {isl.LiftDeckWorld.y - deckY:F3} m dal ponte dell'isola, ovest aperto {isl.LiftWestOpen}, est aperto {isl.LiftEastOpen}");
            var cables = isl.transform.Find("Ascensore: cavi");
            bool four = cables != null && cables.childCount == 4;
            float worstLug = 0f;
            if (four) for (int i = 0; i < 4; i++) { var lr = isl.LiftCable(i); worstLug = Mathf.Max(worstLug, lr.GetPosition(lr.positionCount - 1).y - (isl.LiftPlatform.position.y + 1.66f)); }
            Check("ascensore: la piattaforma pende da quattro cavi, che arrivano agli occhielli sui suoi angoli", four && worstLug < 0.05f && worstLug > -0.05f, four ? $"scarto dell'attacco {worstLug:F3} m" : "cavi non trovati");

            // ---------------------------------------------------------------- the lane: a bike is ridden onto the platform and stopped before the gate
            ResetGarage();
            SetPoints(0);
            yield return Frames(3);
            yield return WaitFor(() => FirstBike() != null && FirstBike().Settled, 5f);
            var bike = FirstBike();
            bike.Park(isl.WorldOf(new Vector3(66f, 0.05f, DesertLift.DockZ)), Mathf.PI * 0.5f);          // the bike is put at the start of the lane, facing east: a test does not ride all the way from the hangar
            bike.Reattach();
            yield return Frames(2);
            bool mounted = false;
            yield return MountByUse(bike, "ascensore: la moto sulla corsia", ok => mounted = ok);
            Check("ascensore: si sale in sella alla moto, sulla corsia che porta all'ascensore", mounted && pl.RideGrounded && isl.Carries(pl.transform.position), $"in sella {pl.Riding}");
            if (mounted)
            {
                float top = 0f; bool onDeck = false;
                int crashes = 0; float prevCool = 0f, t0 = Time.time;
                while (Time.time - t0 < 16f && pl.Riding)
                {
                    Vector3 want = isl.WorldOf(new Vector3(96f, 0f, DesertLift.DockZ)) - pl.transform.position; want.y = 0f;
                    float diff = Mathf.DeltaAngle(pl.RideHeading * Mathf.Rad2Deg, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg);
                    DesertBike.botSteer = Mathf.Clamp(diff / 25f, -1f, 1f); DesertBike.botThrottle = 1f;
                    yield return null;
                    top = Mathf.Max(top, pl.RideSpeed);
                    onDeck |= isl.OnLiftDeck(pl.transform.position, 0.15f);
                    float cool = pl.RideCrashCooldown;
                    if (cool > 0.7f && prevCool <= 0.7f) crashes++;
                    prevCool = cool;
                    if (onDeck && top > 4f && Mathf.Abs(pl.RideSpeed) < 0.25f) break;
                }
                DesertBike.BotReset();
                Vector2 uv = DeckUV(pl.transform.position);
                Check("ascensore: a tutto gas lungo la corsia la moto sale sulla piattaforma e si ferma prima del portello est, dolcemente (nessun urto)", top > 6f && onDeck && uv.x > 3.9f && uv.x < 5.1f && Mathf.Abs(uv.y) < 1.0f && Mathf.Abs(pl.RideSpeed) < 0.5f && crashes == 0 && pl.RideGrounded,
                    $"punta {top * 3.6f:F0} km/h, ferma a {uv.x:F2} m dal bordo ovest del ponte (il portello est e' a {DesertLift.Length:F1}) e {uv.y:F2} m dall'asse, {crashes} urti, {pl.RideSpeed * 3.6f:F1} km/h, a terra {pl.RideGrounded}");
                yield return StopAndDismount();
            }
            Check("ascensore: la moto lasciata sul ponte e' figlia della piattaforma (va dove va lei)", bike.transform.parent == isl.LiftPlatform, $"padre {(bike.transform.parent != null ? bike.transform.parent.name : "nessuno")}");

            // ---------------------------------------------------------------- the lever, with the island going
            for (int i = 0; i < 4; i++) isl.AddMan();
            yield return WaitFor(() => isl.Speed > 0.5f, 12f);
            float speedAtLever = isl.Speed;
            var console = isl.LiftConsoleSpot;
            pl.Teleport(DeckAt(0.75f, -1.0f));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(console.Point);
            yield return new WaitForSeconds(0.2f);
            Face(console.Point);
            yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)console;
            string prompt = chosen ? console.Prompt : "";
            Check("ascensore: sulla piattaforma F sceglie la leva e dice che porta giu' (moto, aereo, persone) e che l'isola si ferma", chosen && prompt.StartsWith("SCENDI CON L'ASCENSORE") && prompt.Contains("L'isola si ferma"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}");
            if (chosen) Interact.TryUse();
            yield return null;
            Check("ascensore: tirata la leva l'isola e' frenata subito (e la piattaforma aspetta che sia ferma)", isl.LiftAsked && isl.HoldIsland && isl.LiftState == DesertLift.State.Docked, $"richiesta {isl.LiftAsked}, isola trattenuta {isl.HoldIsland}, stato {isl.LiftState}, {speedAtLever:F2} m/s");

            // the way down: the island is still before the platform moves, the platform is gentle, what stands on it goes with it
            float pathAtLever = isl.Path;
            Vector3 rel0 = Vector3.zero; bool haveRel = false;
            float worstCarry = 0f, maxSpeed = 0f, worstAcc = 0f, prevV = 0f, speedAtStart = -1f, pathAtStart = 0f, notGrounded = 0f, frames = 0f, tRide = 0f;
            float t1 = Time.time;
            while (isl.LiftState != DesertLift.State.Grounded && Time.time - t1 < 120f)
            {
                yield return null;
                if (isl.LiftState == DesertLift.State.Lowering)
                {
                    if (speedAtStart < 0f) { speedAtStart = isl.Speed; pathAtStart = isl.Path; tRide = Time.time; }
                    Vector3 rel = isl.LiftPlatform.InverseTransformPoint(pl.transform.position);
                    if (!haveRel) { rel0 = rel; haveRel = true; }
                    worstCarry = Mathf.Max(worstCarry, (rel - rel0).magnitude);
                    maxSpeed = Mathf.Max(maxSpeed, isl.LiftSpeed);
                    float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                    if (Mathf.Abs(isl.LiftSpeed) > 0.01f) worstAcc = Mathf.Max(worstAcc, Mathf.Abs(isl.LiftSpeed - prevV) / dt);
                    prevV = isl.LiftSpeed;
                    frames++; if (!cc.isGrounded) notGrounded++;
                }
            }
            yield return WaitFor(() => isl.LiftEastOpen, 4f);
            Check("ascensore: la piattaforma parte solo a isola ferma (ferma per davvero, resta ferma finche' l'ascensore e' fuori) e scende", isl.LiftState == DesertLift.State.Grounded && speedAtStart == 0f && isl.Speed == 0f && isl.Path == pathAtStart && pathAtStart - pathAtLever < 6f && isl.Men == 4,
                $"stato {isl.LiftState}, l'isola andava a {speedAtLever:F2} m/s alla leva, fermata a {pathAtStart - pathAtLever:F1} m, alla partenza {speedAtStart:F2} m/s, all'arrivo {isl.Speed:F2} m/s ({isl.Path - pathAtStart:F2} m di strada in piu'), {isl.Men} uomini");
            Check("ascensore: la discesa e' dolce (mai oltre 2,4 m/s2 e 11 m/s) e dura meno di 40 s", maxSpeed <= DesertLift.MaxSpeed + 0.05f && worstAcc <= DesertLift.Accel * 1.35f + 0.5f && Time.time - tRide < 40f,
                $"massimo {maxSpeed:F1} m/s, accelerazione massima {worstAcc:F2} m/s2, {Time.time - tRide:F1} s da fermo a terra");
            Check("ascensore: chi sta sulla piattaforma scende con lei (resta fermo rispetto al ponte, a terra)", worstCarry < 0.15f && notGrounded / Mathf.Max(1f, frames) < 0.05f && isl.OnLiftDeck(pl.transform.position, 0.3f),
                $"scarto massimo rispetto al ponte {worstCarry:F3} m, non a terra in {notGrounded / Mathf.Max(1f, frames) * 100f:F1}% dei fotogrammi, sul ponte {isl.OnLiftDeck(pl.transform.position, 0.3f)}");
            Check("ascensore: la moto parcheggiata sul ponte e' scesa con la piattaforma", bike != null && isl.OnLiftDeck(bike.transform.position, 0.3f) && bike.transform.parent == isl.LiftPlatform, bike == null ? "perduta" : $"sul ponte {isl.OnLiftDeck(bike.transform.position, 0.3f)}");

            // the landing
            var site = isl.LiftLanding;
            float worstLeg = 0f; for (int i = 0; i < 4; i++) worstLeg = Mathf.Max(worstLeg, Mathf.Abs(isl.LiftLegGap(i)));
            Vector3 deckC = isl.LiftDeckWorld;
            float highest = float.MinValue, lowest = float.MaxValue;
            for (float du = -DesertLift.Length * 0.5f; du <= DesertLift.Length * 0.5f + 1e-3f; du += 0.5f)
                for (float dv = -DesertLift.Width * 0.5f; dv <= DesertLift.Width * 0.5f + 1e-3f; dv += 0.5f) { float g = DesertWorld.Height(deckC.x + du, deckC.z + dv); highest = Mathf.Max(highest, g); lowest = Mathf.Min(lowest, g); }
            Vector3 tip = isl.LiftRampTip;
            float tipGap = tip.y - DesertWorld.Height(tip.x, tip.z);
            Check("ascensore: la piattaforma posa il ponte appena sopra il punto piu' alto della sabbia (25 cm), senza sprofondarci", site.ok && deckC.y > highest + 0.15f && deckC.y < highest + 0.40f && Mathf.Abs(deckC.y - site.plateY) < 0.02f && highest - lowest <= DesertLift.MaxRelief + 0.01f,
                $"ponte a {deckC.y - highest:F2} m sopra la sabbia piu' alta ({highest - lowest:F2} m di dislivello sotto), il piano d'atterraggio diceva {site.plateY:F2} (ponte a {deckC.y:F2})");
            Check("ascensore: le quattro gambe arrivano alla sabbia sotto gli angoli", worstLeg < 0.2f, $"scarto massimo della punta di una gamba dalla sabbia {worstLeg:F2} m");
            Check("ascensore: la rampa e' giu' e la sua punta tocca la sabbia", isl.LiftEastOpen && Mathf.Abs(tipGap) < 0.3f && isl.RampClear(), $"punta a {tipGap:F2} m dalla sabbia, rampa di {site.rampLength:F1} m, aperta {isl.LiftEastOpen}, libera {isl.RampClear()}");
            var swept = DesertScatter.I.StandingOn(isl.LiftClearFrom, isl.LiftClearTo, DesertLift.Width * 0.5f + 0.5f);
            Check("ascensore: a terra niente della sabbia (sassi, cespugli, alberi) attraversa la piattaforma e la rampa", swept.drawn == 0 && swept.solid == 0, $"li' ci sono {swept.grow} cose della sabbia, se ne disegnano {swept.drawn}, se ne urtano {swept.solid}");

            // ---------------------------------------------------------------- the bike is ridden down the ramp and back up
            bool down = false;
            yield return MountFrom(bike, bike.transform.position + new Vector3(-1.3f, 0.08f, -0.25f), "ascensore: la moto sul ponte, a terra", ok => down = ok);
            if (down)
            {
                int crashesDown = 0; float airDown = 0f;
                Vector3 outAim = new Vector3(tip.x - isl.Position.x + 26f, 0f, isl.LocalOf(deckC).z);
                yield return RideLocal(outAim, 6f, () => isl.LocalOf(pl.transform.position).x > outAim.x - 2f, 25f, (c, a) => { crashesDown = c; airDown = a; });
                float sandErr = pl.transform.position.y - DesertWorld.Height(pl.transform.position.x, pl.transform.position.z);
                Check("ascensore: dalla piattaforma la moto scende la rampa e arriva sulla sabbia, senza urti e senza staccarsi dal suolo", pl.Riding && pl.RideGrounded && Mathf.Abs(sandErr) < 0.7f && crashesDown == 0 && airDown < 0.1f && !isl.OnLiftDeck(pl.transform.position, 0.5f),
                    $"in sella {pl.Riding}, a {sandErr:F2} m dalla sabbia, {crashesDown} urti, in aria il {airDown * 100f:F0}% del tempo");
                int crashesUp = 0; float airUp = 0f;
                Vector3 westAim = new Vector3(DesertLift.PlatformX0 - 5f, 0f, isl.LocalOf(deckC).z);
                bool onD = false, atRest = false; float topUp = 0f;
                yield return RideLocal(westAim, 6f, () => { onD |= isl.OnLiftDeck(pl.transform.position, 0.1f); topUp = Mathf.Max(topUp, Mathf.Abs(pl.RideSpeed)); atRest = onD && topUp > 3f && Mathf.Abs(pl.RideSpeed) < 0.25f; return atRest; }, 30f, (c, a) => { crashesUp = c; airUp = a; });
                Vector2 uv = DeckUV(pl.transform.position);
                Check("ascensore: la moto risale la rampa, attraversa il ponte e si ferma prima del portello ovest (alzato), senza urti", onD && atRest && uv.x > 0.8f && uv.x < 2.2f && crashesUp == 0 && airUp < 0.1f,
                    $"sul ponte {onD}, ferma a {uv.x:F2} m dal bordo ovest (margine {DesertLift.DeckEndMargin:F1}), {crashesUp} urti, in aria il {airUp * 100f:F0}%");
                yield return StopAndDismount();
            }

            // ---------------------------------------------------------------- the way up
            pl.Teleport(DeckAt(0.75f, -1.0f));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(console.Point);
            yield return new WaitForSeconds(0.2f);
            Face(console.Point);
            yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)console;
            prompt = chosen ? console.Prompt : "";
            Check("ascensore: a terra la leva dice che porta su, e che l'isola riparte", chosen && prompt.StartsWith("SALI CON L'ASCENSORE") && prompt.Contains("L'isola riparte"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}" + WhyNot(console));
            if (chosen) Interact.TryUse();
            haveRel = false; worstCarry = 0f; frames = 0f; notGrounded = 0f; maxSpeed = 0f;
            t1 = Time.time;
            while (isl.LiftState != DesertLift.State.Docked && Time.time - t1 < 120f)
            {
                yield return null;
                if (isl.LiftState == DesertLift.State.Raising)
                {
                    Vector3 rel = isl.LiftPlatform.InverseTransformPoint(pl.transform.position);
                    if (!haveRel) { rel0 = rel; haveRel = true; }
                    worstCarry = Mathf.Max(worstCarry, (rel - rel0).magnitude);
                    maxSpeed = Mathf.Max(maxSpeed, isl.LiftSpeed);
                    frames++; if (!cc.isGrounded) notGrounded++;
                }
            }
            yield return WaitFor(() => isl.LiftWestOpen, 4f);
            Check("ascensore: la piattaforma risale con chi c'e' sopra, ferma a livello del ponte, e il portello ovest si abbassa", isl.LiftState == DesertLift.State.Docked && isl.LiftWestOpen && Mathf.Abs(isl.LiftDeckWorld.y - deckY) < 0.01f && worstCarry < 0.2f && notGrounded / Mathf.Max(1f, frames) < 0.05f && maxSpeed <= DesertLift.MaxSpeed + 0.05f,
                $"stato {isl.LiftState}, ponte a {isl.LiftDeckWorld.y - deckY:F3} m dal ponte dell'isola, scarto massimo di chi e' sopra {worstCarry:F3} m, non a terra {notGrounded / Mathf.Max(1f, frames) * 100f:F1}%, {maxSpeed:F1} m/s");
            yield return null;
            var back = DesertScatter.I.StandingOn(isl.LiftClearFrom, isl.LiftClearTo, DesertLift.Width * 0.5f + 0.5f);
            Check("ascensore: tornata su la piattaforma, la sabbia riprende le sue cose dov'erano", back.drawn == back.grow, $"{back.drawn} disegnate di {back.grow}");
            yield return WaitFor(() => isl.Speed > 0.3f, 12f);
            Check("ascensore: su, l'isola e' lasciata andare e riparte (gli uomini tirano ancora)", !isl.HoldIsland && isl.Speed > 0.3f && isl.Path > pathAtStart, $"trattenuta {isl.HoldIsland}, {isl.Speed:F2} m/s, {isl.Path - pathAtStart:F1} m dopo la sosta");
            bool up = false;
            yield return MountFrom(bike, bike.transform.position + new Vector3(0f, 0.08f, 1.2f), "ascensore: la moto sul ponte, su", ok => up = ok);          // from its north side: the lever is on the south rail, and a lever that is nearer would be the one F chose
            if (up)
            {
                int crashesOff = 0; float airOff = 0f;
                yield return RideLocal(new Vector3(66f, 0f, isl.LiftRailZ), 6f, () => isl.LocalOf(pl.transform.position).x < 70f, 20f, (c, a) => { crashesOff = c; airOff = a; });
                Check("ascensore: dal ponte la moto passa sul portello abbassato e rientra sull'isola, senza urti", pl.Riding && pl.RideGrounded && isl.Carries(pl.transform.position) && !isl.OnLiftDeck(pl.transform.position, 0.3f) && crashesOff == 0 && airOff < 0.1f,
                    $"in sella {pl.Riding}, sull'isola {isl.Carries(pl.transform.position)}, {crashesOff} urti, in aria il {airOff * 100f:F0}%");
                yield return StopAndDismount();
            }
            DesertBike.BotReset();

            // ---------------------------------------------------------------- called down from the sand with the handle at the foot of the rope
            var bell = isl.LiftBellSpot;
            Vector3 foot = isl.RopeFoot;
            pl.Teleport(new Vector3(foot.x - 1.2f, DesertWorld.Height(foot.x - 1.2f, foot.z - 0.7f) + 0.1f, foot.z - 0.7f));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 6f);
            Face(bell.Point);
            yield return new WaitForSeconds(0.2f);
            Face(bell.Point);
            yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)bell;
            prompt = chosen ? bell.Prompt : "";
            Check("ascensore: sulla sabbia, alla maniglia in fondo alla corda, F sceglie la maniglia e dice che chiama l'ascensore (e che l'isola si ferma)", chosen && prompt.StartsWith("CHIAMA L'ASCENSORE") && prompt.Contains("L'isola si ferma"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}" + WhyNot(bell));
            if (chosen) Interact.TryUse();
            yield return null;
            Check("ascensore: tirata la maniglia l'isola e' trattenuta e la piattaforma si prepara", isl.LiftAsked && isl.HoldIsland, $"richiesta {isl.LiftAsked}, trattenuta {isl.HoldIsland}");
            yield return WaitFor(() => isl.LiftState == DesertLift.State.Lowering, 60f);
            Check("ascensore: l'isola si ferma, la piattaforma corre sul binario fino al punto buono e comincia a scendere (la sabbia sotto e' tenuta pronta)", isl.LiftState == DesertLift.State.Lowering && isl.Speed < 0.005f && isl.LiftLanding.ok && DesertTerrain.Pins.Count > 0,
                $"stato {isl.LiftState}, {isl.Speed:F2} m/s, posto buono {isl.LiftLanding.ok}, sul binario a {isl.LiftRailZ:F1}, punti tenuti {DesertTerrain.Pins.Count}");

            // a bike left on the sand where it is coming down (looked at again when it has landed, further on)
            Vector3 beneath = isl.LiftDeckWorld + new Vector3(1.6f, 0f, 1.2f);
            bike.Park(new Vector3(beneath.x, DesertWorld.Height(beneath.x, beneath.z) + 0.05f, beneath.z), bike.Heading);

            // ---------------------------------------------------------------- it hovers over somebody who stands under it
            yield return WaitFor(() => isl.LiftState == DesertLift.State.Lowering && isl.LiftDeckWorld.y - isl.LiftLanding.plateY < 70f, 60f);
            Vector3 under = isl.LiftDeckWorld;
            pl.Teleport(new Vector3(under.x, DesertWorld.Height(under.x, under.z) + 0.1f, under.z));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 6f);
            bool groundedUnder = cc.isGrounded;
            float minClear = 999f, minAbove = 999f, tU = Time.time;
            while (Time.time - tU < 9f)
            {
                yield return null;
                float dY = isl.LiftDeckWorld.y;
                minClear = Mathf.Min(minClear, dY - (pl.transform.position.y + 1.8f));
                minAbove = Mathf.Min(minAbove, dY - isl.LiftLanding.plateY);
            }
            Check("ascensore: se qualcuno sta sulla sabbia dove la piattaforma scende, lei si ferma in alto e resta li' (non gli cala addosso)", groundedUnder && isl.LiftState == DesertLift.State.Lowering && minClear > 4f && minAbove > 6f && minAbove < 20f,
                $"a terra sotto {groundedUnder}, stato {isl.LiftState}, il ponte non e' mai sceso a meno di {minClear:F1} m dalla sua testa ({minAbove:F1} m dal piano d'atterraggio)");
            pl.Teleport(new Vector3(under.x + 16f, DesertWorld.Height(under.x + 16f, under.z) + 0.1f, under.z));
            yield return null;
            yield return WaitFor(() => isl.LiftState == DesertLift.State.Grounded, 40f);
            yield return WaitFor(() => isl.LiftEastOpen, 4f);
            Check("ascensore: appena la sabbia e' libera la piattaforma finisce di scendere e atterra", isl.LiftState == DesertLift.State.Grounded && isl.LiftEastOpen && Mathf.Abs(isl.LiftDeckWorld.y - isl.LiftLanding.plateY) < 0.02f, $"stato {isl.LiftState}, rampa giu' {isl.LiftEastOpen}, ponte a {isl.LiftDeckWorld.y - isl.LiftLanding.plateY:F3} m dal piano");
            Vector3 aside = isl.LocalOf(bike.transform.position);
            float rampEnd = DesertLift.PlatformX1 + isl.LiftLanding.rampLength * Mathf.Cos(DesertLift.RampAngleDeg * Mathf.Deg2Rad);
            bool outOfTheWay = Mathf.Abs(aside.z - isl.LiftRailZ) > DesertLift.Width * 0.5f + 0.9f || aside.x > rampEnd + 0.9f || aside.x < DesertLift.PlatformX0 - 0.9f;
            float overSand = bike.transform.position.y - DesertWorld.Height(bike.transform.position.x, bike.transform.position.z);
            Check("ascensore: la moto lasciata sulla sabbia dove la piattaforma si posa e' spostata di lato (non ci finisce sotto), e resta sulla sabbia", outOfTheWay && overSand > -0.2f && overSand < 0.6f && bike.transform.parent != isl.LiftPlatform,
                $"la moto e' a {aside.x - DesertLift.PlatformX0:F1} m dal bordo ovest del ponte e {aside.z - isl.LiftRailZ:F1} m dal suo asse (la rampa finisce a {rampEnd - DesertLift.PlatformX0:F1}), {overSand:F2} m sopra la sabbia");

            // ---------------------------------------------------------------- it does not rise with somebody on its ramp
            Vector3 hinge = isl.LiftPlatform.TransformPoint(new Vector3(DesertLift.Length, 0f, 0f)), rampTip = isl.LiftRampTip;
            Vector3 onRamp = Vector3.Lerp(hinge, rampTip, 0.6f);
            pl.Teleport(onRamp + Vector3.up * 0.5f);
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            string refusal = isl.LiftRequestRaise();
            string consolePrompt = isl.LiftConsolePrompt();
            yield return new WaitForSeconds(1.5f);
            Check("ascensore: con qualcuno sulla rampa la piattaforma non sale, e la leva dice di liberarla", refusal != null && refusal.Contains("Libera la rampa") && consolePrompt.StartsWith("LIBERA LA RAMPA") && !isl.RaiseAsked && isl.LiftState == DesertLift.State.Grounded && !isl.RampClear(),
                $"risposta '{refusal}', leva '{consolePrompt.Replace("\n", " / ")}', stato {isl.LiftState}, rampa libera {isl.RampClear()}");

            // ---------------------------------------------------------------- called up from the apron with the pedestal
            var call = isl.LiftCallSpot;
            pl.Teleport(isl.WorldOf(DesertIslandBody.LiftCallPosition + new Vector3(-1.4f, 0.06f, 0.1f)));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(call.Point);
            yield return new WaitForSeconds(0.2f);
            Face(call.Point);
            yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)call;
            prompt = chosen ? call.Prompt : "";
            Check("ascensore: sul molo, al piedistallo, F sceglie il richiamo e dice che la piattaforma e' a terra e sale vuota", chosen && prompt.StartsWith("RICHIAMA L'ASCENSORE") && prompt.Contains("sale vuota"), chosen ? prompt.Replace("\n", " / ") : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}" + WhyNot(call));
            if (chosen) Interact.TryUse();
            Check("ascensore: richiamata, la piattaforma si prepara a salire", isl.RaiseAsked, $"richiesta {isl.RaiseAsked}");
            yield return WaitFor(() => isl.LiftState == DesertLift.State.Docked, 90f);
            yield return WaitFor(() => isl.LiftWestOpen, 4f);
            Check("ascensore: la piattaforma e' di nuovo al molo, a livello del ponte, e l'isola e' lasciata andare (la sabbia non e' piu' tenuta)", isl.LiftState == DesertLift.State.Docked && isl.LiftWestOpen && !isl.HoldIsland && Mathf.Abs(isl.LiftDeckWorld.y - deckY) < 0.01f && DesertTerrain.Pins.Count == 0,
                $"stato {isl.LiftState}, ponte a {isl.LiftDeckWorld.y - deckY:F3} m, trattenuta {isl.HoldIsland}, punti tenuti {DesertTerrain.Pins.Count}");

            // ---------------------------------------------------------------- nobody near: it goes back to its lane
            pl.Teleport(OnIsland(30f, 5f));
            yield return null;
            yield return WaitFor(() => Mathf.Abs(isl.LiftRailZ - DesertLift.DockZ) < 0.05f && isl.LiftWestOpen, 45f);
            Check("ascensore: se nessuno e' vicino la piattaforma torna da sola alla sua corsia, e il portello si riabbassa", Mathf.Abs(isl.LiftRailZ - DesertLift.DockZ) < 0.05f && isl.LiftWestOpen, $"sul binario a {isl.LiftRailZ:F1} (la corsia e' a {DesertLift.DockZ:F0}), portello abbassato {isl.LiftWestOpen}");

            // ---------------------------------------------------------------- docked further along the edge: the pedestal brings it home at once (by itself it waits until nobody is near it)
            bool put = isl.TestRailTo(30f);
            pl.Teleport(isl.WorldOf(DesertIslandBody.LiftCallPosition + new Vector3(-1.4f, 0.06f, 0.1f)));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Face(call.Point);
            yield return new WaitForSeconds(0.2f);
            Face(call.Point);
            yield return null;
            chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)call;
            prompt = chosen ? call.Prompt : "";
            bool stoodThere = !isl.RailBusy && Mathf.Abs(isl.LiftRailZ - 30f) < 0.05f;
            if (chosen) Interact.TryUse();
            yield return null;
            bool onItsWay = isl.RailBusy;
            yield return WaitFor(() => Mathf.Abs(isl.LiftRailZ - DesertLift.DockZ) < 0.05f && isl.LiftWestOpen, 30f);
            Check("ascensore: se la piattaforma e' ferma piu' in la' lungo il bordo, il piedistallo lo dice e la richiama subito al molo", put && chosen && stoodThere && prompt.StartsWith("RICHIAMA L'ASCENSORE") && prompt.Contains("torna qui") && onItsWay && Mathf.Abs(isl.LiftRailZ - DesertLift.DockZ) < 0.05f && isl.LiftWestOpen,
                $"spostata {put}, F ha scelto il piedistallo {chosen}, ferma la' {stoodThere}, scritta '{prompt.Replace("\n", " / ")}', partita {onItsWay}, ora sul binario a {isl.LiftRailZ:F1}, portello abbassato {isl.LiftWestOpen}" + (chosen ? "" : WhyNot(call)));
            DesertBike.BotReset();
            yield return LiftFromTheSaddle(bike);
            DesertBike.BotReset();
            if (shots) yield return LiftShots();
        }

        /// <summary>The photos of the lift: the platform at its dock by day, and at night with its lamps.</summary>
        IEnumerator LiftShots()
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            isl.SetHalted(true);
            yield return WaitFor(() => isl.Speed < 0.02f, 25f);
            var cc = pl.GetComponent<CharacterController>();
            pl.Teleport(OnIsland(68f, 66f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("ascensore_molo", 15.5f, isl.WorldOf(new Vector3(84f, 3f, DesertLift.DockZ)), 0.9f);
            yield return Snap("ascensore_sera", 21.8f, isl.WorldOf(new Vector3(84f, 3f, DesertLift.DockZ)), 1.4f);
        }
    }
}
#endif
