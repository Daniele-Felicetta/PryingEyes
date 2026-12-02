#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using PryingEyes.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly armati: i predoni, i soldati e i cecchini delle torri (Enemy.Gunman.cs, Enemy.Sniper.cs, DesertSnipers). Sulla sabbia aperta: i corpi hanno in mano le
    /// loro armi, chi sta di guardia non spara, chi e' sveglio porta il fucile alla spalla (il preavviso) e poi spara e fa male, le pattuglie arrivano da sole e lontane. Sulla torre
    /// di riferimento: i cecchini salgono quando si e' vicini, mirano col filo rosso per un paio di secondi, colpiscono chi sta fermo e mancano chi si scansa all'ultimo, oltre la
    /// loro gittata non sparano, a chi sta sotto tirano con la pistola, e un morto non torna. Con -desertshots le fotografie dal punto del giocatore (alcune a campo stretto,
    /// come da un cannocchiale).</summary>
    public sealed partial class DesertTest
    {
        Enemy ArmedAt(GunmanKind kind, Vector3 at)
        {
            GroundAt(at.x, at.z, out float y);
            at.y = y;
            if (NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
            return Enemy.Spawn(Enemy.GunmanType(kind), at);
        }

        /// <summary>Via i nemici che camminano (non i cecchini, non i boss).</summary>
        static void ClearWalkers()
        {
            foreach (var g in new List<Enemy>(Enemy.All))
                if (g != null && g.maxHp < 3000f && !Enemy.IsSniper(g.type)) Enemy.Remove(g);
        }

        /// <summary>Gli armati in giro sulla sabbia (fuori da ogni luogo).</summary>
        static void PatrolsAbroad(List<Enemy> into)
        {
            into.Clear();
            var sites = new List<Site>();
            foreach (var e in Enemy.All)
            {
                if (e == null || e.IsDead || !Enemy.IsGunman(e.type) || Enemy.IsSniper(e.type)) continue;
                var p = e.transform.position;
                DesertWorld.SitesNearKnown(p.x, p.z, 7f, sites);
                if (sites.Count == 0) into.Add(e);
            }
        }

        /// <summary>Una foto dagli occhi del giocatore verso 'look'; con 'fov' (gradi) a campo stretto.</summary>
        void LookShot(string name, Vector3 look, float fov = 0f)
        {
            if (!shots) return;
            var cam = Pl.cam; var lens = cam.GetComponent<Camera>();
            Quaternion r0 = cam.rotation; float f0 = lens != null ? lens.fieldOfView : 0f;
            cam.rotation = Quaternion.LookRotation(look - cam.position);
            if (fov > 0f && lens != null) lens.fieldOfView = fov;
            Shot(name);
            cam.rotation = r0;
            if (fov > 0f && lens != null) lens.fieldOfView = f0;
        }

        /// <summary>Un attimo fermi, con chi e' in 'face' rivolto al giocatore, poi la foto.</summary>
        IEnumerator FolkShot(List<Enemy> face, string name, Vector3 look, float fov)
        {
            if (!shots) yield break;
            float t0 = Time.time;
            while (Time.time - t0 < 1.2f)
            {
                Face(look);
                foreach (var e in face)
                {
                    if (e == null || e.IsDead) continue;
                    var to = Pl.transform.position - e.transform.position; to.y = 0f;
                    e.transform.rotation = Quaternion.LookRotation(to);
                }
                yield return null;
            }
            LookShot(name, look, fov);
            yield return null;
        }

        static float Vitals => Pl.hp + Pl.shield;

        /// <summary>A pochi metri il regista del deserto li sveglierebbe: per le fotografie si rimettono a riposo a ogni fotogramma.</summary>
        static IEnumerator KeepAsleep(List<Enemy> folk)
        {
            while (true)
            {
                foreach (var e in folk) if (e != null && !e.IsDead && !e.dormant) e.Doze();
                yield return null;
            }
        }

        IEnumerator ArmedFolk()
        {
            var pl = Pl; var sky = DesertSky.I;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            godMode = true; pl.invulnerable = true;
            bool dropsWere = Drops.disabled; Drops.disabled = true;

            // ---- A: quattro in fila, di guardia
            var open = OpenSand(300f);
            yield return GoTo(open.x, open.y, 3f);
            yield return WaitFor(() => DesertNav.ReadyAround(pl.transform.position, 40f), 30f);
            if (sky != null) sky.SetHour(10.5f, true);
            ClearHorde();
            Vector3 here = pl.transform.position, fwd = Vector3.forward, right = Vector3.right;
            var line = new List<Enemy>();
            for (int i = 0; i < 4; i++)
            {
                var e = ArmedAt(i < 2 ? GunmanKind.Predone : GunmanKind.Soldato, here + right * (-2.1f + 1.4f * i) + fwd * (i == 0 || i == 3 ? 4.4f : 5f));
                if (e == null) continue;
                e.Doze(); e.speed = 0f;
                var q = e.transform.position;
                e.SetHome(new Vector2(q.x - 0.1f, q.z - 0.1f), new Vector2(q.x + 0.1f, q.z + 0.1f));
                line.Add(e);
            }
            var asleep = StartCoroutine(KeepAsleep(line));
            yield return new WaitForSeconds(1.5f);
            Check("armati: due predoni e due soldati nascono col loro corpo", line.Count == 4 && line.TrueForAll(e => e != null && e.GunBody != null), $"{line.Count} nati");
            var held = new List<string>(); bool theirs = true;
            foreach (var e in line)
            {
                var list = Enemy.KindOf(e.type) == GunmanKind.Predone ? Gunmen.RaiderArms : Gunmen.SoldierArms;
                theirs &= System.Array.IndexOf(list, e.GunId) >= 0 && e.GunBody.WeaponRoot != null;
                float tall = e.GunBody.Head != null ? e.GunBody.Head.position.y - e.transform.position.y : 0f;
                held.Add($"{e.type} {e.GunId} testa a {tall:F2} m");
            }
            Check("armati: ognuno ha in mano un'arma della sua gente", line.Count > 0 && theirs, string.Join("; ", held));
            yield return FolkShot(line, "armati_01_fila", here + fwd * 5f + Vector3.up * 1.05f, 0f);
            if (line.Count == 4)
            {
                yield return FolkShot(line, "armati_02_predoni", (line[0].transform.position + line[1].transform.position) * 0.5f + Vector3.up * 1.05f, 32f);
                yield return FolkShot(line, "armati_03_soldati", (line[2].transform.position + line[3].transform.position) * 0.5f + Vector3.up * 1.05f, 32f);
            }
            StopCoroutine(asleep);
            foreach (var e in line) if (e != null) Enemy.Remove(e);

            // di guardia e oltre i 30 m del risveglio: a tiro, ma non si accorgono di nulla
            var resting = new List<Enemy>();
            for (int i = 0; i < 2; i++)
            {
                var e = ArmedAt(i == 0 ? GunmanKind.Predone : GunmanKind.Soldato, here + right * (3f * i - 1.5f) + fwd * 40f);
                if (e == null) continue;
                e.Doze();
                var q = e.transform.position;
                e.SetHome(new Vector2(q.x - 1f, q.z - 1f), new Vector2(q.x + 1f, q.z + 1f));
                resting.Add(e);
            }
            yield return new WaitForSeconds(6f);
            var asRest = new List<string>();
            foreach (var e in resting)
                if (e != null) asRest.Add($"{e.type} a {Flat(e.transform.position, pl.transform.position):F0} m, riposa {e.dormant}, colpi {e.ShotsFired}, in vista {HotelNav.ClearLine(e.transform.position + Vector3.up * 1.52f, pl.transform.position + Vector3.up * 1.2f)}");
            Check("armati: chi riposa a 40 m non si sveglia e non spara", resting.Count == 2 && resting.TrueForAll(e => e != null && e.dormant && e.ShotsFired == 0), string.Join("; ", asRest));
            foreach (var e in resting) if (e != null) Enemy.Remove(e);

            // ---- B: un soldato sveglio a 14 m: il fucile alla spalla, poi il colpo
            ClearHorde(true);
            yield return null;
            var solo = ArmedAt(GunmanKind.Soldato, here + fwd * 14f);
            yield return WaitFor(() => solo != null && solo.TakingAim, 10f);
            float aimed = Time.time;
            Check("armati: il soldato sveglio porta il fucile alla spalla", solo != null && solo.TakingAim);
            if (solo != null)
            {
                yield return new WaitForSeconds(0.25f);
                LookShot("armati_04_mira", solo.transform.position + Vector3.up * 1.1f, 30f);
                yield return WaitFor(() => solo != null && solo.ShotsFired > 0, 8f);
                float waited = Time.time - aimed;
                if (solo != null && solo.ShotsFired > 0) LookShot("armati_05_sparo", solo.transform.position + Vector3.up * 1.1f, 30f);
                Check("armati: spara solo dopo il preavviso (almeno 0,45 s col fucile su)", solo != null && solo.ShotsFired > 0 && waited >= 0.45f, $"{waited:F2} s");
                if (solo != null) Enemy.Remove(solo);
            }

            // ---- C: un predone e un soldato contro chi sta fermo
            ClearHorde(true);
            yield return new WaitForSeconds(0.5f);
            godMode = false; pl.invulnerable = false; pl.hp = 100f; pl.shield = 50f;
            var raider = ArmedAt(GunmanKind.Predone, here + fwd * 17f - right * 3f);
            var soldier = ArmedAt(GunmanKind.Soldato, here + fwd * 14f + right * 3f);
            float life0 = Vitals, t3 = Time.time, firstHurt = -1f;
            while (Time.time - t3 < 14f && Vitals > life0 - 45f && pl.alive && !pl.Downed)
            {
                if (firstHurt < 0f && Vitals < life0 - 0.5f) firstHurt = Time.time - t3;
                yield return null;
            }
            float lost = life0 - Vitals;
            bool stood = pl.alive && !pl.Downed;
            godMode = true; pl.invulnerable = true; pl.hp = 100f; pl.shield = 50f;
            int fired = (raider != null ? raider.ShotsFired : 0) + (soldier != null ? soldier.ShotsFired : 0);
            Check("armati: da una quindicina di metri colpiscono chi sta fermo", lost > 5f, $"-{lost:F0} in {Time.time - t3:F1} s, {fired} colpi sparati");
            Check("armati: il primo colpo non arriva di sorpresa e non stende subito", firstHurt >= 0.5f && stood, $"primo danno dopo {firstHurt:F2} s, in piedi {stood}");
            ClearHorde(true);

            // ---- D: le pattuglie arrivano da sole, e lontane
            var wild = OpenSand(900f);
            yield return GoTo(wild.x, wild.y, 3f);
            yield return WaitFor(() => DesertNav.ReadyAround(pl.transform.position, 90f), 40f);
            if (sky != null) sky.SetHour(11f, true);
            ClearHorde();
            var patrol = new List<Enemy>();
            float t4 = Time.time, cleared = Time.time;
            while (Time.time - t4 < 100f && patrol.Count == 0)
            {
                PatrolsAbroad(patrol);
                if (patrol.Count == 0 && Time.time - cleared > 14f) { ClearHorde(true); cleared = Time.time; }
                yield return new WaitForSeconds(0.5f);
            }
            float nearest = 999f; var who = new List<string>();
            foreach (var e in patrol) { float d = Flat(e.transform.position, pl.transform.position); nearest = Mathf.Min(nearest, d); who.Add($"{e.type} a {d:F0} m"); }
            Check("armati: sulla sabbia arrivano da sole pattuglie armate, lontane (oltre 40 m) e non troppe", patrol.Count > 0 && patrol.Count <= GunmanMix.PatrolCap(1) && nearest > 40f,
                $"pericolo {DesertMode.Danger(wild.x, wild.y):F2}, dopo {Time.time - t4:F0} s: {string.Join(", ", who)}");
            if (patrol.Count > 0)
            {
                yield return new WaitForSeconds(0.5f);
                if (patrol[0] != null) LookShot("armati_06_pattuglia", patrol[0].transform.position + Vector3.up * 1f, 18f);
            }
            ClearHorde();

            // ---- E: i cecchini della torre di riferimento
            var tower = DesertWorld.Landmark();
            int want = DesertSnipers.CountFor(tower);
            Check("armati: la torre di riferimento ha i suoi cecchini", tower != null && want >= 1, $"{want}");
            if (tower == null || want < 1) { Drops.disabled = dropsWere; yield break; }
            yield return GoTo(tower.CentreX, tower.fz0 - 120f, 2f);
            yield return WaitFor(() => AllBuilt(RtOf(tower)), 110f);
            var up = new List<Enemy>();
            yield return WaitFor(() => { DesertSnipers.Standing(RtOf(tower), up); return up.Count == want; }, 30f);
            Check("armati: a un centinaio di metri i cecchini sono sulla torre", up.Count == want, $"{up.Count} di {want}, guscio {AllBuilt(RtOf(tower))}");
            if (up.Count == 0) { Drops.disabled = dropsWere; yield break; }
            bool high = true; var posts = new List<string>();
            foreach (var s in up)
            {
                float above = s.Post.y - DesertWorld.Height(s.Post.x, s.Post.z);
                high &= above > 4f;
                posts.Add($"{s.type} {s.GunId} in {s.Post:F1} ({above:F1} m sopra la sabbia, guarda {s.PostFacing:F0})");
            }
            Check("armati: stanno in alto (tetto o balcone)", high, string.Join("; ", posts));
            var first = up[0];
            Vector3 post = first.Post, facing = first.PostFacing;
            if (sky != null) sky.SetHour(11f, true);

            // si mettono in mostra da 65 m, sul lato che guardano
            Vector3 spot = post + facing * 65f;
            yield return GoTo(spot.x, spot.z, 0.5f);
            ClearWalkers();
            Enemy aiming = null;
            yield return WaitFor(() => { DesertSnipers.Standing(RtOf(tower), up); aiming = up.Find(e => e.SightOn); return aiming != null; }, 25f);
            var seen = new List<string>();
            foreach (var e in up) seen.Add($"{e.type} {e.GunId} fase {e.SniperPhase}, a {Flat(e.transform.position, pl.transform.position):F0} m, vede {HotelNav.ClearLine(e.transform.position + Vector3.up * 1.52f, pl.transform.position + Vector3.up * 1.2f)}");
            Check("armati: da 65 m un cecchino prende di mira, col filo rosso", aiming != null, string.Join("; ", seen));
            if (aiming != null)
            {
                float since = Time.time;
                int before = aiming.ShotsFired;
                yield return new WaitForSeconds(1.1f);
                if (aiming != null)
                {
                    LookShot("armati_07_cecchino_a_occhio", aiming.transform.position + Vector3.up * 1f);
                    LookShot("armati_08_cecchino_cannocchiale", aiming.transform.position + Vector3.up * 1f, 12f);
                }
                // si resta fermi: il colpo arriva
                godMode = false; pl.invulnerable = false; pl.hp = 100f; pl.shield = 50f;
                float lifeA = Vitals;
                yield return WaitFor(() => aiming == null || aiming.ShotsFired > before, 8f);
                float aimFor = Time.time - since;
                if (aiming != null) LookShot("armati_09_cecchino_spara", aiming.transform.position + Vector3.up * 1f, 12f);
                yield return null;
                float hurt = lifeA - Vitals;
                godMode = true; pl.invulnerable = true; pl.hp = 100f; pl.shield = 50f;
                Check("armati: il cecchino spara dopo almeno un secondo e mezzo di mira", aiming != null && aiming.ShotsFired > before && aimFor >= 1.5f, $"{aimFor:F2} s");
                Check("armati: chi resta fermo nel mirino viene colpito", hurt > 20f, $"-{hurt:F0}");

                // si scansa nell'ultimo istante: il colpo manca
                yield return GoTo(spot.x, spot.z, 0.5f);
                ClearWalkers();
                Enemy locked = null;
                yield return WaitFor(() => { DesertSnipers.Standing(RtOf(tower), up); locked = up.Find(e => e.SniperPhase == SniperAim.Phase.Locked); return locked != null; }, 30f);
                if (locked != null)
                {
                    int had = locked.ShotsFired;
                    Vector3 across = Vector3.Cross(Vector3.up, facing).normalized;
                    godMode = false; pl.invulnerable = false; pl.hp = 100f; pl.shield = 50f;
                    float lifeB = Vitals;
                    Vector3 aside = pl.transform.position + across * 2.6f;
                    GroundAt(aside.x, aside.z, out float gy); aside.y = gy + 0.05f;
                    pl.Teleport(aside);
                    yield return WaitFor(() => locked == null || locked.ShotsFired > had, 3f);
                    yield return null;
                    float dodged = lifeB - Vitals;
                    godMode = true; pl.invulnerable = true; pl.hp = 100f; pl.shield = 50f;
                    Check("armati: chi si scansa quando il filo si ferma non viene colpito", locked != null && locked.ShotsFired > had && dodged < 1f, $"-{dodged:F0}");
                }
                else Check("armati: la mira del cecchino si aggancia", false, "mai agganciata");
            }

            // da vicino al piede, com'e' messo (una foto di lato alla sua postazione) e la torre da quaranta metri
            Vector3 near = post + facing * 40f;
            yield return GoTo(near.x, near.z, 0.5f);
            ClearWalkers();
            yield return new WaitForSeconds(1.5f);
            if (first != null)
            {
                LookShot("armati_10_torre_da_sotto", first.transform.position + Vector3.up * 0.8f);
                LookShot("armati_11_torre_da_sotto_stretto", first.transform.position + Vector3.up * 0.8f, 16f);
                if (shots)
                {
                    var cam = pl.cam; Vector3 p0 = cam.position; Quaternion r0 = cam.rotation;
                    Vector3 side = Vector3.Cross(Vector3.up, facing).normalized;
                    cam.position = first.Post + facing * 3.4f + side * 1.8f + Vector3.up * 1.9f;
                    cam.rotation = Quaternion.LookRotation(first.Post + Vector3.up * 0.8f - cam.position);
                    Shot("armati_12_postazione");
                    cam.position = p0; cam.rotation = r0;
                }
            }

            // oltre la gittata: niente mira, niente colpi
            Vector3 beyond = post + facing * 178f;
            yield return GoTo(beyond.x, beyond.z, 0.5f);
            ClearWalkers();
            yield return new WaitForSeconds(2.5f);
            DesertSnipers.Standing(RtOf(tower), up);
            int shot0 = 0; foreach (var e in up) shot0 += e.ShotsFired;
            bool quiet = true;
            float t5 = Time.time;
            while (Time.time - t5 < 7f) { foreach (var e in up) if (e != null && e.SightOn) quiet = false; yield return null; }
            int shot1 = 0; foreach (var e in up) if (e != null) shot1 += e.ShotsFired;
            Check("armati: oltre la gittata (178 m) i cecchini restano al posto e non sparano", up.Count == want && quiet && shot1 == shot0, $"{up.Count} su, colpi {shot1 - shot0}, mira {!quiet}");

            // sotto la torre: la pistola
            Vector3 under = post + facing * 11f;
            yield return GoTo(under.x, under.z, 0.5f);
            ClearWalkers();
            yield return WaitFor(() => first != null && first.GunId == Gunmen.Sidearm, 4f);
            Check("armati: a chi sta sotto (11 m) il cecchino tira con la pistola", first != null && first.GunId == Gunmen.Sidearm, first != null ? first.GunId : "sparito");

            // un morto non torna
            if (first != null) first.Damage(100000f, first.AimPoint, false, false);
            yield return new WaitForSeconds(1.5f);
            yield return GoTo(tower.CentreX, tower.fz0 - 320f, 2f);
            yield return WaitFor(() => { DesertSnipers.Standing(RtOf(tower), up); return up.Count == 0; }, 10f);
            Check("armati: lontano dalla torre i cecchini non ci sono", up.Count == 0, $"{up.Count}");
            yield return GoTo(tower.CentreX, tower.fz0 - 120f, 2f);
            yield return WaitFor(() => AllBuilt(RtOf(tower)), 110f);
            yield return new WaitForSeconds(3f);
            DesertSnipers.Standing(RtOf(tower), up);
            Check("armati: tornando, chi e' morto non c'e' piu'", up.Count == want - 1, $"{up.Count} invece di {want - 1}");

            ClearHorde();
            if (sky != null) sky.Frozen = false;
            Drops.disabled = dropsWere;
        }
    }
}
#endif
