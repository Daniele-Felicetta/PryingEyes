#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly isolacosti (with graphics, hidden window): what a frame of the flying island costs at 1920x1080 (<c>RenderMs</c>: the camera drawn by hand, the median of nine) from the
    /// places a player stands, by day and by night, with a full hangar and a full crew. At each place it also switches off, one at a time, what the island adds (its lamps, the men, the ropes, the
    /// rock and what hangs from it, the things on it and round it, the cathedral), so that the line says where the milliseconds go. Above 33 ms a place is a problem.</summary>
    public sealed partial class DesertTest
    {
        IEnumerator IslandCosts()
        {
            var isl = Isl; var pl = Pl; var sky = DesertSky.I;
            Check("isola: costi: serve l'isola e la scheda grafica (senza -nographics)", isl != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null, isl == null ? "nessuna isola" : "");
            if (isl == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            Time.timeScale = 1f;
            foreach (var d in DesertBikeDefs.All) if (!d.Free) DesertGarage.Grant(0, d);
            DesertBikes.Rebuild();
            while (isl.Men < DesertIslandBody.Max) isl.AddMan();
            isl.SetHalted(true);
            yield return new WaitForSeconds(3f);
            perfWorst = 0f;
            Vector3 L(float x, float y, float z) => isl.WorldOf(new Vector3(x, y, z));
            Vector3 p = isl.Position;
            Vector3 Sand(float x, float z) => new Vector3(x, DesertWorld.Height(x, z) + 0.08f, z);

            IEnumerator Place(string what, Vector3 feet, Vector3 look, float hour)
            {
                if (sky != null) sky.SetHour(hour, true);
                pl.Teleport(feet);
                Face(look);
                yield return new WaitForSeconds(2.5f);
                Face(look);
                yield return null;
                yield return IslandCostAt(what);
            }

            yield return Place("sul sagrato verso la cattedrale (giorno)", OnIsland(DesertIsland.SpawnX, DesertIsland.SpawnZ), L(23.5f, 6f, 30f), 10f);
            yield return Place("sul piazzale verso la corda (giorno)", OnIsland(23.5f, -12f), L(18f, -40f, -90f), 10f);
            yield return Place("davanti all'hangar pieno (giorno)", OnIsland(47.8f, 1.5f), L(59f, 1.4f, 11f), 10f);
            yield return Place("sul sagrato (notte)", OnIsland(DesertIsland.SpawnX, DesertIsland.SpawnZ), L(23.5f, 6f, 30f), 23f);
            yield return Place("davanti all'hangar pieno (notte)", OnIsland(47.8f, 1.5f), L(59f, 1.4f, 11f), 23f);
            yield return Place("dalla sabbia sotto l'isola (giorno)", Sand(p.x + 100f, p.z + 30f), L(30f, -30f, 35f), 10f);
            yield return Place("dalla sabbia sotto l'isola (notte)", Sand(p.x + 100f, p.z + 30f), L(30f, -30f, 35f), 23f);
            yield return Place("dalla sabbia a 150 m (notte)", Sand(p.x + 20f, p.z - 190f), L(23.5f, -6f, 20f), 23f);
            Vector3 man = isl.ManPosition(6);
            yield return Place("fra gli uomini alle funi (giorno)", Sand(man.x - 20f, man.z + 6f), man + Vector3.up, 10f);
            if (sky != null) sky.Frozen = false;
            Debug.Log($"[PryingEyes] desertotest isola costi: il posto peggiore costa {perfWorst:F1} ms a 1920x1080");
        }

        IEnumerator IslandCostAt(string place)
        {
            var isl = Isl;
            float all = RenderMs();
            if (all < 0f) yield break;
            perfWorst = Mathf.Max(perfWorst, all);
            Check($"isola: {place}: un fotogramma a 1920x1080 costa meno di 33 ms (30 al secondo)", all < 33f, $"{all:F1} ms");

            var lamps = new List<Light>();
            foreach (var l in isl.GetComponentsInChildren<Light>(false)) if (l.enabled && l.type != LightType.Directional) lamps.Add(l);
            var crewRoot = isl.CrewRoot;
            var ropes = new List<LineRenderer>();
            ropes.AddRange(isl.GetComponentsInChildren<LineRenderer>(false));
            if (crewRoot != null) ropes.AddRange(crewRoot.GetComponentsInChildren<LineRenderer>(false));
            var rock = new List<Renderer>();
            foreach (var name in new[] { "Roccia", "Cornicioni", "Contrafforti", "Radici", "Catene e lanterne", "Vetri delle lanterne" })
            {
                var t = isl.transform.Find(name);
                if (t != null && t.TryGetComponent<Renderer>(out var r)) rock.Add(r);
            }
            var scenery = new List<Renderer>();
            foreach (var name in new[] { "Pianoro", "Pianoro (arredi)", "Rocce sospese", "Sabbia che cola" })
            {
                var t = isl.transform.Find(name);
                if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>(false)) if (r.enabled) scenery.Add(r);
            }
            var hubRenderers = new List<Renderer>();
            if (isl.Hub != null && isl.Hub.root != null) foreach (var r in isl.Hub.root.GetComponentsInChildren<Renderer>(false)) if (r.enabled) hubRenderers.Add(r);

            var sb = new StringBuilder($"[PryingEyes] desertotest isola costi {place}: tutto {all:F1} ms");
            sb.Append($" [{lamps.Count} luci dell'isola, {isl.Men} uomini, {ropes.Count} funi, {hubRenderers.Count} pezzi della cattedrale]");
            var steps = new List<(string name, Action off, Action on)>
            {
                ("le luci dell'isola", () => { foreach (var l in lamps) if (l != null) l.enabled = false; }, () => { foreach (var l in lamps) if (l != null) l.enabled = true; }),
                ("gli uomini", () => { if (crewRoot != null) crewRoot.gameObject.SetActive(false); }, () => { if (crewRoot != null) crewRoot.gameObject.SetActive(true); }),
                ("le funi", () => { foreach (var l in ropes) if (l != null) l.enabled = false; }, () => { foreach (var l in ropes) if (l != null) l.enabled = true; }),
                ("la roccia", () => { foreach (var r in rock) if (r != null) r.enabled = false; }, () => { foreach (var r in rock) if (r != null) r.enabled = true; }),
                ("il paesaggio", () => { foreach (var r in scenery) if (r != null) r.enabled = false; }, () => { foreach (var r in scenery) if (r != null) r.enabled = true; }),
                ("la cattedrale", () => { foreach (var r in hubRenderers) if (r != null) r.enabled = false; }, () => { foreach (var r in hubRenderers) if (r != null) r.enabled = true; }),
            };
            foreach (var (name, off, on) in steps)
            {
                off(); yield return null;
                float ms = RenderMs(6);
                on(); yield return null;
                sb.Append($", senza {name} {ms:F1}");
            }
            sb.Append($", di nuovo tutto {RenderMs(6):F1}");
            Debug.Log(sb.ToString());
        }
    }
}
#endif
