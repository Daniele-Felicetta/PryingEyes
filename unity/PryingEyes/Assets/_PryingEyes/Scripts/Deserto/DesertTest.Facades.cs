#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using PryingEyes.Proc;
using Unity.Profiling;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly facciate: le torri e i teatri del deserto come li vede chi gioca. Con -desertshots le fotografie ad altezza d'uomo (dalla porta, da trenta e da settanta metri, a due passi
    /// dal muro, da lontano col guscio e piu' lontano con la pelle, di notte); con la scheda grafica anche il costo in ogni inquadratura: il fotogramma a 1920x1080, i triangoli e i disegni che il motore
    /// conta su un solo disegno della camera, i pezzi di mesh in vista e il peso delle mesh del luogo (muri, facciata, pelle lontana). Le inquadrature partono dalla pianta, quindi sono le stesse prima e
    /// dopo un ritocco dell'esterno.</summary>
    public sealed partial class DesertTest
    {
        static readonly string[] RenderCounters = { "Triangles Count", "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Shadow Casters Count" };

        IEnumerator Facades()
        {
            var sky = DesertSky.I;
            var towers = new List<Site>();
            var seen = new HashSet<string>();
            var landmark = DesertWorld.Landmark();
            if (landmark != null) { towers.Add(landmark); seen.Add(TowerKey(landmark)); }
            PickDistinct(s => s.IsTower && s != landmark, TowerKey, 4, towers, seen);
            var theatres = new List<Site>();
            PickDistinct(s => s.kind == SiteKind.Teatro && s.plan != null, s => s.state.ToString(), 2, theatres, new HashSet<string>());
            Debug.Log($"[PryingEyes] desertotest facciate: torri {string.Join("; ", towers)}; teatri {string.Join("; ", theatres)}");
            Check("ci sono torri e teatri da guardare", towers.Count >= 2 && theatres.Count >= 1, $"{towers.Count} torri, {theatres.Count} teatri");
            for (int i = 0; i < towers.Count; i++) yield return TowerViews(towers[i], i + 1);
            for (int i = 0; i < theatres.Count; i++) yield return TheatreViews(theatres[i], i + 1);
            if (sky != null) sky.Frozen = false;
        }

        static string TowerKey(Site s) => (s.church ? "chiesa" : s.theme.ToString()) + "/" + s.state;

        /// <summary>I luoghi che passano il filtro, dal piu' vicino (per anelli di celle) e uno per ogni chiave.</summary>
        static void PickDistinct(Func<Site, bool> want, Func<Site, string> key, int count, List<Site> into, HashSet<string> seen)
        {
            for (int ring = 1; ring <= 16 && into.Count < count; ring++)
                for (int cx = -ring; cx <= ring && into.Count < count; cx++)
                    for (int cz = -ring; cz <= ring && into.Count < count; cz++)
                    {
                        if (Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz)) != ring) continue;
                        var s = DesertWorld.SiteOf(cx, cz);
                        if (s != null && want(s) && seen.Add(key(s))) into.Add(s);
                    }
        }

        /// <summary>La porta piu' larga sulla sabbia di un luogo: dov'e' (m) e verso dove guarda. Senza porte il lato sud.</summary>
        static bool SandDoor(Site s, out Vector3 at, out Vector3 outward)
        {
            var p = s.IsStack ? s.levels[s.entrance] : s.plan;
            Opening best = null;
            foreach (var o in p.openings)
                if (o.b < 0 && o.sill < 0.01f && !o.oneSided && o.style != OpenStyle.Ascensore && o.style != OpenStyle.Passaggio && (best == null || o.width > best.width)) best = o;
            if (best == null) { at = new Vector3(s.CentreX, s.padY, s.fz0); outward = Vector3.back; return false; }
            var r = p.rooms[best.a];
            float c = best.center * 0.1f, l = best.line * 0.1f;
            at = best.alongX ? new Vector3(c, s.padY, l) : new Vector3(l, s.padY, c);
            outward = best.alongX ? new Vector3(0f, 0f, Mathf.Sign(l - r.CenterZ)) : new Vector3(Mathf.Sign(l - r.CenterX), 0f, 0f);
            return true;
        }

        /// <summary>L'ora della giornata in cui il sole batte di sbieco su un muro che guarda verso 'face' (cosi' si leggono rilievi e rientranze); la stessa prima e dopo.</summary>
        static float SunOn(Vector3 face)
        {
            float best = 11f, score = float.MaxValue;
            foreach (float h in new[] { 8.2f, 9.5f, 11f, 13f, 14.8f, 16.2f })
            {
                var e = DesertClock.Evaluate(h);
                float d = Vector3.Dot(new Vector3(e.sunX, 0f, e.sunZ).normalized, face);
                float miss = Mathf.Abs(d - 0.62f);
                if (miss < score) { score = miss; best = h; }
            }
            return best;
        }

        IEnumerator TowerViews(Site s, int n)
        {
            string nm = $"fac_torre{n}";
            var centre = new Vector3(s.CentreX, s.padY, s.CentreZ);
            SandDoor(s, out var door, out var face);
            var side = Vector3.Cross(Vector3.up, face);
            float h = s.Height, day = SunOn(face);
            yield return GoTo(door.x + face.x * 14f, door.z + face.z * 14f);
            yield return WaitFor(() => AllBuilt(RtOf(s)), 90f);
            Check($"facciate: la torre {n} ({s.theme}{(s.church ? ", chiesa" : "")}, {s.state}) si costruisce", AllBuilt(RtOf(s)), s.ToString());
            if (!AllBuilt(RtOf(s))) yield break;
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[PryingEyes] desertotest facciate: torre {n} {s}, peso {SiteWeight(s)}");
            yield return Viewpoint(nm + "_a_porta", s, day, door + face * 11f, new Vector3(door.x, s.padY + 6.5f, door.z));
            yield return Viewpoint(nm + "_b_trenta", s, day, door + face * 28f + side * 13f, centre + Vector3.up * h * 0.4f);
            yield return Viewpoint(nm + "_c_intera", s, day, centre + (face * 0.8f + side * 0.6f).normalized * 78f, centre + Vector3.up * h * 0.48f);
            // a due passi dal muro: il lato opposto alle terrazze, guardando in su lungo la parete
            var wall = new Vector3(s.fx0 + (s.fx1 - s.fx0) * 0.62f, s.padY, s.fz0);
            yield return Viewpoint(nm + "_d_muro", s, SunOn(Vector3.back), wall + Vector3.back * 3.4f + Vector3.left * 3.5f, wall + new Vector3(0.8f, 4.6f, 0f));
            yield return Viewpoint(nm + "_e_lontana", s, day, centre + (face * 0.6f - side * 0.8f).normalized * 215f, centre + Vector3.up * h * 0.55f);
            yield return Viewpoint(nm + "_f_notte", s, 22.8f, centre + (face * 0.9f - side * 0.45f).normalized * 52f, centre + Vector3.up * h * 0.36f);
            // oltre 430 m il guscio si scarica e resta la pelle
            var far = centre + face * 520f;
            yield return GoTo(far.x, far.z, 4f);
            yield return WaitFor(() => { var skin = Dd != null ? Dd.FarSkinOf(s) : null; return RtOf(s) == null && skin != null && skin.Done && skin.Shown; }, 60f);
            Debug.Log($"[PryingEyes] desertotest facciate: torre {n} da lontano, peso {SiteWeight(s)}");
            yield return Viewpoint(nm + "_g_orizzonte", s, day, far, centre + Vector3.up * h * 0.5f);
        }

        IEnumerator TheatreViews(Site s, int n)
        {
            string nm = $"fac_teatro{n}";
            var p = s.plan;
            var foyer = p.Find(RoomKind.Foyer); var hall = p.Find(RoomKind.Platea);
            Check($"facciate: il teatro {n} ha foyer e platea", foyer != null && hall != null, s.ToString());
            if (foyer == null || hall == null) yield break;
            var centre = new Vector3(s.CentreX, s.padY, s.CentreZ);
            var away = new Vector3(foyer.CenterX - hall.CenterX, 0f, foyer.CenterZ - hall.CenterZ);
            var face = Mathf.Abs(away.x) > Mathf.Abs(away.z) ? new Vector3(Mathf.Sign(away.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(away.z));
            var side = Vector3.Cross(Vector3.up, face);
            // il centro del muro del foyer dalla parte opposta alla sala: la fronte del teatro
            var front = new Vector3(foyer.CenterX, s.padY, foyer.CenterZ) + face * (Mathf.Abs(face.x) > 0.5f ? foyer.W : foyer.D) * 0.05f;
            float day = SunOn(face);
            yield return GoTo(front.x + face.x * 16f, front.z + face.z * 16f);
            yield return WaitFor(() => AllBuilt(RtOf(s)), 90f);
            Check($"facciate: il teatro {n} ({s.state}) si costruisce", AllBuilt(RtOf(s)), s.ToString());
            if (!AllBuilt(RtOf(s))) yield break;
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[PryingEyes] desertotest facciate: teatro {n} {s}, fronte a {front:F1} verso {face}, peso {SiteWeight(s)}");
            yield return Viewpoint(nm + "_a_fronte", s, day, front + face * 17f, front + Vector3.up * 4.2f);
            yield return Viewpoint(nm + "_b_trequarti", s, day, front + face * 19f + side * 19f, front + Vector3.up * 4f - side * 1.5f);
            SandDoor(s, out var door, out var outward);
            yield return Viewpoint(nm + "_c_porta", s, SunOn(outward), door + outward * 6.5f + Vector3.Cross(Vector3.up, outward) * 1.2f, door + Vector3.up * 2.9f);
            yield return Viewpoint(nm + "_d_lontano", s, day, front + face * 70f - side * 28f, centre + Vector3.up * 5f);
            var lateral = Mathf.Abs(side.x) > 0.5f ? (s.fx1 - s.fx0) * 0.5f : (s.fz1 - s.fz0) * 0.5f;
            yield return Viewpoint(nm + "_e_fianco", s, SunOn(-side), centre - side * (lateral + 22f), centre + Vector3.up * 4f);
            yield return Viewpoint(nm + "_f_notte", s, 22.8f, front + face * 19f - side * 9f, front + Vector3.up * 4.2f);
            // la porta per cui si entra, da qualche passo piu' in la': in quasi tutti i teatri sta su un fianco della sala, con la sua composizione
            yield return Viewpoint(nm + "_h_ingresso", s, SunOn(outward), door + outward * 13f - Vector3.Cross(Vector3.up, outward) * 6f, door + Vector3.up * 4f);
            if (shots)
            {
                var sky = DesertSky.I;
                if (sky != null) sky.SetHour(day, true);
                var up = front + face * 26f + side * 14f + Vector3.up * 27f;
                Pl.Teleport(up);
                Face(centre + Vector3.up * 3f);
                yield return null;
                Shot(nm + "_g_alto");
                yield return null;
                if (sky != null) sky.Frozen = false;
            }
        }

        /// <summary>Un punto di vista: ci si mette li' (a terra), si misura il costo (con la scheda grafica) e si fotografa.</summary>
        IEnumerator Viewpoint(string name, Site s, float hour, Vector3 from, Vector3 look)
        {
            var sky = DesertSky.I;
            if (sky != null) sky.SetHour(hour, true);
            yield return GoTo(from.x, from.z, 3f);
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            Face(look);
            yield return new WaitForSeconds(1.2f);
            Face(look);
            yield return null;
            yield return Measure(name);
            yield return Snap(name, hour, look, 0.4f);
            if (sky != null) sky.Frozen = false;
        }

        IEnumerator Measure(string what)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Camera.main == null) yield break;
            float ms = RenderMs();
            var recorders = new ProfilerRecorder[RenderCounters.Length];
            for (int i = 0; i < recorders.Length; i++) recorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, RenderCounters[i]);
            yield return null;
            RenderOnce();
            yield return null;
            var counted = new System.Text.StringBuilder();
            for (int i = 0; i < recorders.Length; i++)
            {
                counted.Append(", ").Append(RenderCounters[i]).Append(' ').Append(recorders[i].Valid ? recorders[i].LastValue.ToString() : "n/d");
                recorders[i].Dispose();
            }
            InView(out int renderers, out int parts, out long triangles);
            Debug.Log($"[PryingEyes] desertotest facciate misura {what}: {ms:F1} ms a 1920x1080{counted}; in vista {renderers} mesh, {parts} pezzi, {triangles} triangoli");
        }

        /// <summary>Un solo disegno della camera a 1920x1080: i contatori del motore del fotogramma dopo sono quelli di questo.</summary>
        void RenderOnce()
        {
            var cam = Camera.main;
            renderFrame = Time.frameCount;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>Le mesh accese dentro il tronco di vista della camera (a 16:9): quante, quanti pezzi (uno per materiale: un disegno) e quanti triangoli. Non conta le ombre ne' quello che un LOD spegne.</summary>
        static void InView(out int renderers, out int parts, out long triangles)
        {
            renderers = 0; parts = 0; triangles = 0;
            var cam = Camera.main;
            cam.aspect = 1920f / 1080f;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            cam.ResetAspect();
            foreach (var mr in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!mr.enabled || !GeometryUtility.TestPlanesAABB(planes, mr.bounds)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                renderers++;
                for (int i = 0; i < mesh.subMeshCount; i++) { parts++; triangles += (long)mesh.GetIndexCount(i) / 3; }
            }
        }

        /// <summary>Quanto pesano le mesh di un luogo: i muri veri (Guscio), l'esterno (Facciata e le sue parti) e la pelle lontana, in triangoli e pezzi.</summary>
        static string SiteWeight(Site s)
        {
            long shell = 0, dress = 0; int shellParts = 0, dressParts = 0;
            var rt = RtOf(s);
            if (rt != null)
                foreach (var fi in rt.fis)
                {
                    if (fi == null || fi.root == null) continue;
                    foreach (var mf in fi.root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        bool isShell = mf.name.StartsWith("Guscio"), isDress = mf.name.StartsWith("Facciata");
                        if (!isShell && !isDress || mf.sharedMesh == null) continue;
                        long t = 0; for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) t += (long)mf.sharedMesh.GetIndexCount(i) / 3;
                        if (isShell) { shell += t; shellParts += mf.sharedMesh.subMeshCount; } else { dress += t; dressParts += mf.sharedMesh.subMeshCount; }
                    }
                }
            string text = rt != null ? $"muri {shell} triangoli in {shellParts} pezzi, facciata {dress} in {dressParts}" : "guscio non caricato";
            var skin = Dd != null ? Dd.FarSkinOf(s) : null;
            if (skin != null) { skin.Weigh(out long t, out int parts); text += $", pelle lontana {t} in {parts}{(skin.Done ? "" : " (a meta')")}"; }
            return text;
        }
    }
}
#endif
