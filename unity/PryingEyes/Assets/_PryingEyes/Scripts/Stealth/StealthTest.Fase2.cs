#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using PryingEyes.Proc;

namespace PryingEyes
{
    /// <summary>The suites of phase 2 (the knife and the power-ups):
    ///   PryingEyes.exe -batchmode [-nographics] -autotest -stealthtest -knifetest -seed N -floor N    result in hotel_build/furtivo/coltello.txt
    ///   PryingEyes.exe -batchmode [-nographics] -autotest -stealthtest -droptest  -seed N -floor N    result in hotel_build/furtivo/drop.txt
    /// Exit 0 ok, 1 failed, 2 the floor has not the clearing that the suite needs (change the seed). Without -nographics they take the photos of the knife (the
    /// poses in mid-air, with the hands) and of the four power-ups.</summary>
    public partial class StealthTest
    {
        // ------------------------------------------------------------------ scena
        /// <summary>Uno spiazzo libero per le scene di prova: dove sta il bersaglio e in che direzione guarda 'dir'. Dietro di lui, a 1,9 m,
        /// sta il giocatore, e a 3,2 m dal giocatore (di fianco) un testimone (il posto che le prove del rumore volevano libero: lo spiazzo si cerca ancora cosi', per
        /// non cambiare luogo alle prove). Tutto sulla navmesh e senza muri o mobili in mezzo.</summary>
        static bool FindOpenSpot(FloorInstance fi, out Vector3 spot, out Vector3 dir, float back = 1.9f)
        {
            spot = Vector3.zero; dir = Vector3.forward;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            Vector3 up1 = Vector3.up * 1.0f;
            bool Free(Vector3 q) => NavMesh.SamplePosition(q, out NavMeshHit fh, 0.3f, NavMesh.AllAreas)
                                    && !Physics.CheckSphere(fh.position + up1, 0.55f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
            foreach (var r in fi.plan.rooms)
            {
                if (r.IsLift || r.type == RoomType.Segreta) continue;      // la stanza segreta e' un posto a parte (si entra a carponi)
                float x0 = r.x0 * 0.1f + 1.3f, x1 = r.x1 * 0.1f - 1.3f, z0 = r.z0 * 0.1f + 1.3f, z1 = r.z1 * 0.1f - 1.3f;
                for (float x = x0; x <= x1; x += 0.8f)
                    for (float z = z0; z <= z1; z += 0.8f)
                        foreach (var d in dirs)
                        {
                            var m = new Vector3(x, 0f, z);
                            var pp = m - d * back;
                            var ww = pp + Vector3.Cross(Vector3.up, d) * 3.2f;
                            if (!Free(m) || !Free(pp) || !Free(ww)) continue;
                            if (!HotelNav.ClearLine(m + up1, pp + up1) || !HotelNav.ClearLine(pp + up1, ww + up1)) continue;
                            // il testimone sente senza muri in mezzo (un muro dimezza la portata dei rumori): linee libere ad altezza d'orecchio
                            if (!HotelNav.ClearLine(ww + Vector3.up * 1.4f, m + Vector3.up * 1.2f) || !HotelNav.ClearLine(ww + Vector3.up * 1.4f, pp + Vector3.up * 2.0f)) continue;
                            if (Physics.Raycast(m + up1, d, 1.2f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                            spot = m; dir = d;
                            return true;
                        }
            }
            return false;
        }

        // ------------------------------------------------------------------ coltello (-knifetest)
        /// <summary>The knife: the slash that kills (130 points), the one that does not (the enemy lives with what is left, the hit pays 10, the second one kills),
        /// the swing at nothing, the weapon that goes down and comes back, and with the graphics the photos of the poses. The grab from behind, which this suite used
        /// to prove too, went with the stealth that made it possible.</summary>
        IEnumerator CheckKnife()
        {
            var gm = GameManager.I;
            var fd = FloorDirector.I;
            var pl = gm.player;
            bool shots = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            yield return new WaitForSeconds(2.0f);
            var kn = Knife.I;
            Check("il coltello c'e' (StealthRig)", kn != null);
            if (kn == null) yield break;
            var wp = pl.weapon;
            Drops.disabled = true;
            Enemy.ClearAll();
            PlayerController.holdLook = true;
            pl.invulnerable = true;
            Enemy.debugFreeze = true;
            Enemy.debugNoSense = true;                       // the target does not fight back: the test decides what it does
            if (!FindOpenSpot(fd.cur, out Vector3 spot, out Vector3 dir)) { Log("nessuno spiazzo libero su questo piano: prova non applicabile (cambia seme)"); NotApplicable("nessuno spiazzo libero su questo piano (cambia seme)"); yield break; }
            Log($"piano {fd.floor} seme {fd.runSeed}: spiazzo in ({spot.x:F1},{spot.z:F1}), il bersaglio guarda ({dir.x:F0},{dir.z:F0})");

            // the target looks at the player (or away from him), who stands 'gap' metres from it along 'dir'
            Enemy monk = null;
            void Stage(Enemy.EnemyType type, bool faceMe, float gap)
            {
                Enemy.ClearAll();
                monk = Enemy.Spawn(type, spot);
                monk.transform.rotation = Quaternion.LookRotation(faceMe ? -dir : dir);
                pl.Teleport(NavPoint(monk.transform.position - dir * gap));
                pl.yaw = Mathf.Atan2(dir.x, dir.z);
                pl.pitch = 0f;
            }
            // G, e si aspetta la fine dell'animazione (e che l'arma risalga)
            IEnumerator Hit()
            {
                kn.DebugAttack();
                float tw = Time.time;
                yield return null;
                while (kn.Playing && Time.time - tw < 3f) yield return null;
                yield return new WaitForSeconds(0.35f);
            }

            // ----- 1) il fendente che uccide: un colpo (120) basta a chi ha 100 PV
            Log("--- fendente che uccide");
            Stage(Enemy.EnemyType.Monaco, true, 1.3f);
            monk.hp = 100f;
            yield return new WaitForSeconds(0.4f);
            int s0 = gm.score, st0 = Knife.statStabs;
            kn.DebugAttack();
            yield return new WaitForSeconds(0.1f);
            Check("durante il colpo l'arma si ritrae", kn.Playing && wp.KnifeBusy);
            float tw1 = Time.time;
            while (kn.Playing && Time.time - tw1 < 3f) yield return null;
            yield return new WaitForSeconds(0.4f);
            Check("il fendente uccide e conta come colpo", monk.IsDead && Knife.statStabs == st0 + 1, $"morto {monk.IsDead}, colpi {Knife.statStabs - st0}");
            Check("l'uccisione col coltello vale 130", gm.score - s0 == Punti.Coltello, $"+{gm.score - s0}");
            Check("a fine colpo l'arma torna", !wp.KnifeBusy && !kn.Playing);

            // ----- 2) il fendente che non uccide: chi sopravvive resta con quello che gli e' rimasto, il colpo paga 10, il secondo uccide
            Log("--- fendente che non uccide");
            Stage(Enemy.EnemyType.Monaco, true, 1.3f);
            yield return new WaitForSeconds(0.4f);
            s0 = gm.score; st0 = Knife.statStabs;
            yield return Hit();
            Check("sopravvive con 80 PV", !monk.IsDead && Mathf.Abs(monk.hp - (200f - Knife.StabDamage)) < 0.5f, $"hp {monk.hp:F0}");
            Check("un colpo che non uccide paga 10", gm.score - s0 == Punti.Colpo, $"+{gm.score - s0}");
            s0 = gm.score;
            yield return Hit();
            Check("il secondo fendente lo uccide: 130", monk.IsDead && gm.score - s0 == Punti.Coltello, $"morto {monk.IsDead}, +{gm.score - s0}");

            // ----- 3) a vuoto
            Log("--- fendente a vuoto");
            Enemy.ClearAll();
            yield return null;
            int wf0 = Knife.statWhiffs;
            yield return Hit();
            Check("a vuoto: contato come mancato", Knife.statWhiffs == wf0 + 1 && !wp.KnifeBusy, $"mancati {Knife.statWhiffs - wf0}");

            // ----- 4) foto: le pose del coltello (mani comprese)
            if (shots)
            {
                Log("--- foto");
                Enemy.debugNoSense = false;
                var torch = Torch.I;                                    // senza torcia il corridoio e' nero e non si vede nemmeno il guanto
                if (torch != null) { torch.charge = 1f; if (!torch.on) torch.Toggle(); }
                Stage(Enemy.EnemyType.Monaco, false, 1.9f);
                yield return new WaitForSeconds(0.8f);
                var poses = new[]
                {
                    (name: "taglio_salita", kind: 0, t: 0.10f), (name: "taglio_colpo", kind: 0, t: 0.19f), (name: "taglio_fine", kind: 0, t: 0.29f),
                    (name: "affondo_colpo", kind: 1, t: 0.17f), (name: "affondo_fine", kind: 1, t: 0.26f),
                };
                foreach (var p in poses)
                {
                    kn.DebugShow(p.kind, p.t);
                    yield return new WaitForSeconds(0.45f);                // l'arma si e' abbassata del tutto
                    GameManager.CamShot(Dir + "/coltello_" + p.name + ".png", null, false);
                }
                kn.DebugHide();
                if (torch != null && torch.on) torch.Toggle();
            }

            Log(Failed == 0 ? "ESITO: ok" : "ESITO: FALLITO");
        }

        // ------------------------------------------------------------------ potenziamenti (-droptest)
        /// <summary>The power-ups: the fall from a kill and the cap of four for a floor, the four effects (Reliquiario: ammunition; Campana: +400, kills within 22 m;
        /// Sguardo and Offerta: 30 s), the expiry of those left on the floor and, with the graphics, the photo of the four models. The Fantasma bonus went with the
        /// candles, and the Processione dei Lumi (every fifth wave: only Veglie, more of them, a Reliquiario as the gift) is played by survivaltest on the wave cycle.</summary>
        IEnumerator CheckDrops()
        {
            var gm = GameManager.I;
            var fd = FloorDirector.I;
            var pl = gm.player;
            var wp = pl.weapon;
            bool shots = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            yield return new WaitForSeconds(2.0f);
            Log($"piano {fd.floor} seme {fd.runSeed}: stanze={fd.cur.plan.rooms.Count}");
            Drops.disabled = true;
            Enemy.ClearAll();
            PlayerController.holdLook = true;
            pl.invulnerable = true;
            Enemy.debugFreeze = true;
            Enemy.debugNoSense = false;
            if (!FindOpenSpot(fd.cur, out Vector3 spot, out Vector3 dir)) { Log("nessuno spiazzo libero su questo piano: prova non applicabile (cambia seme)"); NotApplicable("nessuno spiazzo libero su questo piano (cambia seme)"); yield break; }
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 home = NavPoint(spot - dir * 1.9f);                // dove sta il giocatore a riposo
            void Home() { pl.Teleport(home); pl.yaw = Mathf.Atan2(dir.x, dir.z); pl.pitch = 0f; }
            Home();

            // punti della navmesh a varie distanze dal giocatore: i centri delle stanze
            var ring = new List<Vector3>();
            foreach (var r in fd.cur.plan.rooms)
            {
                if (r.IsLift) continue;
                if (NavMesh.SamplePosition(new Vector3(r.CenterX, 0f, r.CenterZ), out NavMeshHit rh, 2f, NavMesh.AllAreas)) ring.Add(rh.position);
            }
            bool PickAt(float dmin, float dmax, out Vector3 found)
            {
                found = Vector3.zero;
                float bd = float.MaxValue;
                foreach (var q in ring)
                {
                    float d = Vector3.Distance(q, home);
                    if (d < dmin || d > dmax || d >= bd) continue;
                    bd = d; found = q;
                }
                return bd < float.MaxValue;
            }
            int s, n0, f0, pk0, e0;

            // ----- 1) la caduta dall'uccisione (forzata), la raccolta, il tetto di quattro per piano
            Log("--- caduta dall'uccisione");
            Drops.disabled = false;
            n0 = Drops.statSpawned; f0 = Drops.OnFloor; pk0 = Drops.statPicked;
            Drops.forceNext = true;
            var victim = Enemy.Spawn(Enemy.EnemyType.Monaco, NavPoint(home + dir * 6f));
            victim.Damage(100000f, victim.AimPoint, false, true);
            yield return new WaitForSeconds(0.2f);
            var drop = Drops.Live.Count > 0 ? Drops.Live[0] : null;
            Check("l'uccisione forzata lascia un potenziamento", Drops.statSpawned == n0 + 1 && Drops.OnFloor == f0 + 1 && drop != null && !Drops.forceNext, $"caduti {Drops.statSpawned - n0}, sul piano {Drops.OnFloor}");
            Check("cade dove e' morto", drop != null && Vector3.Distance(drop.transform.position, Drops.lastKillPos) < 2.5f, drop != null ? $"a {Vector3.Distance(drop.transform.position, Drops.lastKillPos):F1} m" : "");
            yield return new WaitForSeconds(0.8f);
            Check("a sei metri dal giocatore non si prende da solo", Drops.statPicked == pk0 && Drops.Live.Count == 1);
            if (drop != null)
            {
                var kind = drop.kind;
                pl.Teleport(NavPoint(drop.transform.position));
                yield return new WaitForSeconds(1.0f);
                Check("passandoci vicino lo si prende", Drops.statPicked == pk0 + 1 && Drops.Live.Count == 0, kind.ToString());
            }
            Drops.OnPlayerDied();                                   // spegne i timer di quello che e' stato preso
            Home();
            // tetto: arrivo a quattro con regali lontani dal giocatore, poi uccido a ripetizione
            e0 = Drops.statExpired;
            int nFar = 0;
            Vector3 farSpot = PickAt(9f, 80f, out Vector3 fp) ? fp : NavPoint(home + dir * 9f);
            while (Drops.OnFloor < Drops.PerFloor) { Drops.Spawn(DropKind.Ammo, farSpot + side * (nFar * 0.6f), true); nFar++; }
            n0 = Drops.statSpawned;
            for (int i = 0; i < 48; i++)
            {
                var v = Enemy.Spawn(Enemy.EnemyType.Monaco, NavPoint(home + dir * 6f));
                v.Damage(100000f, v.AimPoint, false, true, DamageSource.Knife);             // il coltello e' la fonte piu' generosa che resta (9% a uccisione)
                if (i % 6 == 5) yield return null;
            }
            Check("raggiunti i quattro del piano non cade piu' niente", Drops.statSpawned == n0 && Drops.OnFloor == Drops.PerFloor, $"caduti {Drops.statSpawned - n0}, sul piano {Drops.OnFloor}/{Drops.PerFloor}");
            Drops.disabled = true;
            Enemy.ClearAll();

            // ----- 2) Reliquiario
            Log("--- Reliquiario");
            wp.mag = 0; wp.reserve = 0;
            pk0 = Drops.statPicked;
            Drops.Spawn(DropKind.Ammo, pl.transform.position, false);
            yield return new WaitForSeconds(1.0f);
            Check("Reliquiario: caricatore e riserva al massimo", Drops.statPicked == pk0 + 1 && wp.mag == wp.magSize && wp.reserve == wp.reserveMax, $"{wp.mag}/{wp.magSize}, riserva {wp.reserve}/{wp.reserveMax}");
            if (wp.WeaponInSlot(1) >= 0)
                Check("Reliquiario: anche l'altra arma", wp.ReserveOf(1) == WeaponDefs.All[wp.WeaponInSlot(1)].reserveMax);

            // ----- 3) Campana
            Log("--- Campana");
            Enemy.ClearAll();
            Home();
            yield return null;
            var near = Enemy.Spawn(Enemy.EnemyType.Monaco, NavPoint(home + dir * 4f));
            Enemy mid = null, far = null;
            if (PickAt(10f, 19f, out Vector3 qMid)) mid = Enemy.Spawn(Enemy.EnemyType.Monaco, qMid);
            Vector3 qFar = Vector3.zero;
            if (PickAt(23f, 27f, out qFar) || PickAt(23f, 300f, out qFar)) far = Enemy.Spawn(Enemy.EnemyType.Monaco, qFar);
            float dMid = mid != null ? Vector3.Distance(mid.transform.position, pl.transform.position) : 0f;
            float dFar = far != null ? Vector3.Distance(far.transform.position, pl.transform.position) : 0f;
            Log($"bersagli: vicino {Vector3.Distance(near.transform.position, pl.transform.position):F1} m, medio {(mid != null ? dMid.ToString("F1") : "-")} m, lontano {(far != null ? dFar.ToString("F1") : "-")} m");
            s = gm.score; n0 = Drops.statSpawned; int nk0 = Drops.statNuked;
            int medals0 = Medals.Points;                             // le medaglie (2026-11-15) pagano a parte: due morti insieme sono una Doppietta, +20
            Drops.Apply(DropKind.Nuke);
            yield return new WaitForSeconds(0.3f);
            int medals = Medals.Points - medals0;
            Check("Campana: uccide chi e' vicino e chi e' entro 22 m", near.IsDead && (mid == null || mid.IsDead), $"vicino {near.IsDead}, medio {(mid != null ? mid.IsDead.ToString() : "-")}");
            if (far != null && dFar > Drops.NukeRadius + 0.5f) Check("Campana: chi e' oltre 22 m sopravvive", !far.IsDead, $"a {dFar:F0} m");
            // i 400 della Campana, e nient'altro: niente punti a testa (Punti.PerUccisione dice 0 per DamageSource.Nuke); le medaglie a catena si tolgono dal conto
            Check("Campana: +400 punti in tutto, nessun punto a testa", gm.score - s - medals == Drops.NukePoints, $"+{gm.score - s}" + (medals > 0 ? $" ({medals} di medaglie)" : ""));
            Check("Campana: conta le uccisioni", Drops.statNuked - nk0 == 1 + (mid != null ? 1 : 0), $"{Drops.statNuked - nk0}");
            Check("Campana: le sue uccisioni non fanno cadere altro", Drops.statSpawned == n0);
            Enemy.ClearAll();

            // ----- 4) Sguardo e Offerta, e la scadenza di quelli lasciati a terra
            Log("--- Sguardo e Offerta");
            Drops.OnPlayerDied();
            Home();
            pk0 = Drops.statPicked;
            Drops.Spawn(DropKind.Insta, pl.transform.position, false);
            Drops.Spawn(DropKind.Double, pl.transform.position, false);
            yield return new WaitForSeconds(1.0f);
            float tBoth = Time.time - 1.0f;                         // quando sono stati presi (circa)
            Check("Sguardo e Offerta presi", Drops.statPicked == pk0 + 2, $"{Drops.statPicked - pk0}");
            Check("Sguardo: ogni colpo uccide, per 30 s", Drops.InstaKill && Drops.InstaLeft > 28f && Drops.InstaLeft <= Drops.Duration, $"{Drops.InstaLeft:F1} s");
            Check("Offerta: i punti valgono il doppio, per 30 s", Drops.DoublePoints && Drops.DoubleLeft > 28f && Drops.DoubleLeft <= Drops.Duration, $"{Drops.DoubleLeft:F1} s");
            s = gm.score;
            gm.AddPoints(10);
            Check("Offerta: 10 punti ne valgono 20", gm.score - s == 20, $"+{gm.score - s}");
            var vi = Enemy.Spawn(Enemy.EnemyType.Monaco, NavPoint(home + dir * 6f));
            s = gm.score;
            vi.Damage(1f, vi.AimPoint, false, true);
            Check("Sguardo: un colpo da 1 uccide un monaco da 200 PV", vi.IsDead, $"hp {vi.hp:F0}");
            Check("Offerta: l'uccisione vale il doppio (120)", gm.score - s == 2 * Punti.Uccisione, $"+{gm.score - s}");
            float tw2 = Time.time;
            while (Time.time - tw2 < 40f && (Drops.InstaKill || Drops.DoublePoints || Drops.Live.Count > 0)) yield return new WaitForSeconds(0.5f);
            float lived = Time.time - tBoth;
            Check("Sguardo e Offerta finiscono dopo 30 s", !Drops.InstaKill && !Drops.DoublePoints && lived > 29f && lived < 33f, $"{lived:F1} s");
            Check("i potenziamenti non presi spariscono dopo 30 s", Drops.Live.Count == 0 && Drops.statExpired - e0 == nFar, $"scaduti {Drops.statExpired - e0}/{nFar}");

            // ----- 5) foto dei quattro modelli
            if (shots)
            {
                Log("--- foto");
                Drops.OnPlayerDied();
                Drops.disabled = true;
                Enemy.ClearAll();
                foreach (var pk in new List<DropPickup>(Drops.Live)) if (pk != null) Destroy(pk.gameObject);
                Drops.NewFloor();
                Home();
                yield return new WaitForSeconds(0.3f);
                var kinds = new[] { DropKind.Ammo, DropKind.Insta, DropKind.Double, DropKind.Nuke };
                for (int i = 0; i < 4; i++) Drops.Spawn(kinds[i], home + dir * 3.6f + side * ((i - 1.5f) * 1.1f), false);
                yield return new WaitForSeconds(1.2f);
                Shot("drop_quattro");
                foreach (var pk in new List<DropPickup>(Drops.Live))
                {
                    Vector3 from = NavPoint(pk.transform.position - dir * 2.05f);          // appena fuori portata di raccolta
                    pl.Teleport(from);
                    Vector3 look = pk.Center - (from + Vector3.up * 1.6f);
                    pl.yaw = Mathf.Atan2(look.x, look.z);
                    pl.pitch = Mathf.Atan2(-look.y, new Vector2(look.x, look.z).magnitude);
                    yield return new WaitForSeconds(0.25f);
                    GameManager.CamShot(Dir + "/drop_" + pk.kind + ".png", null, false);
                }
            }

            Log(Failed == 0 ? "ESITO: ok" : "ESITO: FALLITO");
        }

        // ------------------------------------------------------------------ i volanti non spingono il giocatore (-pushtest)
        /// <summary>Un giocatore fermo (nessun comando) con dieci falene all'attacco addosso: i loro collider non devono spostarlo ne' farlo
        /// uscire dal pavimento. Con -bodiesclash (il vecchio comportamento) la prova serve a vedere il difetto; esito in
        /// hotel_build/furtivo/spinta.txt, uscita 0 ok, 1 fallito, 2 nessuno spiazzo libero.
        ///   PryingEyes.exe -batchmode -nographics -autotest -stealthtest -pushtest -seed N -floor N [-bodiesclash]</summary>
        IEnumerator CheckPush()
        {
            var gm = GameManager.I;
            var fd = FloorDirector.I;
            var pl = gm.player;
            yield return new WaitForSeconds(2.0f);
            Log($"piano {fd.floor} seme {fd.runSeed}: stanze={fd.cur.plan.rooms.Count}; vecchio comportamento (-bodiesclash): {System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bodiesclash") >= 0}");
            Drops.disabled = true;
            Enemy.ClearAll();
            PlayerController.holdLook = true;
            pl.invulnerable = true;
            Enemy.debugFreeze = false;
            if (!FindOpenSpot(fd.cur, out Vector3 spot, out Vector3 dir)) { Log("nessuno spiazzo libero su questo piano: prova non applicabile (cambia seme)"); NotApplicable("nessuno spiazzo libero su questo piano (cambia seme)"); yield break; }
            Vector3 home = NavPoint(spot - dir * 1.9f);
            pl.Teleport(home);
            pl.yaw = Mathf.Atan2(dir.x, dir.z);
            pl.pitch = 0f;
            yield return new WaitForSeconds(0.6f);                       // il controller si posa a terra
            Vector3 start = pl.transform.position;
            int falls0 = FloorDirector.statFalls;
            const int N = 10;
            for (int i = 0; i < N; i++)
            {
                Vector3 p = start + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * (2.4f + (i % 3) * 0.6f);
                p.y = 1.8f;
                var e = Enemy.Spawn(Enemy.EnemyType.Veglia, p);
                e.MakeRelentless();
            }
            float t0 = Time.time, maxMove = 0f, minY = 99f, nearest = 99f;
            while (Time.time - t0 < 14f)
            {
                Vector3 pp = pl.transform.position;
                maxMove = Mathf.Max(maxMove, new Vector2(pp.x - start.x, pp.z - start.z).magnitude);
                minY = Mathf.Min(minY, pp.y);
                foreach (var e in Enemy.All)
                {
                    if (e == null || e.IsDead) continue;
                    Vector3 q = e.transform.position;
                    if (q.y < 0.3f || q.y > 2.2f) continue;               // all'altezza del corpo
                    nearest = Mathf.Min(nearest, new Vector2(q.x - pp.x, q.z - pp.z).magnitude);
                }
                yield return null;
            }
            Log($"misure: spostamento massimo {maxMove:F2} m, quota minima {minY:F2}, falena piu' vicina all'asse del giocatore {nearest:F2} m, cadute {FloorDirector.statFalls - falls0}");
            Check("le falene non spostano un giocatore fermo", maxMove < 0.1f, $"{maxMove:F2} m in 14 s");
            Check("e non lo fanno uscire dal pavimento", minY > -0.5f && FloorDirector.statFalls == falls0, $"quota minima {minY:F2}, cadute {FloorDirector.statFalls - falls0}");
            Enemy.ClearAll();
            Log(Failed == 0 ? "ESITO: ok" : "ESITO: FALLITO");
        }
    }
}
#endif
