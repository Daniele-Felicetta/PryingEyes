#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using PryingEyes.Proc;
using PryingEyes.Testing;

namespace PryingEyes
{
    /// <summary>-autotest -survivaltest [-seed N]: il ciclo a ondate della Torre da soli. La prima ondata parte da sola, nasce solo nelle aree
    /// aperte (e solo in quelle comprate dopo), mai addosso al giocatore e col tetto dei vivi; il premio arriva una volta; tre ondate aprono
    /// l'ascensore; la morte annulla l'ondata e rimette il numero; la quinta e' la Processione dei Lumi (solo Veglie, piu' numerose, regalo).
    /// I nemici li uccide la prova (senza punti: il premio si misura da solo).
    /// Il risultato non dipende da cosa esce a sorte (due cose lo facevano): la Prova dell'ondata e' fissata (Prove.pinned, vedi Run:
    /// Furia si completa da sola con le uccisioni a raffica e paga +520/+640 piu' un potenziamento) e il conto del premio somma i punti dei
    /// colpi che non uccidono (Punti.paidForHits: lo scoppio di un Appestato ferisce chi gli sta accanto e lo lascia vivo, +10 l'uno).
    /// Quel caso, che nelle ondate capita solo a volte, qui e' forzato a ogni giro (BurstPays).</summary>
    public sealed class SurvivalTest : PlayerTest
    {
        protected override string Suite { get { return "survivaltest"; } }
        protected override string ExceptionCheck { get { return null; } }       // la prova non ne ha mai avuto uno
        protected override bool HoldFire { get { return true; } }               // the bot of the automatic run does not shoot by itself (-survivaltest was in the no-fire flags of GameManager)
        protected override string PhotoFlag { get { return "-survivalshots"; } }
        protected override void Finish() { Time.timeScale = 1f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { InstallWhen<SurvivalTest>("-survivaltest"); }

        static int Alive()
        {
            int n = 0;
            foreach (var e in Enemy.All) if (e != null && !e.IsDead) n++;
            return n;
        }

        static void KillAll()
        {
            foreach (var e in new List<Enemy>(Enemy.All))
                if (e != null && !e.IsDead) e.Damage(99999f, e.transform.position + Vector3.up, false, false);
        }

        readonly Dictionary<int, int> spawnsPerRoom = new Dictionary<int, int>();
        float waveDelay;

        /// <summary>Aspetta e gioca un'ondata uccidendo tutti i nemici appena nascono (ogni 0,4 s). Controlla le regole di nascita.</summary>
        IEnumerator PlayWave(int round, bool moth, int expectedTarget, int expectedCap)
        {
            var rd = RoundDirector.I; var fd = FloorDirector.I; var gm = GameManager.I; var access = RoomAccessDoors.I;
            string tag = $"ondata {round}: ";
            float t0 = Time.time;
            while (!rd.Fighting && Time.time - t0 < 45f) yield return null;
            waveDelay = Time.time - t0;
            Check(tag + "parte da sola", rd.Fighting && RoundDirector.Round == round, $"round {RoundDirector.Round}, dopo {waveDelay:F1} s");
            if (!rd.Fighting) yield break;
            Check(tag + "numero di nemici previsto", rd.Target == expectedTarget, $"{rd.Target} invece di {expectedTarget}");
            Check(tag + (moth ? "e' una Processione" : "non e' una Processione"), rd.Moth == moth);
            int scoreBefore = gm.score, statBefore = Drops.statSpawned, medalsBefore = Medals.Points, hitsBefore = Punti.paidForHits;
            var seen = new HashSet<Enemy>();
            int outside = 0, notHunting = 0, tooClose = 0, wrongType = 0, wrongSpeed = 0, maxAlive = 0, armed = 0;
            float killT = 0f, started = Time.time;
            while (rd.Fighting && Time.time - started < 150f)
            {
                foreach (var e in Enemy.All)
                {
                    if (e == null || e.IsDead || !seen.Add(e)) continue;
                    var room = fd.cur.RoomAt(e.transform.position);
                    if (room == null || !access.Access.IsOpen(room.id)) outside++;
                    else spawnsPerRoom[room.id] = (spawnsPerRoom.TryGetValue(room.id, out int c) ? c : 0) + 1;
                    if (e.alert != Alert.Hunting || !e.relentless) notHunting++;
                    if (Targets.NearestDistance(e.transform.position) < 3f) tooClose++;
                    if (moth && e.type != Enemy.EnemyType.Veglia) wrongType++;
                    if (Enemy.IsGunman(e.type)) armed++;
                    if (e.type == Enemy.EnemyType.Monaco)
                    {
                        float multiplier = SurvivalMode.SpeedMultiplier(round, false);
                        if (e.speed < 1.30f * multiplier - .001f || e.speed > 1.60f * multiplier + .001f) wrongSpeed++;
                    }
                }
                maxAlive = Mathf.Max(maxAlive, rd.Alive);
                killT -= Time.deltaTime;
                if (killT <= 0f) { killT = 0.4f; KillAll(); }
                yield return null;
            }
            Check(tag + "finisce", !rd.Fighting, $"{Time.time - started:F0} s, {seen.Count} nati, {armed} armati");
            Check(tag + "nascono tutti", seen.Count == expectedTarget && rd.Spawned == expectedTarget, $"{seen.Count}/{expectedTarget}, contati {rd.Spawned}");
            Check(tag + "mai in un'area chiusa", outside == 0, $"{outside} fuori");
            Check(tag + "sempre all'attacco", notHunting == 0, $"{notHunting} no");
            Check(tag + "velocità reale senza doppio moltiplicatore", wrongSpeed == 0);
            Check(tag + "mai addosso a chi gioca", tooClose == 0, $"{tooClose} a meno di 3 m");
            Check(tag + "tetto dei vivi rispettato", maxAlive <= expectedCap, $"massimo {maxAlive}, tetto {expectedCap}");
            if (moth) Check(tag + "solo Veglie", wrongType == 0, $"{wrongType} di altro tipo");
            // ogni uccisione paga comunque (awardPoints=false toglie solo i 10 per colpo) e le medaglie delle serie (Medals.cs: KillAll ne fa
            // a raffica) pagano a parte; pagano a parte anche i colpi che non uccidono ma non vengono da KillAll: lo scoppio di un Appestato
            // ferisce chi gli sta accanto (+10 l'uno, Punti.paidForHits). Il resto e' il premio dell'ondata, versato una volta sola
            int kills = seen.Count * Punti.PerUccisione(DamageSource.Gun, false), medals = Medals.Points - medalsBefore, hits = Punti.paidForHits - hitsBefore;
            int expectScore = RoundRules.Reward(round) + kills + medals + hits;
            Check(tag + "premio una volta sola", gm.score - scoreBefore == expectScore, $"+{gm.score - scoreBefore}, atteso +{expectScore} (premio {RoundRules.Reward(round)} + uccisioni {kills} + medaglie {medals} + colpi {hits})");
            Check(tag + (moth ? "il regalo della Processione cade" : "nessun regalo"), Drops.statSpawned - statBefore == (moth ? 1 : 0), $"{Drops.statSpawned - statBefore} potenziamenti");
            Check(tag + "pausa prima della successiva", !rd.Fighting && rd.NextWave > 8.5f && rd.NextWave <= RoundDirector.WaveBreak, $"{rd.NextWave:F1} s");
        }

        /// <summary>Lo scoppio di un Appestato, a mano e fra un'ondata e l'altra. Chi gli sta accanto e sopravvive prende un colpo che paga
        /// Punti.Colpo (10); l'uccisione di ognuno paga a parte (60). E' il +10 che KillAll fa a volte senza volerlo nelle ondate dalla
        /// quarta (ogni ondata ha in media tre Appestati): se uno muore con un monaco a pochi metri, lo scoppio lo ferisce e lui
        /// sopravvive, e 'premio una volta sola' deve contarlo (86/87 del 17 novembre 2026: un Appestato e un monaco nati a 3,3 m l'uno
        /// dall'altro, uccisi nello stesso passaggio). Qui il caso c'e' a ogni giro: a 3 m si e' dentro il raggio dello scoppio (3,6 m)
        /// ma il danno (320 al centro, 90 al bordo) non basta a uccidere un monaco di 200 di vita (ci riesce fino a 1,9 m).</summary>
        IEnumerator BurstPays()
        {
            var gm = GameManager.I;
            bool found = MeleeTest.FindArena(out Vector3 spot, out Vector3 forward);
            Check("scoppio: c'e' un tratto libero sulla navmesh", found);
            if (!found) yield break;
            var plague = Enemy.Spawn(Enemy.EnemyType.Appestato, spot);
            var monk = Enemy.Spawn(Enemy.EnemyType.Monaco, spot + forward * 3f);
            int score0 = gm.score, hits0 = Punti.paidForHits, medals0 = Medals.Points;
            float apart = Vector3.Distance(plague.transform.position, monk.transform.position);
            plague.Damage(plague.hp + 5f, plague.AimPoint, false, false);          // come KillAll: senza i 10 per colpo
            Check("scoppio: l'Appestato ucciso ferisce il monaco a 3 m e lo lascia vivo", plague.IsDead && !monk.IsDead && monk.hp < monk.maxHp - 1f,
                $"a {apart:F1} m, vita {monk.hp:F0}/{monk.maxHp:F0}");
            int hits = Punti.paidForHits - hits0;
            Check("scoppio: il colpo che non uccide paga 10 e l'uccisione dell'Appestato 60",
                hits == Punti.Colpo && gm.score - score0 == Punti.Uccisione + Punti.Colpo + (Medals.Points - medals0),
                $"+{gm.score - score0}, colpi {hits}, medaglie {Medals.Points - medals0}");
            monk.Damage(monk.hp + 5f, monk.AimPoint, false, false);
            Check("scoppio: il monaco ferito paga 60 uccidendolo e non altri 10", monk.IsDead && Punti.paidForHits - hits0 == Punti.Colpo &&
                gm.score - score0 == 2 * Punti.Uccisione + Punti.Colpo + (Medals.Points - medals0),
                $"+{gm.score - score0}, colpi {Punti.paidForHits - hits0}, medaglie {Medals.Points - medals0}");
            foreach (var cloud in FindObjectsByType<ToxicCloud>(FindObjectsSortMode.None)) Destroy(cloud.gameObject);     // la nube non deve ferire chi nasce nell'ondata dopo
            yield return null;
        }

        protected override IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + 90f;
            while ((FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning) && Time.realtimeSinceStartup < deadline) yield return null;
            var fd = FloorDirector.I; var gm = GameManager.I; var pl = gm.player;
            var rd = RoundDirector.I; var access = RoomAccessDoors.I;
            Check("piano pronto", fd != null && fd.cur != null && rd != null && access != null);
            if (fd == null || fd.cur == null || rd == null || access == null) yield break;
            Drops.disabled = true;                        // niente cadute a caso: il regalo della Processione si conta da solo
            Prove.pinned = Prove.Kind.Testa;              // niente Prova a caso: KillAll non uccide alla testa, quindi non la completa (Furia si')
            pl.invulnerable = true;
            Check("ciclo a ondate attivo", SurvivalMode.Enabled && RoundDirector.Enabled && !SurvivalMode.HoldWaves);
            Check("stealth spento", !Stealth.Enabled);
            Check("nessuna candela", fd.cur.candles.Count == 0);
            Check("velocità cresce e si ferma alla decima ondata",
                SurvivalMode.SpeedMultiplier(1, false) < SurvivalMode.SpeedMultiplier(5, false) &&
                Mathf.Approximately(SurvivalMode.SpeedMultiplier(10, false), SurvivalMode.SpeedMultiplier(100, false)) &&
                Mathf.Approximately(SurvivalMode.SpeedMultiplier(0, false), 1.6f) &&
                Mathf.Approximately(SurvivalMode.SpeedMultiplier(100, true), 1.15f));
            Check("nessun nemico prima dell'ondata", Alive() == 0 && !rd.Fighting && RoundDirector.Round == 0);
            Check("ascensore sigillato", !fd.ExitOpen);
            Time.timeScale = 3f;

            // ---- ondata 1: parte da sola dopo ~8 s dall'arrivo
            yield return PlayWave(1, false, RoundDirector.SurvivalTarget(1, 1), RoundDirector.SurvivalCap(1, 1));
            Check("la prima ondata parte dopo circa 8 s dall'arrivo", Mathf.Abs(waveDelay - RoundDirector.FirstWaveDelay) < 1.5f, $"{waveDelay:F1} s");
            Check("ondate superate: una", rd.FloorWaves == 1 && !fd.ExitOpen);

            // ---- si compra un'area e ci si va: i nemici nascono anche li', mai in quelle ancora chiuse
            PaidRoomDoor door = null;
            foreach (var d in access.Doors) if (d.TargetRoom >= 0) { door = d; break; }
            Check("c'e' una porta da comprare", door != null);
            int bought = -1;
            if (door != null)
            {
                int room = door.TargetRoom, from = access.OpenSide(door);
                Check("l'acquisto riesce coi punti", access.Access.TryBuy(from, room, 100000, out int cost) && cost > 0 && access.Access.IsOpen(room), $"{cost} punti");
                bought = room;
                yield return new WaitForSeconds(2.2f);
                var r = fd.cur.plan.rooms[room];
                if (NavMesh.SamplePosition(new Vector3(r.CenterX, 0.1f, r.CenterZ), out var spot, 6f, HotelNav.EnemyMask)) pl.Teleport(spot.position);
                Check("la porta pagata e' salita", door.Shutter.IsUp);
            }
            yield return PlayWave(2, false, RoundDirector.SurvivalTarget(2, 1), RoundDirector.SurvivalCap(2, 1));
            Check("ondate superate: due", rd.FloorWaves == 2 && !fd.ExitOpen);
            if (bought >= 0)
            {
                spawnsPerRoom.TryGetValue(bought, out int inBought);
                Debug.Log($"[PryingEyes] survivaltest nascite per area: {string.Join(", ", System.Linq.Enumerable.Select(spawnsPerRoom, kv => kv.Key + "=" + kv.Value))}");
                Check("nell'area comprata, dove sta il giocatore, nasce qualcuno", inBought > 0, $"area {bought}: {inBought} nascite");
            }

            // ---- ondata 3: l'ascensore si apre alla fine
            yield return PlayWave(3, false, RoundDirector.SurvivalTarget(3, 1), RoundDirector.SurvivalCap(3, 1));
            Check("tre ondate aprono l'ascensore", rd.FloorWaves == 3 && fd.ExitOpen);
            yield return BurstPays();

            // ---- la morte annulla l'ondata
            rd.SurvivalNextWaveIn(0f);
            float w = Time.time;
            while ((!rd.Fighting || Alive() < 3) && Time.time - w < 40f) yield return null;
            int before = RoundDirector.Round;
            Check("ondata 4 in corso con almeno tre nemici", rd.Fighting && Alive() >= 3 && before == 4, $"round {before}, vivi {Alive()}");
            pl.invulnerable = false;
            pl.Hurt(99999f);
            yield return null; yield return null;
            // 0.7.2: a zero si va a terra e l'ondata continua (ci si puo' ancora rialzare); la morte vera arriva col dissanguamento
            Check("a terra: l'ondata continua", pl.alive && pl.Downed && rd.Fighting, $"vivo {pl.alive}, a terra {pl.Downed}");
            pl.BleedOutNow();
            yield return null; yield return null;
            Check("morte: l'ondata e' annullata e i nemici spariscono", !pl.alive && !rd.Fighting && Alive() == 0, $"vivi {Alive()}");
            Check("morte: il numero dell'ondata torna indietro", RoundDirector.Round == before - 1, $"round {RoundDirector.Round}");
            w = Time.time;
            while (!pl.alive && Time.time - w < 12f) yield return null;
            pl.invulnerable = true;
            Check("il giocatore rinasce", pl.alive);
            Check("l'ascensore resta aperto", fd.ExitOpen);
            yield return PlayWave(before, false, RoundDirector.SurvivalTarget(before, 1), RoundDirector.SurvivalCap(before, 1));

            // ---- la quinta e' la Processione dei Lumi
            rd.SurvivalNextWaveIn(0f);
            int mothTarget = Mathf.Min(100, Mathf.RoundToInt(RoundDirector.SurvivalTarget(5, 1) * RoundRules.MothCountMul));
            yield return PlayWave(5, true, mothTarget, RoundDirector.SurvivalCap(5, 1) + RoundRules.MothAliveBonus);

            // ---- la gente armata nella torre, solo se chiesta (-survivalarmed)
            if (TestRun.Has("-survivalarmed")) yield return ArmedInTheTower();
        }

