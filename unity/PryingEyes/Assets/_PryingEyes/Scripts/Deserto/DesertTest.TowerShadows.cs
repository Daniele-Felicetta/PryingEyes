#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly torreombre -desertshots: "alcune ombre nelle torri sono buggate, tante strisce nere che lampeggiano, nei piani con il soffitto a travi" (segnalazione del 2026-11-29).
    /// Fotografa la sala a travi di un piano della torre di riferimento (la sala grande di ogni livello ha il soffitto a travi: <c>PlanGen.StackLevel</c>) e ne misura il lampeggio in tre modi:
    /// a camera ferma disegna 24 volte in due secondi e fa la mappa dei pixel che cambiano (dove sono le strisce?), poi la rifa togliendo un pezzo alla volta (le ombre delle lampade, della torcia, del sole,
    /// l'occlusione ambientale, il tremolio delle lampade); camminando nella sala fa un foglio di fotogrammi e conta quante volte cambia l'insieme delle lampade che fanno ombra.</summary>
    public sealed partial class DesertTest
    {
        RenderTexture towerRt;
        Texture2D towerTex;
        const int TowerW = 640, TowerH = 360;
        /// <summary>Dalla riga (contata dal basso) 45% in su: l'immagine senza l'arma e le mani, che ondeggiano e falsano ogni misura.</summary>
        static readonly int TowerRow0 = TowerH * 45 / 100;
        Color32[] towerPx;

        /// <summary>Disegna a mano un fotogramma della camera del giocatore e ne ritorna la luminanza (0..1) per pixel; i colori restano in towerPx. Senza post-elaborazione la grana della pellicola non conta come lampeggio.</summary>
        float[] TowerGrab(bool post = false)
        {
            var cam = Pl.cam.GetComponent<Camera>();
            if (towerRt == null)
            {
                towerRt = new RenderTexture(TowerW, TowerH, 24) { antiAliasing = 4 };
                towerTex = new Texture2D(TowerW, TowerH, TextureFormat.RGB24, false);
            }
            var data = cam.GetUniversalAdditionalCameraData();
            bool oldPost = data.renderPostProcessing;
            data.renderPostProcessing = post;
            var prev = cam.targetTexture; var old = RenderTexture.active;
            renderFrame = Time.frameCount;
            cam.targetTexture = towerRt;
            cam.Render();
            cam.targetTexture = prev;
            data.renderPostProcessing = oldPost;
            RenderTexture.active = towerRt;
            towerTex.ReadPixels(new Rect(0, 0, TowerW, TowerH), 0, 0);
            RenderTexture.active = old;
            towerPx = towerTex.GetPixels32();
            var lum = new float[towerPx.Length];
            for (int i = 0; i < towerPx.Length; i++) lum[i] = (0.2126f * towerPx[i].r + 0.7152f * towerPx[i].g + 0.0722f * towerPx[i].b) / 255f;
            return lum;
        }

        /// <summary>Quota dei pixel della parte alta (senza l'arma) che cambiano di piu' di 'thr' tra due disegni.</summary>
        static float TowerFrac(float[] a, float[] b, float thr, out float mean)
        {
            double sum = 0; int big = 0, n = 0;
            for (int i = TowerRow0 * TowerW; i < a.Length; i++) { float d = Mathf.Abs(a[i] - b[i]); sum += d; if (d > thr) big++; n++; }
            mean = (float)(sum / Mathf.Max(1, n));
            return big / (float)Mathf.Max(1, n);
        }

        static void TowerSaveGray(float[] v, float scale, string path)
        {
            var t = new Texture2D(TowerW, TowerH, TextureFormat.RGB24, false);
            var px = new Color32[v.Length];
            for (int i = 0; i < v.Length; i++) { byte b = (byte)Mathf.Clamp(v[i] * scale * 255f, 0f, 255f); px[i] = new Color32(b, b, b, 255); }
            t.SetPixels32(px);
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
        }

        /// <summary>Un foglio di fotogrammi (parte alta, senza l'arma), a due colonne, il primo in alto a sinistra.</summary>
        static void TowerMosaic(List<Color32[]> pics, string path)
        {
            int ch = TowerH - TowerRow0, cols = 2, rows = (pics.Count + cols - 1) / cols;
            var t = new Texture2D(TowerW * cols, ch * rows, TextureFormat.RGB24, false);
            var cell = new Color32[TowerW * ch];
            for (int i = 0; i < pics.Count; i++)
            {
                Array.Copy(pics[i], TowerRow0 * TowerW, cell, 0, cell.Length);
                t.SetPixels32((i % cols) * TowerW, (rows - 1 - i / cols) * ch, TowerW, ch, cell);
            }
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
        }

        /// <summary>Accende o spegne la funzione dell'occlusione ambientale del renderer (di riflessione: la lista dei renderer e' interna alla risorsa).</summary>
        static bool TowerSetSsao(bool on)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return false;
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            var list = field != null ? field.GetValue(asset) as ScriptableRendererData[] : null;
            if (list == null) return false;
            bool any = false;
            foreach (var data in list)
                if (data != null)
                    foreach (var feature in data.rendererFeatures)
                        if (feature is ScreenSpaceAmbientOcclusion) { feature.SetActive(on); any = true; }
            return any;
        }

        static void TowerLogLights(Vector3 p, string tag)
        {
            var list = new List<Light>(FindObjectsByType<Light>(FindObjectsSortMode.None));
            list.RemoveAll(l => l == null || !l.enabled || !l.gameObject.activeInHierarchy);
            list.Sort((a, b) => (a.transform.position - p).sqrMagnitude.CompareTo((b.transform.position - p).sqrMagnitude));
            for (int i = 0; i < Mathf.Min(16, list.Count); i++)
            {
                var l = list[i];
                var ad = l.GetComponent<UniversalAdditionalLightData>();
                Debug.Log($"[PryingEyes] desertotest torreombre luci {tag} #{i}: {l.name} ({(l.transform.parent != null ? l.transform.parent.name : "-")}) {l.type} a {Vector3.Distance(l.transform.position, p):F1} m, y {l.transform.position.y:F2}, ombre {l.shadows} (forza {l.shadowStrength:F2}, bias {l.shadowBias:F3}/{l.shadowNormalBias:F3}, risoluzione {l.shadowResolution}{(ad != null ? $", pipeline {ad.usePipelineSettings}, livello {ad.additionalLightsShadowResolutionTier}" : "")}), intensita' {l.intensity:F1}, portata {l.range:F1}{(l.GetComponent<LampFlicker>() != null ? ", tremola" : "")}");
            }
        }

        /// <summary>Una foto: la torcia accesa o spenta, lo sguardo verso 'look', e (subito prima di disegnare) una modifica che il chiamante vuole provare.</summary>
        IEnumerator TowerTake(string tag, Vector3 look, bool torchOn, Action apply = null, Action undo = null)
        {
            var torch = Torch.I;
            if (torch != null && torch.on != torchOn) torch.Toggle();
            Face(look);
            yield return new WaitForSeconds(0.6f);
            Face(look);
            yield return null;
            apply?.Invoke();
            Shot("torreombre_" + tag);
            undo?.Invoke();
            yield return null;
        }

        /// <summary>A camera ferma 24 disegni in due secondi: per ogni pixel della parte alta la deviazione standard della luminanza nel tempo e' la mappa del lampeggio (salvata: bianco = cambia molto).
        /// Ritorna la deviazione media e la quota di pixel con deviazione oltre 0,03.</summary>
        IEnumerator TowerHeat(string tag, Vector3 look, bool torchOn, Action apply, Action undo, Action<float, float> result)
        {
            var torch = Torch.I;
            if (torch != null && torch.on != torchOn) torch.Toggle();
            Face(look);
            yield return new WaitForSeconds(0.5f);
            Face(look);
            apply?.Invoke();
            yield return null;
            const int N = 24;
            var sum = new float[TowerW * TowerH]; var sq = new float[TowerW * TowerH];
            float[] prev = null; float worstFrac = 0f;
            for (int i = 0; i < N; i++)
            {
                Face(look);
                var f = TowerGrab();
                for (int k = 0; k < f.Length; k++) { sum[k] += f[k]; sq[k] += f[k] * f[k]; }
                if (prev != null) worstFrac = Mathf.Max(worstFrac, TowerFrac(prev, f, 0.08f, out _));
                prev = f;
                yield return new WaitForSeconds(0.08f);
            }
            undo?.Invoke();
            var sd = new float[sum.Length];
            double tot = 0; int hot = 0, n = 0;
            for (int k = 0; k < sd.Length; k++)
            {
                float mean = sum[k] / N;
                sd[k] = Mathf.Sqrt(Mathf.Max(0f, sq[k] / N - mean * mean));
                if (k >= TowerRow0 * TowerW) { tot += sd[k]; if (sd[k] > 0.03f) hot++; n++; }
            }
            if (shots) TowerSaveGray(sd, 10f, TestPaths.Out("deserto/torreombre_calore_" + tag + ".png"));
            float avg = (float)(tot / Mathf.Max(1, n)), hotFrac = hot / (float)Mathf.Max(1, n);
            Debug.Log($"[PryingEyes] desertotest torreombre calore {tag}: deviazione media {avg * 100f:F2}%, {hotFrac * 100f:F2}% dei pixel hanno deviazione oltre il 3%, coppia peggiore {worstFrac * 100f:F2}% dei pixel oltre l'8%");
            result?.Invoke(avg, hotFrac);
        }

        static string TowerCastSig(out int n)
        {
            var sb = new StringBuilder(); n = 0;
            foreach (var e in LightPool.All)
                if (e.l != null && e.l.enabled && e.l.shadows != LightShadows.None) { sb.Append(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(e.l)).Append(','); n++; }
            return sb.ToString();
        }

        static void TowerSavePop(Color32[] a, Color32[] b, string path)
        {
            int ch = TowerH - TowerRow0;
            var t = new Texture2D(TowerW * 3, ch, TextureFormat.RGB24, false);
            var ca = new Color32[TowerW * ch]; var cb = new Color32[TowerW * ch]; var cd = new Color32[TowerW * ch];
            Array.Copy(a, TowerRow0 * TowerW, ca, 0, ca.Length); Array.Copy(b, TowerRow0 * TowerW, cb, 0, cb.Length);
            for (int i = 0; i < cd.Length; i++)
            {
                int d = (Mathf.Abs(ca[i].r - cb[i].r) + Mathf.Abs(ca[i].g - cb[i].g) + Mathf.Abs(ca[i].b - cb[i].b)) / 3;
                byte v = (byte)Mathf.Clamp(d * 4, 0, 255);
                cd[i] = new Color32(v, v, v, 255);
            }
            t.SetPixels32(0, 0, TowerW, ch, ca); t.SetPixels32(TowerW, 0, TowerW, ch, cb); t.SetPixels32(TowerW * 2, 0, TowerW, ch, cd);
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
        }

        /// <summary>L'area (in pixel) delle fette dell'atlante delle ombre che URP chiede in questo fotogramma: ogni luce a punto con ombra ne chiede 6, ogni faro 1, se la sfera della sua portata tocca il campo visivo,
        /// e ognuna della risoluzione del livello della sua luce (basso, medio, alto: nel gioco le lampade del pool chiedono il medio, la torcia l'alto).</summary>
        static double TowerAtlasArea(Camera cam)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var res = urp != null ? new[] { urp.additionalLightsShadowResolutionTierLow, urp.additionalLightsShadowResolutionTierMedium, urp.additionalLightsShadowResolutionTierHigh } : new[] { 256, 512, 1024 };
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            double area = 0;
            void Count(Light l)
            {
                if (l == null || !l.enabled || l.shadows == LightShadows.None || l.shadowStrength <= 0f) return;
                Vector3 p = l.transform.position;
                foreach (var pl in planes) if (pl.GetDistanceToPoint(p) < -l.range) return;
                int r = res[Mathf.Clamp(l.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier, 0, 2)];
                area += (l.type == LightType.Point ? 6 : 1) * (double)r * r;
            }
            foreach (var e in LightPool.All) Count(e.l);
            if (Torch.I != null) Count(Torch.I.Beam);
            return area;
        }

        /// <summary>Di quante volte (1, 2, 4...) URP rimpicciolisce le fette (per lato) per farle stare nell'atlante: e' la regola di AdditionalLightsShadowAtlasLayout, rifatta qui con l'area perche' il risultato non e' leggibile.
        /// Ogni volta che cambia, le ombre di tutte le luci cambiano di colpo di nitidezza e di scostamento.</summary>
        static int TowerAtlasScale(double area)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            double atlas = urp != null ? urp.additionalLightsShadowmapResolution : 4096;
            int k = 1;
            while (area / ((double)k * k) > atlas * atlas) k *= 2;
            return k;
        }

        /// <summary>Cammina nella sala (di notte, torcia accesa, sguardo un po' in su, lampade senza tremolio) e a ogni fotogramma misura di quanto cambia l'immagine della parte alta. Conta quante volte cambia l'insieme delle
        /// lampade che fanno ombra e quanto cambia l'immagine in quel fotogramma rispetto agli altri (uno scatto = ombre che compaiono o spariscono di colpo), e quante volte cambia la scala dell'atlante delle ombre.</summary>
        IEnumerator TowerWalk(string tag, Vector3 from, Vector3 dir, float length)
        {
            var pl = Pl;
            var cam = pl.cam.GetComponent<Camera>();
            var torch = Torch.I;
            if (torch != null && !torch.on) torch.Toggle();
            ClearHorde(true);
            var steady = new List<MonoBehaviour>();
            steady.AddRange(FindObjectsByType<LampFlicker>(FindObjectsSortMode.None));
            steady.AddRange(FindObjectsByType<NeonFlicker>(FindObjectsSortMode.None));
            foreach (var f in steady) if (f != null) f.enabled = false;
            foreach (var e in LightPool.All) if (e.l != null && e.electric) e.l.intensity = e.baseI;
            pl.Teleport(from);
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            Face(from + dir * 10f + Vector3.up * 3.5f);
            yield return new WaitForSeconds(1.0f);
            string last = null; int changes = 0, frames = 0, scaleFlips = 0, lastScale = -1, popPics = 0;
            var scaleFrames = new Dictionary<int, int>();
            var still = new List<float>(); var pops = new List<float>(); var flipPops = new List<float>();
            float[] prev = null; Color32[] prevPx = null;
            float t0 = Time.time; Vector3 start = pl.transform.position;
            var log = new StringBuilder();
            PlayerController.holdLook = false;      // il bot cammina (e gira lo sguardo verso dove va) solo con holdLook spento
            while (Time.time - t0 < 8f && Flat(pl.transform.position, start) < length)
            {
                PlayerController.botDir = dir;
                pl.pitch = -0.33f;
                frames++;
                string sig = TowerCastSig(out int nc);
                bool swapped = last != null && sig != last;
                if (swapped) { changes++; if (changes <= 12) log.Append($" [{Time.time - t0:F1}s]"); }
                last = sig;
                int scale = TowerAtlasScale(TowerAtlasArea(cam));
                scaleFrames[scale] = scaleFrames.TryGetValue(scale, out int c0) ? c0 + 1 : 1;
                bool flipped = lastScale >= 0 && scale != lastScale;
                if (flipped) scaleFlips++;
                lastScale = scale;
                var cur = TowerGrab();
                var curPx = towerPx;
                if (prev != null)
                {
                    TowerFrac(prev, cur, 1f, out float mean);
                    if (swapped) pops.Add(mean); else if (flipped) flipPops.Add(mean); else still.Add(mean);
                    if (swapped && popPics < 3 && shots) { TowerSavePop(prevPx, curPx, TestPaths.Out($"deserto/torreombre_scatto_{tag}_{popPics}.png")); popPics++; }
                }
                prev = cur; prevPx = curPx;
                yield return null;
            }
            PlayerController.botDir = Vector3.zero; PlayerController.holdLook = true;
            foreach (var f in steady) if (f != null) f.enabled = true;
            still.Sort();
            float med = still.Count > 0 ? still[still.Count / 2] : 0f, p95 = still.Count > 0 ? still[Mathf.Min(still.Count - 1, still.Count * 95 / 100)] : 0f;
            float popMean = 0f, popMax = 0f; foreach (var v in pops) { popMean += v; popMax = Mathf.Max(popMax, v); } if (pops.Count > 0) popMean /= pops.Count;
            float flipMean = 0f, flipMax = 0f; foreach (var v in flipPops) { flipMean += v; flipMax = Mathf.Max(flipMax, v); } if (flipPops.Count > 0) flipMean /= flipPops.Count;
            var sc = new StringBuilder(); foreach (var kv in scaleFrames) sc.Append($" 1/{kv.Key}: {kv.Value}");
            Debug.Log($"[PryingEyes] desertotest torreombre camminata {tag}: {Flat(pl.transform.position, start):F1} m in {Time.time - t0:F1} s, {frames} fotogrammi, l'insieme delle lampade con ombra cambia {changes} volte{log}; la differenza media tra fotogrammi e' {med * 100f:F2}% (95 percentile {p95 * 100f:F2}%), nei {pops.Count} fotogrammi con scambio {popMean * 100f:F2}% (massimo {popMax * 100f:F2}%), nei {flipPops.Count} con cambio di scala {flipMean * 100f:F2}% (massimo {flipMax * 100f:F2}%); scala dell'atlante delle ombre: cambia {scaleFlips} volte, fotogrammi per scala:{sc}");
        }

        /// <summary>Gira su se stesso a 1,5 rad/s per sei secondi con la torcia accesa: conta quante volte cambia l'insieme delle lampade con ombra e la scala dell'atlante delle ombre.</summary>
        IEnumerator TowerTurn(string tag, Vector3 at)
        {
            var pl = Pl;
            var cam = pl.cam.GetComponent<Camera>();
            var torch = Torch.I;
            if (torch != null && !torch.on) torch.Toggle();
            ClearHorde(true);
            pl.Teleport(at);
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            yield return new WaitForSeconds(1.0f);
            string last = null; int changes = 0, frames = 0, scaleFlips = 0, lastScale = -1;
            var scaleFrames = new Dictionary<int, int>();
            float t0 = Time.time;
            pl.pitch = -0.2f;
            while (Time.time - t0 < 6f)
            {
                pl.yaw += 1.5f * Time.deltaTime;
                frames++;
                string sig = TowerCastSig(out int nc);
                if (last != null && sig != last) changes++;
                last = sig;
                int scale = TowerAtlasScale(TowerAtlasArea(cam));
                scaleFrames[scale] = scaleFrames.TryGetValue(scale, out int c0) ? c0 + 1 : 1;
                if (lastScale >= 0 && scale != lastScale) scaleFlips++;
                lastScale = scale;
                yield return null;
            }
            var sc = new StringBuilder(); foreach (var kv in scaleFrames) sc.Append($" 1/{kv.Key}: {kv.Value}");
            Debug.Log($"[PryingEyes] desertotest torreombre giro {tag}: un giro e mezzo in {Time.time - t0:F1} s, {frames} fotogrammi, l'insieme delle lampade con ombra cambia {changes} volte; scala dell'atlante delle ombre: cambia {scaleFlips} volte, fotogrammi per scala:{sc}");
        }

        /// <summary>Quanti pezzi dei lampadari a corona (i prop "chi_lampadario", anche quelli delle sale d'albergo, di teatro e del guardaroba) hanno ancora l'ombra accesa. La luce sta dentro la gabbia di fili del
        /// lampadario, a pochi centimetri: con l'ombra i fili gettavano sul soffitto righe nere larghe una spanna, a raggiera, che lampeggiavano con la lampada (RoomKits.Crown). 'total' = i pezzi esaminati.</summary>
        static int TowerChandelierCasters(out int total)
        {
            int casters = 0; total = 0;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                bool inside = false;
                for (var t = r.transform; t != null && !inside; t = t.parent) inside = t.name == "chi_lampadario";
                if (!inside) continue;
                total++;
                if (r.shadowCastingMode != ShadowCastingMode.Off) casters++;
            }
            return casters;
        }

        /// <summary>Le travi dei soffitti piani (CeilKind.Beams: la lastra a quota H e travi alte 30 cm appese sotto) erano scatole chiuse: la faccia di sopra di una trave stava alla quota del soffitto, cioe' a filo del pavimento
        /// del piano di sopra (LevelHeight = wallH), e dall'alto le due facce si contendevano i pixel: strisce nere larghe quanto le travi, ogni 2,5 m, che lampeggiavano quando ci si muoveva (FloorBuilder.FlatBeams).
        /// Conta le facce rivolte in su che stanno alla quota del soffitto nei soffitti a travi entro 'radius' (in pianta) da 'centre'; 'ceilings' = i soffitti a travi esaminati.</summary>
        static int TowerBeamTopFaces(Vector3 centre, float radius, out int ceilings)
        {
            int faces = 0; ceilings = 0;
            foreach (var mr in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr.name != "Soffitto") continue;
                var b = mr.bounds;
                if (Mathf.Abs(b.center.x - centre.x) > radius || Mathf.Abs(b.center.z - centre.z) > radius) continue;
                if (b.size.y < 0.25f || b.size.y > 0.35f) continue;         // la lastra con le travi di 30 cm appese: i soffitti piani sono alti 0, quelli a volta e a capriate molto di piu'
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;
                ceilings++;
                var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
                var tr = mr.transform;
                float top = b.max.y;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    bool atTop = true;
                    for (int k = 0; k < 3 && atTop; k++) atTop = Mathf.Abs(tr.TransformPoint(v[t[i + k]]).y - top) < 0.003f;
                    if (atTop && n.Length > t[i] && tr.TransformDirection(n[t[i]]).y > 0.5f) faces++;
                }
            }
            return faces;
        }

        /// <summary>La prova di <see cref="TowerBeamTopFaces"/> su due soffitti finti, lontani da tutto: una trave fatta come prima (con la faccia di sopra) e una fatta come ora. Se la prima non e' vista, la prova non misura niente.
        /// 'withTop' = le facce in su viste sulla trave di prima (2 triangoli), 'withoutTop' = quelle sulla trave di adesso (0); -1 se il soffitto finto non e' stato trovato, -2 se manca lo shader.</summary>
        static void TowerBeamTopFacesSelfTest(out int withTop, out int withoutTop)
        {
            withTop = withoutTop = -2;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            const float H = 5.4f, far = 50000f;          // lontano in pianta da ogni luogo del mondo (la quota resta bassa: i float a 50 km sbagliano di mezzo centimetro)
            int Count(bool top)
            {
                var mat = new Material(shader);
                var mb = new MeshBuilder();
                mb.Quad(mat, new Vector3(0, H, 0), new Vector3(4, H, 0), new Vector3(4, H, 4), new Vector3(0, H, 4), Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.down);
                mb.Beam(mat, new Vector3(2, H - 0.15f, 0), new Vector3(2, H - 0.15f, 4), 0.24f, 0.30f, Vector3.up, top);
                var mesh = mb.ToMesh("prova_travi", out var mats);
                var go = new GameObject("Soffitto");
                go.transform.position = new Vector3(far, 100f, far);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                int faces = TowerBeamTopFaces(new Vector3(far + 2f, 100f + H, far + 2f), 5f, out int found);
                DestroyImmediate(go); DestroyImmediate(mesh); DestroyImmediate(mat);
                return found == 1 ? faces : -1;
            }
            withTop = Count(true);
            withoutTop = Count(false);
        }

        static string TowerArg(string name, string def)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        /// <summary>La torre da provare: 'chiesa' e' quella di riferimento (sala grande = navata, lampadari a corona); 'sanatorio' e 'albergo' la prima torre non di chiesa di quel tema (sala = refettorio con i tubi al neon,
        /// o sala da ballo e ristorante con lampadari e lampadine a soffitto), dal centro verso fuori.</summary>
        static Site TowerPick(string kind)
        {
            if (kind == "chiesa") return DesertWorld.Landmark();
            Theme want = kind == "sanatorio" ? Theme.Sanatorio : Theme.Albergo;
            for (int ring = 0; ring <= 18; ring++)
                for (int cx = -ring; cx <= ring; cx++)
                    for (int cz = -ring; cz <= ring; cz++)
                    {
                        if (Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz)) != ring) continue;
                        var t = DesertWorld.SiteOf(cx, cz);
                        if (t != null && t.IsTower && !t.church && t.theme == want && t.LevelCount >= 4) return t;
                    }
            return null;
        }

        /// <summary>Strisce nere dritte sul pavimento, larghe quanto le travi e una a ogni trave (foto della sala dell'albergo, dal centro verso il muro): di chi sono? Misurate sulla foto "muro_torcia" stanno a 1,25 m dal centro e ogni
        /// 2,5 m, cioe' sotto le travi del piano di sotto, che arrivano a filo di questo pavimento. Questa fotografa dallo stesso punto con un pezzo alla volta in meno (i soffitti del piano di sotto, quello della sala, la luna), con le
        /// lampade ferme e senza nemici: la foto che non ha piu' le strisce dice chi le fa. Prima dice cosa c'e' sopra la testa e quante facce rivolte in su stanno alla quota dei soffitti a travi.</summary>
        IEnumerator TowerFloorStripes(int level, Vector3 hc, float wallH, Light sun, Vector3 lookWall)
        {
            float floorY = hc.y - 0.1f;
            Vector3 look = lookWall;
            foreach (var g in new List<Enemy>(Enemy.All)) if (g != null) Enemy.Remove(g);     // un nemico che si avvicina entra nelle foto a meta' serie
            var steady = new List<MonoBehaviour>();
            steady.AddRange(FindObjectsByType<LampFlicker>(FindObjectsSortMode.None));
            steady.AddRange(FindObjectsByType<NeonFlicker>(FindObjectsSortMode.None));
            foreach (var f in steady) if (f != null) f.enabled = false;
            foreach (var e in LightPool.All) if (e.l != null) e.l.intensity = e.baseI;
            var overhead = Physics.RaycastAll(Pl.cam.position, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(overhead, (p, q) => p.distance.CompareTo(q.distance));
            var oh = new StringBuilder();
            for (int i = 0; i < Mathf.Min(8, overhead.Length); i++)
            {
                var hit = overhead[i]; var hr = hit.collider.GetComponent<MeshRenderer>();
                oh.Append($" [{hit.collider.name} ({(hit.collider.transform.parent != null ? hit.collider.transform.parent.name : "-")}) a +{hit.distance:F2} m{(hr != null ? ", ombra " + hr.shadowCastingMode : "")}]");
            }
            int topFaces = TowerBeamTopFaces(hc, 14f, out int beamCeilings);
            Debug.Log($"[PryingEyes] desertotest torreombre piano {level}: sopra la testa:{oh}; facce in su a quota soffitto: {topFaces} su {beamCeilings} soffitti a travi entro 14 m");
            var below = new List<Renderer>(); var above = new List<Renderer>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name != "Soffitto") continue;
                var b = r.bounds;
                if (Mathf.Abs(b.center.x - hc.x) > 14f || Mathf.Abs(b.center.z - hc.z) > 14f) continue;
                if (Mathf.Abs(b.max.y - floorY) < 0.06f) below.Add(r);
                else if (Mathf.Abs(b.max.y - (floorY + wallH)) < 0.06f) above.Add(r);
            }
            Debug.Log($"[PryingEyes] desertotest torreombre piano {level}: pavimento a {floorY:F2}, soffitti trovati: {below.Count} sotto, {above.Count} sopra");
            yield return TowerTake($"{level}_suolo_base", look, true);
            yield return TowerTake($"{level}_suolo_senza_soffitti_sotto", look, true, () => { foreach (var r in below) r.enabled = false; }, () => { foreach (var r in below) r.enabled = true; });
            yield return TowerTake($"{level}_suolo_senza_soffitti_sopra", look, true, () => { foreach (var r in above) r.enabled = false; }, () => { foreach (var r in above) r.enabled = true; });
            yield return TowerTake($"{level}_suolo_senza_luna", look, true, () => { if (sun != null) sun.enabled = false; }, () => { if (sun != null) sun.enabled = true; });
            foreach (var f in steady) if (f != null) f.enabled = true;
        }

        /// <summary>Tutto quel che si vuole sapere di un piano: foto, mappe del lampeggio per variante, camminata.</summary>
        IEnumerator TowerLevelRun(SiteRt rt, Site s, int level, bool photos)
        {
            var sky = DesertSky.I;
            var sun = RenderSettings.sun;
            var hall = PlanGen.HallRoom(s.levels[level]);
            Vector3 hc = Centre(hall, s.LevelY(level) + 0.1f);
            Pl.Teleport(hc);
            yield return WaitFor(() => rt.UnitDressed(level), 90f);
            Check($"torreombre piano {level}: la sala e' arredata", rt.UnitDressed(level), $"{rt.DressedRooms} stanze arredate");
            int chCast = TowerChandelierCasters(out int chTotal);
            Check($"torreombre piano {level}: i lampadari non gettano ombre", chCast == 0, $"{chCast} pezzi con l'ombra su {chTotal} di lampadari");
            int topFaces = TowerBeamTopFaces(hc, 14f, out int beamCeilings);
            Check($"torreombre piano {level}: le travi dei soffitti non hanno la faccia di sopra (a filo del pavimento del piano di sopra: strisce nere che lampeggiano)", beamCeilings > 0 && topFaces == 0, $"{topFaces} facce in su a quota soffitto su {beamCeilings} soffitti a travi");
            yield return new WaitForSeconds(2f);
            float ceilY = hc.y + (hall.wallH - 0.1f);
            Debug.Log($"[PryingEyes] desertotest torreombre piano {level}: torre {s}, sala {hall.id} {hall.kind} {hall.x1 - hall.x0}x{hall.z1 - hall.z0} dm, soffitto {hall.ceil} a {hall.wallH:F2} m (quota {ceilY:F2}), tema {s.levels[level].theme}, il giocatore e' a {Pl.transform.position:F2}, occhio a {Pl.cam.position:F2}");
            Vector3 look0 = new Vector3(hc.x + 8f, ceilY, hc.z);
            Vector3 lookWall = new Vector3(hc.x, hc.y + 1.5f, hc.z - 9f);

            if (sky != null) sky.SetHour(23.5f, true);
            yield return new WaitForSeconds(0.5f);
            TowerLogLights(Pl.cam.position, $"{level}_notte");
            if (photos)
            {
                yield return TowerTake($"{level}_notte_alto_est_torcia", look0, true);
                yield return TowerTake($"{level}_notte_alto_est_buio", look0, false);
                yield return TowerTake($"{level}_notte_muro_torcia", lookWall, true);
                yield return TowerFloorStripes(level, hc, hall.wallH, sun, lookWall);
            }

            // sotto la lampada piu' vicina che fa ombra (un tubo al neon, un lampadario, una lampadina a soffitto): le strisce delle travi si vedono qui
            PoolLight lamp = null; float bestD = 1e9f;
            foreach (var e in LightPool.All)
            {
                if (e.l == null || !e.canShadow || !e.l.enabled) continue;
                var lq = e.l.transform.position;
                if (lq.y < hc.y + 2.8f || lq.y > hc.y + 5.6f || Flat(lq, hc) > 10f) continue;
                float dd = Flat(lq, hc) + Mathf.Abs(lq.y - hc.y) * 0.1f;
                if (dd < bestD) { bestD = dd; lamp = e; }
            }
            var steady = new List<MonoBehaviour>();
            steady.AddRange(FindObjectsByType<LampFlicker>(FindObjectsSortMode.None));
            steady.AddRange(FindObjectsByType<NeonFlicker>(FindObjectsSortMode.None));
            Debug.Log($"[PryingEyes] desertotest torreombre piano {level}: lampada scelta {(lamp != null ? lamp.l.name + " (" + (lamp.l.transform.parent != null ? lamp.l.transform.parent.name : "-") + ") a " + lamp.l.transform.position.ToString("F2") + ", " + lamp.l.type + ", intensita' " + lamp.baseI.ToString("F1") + ", portata " + lamp.l.range.ToString("F1") : "nessuna")}");
            if (lamp != null && photos)
            {
                Vector3 lp = lamp.l.transform.position;
                Vector3 stand = new Vector3(lp.x + 2.5f, hc.y, lp.z);
                Pl.Teleport(stand);
                yield return new WaitForSeconds(1.0f);
                Vector3 lampLook = lp + Vector3.up * 0.4f;
                yield return TowerTake($"{level}_lampada_base", lampLook, false);
                yield return TowerTake($"{level}_lampada_senza_tremolio", lampLook, false,
                    () => { foreach (var f in steady) if (f != null) f.enabled = false; foreach (var e in LightPool.All) if (e.l != null && e.l.shadows != LightShadows.None) e.l.intensity = e.baseI; },
                    () => { foreach (var f in steady) if (f != null) f.enabled = true; });
                yield return TowerTake($"{level}_lampada_senza_ombre_lampade", lampLook, false,
                    () => { foreach (var e in LightPool.All) if (e.l != null) e.l.shadows = LightShadows.None; }, () => LightPool.Tick(true));
                yield return TowerTake($"{level}_lampada_torcia", lampLook, true);
                float la = 0f, lh = 0f;
                yield return TowerHeat($"{level}_lampada_base", lampLook, false, null, null, (m, h) => { la = m; lh = h; });
                yield return TowerHeat($"{level}_lampada_senza_ombre_lampade", lampLook, false,
                    () => { foreach (var e in LightPool.All) if (e.l != null) e.l.shadows = LightShadows.None; }, () => LightPool.Tick(true), (m, h) => { la = m; lh = h; });
                Pl.Teleport(hc);
                yield return new WaitForSeconds(1.0f);
            }

            // le mappe del lampeggio, di notte, torcia accesa, con un pezzo alla volta in meno
            var pool = new List<PoolLight>(LightPool.All);
            var flickers = new List<MonoBehaviour>();
            flickers.AddRange(FindObjectsByType<LampFlicker>(FindObjectsSortMode.None));
            flickers.AddRange(FindObjectsByType<NeonFlicker>(FindObjectsSortMode.None));
            var variants = new List<(string name, Action apply, Action undo)>
            {
                ("base", null, null),
                ("senza_ssao", () => TowerSetSsao(false), () => TowerSetSsao(true)),
                ("senza_ombre_lampade", () => { foreach (var e in pool) if (e.l != null) e.l.shadows = LightShadows.None; }, () => LightPool.Tick(true)),
                ("senza_ombre_torcia", () => { if (Torch.I != null) Torch.I.Beam.shadows = LightShadows.None; }, () => { if (Torch.I != null) Torch.I.Beam.shadows = LightShadows.Soft; }),
                ("senza_tremolio", () => { foreach (var f in flickers) if (f != null) f.enabled = false; foreach (var e in pool) if (e.l != null) e.l.intensity = e.baseI; },
                                   () => { foreach (var f in flickers) if (f != null) f.enabled = true; }),
                ("nessuna_ombra", () => { foreach (var e in pool) if (e.l != null) e.l.shadows = LightShadows.None; if (Torch.I != null) Torch.I.Beam.shadows = LightShadows.None; },
                                  () => { LightPool.Tick(true); if (Torch.I != null) Torch.I.Beam.shadows = LightShadows.Soft; }),
            };
            foreach (var v in variants)
            {
                float avg = 0f, hot = 0f;
                yield return TowerHeat($"{level}_notte_{v.name}", look0, true, v.apply, v.undo, (m, h) => { avg = m; hot = h; });
            }
            float a2 = 0f, h2 = 0f;
            yield return TowerHeat($"{level}_notte_base_buio", look0, false, null, null, (m, h) => { a2 = m; h2 = h; });
            yield return TowerHeat($"{level}_notte_muro_base", lookWall, true, null, null, (m, h) => { a2 = m; h2 = h; });

            // di giorno, con il sole (la torcia spenta)
            if (sky != null) sky.SetHour(12f, true);
            yield return new WaitForSeconds(0.6f);
            if (photos) yield return TowerTake($"{level}_giorno_alto_est_buio", look0, false);
            yield return TowerHeat($"{level}_giorno_base_buio", look0, false, null, null, (m, h) => { a2 = m; h2 = h; });
            yield return TowerHeat($"{level}_giorno_senza_sole", look0, false, () => { if (sun != null) sun.shadows = LightShadows.None; }, () => { if (sun != null) sun.shadows = LightShadows.Soft; }, (m, h) => { a2 = m; h2 = h; });
            yield return TowerTake($"{level}_giorno_su_buio", new Vector3(hc.x, ceilY, hc.z + 0.05f), false);

            if (sky != null) sky.SetHour(23.5f, true);
            yield return new WaitForSeconds(0.5f);
            yield return TowerWalk($"{level}_x", hc + new Vector3(-8f, 0f, 0f), Vector3.right, 14f);
            yield return TowerWalk($"{level}_z", hc + new Vector3(0f, 0f, -8f), Vector3.forward, 14f);
            yield return TowerTurn($"{level}", hc);
        }

        IEnumerator TowerBeamShadows()
        {
            string kind = TowerArg("-towertheme", "chiesa");
            var s = TowerPick(kind);
            Check($"torreombre: c'e' una torre di tema {kind} con dei piani", s != null && s.IsTower && s.LevelCount >= 4, s?.ToString() ?? "manca");
            if (s != null) Debug.Log($"[PryingEyes] desertotest torreombre: torre {kind} scelta {s} ({s.theme}, chiesa {s.church}, {s.LevelCount} livelli)");
            if (s == null || !s.IsTower) yield break;
            if (!shots || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("[PryingEyes] desertotest torreombre: serve -desertshots e una scheda grafica");
                yield break;
            }
            int level = Mathf.Clamp((int)FlatArg("-towerlevel", 2f), 1, s.LevelCount - 1);
            yield return GoTo(s.CentreX, s.fz0 - 12f);
            yield return WaitFor(() => AllBuilt(RtOf(s)), 90f);
            var rt = RtOf(s);
            Check("torreombre: tutti i piani hanno il guscio", AllBuilt(rt), rt == null ? "non caricata" : "");
            if (!AllBuilt(rt)) yield break;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            var hall = PlanGen.HallRoom(s.levels[level]);
            Check("torreombre: la sala del piano ha il soffitto a travi", hall.ceil == CeilKind.Beams, hall.ceil.ToString());
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) Debug.Log($"[PryingEyes] desertotest torreombre: URP distanza ombre {urp.shadowDistance:F0}, cascate {urp.shadowCascadeCount}, luce principale {urp.mainLightShadowmapResolution}, luci aggiuntive {urp.additionalLightsShadowmapResolution}, bias {urp.shadowDepthBias:F2}/{urp.shadowNormalBias:F2}, ombre morbide {urp.supportsSoftShadows}, MSAA {urp.msaaSampleCount}");
            if (Torch.I != null && Torch.I.Beam != null) Debug.Log($"[PryingEyes] desertotest torreombre: torcia ombre {Torch.I.Beam.shadows}, bias {Torch.I.Beam.shadowBias:F3}/{Torch.I.Beam.shadowNormalBias:F3}, near {Torch.I.Beam.shadowNearPlane:F2}, angolo {Torch.I.Beam.spotAngle:F0}, portata {Torch.I.Beam.range:F0}, risoluzione {Torch.I.Beam.shadowResolution}");
            Debug.Log($"[PryingEyes] desertotest torreombre: lampade nel pool {LightPool.Count}, al piu' {LightPool.MaxShadows} con ombra entro {LightPool.ShadowDist:F0} m");

            yield return TowerLevelRun(rt, s, level, true);
            if (FlatArg("-towertop", 0f) > 0.5f && level != s.LevelCount - 1) yield return TowerLevelRun(rt, s, s.LevelCount - 1, true);

            if (Torch.I != null && Torch.I.on) Torch.I.Toggle();
            var sky = DesertSky.I;
            if (sky != null) sky.Frozen = false;
            if (towerRt != null) { towerRt.Release(); towerRt = null; }
        }
    }
}
#endif
