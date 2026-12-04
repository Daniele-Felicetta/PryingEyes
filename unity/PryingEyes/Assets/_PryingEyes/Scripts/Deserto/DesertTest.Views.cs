#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly vedute -desertshots: the flying island photographed from where a player stands (on the plateau, in the hangar, at the lift and the slide, on the sand under it, near the men and far
    /// from them). Almost no checks: the photographs (hotel_build/deserto/vedute_*.png) are to be looked at. It fills the hangar and the ropes first, so that there is something to see.</summary>
    public sealed partial class DesertTest
    {
        IEnumerator Views()
        {
            var isl = Isl; var pl = Pl;
            Check("vedute: la partita ha l'isola volante e si scattano le foto (-desertshots, senza -nographics)", isl != null && shots, isl == null ? "nessuna isola" : "senza -desertshots");
            if (isl == null || !shots) yield break;
            Time.timeScale = 1f;
            // a full hangar (every bike and plane) and a full crew; the island is held so that nothing moves while it is photographed
            foreach (var d in DesertBikeDefs.All) if (!d.Free) DesertGarage.Grant(0, d);
            DesertBikes.Rebuild();
            while (isl.Men < DesertIslandBody.Max) isl.AddMan();
            isl.SetHalted(true);
            yield return new WaitForSeconds(2.5f);

            float x1 = DesertIsland.PlateauX1, dockZ = DesertLift.DockZ, mz = DesertSlide.MountZ;
            Vector3 L(float x, float y, float z) => isl.WorldOf(new Vector3(x, y, z));
            IEnumerator View(string name, Vector3 feet, Vector3 look, float hour = 9.5f)
            {
                pl.Teleport(feet);
                yield return new WaitForSeconds(0.5f);
                yield return Snap("vedute_" + name, hour, look, 1.0f);
            }
            Vector3 Deck(float x, float z) => OnIsland(x, z);

            // ---- on the plateau
            var spawn = Deck(DesertIsland.SpawnX, DesertIsland.SpawnZ);
            // the maps with the island: the minimap (in every picture with the HUD) and the Map page of the Select menu
            IEnumerator Paper(string name, Vector3 feet, Vector3 look)
            {
                pl.Teleport(feet);
                Fd.DebugShowMap(false, true);
                yield return WaitFor(() => Gm.hud.DesertMapWanted > 0 && Gm.hud.DesertMapReady >= Gm.hud.DesertMapWanted, 40f);
                yield return View(name, feet, look);
                if (!Gm.hud.OpenHub(0)) yield break;
                yield return new WaitForSeconds(1.5f);
                Shot("vedute_" + name + "_menu");
                yield return null; yield return null;
                Gm.hud.CloseHub();
                yield return new WaitForSeconds(0.4f);
            }
            yield return Paper("00_cartina_isola", spawn, L(18f, 2f, -45f));
            yield return View("01_nascita_nord", spawn, L(23.5f, 6f, 30f));
            yield return View("02_nascita_sud", spawn, L(18f, 2f, -45f));
            yield return View("03_nascita_est", spawn, L(70f, 3f, 20f));
            yield return View("04_nascita_ovest", spawn, L(-30f, 2f, 2.2f));
            yield return View("05_piazzale_facciata", Deck(23.5f, -27f), L(23.5f, 8f, 10f));
            var hire = DesertIslandBody.HirePosition;
            yield return View("06_campana", Deck(hire.x - 3.5f, hire.z + 4f), L(hire.x - 1.5f, 1.4f, hire.z));
            var halt = DesertIslandBody.HaltPosition;
            yield return View("07_leva", Deck(halt.x - 1f, halt.z + 4f), L(halt.x, 1.2f, halt.z));
            yield return View("08_molo_giu", Deck(DesertIsland.JettyX, DesertIsland.JettyEndZ + 1.3f), L(DesertIsland.JettyX, -100f, DesertIsland.PlateauZ0 - 160f));
            yield return View("09_hangar_da_ovest", Deck(47.8f, 1.5f), L(59f, 1.4f, 11f));
            yield return View("10_hangar_dentro", Deck(51.3f, 8.5f), L(60f, 0.9f, 10.5f));
            yield return View("11_hangar_da_sud", Deck(58.3f, -1f), L(58.3f, 1.8f, 10f));
            yield return View("11a_hangar_da_vicino", Deck(56.5f, 5.2f), L(57.5f, 1.4f, 10f));
            var recall = DesertIslandBody.RecallPosition;
            yield return View("11b_campanello", Deck(recall.x - 2.4f, recall.z - 1.4f), L(recall.x, 1.0f, recall.z));
            yield return View("11c_campanello_di_notte", Deck(recall.x - 4.5f, recall.z - 3.5f), L(recall.x + 0.4f, 1.1f, recall.z + 1f), 22.5f);
            yield return View("12_pista_da_nord", Deck(DesertIslandYard.RunwayX, 97f), L(DesertIslandYard.RunwayX, 0.4f, 30f));
            yield return View("13_pista_verso_sud", Deck(DesertIslandYard.RunwayX - 1.5f, 24f), L(DesertIslandYard.RunwayX, 0.4f, -25f));
            yield return View("14_ascensore", Deck(73f, dockZ + 10f), L(x1 + 2f, 2.5f, dockZ - 2f));
            yield return View("15_ascensore_piattaforma", Deck(DesertLift.PlatformX0 + 4.4f, dockZ + 0.4f), L(DesertLift.PlatformX0 + 0.7f, 0.9f, dockZ - 2f));
            yield return View("15b_ascensore_leva_est", Deck(DesertLift.PlatformX0 + 2.4f, dockZ + 0.6f), L(DesertLift.PlatformX0 + DesertLift.Length - 0.7f, 0.9f, dockZ - 2f));
            var call = DesertIslandBody.LiftCallPosition;
            yield return View("16_richiamo", Deck(call.x - 3.2f, call.z - 0.5f), L(call.x, 1.1f, call.z));
            var lev = DesertIslandBody.SlideLeverPosition;
            yield return View("17_scivolo_leva", Deck(lev.x - 4.2f, lev.z + 1.5f), L(lev.x, 1.1f, mz));
            yield return View("18_bordo_est", Deck(x1 - 1.4f, 30f), L(x1 + 14f, -40f, 24f));
            yield return View("18b_bordo_sud", Deck((DesertIsland.AnchorX(5) + DesertIsland.AnchorX(7)) * 0.5f, DesertIsland.PlateauZ0 + 1.3f),
                L((DesertIsland.AnchorX(5) + DesertIsland.AnchorX(7)) * 0.5f + 5f, -30f, DesertIsland.PlateauZ0 - 11f));
            yield return View("19_cattedrale_est", Deck(66f, 40f), L(47f, 5f, 36f));
            yield return View("20_cattedrale_nord", Deck(23.5f, 98f), L(23.5f, 6f, 60f));
            yield return View("21_cattedrale_ovest", Deck(-24f, 20f), L(2f, 5f, 36f));
            // the old graveyard, the gardens north of the church, the torn rim and what floats and pours off it
            yield return View("21a_cimitero", Deck(-15.5f, 18f), L(-17f, 0.8f, 40f));
            yield return View("21b_cimitero_sera", Deck(-15.5f, 56f), L(-18f, 0.8f, 34f), 17.8f);
            yield return View("21c_giardino_nord", Deck(-8f, 74f), L(20f, 1.2f, 92f));
            yield return View("21d_bordo_ovest", Deck(-31f, 30f), L(-40f, -4f, 52f));
            var falls = DesertIslandScenery.Falls(DesertMode.Seed);
            for (int i = 0; i < 2 && i < falls.Count; i++)
            {
                var f = falls[i];          // beside the stream, a few metres in from the edge, looking out along it
                yield return View("21e_sabbia_che_cola_" + (i + 1), Deck(f.x - f.outX * 4f - f.outZ * 5f, f.z - f.outZ * 4f + f.outX * 5f), L(f.x + f.outX * 3f, -6f, f.z + f.outZ * 3f));
            }
            var plan = Fd.cur.plan;
            var sagrato = plan.rooms[HubPlan.Sagrato]; var nave = plan.rooms[HubPlan.Navata];
            yield return View("22_sagrato", isl.WorldOf(Centre(sagrato, 0.06f)) + new Vector3(0f, 0f, -4f), isl.WorldOf(Centre(nave, 3f)));
            yield return View("23_navata", isl.WorldOf(Centre(nave, 0.06f)) + new Vector3(0f, 0f, -6f), isl.WorldOf(Centre(nave, 3f)) + new Vector3(0f, 0f, 8f));
            yield return View("24_notte_piazzale", Deck(23.5f, -27f), L(23.5f, 8f, 10f), 22.5f);
            yield return View("25_notte_hangar", Deck(47.8f, 1.5f), L(59f, 1.4f, 11f), 22.5f);
            yield return View("26_notte_ascensore", Deck(73f, dockZ + 10f), L(x1 + 2f, 2.5f, dockZ - 2f), 22.5f);

            // ---- from the sand
            Vector3 p = isl.Position;
            Vector3 Sand(float x, float z) => new Vector3(x, DesertWorld.Height(x, z) + 0.08f, z);
            Vector3 foot = isl.RopeFoot;
            yield return Paper("29_cartina_sabbia", Sand(foot.x + 60f, foot.z - 50f), isl.WorldOf(new Vector3(18f, -20f, DesertIsland.PlateauZ0)));
            yield return View("30_sotto_la_corda", Sand(foot.x - 3f, foot.z - 9f), isl.RopePointAt(isl.RopeLength - 25f));
            yield return View("31_da_150m", Sand(p.x + 20f, p.z - 190f), isl.WorldOf(new Vector3(23.5f, -6f, 20f)));
            yield return View("32_da_400m", Sand(p.x + 260f, p.z - 320f), isl.WorldOf(new Vector3(23.5f, -6f, 30f)));
            yield return View("33_da_1km", Sand(p.x + 620f, p.z - 800f), isl.WorldOf(new Vector3(23.5f, -6f, 30f)), 16.5f);
            yield return View("34_da_sotto", Sand(p.x + 100f, p.z + 30f), isl.WorldOf(new Vector3(30f, -30f, 35f)));
            // the shadow of the island on the sand, seen from outside it and from far enough that the real shadows have ended (the shaders' own one takes over)
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                if (DesertSky.I != null) DesertSky.I.SetHour(9.5f, true);
                yield return null;
                Vector3 toSun = -sun.transform.forward;
                if (toSun.y > 0.1f)
                {
                    float deckY = isl.WorldOf(new Vector3(23.5f, -20f, 35f)).y;
                    Vector3 under = isl.WorldOf(new Vector3(23.5f, -20f, 35f)), shade = under - toSun * ((deckY - DesertWorld.Height(p.x, p.z)) / toSun.y);
                    yield return View("34a_ombra_da_vicino", Sand(shade.x + 90f, shade.z - 70f), new Vector3(shade.x, DesertWorld.Height(shade.x, shade.z), shade.z));
                    // from the very lip of the island on that side: a step further in and the edge itself hides it
                    Vector3 away = isl.transform.InverseTransformDirection(new Vector3(shade.x - under.x, 0f, shade.z - under.z)).normalized;
                    float reach = 0f;
                    while (DesertIsland.RoundedBox(DesertIsland.PlateauCentreX + away.x * (reach + 0.25f), DesertIsland.PlateauCentreZ + away.z * (reach + 0.25f)) < -0.3f) reach += 0.25f;
                    yield return View("34b_ombra_dall_isola", Deck(DesertIsland.PlateauCentreX + away.x * reach, DesertIsland.PlateauCentreZ + away.z * reach), new Vector3(shade.x, DesertWorld.Height(shade.x, shade.z), shade.z));
                }
            }
            Vector3 man0 = isl.ManPosition(0), man6 = isl.ManPosition(6);
            yield return View("35_uomo_vicino", Sand(man0.x - 4.5f, man0.z + 3.5f), man0 + Vector3.up * 1f);
            yield return View("35b_uomo_di_fianco", Sand(man0.x - 3.2f, man0.z - 0.4f), man0 + Vector3.up * 1.1f);
            yield return View("35c_uomo_di_fronte", Sand(man0.x + 1.4f, man0.z - 3.4f), man0 + Vector3.up * 1.2f);
            isl.SetHalted(false);          // and on the march: a few seconds to get going, then the player waits where the man is about to pass
            yield return new WaitForSeconds(7f);
            man0 = isl.ManPosition(0);
            yield return View("35d_uomo_in_marcia", Sand(man0.x - 3.5f, man0.z - isl.Speed * 1.7f), man0 + new Vector3(0f, 1.1f, -isl.Speed * 1.55f));
            isl.SetHalted(true);
            yield return WaitFor(() => isl.Speed <= 0f, 30f);
            man0 = isl.ManPosition(0); man6 = isl.ManPosition(6);
            // the rough figure that stands for a man far away, looked at from near (as a telescopic sight would)
            DesertIslandBody.testRoughMen = true;
            yield return View("35e_figura_da_vicino", Sand(man0.x - 5.5f, man0.z - 2.5f), man0 + Vector3.up * 1f);
            DesertIslandBody.testRoughMen = false;
            yield return View("36_uomini_30m", Sand(man6.x - 30f, man6.z + 6f), man6 + Vector3.up * 1f);
            yield return View("37_uomini_150m", Sand(man6.x - 145f, man6.z + 40f), man6 + Vector3.up * 1f);
            yield return View("38_uomini_e_isola", Sand(man6.x - 40f, man6.z - 40f), isl.WorldOf(new Vector3(20f, -10f, -40f)));
            yield return View("39_notte_da_sotto", Sand(p.x + 100f, p.z + 30f), isl.WorldOf(new Vector3(30f, -30f, 35f)), 22.5f);
            yield return View("39b_notte_da_150m", Sand(p.x + 20f, p.z - 190f), isl.WorldOf(new Vector3(23.5f, -6f, 20f)), 22.5f);
            yield return View("39c_sera_da_150m", Sand(p.x + 20f, p.z - 190f), isl.WorldOf(new Vector3(23.5f, -6f, 20f)), 18.6f);

            // ---- the slide, let down and gone down
            string no = isl.SlideRequestDeploy();
            yield return WaitFor(() => isl.SlideReady, 40f);
            if (isl.SlideReady)
            {
                yield return View("40_scivolo_imbocco", Deck(DesertSlide.MountX - 6f, mz), isl.SlideSurfacePoint(40f) + Vector3.up * 0.5f);
                yield return View("41_scivolo_a_meta", isl.SlideSurfacePoint(100f) + Vector3.up * 0.15f, isl.SlideSurfacePoint(170f) + Vector3.up * 0.8f);
                Vector3 f2 = isl.SlideFootWorld, along = isl.SlideDirection, side = new Vector3(-along.z, 0f, along.x);
                yield return View("42_scivolo_dal_piede", Sand(f2.x + along.x * 18f + side.x * 9f, f2.z + along.z * 18f + side.z * 9f), isl.SlideSurfacePoint(isl.SlidePlan.length * 0.4f));
                yield return View("43_scivolo_di_lato", Sand(f2.x + side.x * 110f - along.x * 60f, f2.z + side.z * 110f - along.z * 60f), isl.SlideSurfacePoint(isl.SlidePlan.length * 0.35f));
                pl.Teleport(Deck(60f, 60f));
                yield return new WaitForSeconds(0.5f);
                isl.SlideRequestRetract();
                yield return WaitFor(() => isl.SlideStateNow == DesertIslandBody.SlideState.Retracted, 40f);
            }
            else Debug.Log("[PryingEyes] desertotest vedute: lo scivolo non si e' calato: " + (no ?? "ancora in calata"));

            // ---- the lift on the sand
            yield return WaitFor(() => isl.Speed <= 0f, 5f);
            no = isl.TestLandNow();
            if (no == null)
            {
                yield return new WaitForSeconds(2.0f);
                Vector3 deckW = isl.LiftDeckWorld;
                yield return View("44_ascensore_a_terra", Sand(deckW.x + 16f, deckW.z - 11f), deckW + Vector3.up * 1f);
                yield return View("45_ascensore_dalla_rampa", Sand(isl.LiftRampTip.x + 3f, isl.LiftRampTip.z), deckW + Vector3.up * 1.2f);
                yield return View("46_sulla_piattaforma_a_terra", deckW + Vector3.up * 0.1f, deckW + new Vector3(-6f, 40f, -2f));
                yield return View("47_ascensore_notte", Sand(deckW.x + 16f, deckW.z - 11f), deckW + Vector3.up * 4f, 22.5f);
            }
            else Debug.Log("[PryingEyes] desertotest vedute: l'ascensore non scende: " + no);
            pl.Teleport(Deck(DesertIsland.SpawnX, DesertIsland.SpawnZ));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
#endif
