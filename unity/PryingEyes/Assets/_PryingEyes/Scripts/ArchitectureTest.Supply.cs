#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using PryingEyes.Proc;

namespace PryingEyes
{
    public sealed partial class ArchitectureTest
    {
        // -architecturetest -architecturesupply: the supply of the wave cycle, reachable and buyable with every paid door still closed (what a player has when the first wave
        // starts). With -supplybudget it also samples the first wave and logs how much life it brings against the ammunition of a new player.
        IEnumerator RunSupply()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while ((FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning) && Time.realtimeSinceStartup < deadline) yield return null;
            Check("piano pronto per i rifornimenti", FloorDirector.I != null && FloorDirector.I.cur != null);
            if (Failed > 0) yield break;
            var fi = FloorDirector.I.cur; var gm = GameManager.I; var player = gm.player;
            var access = RoomAccessDoors.I;
            Check("aree a pagamento presenti per il rifornimento", access != null && access.Doors.Count > 0);
            if (access == null) yield break;
            Enemy.ClearAll(); player.invulnerable = true;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            // the areas that are open before any door is bought: the supply has to be in them
            bool allClosed = true;
            foreach (var each in access.Doors)
                if (each.TargetRoom >= 0 && access.Access.IsOpen(each.TargetRoom)) allClosed = false;
            Check("a inizio piano le aree a pagamento sono chiuse", allClosed);
            var supply = new List<WallBuy>();
            foreach (var wall in FindObjectsByType<WallBuy>(FindObjectsSortMode.None))
            {
                var room = fi.RoomAt(wall.transform.position);
                if (room != null && access.Access.IsOpen(room.id)) supply.Add(wall);
            }
            const string label = "aree aperte all'inizio";
            Check(label + " possiedono un'arma rifornibile al loro interno", supply.Count > 0);
            if (supply.Count > 0)
            {
                supply.Sort((a, b) => a.price.CompareTo(b.price));
                bool origin = NavMesh.SamplePosition(player.transform.position, out var sample, 2.5f, HotelNav.EnemyMask);
                Check(label + " punto iniziale raggiungibile", origin);
                if (origin)
                {
                    player.Teleport(sample.position);
                    yield return new WaitForSeconds(0.1f);
                    bool reachable = false;
                    foreach (var wall in supply)
                    {
                        Vector3 position = wall.transform.position + wall.transform.forward * 1.5f; position.y = 0.1f;
                        if (!NavMesh.SamplePosition(position, out var approach, 0.8f, HotelNav.EnemyMask)) continue;
                        var path = new NavMeshPath();
                        if (!NavMesh.CalculatePath(player.transform.position, approach.position, HotelNav.EnemyMask, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                        reachable = true;
                        player.Teleport(approach.position);
                        Vector3 look = wall.transform.position - (approach.position + Vector3.up * player.eyeStand);
                        player.yaw = Mathf.Atan2(look.x, look.z); player.pitch = Mathf.Atan2(-look.y, new Vector2(look.x, look.z).magnitude);
                        player.weapon.ResetLoadout(); gm.AddPoints(500 - gm.score);
                        yield return new WaitForSeconds(0.1f);
                        Check(label + " espositore selezionabile con lo sguardo", WallBuy.Tick(player.cam));
                        Check(label + " arma acquistabile con i punti iniziali", wall.price <= 500);
                        WallBuy.TryBuy();
                        Check(label + " F acquista l'arma al prezzo esposto", player.weapon.CurrentIndex == wall.weaponIndex && gm.score == 500 - wall.price);
                        player.weapon.reserve = 0; gm.AddPoints(wall.AmmoPrice - gm.score);
                        WallBuy.Tick(player.cam);
                        if (Photos)
                        {
                            yield return new WaitForSeconds(1.2f); // lascia esaurire il feedback dei punti assegnati dalla prova.
                            WallBuy.Tick(player.cam);
                            GameManager.CamShot(PhotoPath(fi.plan.theme + "_rifornimento"), null, true);
                        }
                        int before = gm.score, cost = wall.AmmoPrice;
                        WallBuy.TryBuy();
                        Check(label + " F riempie la riserva", player.weapon.reserve == player.weapon.reserveMax);
                        Check(label + " paga il prezzo delle sole munizioni", gm.score == before - cost);
                        before = gm.score; WallBuy.TryBuy();
                        Check(label + " riserva piena non costa altri punti", gm.score == before);
                        break;
                    }
                    Check(label + " accessibili dal punto iniziale con le porte a pagamento chiuse", reachable);
                }
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-supplybudget") >= 0)
            {
                // the first wave of the floor, taken enemy by enemy as it is born: its life against the ammunition of a new player
                var rd = RoundDirector.I;
                SurvivalMode.Hold(false);
                rd.SurvivalNextWaveIn(0f);
                float started = Time.time + 20f;
                while (!rd.Fighting && Time.time < started) yield return null;
                Check("la prima ondata parte", rd.Fighting);
                int count = 0, pistolRounds = 0, supplyRounds = 0;
                var seen = new HashSet<Enemy>();
                deadline = Time.time + 40;
                while (rd.Fighting && Time.time < deadline && count < rd.Target)
                {
                    foreach (var enemy in new List<Enemy>(Enemy.All))
                    {
                        if (!rd.Owns(enemy) || !seen.Add(enemy)) continue;
                        count++;
                        pistolRounds += Mathf.CeilToInt(enemy.hp / WeaponDefs.All[WeaponDefs.IndexOf("p9_pieta")].damage);
                        supplyRounds += Mathf.CeilToInt(enemy.hp / WeaponDefs.All[WeaponDefs.IndexOf("smg_tarantola")].damage);
                        Enemy.Remove(enemy); // registra la salute alla nascita, liberando il tetto dei vivi senza premi o gocce.
                    }
                    yield return null;
                }
                Check("campiona l'intera ondata per il bilancio munizioni", count > 0 && count == rd.Target);
                var pistol = WeaponDefs.All[WeaponDefs.IndexOf("p9_pieta")];
                var smg = WeaponDefs.All[WeaponDefs.IndexOf("smg_tarantola")];
                Debug.Log($"[PryingEyes] supplybudget ondata {RoundDirector.Round} nemici={count} corpo a bruciapelo: pistola={pistolRounds}/{pistol.mag + pistol.reserve} colpi iniziali, mitra={supplyRounds}/{smg.mag + smg.reserve}, rifornimento={smg.reserveMax}");
                rd.OnPlayerDied();
                SurvivalMode.Hold(true);
                yield return null;
            }
        }
    }
}
#endif