        /// <summary>The longest clear stretch from a spawn point of the floor (navmesh all along, nothing at chest height), up to 'most' metres.</summary>
        static float LongStretch(out Vector3 from, out Vector3 forward, float most)
        {
            from = forward = Vector3.zero;
            float best = 0f;
            foreach (var point in FloorDirector.I.cur.groundSpawns)
            {
                if (point.y > 0.5f) continue;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 direction = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                    float d = 0f;
                    while (d + 0.5f <= most)
                    {
                        Vector3 at = point + direction * (d + 0.5f);
                        if (!NavMesh.SamplePosition(at, out var sample, 0.35f, NavMesh.AllAreas) || Mathf.Abs(sample.position.y - point.y) > 0.2f ||
                            Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.6f, 0.3f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) break;
                        d += 0.5f;
                    }
                    if (d > best) { best = d; from = point; forward = direction; }
                }
            }
            return best;
        }

        static void LookAt(PlayerController pl, Vector3 at)
        {
            Vector3 d = at - pl.cam.position;
            pl.yaw = Mathf.Atan2(d.x, d.z);
            pl.pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude);
        }

        static IEnumerator Looking(PlayerController pl, Enemy e, float seconds)
        {
            float t = Time.time;
            while (Time.time - t < seconds && e != null) { LookAt(pl, e.AimPoint); yield return null; }
        }

        static Enemy ArmedAt(Enemy.EnemyType type, Vector3 at)
        {
            if (NavMesh.SamplePosition(at, out var hit, 0.8f, HotelNav.EnemyMask)) at = hit.position;
            var e = Enemy.Spawn(type, at);
            if (e != null) e.MakeRelentless();
            return e;
        }

        /// <summary>-survivalarmed: the people with guns in the tower. A soldier and a raider put at the far end of the longest clear stretch of the floor take aim,
        /// shoot and hurt a player who stands there; with -survivalshots (graphics card) two photographs from the player's eyes.</summary>
        IEnumerator ArmedInTheTower()
        {
            var pl = GameManager.I.player;
            SurvivalMode.Hold(true);
            KillAll();
            Time.timeScale = 1f;
            yield return new WaitForSeconds(5f);        // il cartello di fine ondata se ne va, per le foto
            float length = LongStretch(out Vector3 spot, out Vector3 forward, 14f);
            Check("armati nella torre: c'e' un tratto libero di almeno 7 m", length >= 7f, $"{length:F1} m");
            if (length < 7f) yield break;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            pl.Teleport(spot);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var soldier = ArmedAt(Enemy.EnemyType.Soldato, spot + forward * (length - 0.4f) + right * 0.3f);
            var raider = ArmedAt(Enemy.EnemyType.Predone, spot + forward * (length - 1.8f) - right * 0.5f);
            LookAt(pl, spot + forward * length + Vector3.up * 1.2f);
            yield return new WaitForSeconds(0.1f);
            Check("armati nella torre: un soldato e un predone col loro corpo e un'arma in mano",
                soldier != null && raider != null && soldier.GunBody != null && raider.GunBody != null && soldier.GunId != null && raider.GunId != null,
                $"{soldier?.GunId}, {raider?.GunId}");
            if (soldier == null || raider == null) yield break;

            Enemy aiming = null;
            float t0 = Time.time;
            while (Time.time - t0 < 10f && aiming == null)
            {
                aiming = soldier.TakingAim ? soldier : raider.TakingAim ? raider : null;
                LookAt(pl, soldier.AimPoint);
                yield return null;
            }
            int before = soldier.ShotsFired + raider.ShotsFired;
            float aimedAt = Time.time;
            Check("armati nella torre: prendono di mira", aiming != null, $"dopo {Time.time - t0:F1} s");
            if (aiming != null)
            {
                yield return Looking(pl, aiming, 0.25f);
                LookAt(pl, soldier.AimPoint + right * 0.9f + Vector3.down * 0.4f);       // di lato: il mirino non copra la visiera nella foto
                yield return null;
                Photo("armati_torre_01_mira");
            }
            pl.invulnerable = false; pl.hp = 100f; pl.shield = 50f;
            float life = pl.hp + pl.shield, firstShot = -1f;
            t0 = Time.time;
            while (Time.time - t0 < 14f && pl.alive && !pl.Downed && pl.hp + pl.shield > life - 15f)
            {
                LookAt(pl, soldier.AimPoint);
                yield return null;
                // dopo il fotogramma, non prima: il colpo che chiude l'attesa va contato anche lui
                if (firstShot < 0f && soldier.ShotsFired + raider.ShotsFired > before) firstShot = Time.time - aimedAt;
            }
            float lost = life - pl.hp - pl.shield;
            int shots = soldier.ShotsFired + raider.ShotsFired - before;
            pl.invulnerable = true; pl.hp = 100f; pl.shield = 50f;
            Photo("armati_torre_02_sparo");
            Check("armati nella torre: sparano e colpiscono chi sta fermo", shots > 0 && lost > 5f, $"{shots} colpi, -{lost:F0}, primo colpo dopo {firstShot:F2} s di mira");
            if (TestRun.Has(PhotoFlag) && !soldier.IsDead)
            {
                // da pochi passi, nel buio della sala: la visiera e le spie del soldato
                Vector3 toward = soldier.transform.position - pl.transform.position; toward.y = 0f; toward.Normalize();
                pl.Teleport(soldier.transform.position - toward * 4f);
                float since = Time.time;
                while (Time.time - since < 0.8f) { LookAt(pl, soldier.AimPoint + Vector3.Cross(Vector3.up, toward) * 0.7f + Vector3.down * 0.3f); yield return null; }
                Photo("armati_torre_03_vicino");
            }
            Enemy.Remove(soldier); Enemy.Remove(raider);
            SurvivalMode.Hold(false);
        }
    }
}
#endif
