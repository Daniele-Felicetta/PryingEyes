#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly hangar: the hangar and the runway of the flying island (Scripts/Deserto/DesertIslandBody.Hangar.cs, Rules/Desert/DesertIslandYard.cs), played as a player would play them. The garage is
    /// up here now: the first bike stands in the first bay with its muzzle to the south, a bike that is bought is born in the next bay with its name on the board, and the plane is born on the runway, 70 m
    /// from the edge. Everything parked belongs to the island and goes where it goes. A bike that is ridden is stopped by the edge before it (it can never fall off by mistake), a plane does not climb
    /// off the ground (it flies above the ceiling of the flight, up here) but rolls along the runway and leaves the rock at its end, flying level; and a rider is carried with the island while the men pull it.
    /// With <c>-desertshots</c> the photos: the hangar by day and at night with its lamps, and the runway.</summary>
    public sealed partial class DesertTest
    {
        /// <summary>Where a vehicle stands on the island, in the island's frame.</summary>
        static Vector3 InIsland(DesertBike b) => Isl.LocalOf(b.transform.position);

        static Vector3 BayLocal(int bay)
        {
            DesertIslandYard.Bay(0, bay, out float x, out float z);
            return new Vector3(x, 0f, z);
        }

        /// <summary>Gets on a parked vehicle as a player does: stands in front of it, looks at it, and F chooses it (it must be the vehicle) and sits the player on it.</summary>
        IEnumerator MountByUse(DesertBike b, string what, System.Action<bool> done)
        {
            var pl = Pl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            // in front of its muzzle (the bikes face south, side by side: nothing stands there; where something does, the player stands at its side)
            Vector3 back = b.transform.position + new Vector3(0f, 0.08f, -2.4f);
            Vector3 side = b.transform.position + new Vector3(-1.0f, 0.08f, 0f);
            Vector3 at = Isl.Carries(back) && !Physics.CheckCapsule(back + Vector3.up * 0.4f, back + Vector3.up * 1.5f, 0.3f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) ? back : side;
            pl.Teleport(at);
            yield return null;
            yield return WaitFor(() => pl.GetComponent<CharacterController>().isGrounded, 3f);
            Face(b.Point);
            yield return new WaitForSeconds(0.2f);
            Face(b.Point);
            yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current == (IInteract)b;
            string why = "";
            if (!chosen)
            {
                Vector3 to = b.Point - pl.cam.position; float dist = to.magnitude;
                bool hit = Physics.Raycast(pl.cam.position, to / dist, out var h, dist, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
                why = $"; mira {Vector3.Dot(pl.cam.forward, to / dist):F2} (serve 0,6), prompt '{b.Prompt}', raggio: {(hit ? h.collider.name + " (di " + (h.collider.transform.parent != null ? h.collider.transform.parent.name : "-") + ") a " + h.distance.ToString("F2") + " m" : "libero")}, hud {(Gm.hud != null)}, giocatore a {pl.transform.position:F1}, occhio a {pl.cam.position:F1}";
            }
            Check(what + ": F sceglie il mezzo", chosen, chosen ? "" : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}, il mezzo e' a {Vector3.Distance(pl.cam.position, b.Point):F1} m dall'occhio{why}");
            if (chosen) Interact.TryUse();
            yield return null;
            done(pl.Riding && pl.Bike == b);
        }

        /// <summary>Gets off, as a player does (a plane on the ground needs to stop first), and sends the bike back to its bay.</summary>
        IEnumerator LeaveVehicle()
        {
            var pl = Pl;
            DesertBike.BotReset();
            if (pl.Riding)
            {
                DesertBike.botThrottle = -1f;
                yield return WaitFor(() => Mathf.Abs(pl.RideSpeed) < 0.6f, 6f);
                DesertBike.BotReset();
                pl.Dismount();
            }
            yield return null;
            DesertBikes.ReturnHome(pl);
            yield return null;
        }

        IEnumerator HangarCheck()
        {
            var pl = Pl; var gm = Gm; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero; DesertBike.BotReset();
            Time.timeScale = 1f;
            bool has = isl != null && isl.HasHangar;
            Check("hangar: la partita ha l'isola, con l'hangar (una fila) e un cartello per ognuna delle dieci piazzole", has && isl.HangarRows == 1 && isl.HangarNameBoards.Count == DesertIslandYard.Bays,
                has ? $"{isl.HangarRows} file, {isl.HangarNameBoards.Count} cartelli" : "senza isola o senza hangar");
            if (!has) yield break;
            Check("hangar: l'isola e' ferma e non ha uomini (si parte dal punto di partenza)", isl.Men == 0 && isl.Path == 0f && isl.Speed == 0f, $"{isl.Men} uomini, strada {isl.Path:F1} m");
            bool aside = isl.HangarPostXs.Count >= 4;
            foreach (float postX in isl.HangarPostXs)
                for (int b = 0; b < DesertIslandYard.Bays; b++)
                {
                    DesertIslandYard.Bay(0, b, out float bx, out _);
                    if (Mathf.Abs(postX - bx) < 0.8f) aside = false;
                }
            Check("hangar: i pali della tettoia stanno tra una moto e l'altra, mai davanti a un muso", aside, $"{isl.HangarPostXs.Count} pali");

            // ---------------------------------------------------------------- the first bike in the first bay
            ResetGarage();
            SetPoints(0);
            yield return Frames(3);
            yield return WaitFor(() => FirstBike() != null, 5f);
            yield return WaitFor(() => { var f = FirstBike(); return f != null && f.Settled; }, 5f);
            var starter = FirstBike();
            var live = new List<DesertBike>();
            foreach (var b in DesertBike.All) if (b != null && !b.puppet) live.Add(b);
            Vector3 bay0 = BayLocal(0), bay1 = BayLocal(1);
            bool south = Mathf.Abs(Mathf.DeltaAngle(starter.transform.eulerAngles.y, 180f)) < 3f;
            Check("hangar: all'inizio c'e' solo la moto di casa, nella prima piazzola, col muso a sud", live.Count == 1 && starter.Def.Starter && Flat(InIsland(starter), bay0) < 0.3f && south,
                $"{live.Count} moto, la prima sull'isola a {InIsland(starter):F1} invece di {bay0:F1}, muso a {starter.transform.eulerAngles.y:F0} gradi");
            Check("hangar: la moto parcheggiata e' figlia dell'isola (va dove va lei) e la sua piazzola di casa sta nel sistema dell'isola", starter.transform.parent == isl.transform && Flat(isl.LocalOf(starter.home), bay0) < 0.05f,
                $"padre {(starter.transform.parent != null ? starter.transform.parent.name : "nessuno")}, casa {isl.LocalOf(starter.home):F2}");
            Check("hangar: la moto poggia sulla roccia dell'isola, col collider acceso", starter.Settled && Mathf.Abs(Gap(starter)) < 0.2f && starter.ColliderOn, $"scarto {Gap(starter):F2} m, appoggiata {starter.Settled}");
            string starterName = DesertBikeDefs.Starter.name.ToUpperInvariant();
            Check("hangar: il cartello della prima piazzola dice la moto che c'e', le altre dicono 'libera'", isl.HangarNameBoards[0].text == starterName && isl.HangarNameBoards[1].text == "libera" && isl.HangarNameBoards[DesertIslandYard.Bays - 1].text == "libera",
                $"cartelli: '{isl.HangarNameBoards[0].text}', '{isl.HangarNameBoards[1].text}', '{isl.HangarNameBoards[DesertIslandYard.Bays - 1].text}'");

            // ---------------------------------------------------------------- a bike and the plane are bought: they are born where they belong
            var sale = ForSale();
            var track = sale.Find(d => d.IsPista);
            var plane = sale.Find(d => d.IsPlane);
            gm.AddPoints(track.price + plane.price + 5);
            var rTrack = DesertGarage.TryBuy(0, track, out _);
            var rPlane = DesertGarage.TryBuy(0, plane, out _);
            Check("hangar: si comprano una moto della pista e l'aereo", rTrack == DesertGarage.Result.Bought && rPlane == DesertGarage.Result.Bought, $"{rTrack}, {rPlane}");
            yield return WaitFor(() => BikeOf(track) != null && BikeOf(plane) != null, 3f);
            yield return WaitFor(() => BikeOf(track).Settled && BikeOf(plane).Settled, 5f);
            var bt = BikeOf(track); var bp = BikeOf(plane);
            Check("hangar: la moto comprata nasce nella piazzola dopo quella di casa, figlia dell'isola, col suo nome sul cartello", bt != null && Flat(InIsland(bt), bay1) < 0.3f && bt.transform.parent == isl.transform && isl.HangarNameBoards[1].text == track.name.ToUpperInvariant()
                && isl.HangarNameBoards[2].text == "libera", bt == null ? "non e' nata" : $"a {InIsland(bt):F1} invece di {bay1:F1}, cartello '{isl.HangarNameBoards[1].text}'");
            DesertIslandYard.PlaneSpot(0, out float px, out float pz);
            var planeAt = new Vector3(px, 0f, pz);
            Check("hangar: l'aereo nasce sulla pista, col muso a sud, a 70 m dal bordo dell'isola e figlio dell'isola", bp != null && Flat(InIsland(bp), planeAt) < 0.3f && Mathf.Abs(Mathf.DeltaAngle(bp.transform.eulerAngles.y, 180f)) < 3f
                && bp.transform.parent == isl.transform && DesertIslandYard.RunwayLengthFrom(pz) >= 60f && bp.Settled && Mathf.Abs(Gap(bp)) < 0.25f,
                bp == null ? "non e' nato" : $"a {InIsland(bp):F1} invece di {planeAt:F1}, pista di {DesertIslandYard.RunwayLengthFrom(pz):F0} m, scarto {Gap(bp):F2} m");

            // ---------------------------------------------------------------- a bike ridden at the edge: it stops before it
            bool mounted = false;
            yield return MountByUse(starter, "hangar: la moto di casa", ok => mounted = ok);
            Check("hangar: con F si sale in sella alla moto di casa, sull'isola", mounted && pl.RideGrounded, $"in sella {pl.Riding}");
            if (mounted)
            {
                DesertBike.botThrottle = 1f; DesertBike.botBoost = true;
                float t0 = Time.time, worstDepth = 99f, top = 0f;
                while (Time.time - t0 < 16f)
                {
                    yield return null;
                    Vector3 l = isl.LocalOf(pl.transform.position);
                    worstDepth = Mathf.Min(worstDepth, DesertIslandYard.EdgeDepth(l.x, l.z));
                    top = Mathf.Max(top, pl.RideSpeed);
                    if (top > 8f && Mathf.Abs(pl.RideSpeed) < 0.4f) break;
                }
                Vector3 stopped = isl.LocalOf(pl.transform.position);
                Check("hangar: la moto lanciata a tutto gas verso sud corre e poi si ferma prima del bordo (mai oltre il margine)", top > 8f && worstDepth > 0.8f && isl.Carries(pl.transform.position) && pl.Riding && pl.RideGrounded && Mathf.Abs(pl.RideSpeed) < 1.5f,
                    $"punta {top * 3.6f:F0} km/h, fermata a {stopped:F1} (a {DesertIslandYard.EdgeDepth(stopped.x, stopped.z):F2} m dal bordo, il piu' vicino {worstDepth:F2} m), {pl.RideSpeed * 3.6f:F1} km/h");
                // the edge does not lock the bike in: it can back away from it (reverse) and turn
                DesertBike.botBoost = false; DesertBike.botThrottle = -1f;
                Vector3 before = pl.transform.position;
                yield return new WaitForSeconds(1.2f);
                Check("hangar: dal bordo la moto torna indietro in retromarcia (il bordo non la blocca)", Vector3.Distance(before, pl.transform.position) > 2.5f && DesertIslandYard.EdgeDepth(isl.LocalOf(pl.transform.position).x, isl.LocalOf(pl.transform.position).z) > DesertIslandYard.EdgeDepth(stopped.x, stopped.z),
                    $"si e' spostata di {Vector3.Distance(before, pl.transform.position):F1} m");
                // Use at speed up here does not leap off the bike (the leap would throw the rider off the rock, or off a chute): the bike brakes and he steps off when it is slow, still on the rock
                yield return new WaitForSeconds(1.5f);                          // further from the edge first: the brakes of the edge would keep it from the speed of the key
                DesertBike.botThrottle = 1f;
                yield return WaitFor(() => pl.RideSpeed > 5f, 4f);
                int leaps0 = pl.LeapCount; float fast = pl.RideSpeed;
                pl.Dismount(true);                                              // the Use key does this at 14 km/h or more
                bool stillRiding = pl.Riding;
                DesertBike.BotReset();
                float tOff = Time.time;
                yield return WaitFor(() => !pl.Riding, 6f);
                Check("hangar: Usa in sella a piu' di 14 km/h sull'isola non salta dalla moto: frena, e il pilota scende quando e' lenta, ancora sulla roccia", fast > 3.9f && stillRiding && pl.LeapCount == leaps0 && !pl.Riding && isl.Carries(pl.transform.position) && pl.GetComponent<CharacterController>().isGrounded,
                    $"a {fast * 3.6f:F0} km/h, in sella dopo il tasto {stillRiding}, salti {pl.LeapCount - leaps0}, sceso dopo {Time.time - tOff:F1} s, sull'isola {isl.Carries(pl.transform.position)}");
                yield return LeaveVehicle();
            }
            yield return WaitFor(() => Flat(InIsland(starter), bay0) < 0.3f, 3f);
            Check("hangar: alla rinascita la moto lasciata lontano torna nella sua piazzola", Flat(InIsland(starter), bay0) < 0.3f && starter.transform.parent == isl.transform && starter.rider == null, $"a {InIsland(starter):F1}");

            // ---------------------------------------------------------------- the bell by the corner of the roof calls home what was left about, on foot and from the saddle
            var recall = isl.RecallSpot;
            var walker = pl.GetComponent<CharacterController>();
            pl.Teleport(isl.WorldOf(DesertIslandBody.RecallPosition + new Vector3(0f, 0.06f, -1.5f)));          // south of it: west of it is the wall of the cathedral
            yield return null;
            yield return WaitFor(() => walker.isGrounded, 3f);
            Face(recall.Point);
            yield return new WaitForSeconds(0.2f);
            Face(recall.Point);
            yield return null;
            bool picked = Interact.Tick(pl.cam) && Interact.Current == (IInteract)recall;
            string quiet = recall.Prompt;
            Check("hangar: davanti al campanello F lo sceglie e, coi mezzi tutti a posto, dice che non c'e' niente da richiamare", picked && quiet.Contains("TUTTI AL LORO POSTO"), picked ? quiet : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}");
            // the home bike left on the forecourt side, the plane left down on the sand, far from under the island
            starter.Park(isl.WorldOf(new Vector3(36f, 0.05f, -12f)), 0f);
            Vector3 sand = new Vector3(isl.Position.x - 70f, 0f, isl.Position.z - 70f);
            sand.y = DesertWorld.Height(sand.x, sand.z) + 0.05f;
            bp.Park(sand, 0f);
            yield return null;
            Face(recall.Point);
            yield return null;
            string calling = recall.Prompt;
            bool again = Interact.Tick(pl.cam) && Interact.Current == (IInteract)recall;
            if (again) Interact.TryUse();
            yield return null;
            Check("hangar: con la moto e l'aereo lasciati in giro (l'aereo sulla sabbia) il campanello dice quanti sono, e F li riporta nella piazzola e sulla pista",
                again && calling.Contains("RICHIAMA 1 MOTO E L'AEREO") && Flat(InIsland(starter), bay0) < 0.3f && Flat(InIsland(bp), planeAt) < 0.3f && starter.transform.parent == isl.transform && bp.transform.parent == isl.transform
                && recall.Prompt.Contains("TUTTI AL LORO POSTO"),
                $"scritta '{calling.Replace("\n", " / ")}', moto a {InIsland(starter):F1}, aereo a {InIsland(bp):F1}, dopo: '{recall.Prompt.Replace("\n", " / ")}'");
            // from the saddle: a bike standing short of the bell, muzzle to it; F rings it without getting off and brings back the other bike, not the one under the rider
            starter.Park(isl.WorldOf(DesertIslandBody.RecallPosition + new Vector3(0f, 0.05f, -2.7f)), 0f);
            bt.Park(isl.WorldOf(new Vector3(38f, 0.05f, 20f)), 0f);
            yield return WaitFor(() => starter.Settled && bt.Settled, 5f);
            bool saddled = false;
            yield return MountByUse(starter, "hangar: la moto davanti al campanello", ok => saddled = ok);
            if (saddled)
            {
                yield return new WaitForSeconds(0.4f);
                Face(recall.Point);
                yield return null;
                yield return null;
                bool aimed = Interact.Tick(pl.cam, DesertIslandBody.UsableFromSaddle, 0.9f) && Interact.Current == (IInteract)recall;
                Vector3 under = isl.LocalOf(pl.transform.position);
                pl.RideTestUse();
                yield return null;
                yield return null;
                Check("hangar: in sella, a moto ferma, F suona il campanello senza far scendere: torna l'altra moto, quella sotto il pilota resta dov'e'",
                    aimed && pl.Riding && pl.Bike == starter && Flat(isl.LocalOf(pl.transform.position), under) < 0.3f && Flat(InIsland(bt), bay1) < 0.3f,
                    $"scelto {aimed}, in sella {pl.Riding}, il pilota si e' spostato di {Flat(isl.LocalOf(pl.transform.position), under):F2} m, l'altra moto a {InIsland(bt):F1} (la sua piazzola e' {bay1:F1})");
                yield return LeaveVehicle();
            }
            yield return WaitFor(() => starter.Settled && bt.Settled && bp.Settled, 5f);

            // ---------------------------------------------------------------- the plane: along the runway and off the edge
            bool onPlane = false;
            yield return MountByUse(bp, "hangar: l'aereo", ok => onPlane = ok);
            Check("hangar: con F si sale sull'aereo, sulla pista", onPlane && pl.RideGrounded, $"in sella {pl.Riding}");
            if (onPlane)
            {
                DesertBike.botThrottle = 1f;
                float t0 = Time.time, edge = DesertIslandYard.PlateauEdgeSouth(DesertIslandYard.RunwayX);
                bool climbHeld = false, stayedDown = true, left = false;
                Vector3 leftAt = default; float leftSpeed = 0f;
                while (Time.time - t0 < 30f)
                {
                    yield return null;
                    if (!pl.Riding) break;
                    Vector3 l = isl.LocalOf(pl.transform.position);
                    if (pl.RideGrounded && pl.RideSpeed > DesertFlight.TakeoffSpeed + 3f && l.z > edge + 10f && !climbHeld)
                    {
                        climbHeld = true;
                        DesertBike.botHandbrake = true;          // for a plane it is 'climb': on the deck it must not lift it (it flies above the ceiling of the flight)
                        float tc = Time.time;
                        while (Time.time - tc < 0.45f && pl.Riding && isl.LocalOf(pl.transform.position).z > edge + 3f)
                        {
                            yield return null;
                            if (!pl.RideGrounded) stayedDown = false;
                        }
                        DesertBike.botHandbrake = false;
                    }
                    if (!pl.RideGrounded && pl.RideSpeed > 3f) { left = true; leftAt = l; leftSpeed = pl.RideSpeed; break; }
                }
                Check("hangar: l'aereo tenuto 'in salita' sulla pista non si stacca dal suolo (lassu' non c'e' quota da prendere), prosegue sulla pista", climbHeld && stayedDown, climbHeld ? $"staccato {!stayedDown}" : "non e' mai arrivato a quella velocita' sulla pista");
                Check("hangar: l'aereo lascia la roccia dal bordo, con la velocita' per volare (non cade)", left && leftSpeed >= DesertFlight.TakeoffSpeed && leftAt.z < edge + 6f,
                    left ? $"e' partito da z {leftAt.z:F1} (il bordo e' a {edge:F1}), a {leftSpeed * 3.6f:F0} km/h" : "non ha lasciato l'isola in 30 s");
                if (left)
                {
                    yield return new WaitForSeconds(2.5f);
                    float dropped = isl.Position.y - pl.transform.position.y;
                    Check("hangar: oltre il bordo l'aereo vola livellato (non precipita), a piu' di cento metri sopra la sabbia", pl.Riding && !pl.RideGrounded && dropped < 12f && pl.RideAltitude > 100f,
                        $"{dropped:F1} m sotto la quota della pista, {pl.RideAltitude:F0} m sulla sabbia, {pl.RideSpeed * 3.6f:F0} km/h");
                    // the way back: near the island the plane climbs over the deck again, and lands on the runway from the south
                    float deck = isl.Position.y + DesertIsland.DeckY, h0 = pl.transform.position.y - deck;
                    DesertBike.botThrottle = 1f; DesertBike.botHandbrake = true;
                    yield return new WaitForSeconds(2.5f);
                    DesertBike.botHandbrake = false;
                    float h1 = pl.transform.position.y - deck;
                    Check("hangar: vicino all'isola, tenendo 'in salita', l'aereo risale sopra il piano dell'isola", pl.Riding && h1 > h0 + 8f && h1 > 6f, $"da {h0:F1} a {h1:F1} m sul piano");
                    DesertBike.botThrottle = -1f;
                    Vector3 approach = isl.WorldOf(new Vector3(DesertIslandYard.RunwayX, DesertIsland.DeckY + 5f, edge - 14f));
                    pl.RideTestInAir(approach, 0f, 24f);
                    float tl = Time.time;
                    yield return WaitFor(() => !pl.Riding || pl.RideGrounded && Mathf.Abs(pl.RideSpeed) < 0.5f, 12f);
                    Vector3 down = isl.LocalOf(pl.transform.position);
                    Check("hangar: dal cielo a sud della pista l'aereo atterra sull'isola e si ferma", pl.Riding && pl.RideGrounded && isl.Carries(pl.transform.position) && down.z > edge && Mathf.Abs(down.x - DesertIslandYard.RunwayX) < DesertIslandYard.RunwayHalfWidth + 0.5f,
                        $"fermo dopo {Time.time - tl:F1} s a ({down.x:F1}; {down.z:F1}) con {pl.RideSpeed * 3.6f:F0} km/h, in sella {pl.Riding}, a terra {pl.RideGrounded}");
                    pl.RideTestInAir(pl.transform.position + Vector3.up * 30f, 0f, 20f);          // and up again, so that what follows is the plane lost in the air
                    yield return null;
                }
                DesertBike.BotReset();
                pl.AbortRide();                       // in the air: the plane goes back to where it was born (its home is the spot on the runway)
                yield return null;
                pl.Teleport(isl.SpawnWorld());
                yield return null;
                yield return WaitFor(() => pl.GetComponent<CharacterController>().isGrounded, 3f);
            }
            yield return WaitFor(() => bp != null && Flat(InIsland(bp), planeAt) < 0.3f, 3f);
            Check("hangar: l'aereo perso in volo torna a casa sulla pista", bp != null && Flat(InIsland(bp), planeAt) < 0.3f && bp.transform.parent == isl.transform && bp.rider == null, bp == null ? "perso" : $"a {InIsland(bp):F1}");

            // ---------------------------------------------------------------- the island goes: what is parked goes with it, and so does a rider
            Vector3 lStarter = InIsland(starter), lTrack = InIsland(bt), lPlane = InIsland(bp);
            Vector3 wStarter = starter.transform.position;
            float path0 = isl.Path;
            for (int i = 0; i < 4; i++) isl.AddMan();
            yield return WaitFor(() => isl.Path - path0 > 3.5f, 20f);
            float moved = isl.Path - path0;
            float dMoto = Vector3.Distance(lStarter, InIsland(starter)), dTrack = Vector3.Distance(lTrack, InIsland(bt)), dPlane = Vector3.Distance(lPlane, InIsland(bp));
            Check("hangar: con l'isola in marcia le moto e l'aereo parcheggiati vanno con lei (restano dove sono sull'isola)", moved > 3f && dMoto < 0.05f && dTrack < 0.05f && dPlane < 0.05f && Vector3.Distance(wStarter, starter.transform.position) > 2.5f,
                $"l'isola ha fatto {moved:F1} m, scarti sull'isola: moto {dMoto:F3}, moto della pista {dTrack:F3}, aereo {dPlane:F3} m");
            bool carried = false;
            yield return MountByUse(starter, "hangar: con l'isola in marcia, la moto di casa", ok => carried = ok);
            if (carried)
            {
                Vector3 seat0 = isl.LocalOf(pl.transform.position);
                float p0 = isl.Path;
                yield return new WaitForSeconds(2.5f);
                float drift = Flat(seat0, isl.LocalOf(pl.transform.position));
                Check("hangar: chi e' in sella (fermo) viene portato dall'isola in marcia: resta dov'e' sull'isola", pl.Riding && pl.RideGrounded && isl.Path - p0 > 1.2f && drift < 0.3f && isl.Carries(pl.transform.position),
                    $"l'isola ha fatto {isl.Path - p0:F1} m, il pilota si e' spostato sull'isola di {drift:F2} m");
                yield return LeaveVehicle();
            }
            isl.SetHalted(true);

            // ---------------------------------------------------------------- the lamps under the roof come on at night
            var sky = DesertSky.I;
            if (sky != null)
            {
                sky.SetHour(12f, true);
                yield return WaitFor(() => !isl.HangarLampsOn, 3f);
                bool dayOff = !isl.HangarLampsOn;
                sky.SetHour(22f, true);
                yield return WaitFor(() => isl.HangarLampsOn, 3f);
                bool nightOn = isl.HangarLampsOn;
                Check("hangar: le lampade sotto il tetto sono spente di giorno e accese di notte", dayOff && nightOn, $"di giorno spente {dayOff}, di notte accese {nightOn}");
                sky.Frozen = false;
            }

            if (shots) yield return HangarShots();
            DesertBike.BotReset();
        }

        /// <summary>The photos of the hangar and the runway: by day from the side of the cathedral, at night under the lamps, and the runway with its plane, looking at the edge.</summary>
        IEnumerator HangarShots()
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            isl.SetHalted(true);
            yield return WaitFor(() => isl.Speed < 0.02f, 25f);
            var cc = pl.GetComponent<CharacterController>();
            pl.Teleport(OnIsland(50f, -1f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("hangar_giorno", 15.8f, isl.WorldOf(new Vector3(60f, 1.3f, 10f)), 0.9f);
            pl.Teleport(OnIsland(58.3f, 2.6f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("hangar_sera", 21.8f, isl.WorldOf(new Vector3(58.3f, 1.2f, 10f)), 1.4f);
            pl.Teleport(OnIsland(66f, 24f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("pista_aereo", 16.2f, isl.WorldOf(new Vector3(72f, 1.2f, 42f)), 0.9f);
            pl.Teleport(OnIsland(72f, 30f));
            yield return WaitFor(() => cc.isGrounded, 3f);
            yield return Snap("pista_bordo", 16.2f, isl.WorldOf(new Vector3(72f, -1f, -28f)), 0.9f);
        }
    }
}
#endif
