#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly luci: "gli edifici a volte hanno ombre ... che spariscono e riappaiono" (segnalazione del 2026-11-20), dentro i luoghi. In ogni stanza solo le quattro lampade piu' vicine al giocatore fanno
    /// ombra (LightPool.Tick, ogni 0,2 s): chi sta sotto una lampada ne ha altre due a pari distanza dalle due parti, e con l'oscillazione della testa nella camminata (qualche centimetro) l'ordine tra la quarta e
    /// la quinta cambia a ogni giro: le loro ombre si accendono e si spengono cinque volte al secondo. La prova mette una fila di dodici lampade finte (4 m una dall'altra) lontano da tutto e fa girare il
    /// pool come se il giocatore cammini lungo la fila e come se stia fermo sotto una lampada, e conta i cambi di ombra di ogni lampada.
    /// Poi (segnalazione del 2026-11-29, "tante strisce nere che lampeggiano" nelle sale a travi delle torri) controlla che le ombre cambino piano (LightPool.ShadowFade), che tutte le lampade chiedano la stessa
    /// fetta dell'atlante e che ce ne stiano sempre, e che il tremolio dei lampadari non dipenda dai fotogrammi al secondo (LampFlicker.DropChance). Tutto senza scheda grafica.</summary>
    public sealed partial class DesertTest
    {
        sealed class LightRun { public int toggles, maxLamp, maxCasters; public float metres; }

        /// <summary>Fa girare il pool lungo un percorso (un giro ogni 0,2 s di tempo simulato: tutto in un fotogramma, cosi' nessun giro vero si intromette) e conta quante volte l'ombra di una lampada cambia.</summary>
        static LightRun SimulateLightPool(List<PoolLight> lamps, System.Func<float, Vector3> path, float secs)
        {
            var r = new LightRun(); var perLamp = new int[lamps.Count]; var was = new bool[lamps.Count];
            bool first = true; Vector3 prev = path(0f);
            for (float t = 0f; t <= secs; t += 0.2f)
            {
                Vector3 p = path(t);
                r.metres += Flat(p, prev); prev = p;
                LightPool.Tick(false, p);
                int casters = 0;
                for (int i = 0; i < lamps.Count; i++)
                {
                    bool now = lamps[i].l.shadows != LightShadows.None;
                    if (now) casters++;
                    if (!first && now != was[i]) { r.toggles++; perLamp[i]++; }
                    was[i] = now;
                }
                r.maxCasters = Mathf.Max(r.maxCasters, casters);
                first = false;
            }
            foreach (int n in perLamp) r.maxLamp = Mathf.Max(r.maxLamp, n);
            return r;
        }

        sealed class FadeRun { public float worstStep; public int maxShadowed, halfWay, shadowedAtEnd; }

        /// <summary>Come SimulateLightPool, ma con la dissolvenza come la fa il gioco: un giro del pool ogni 0,2 s (Tick con 'fade') e un passo di dissolvenza a ogni fotogramma, a 60 al secondo. Parte dalle lampade tutte
        /// spente e lontane. Ritorna di quanto, al massimo, e' cambiata in un fotogramma la forza d'ombra di una lampada accesa, quante lampade hanno un'ombra (anche solo in parte) nello stesso momento, e come stanno
        /// le lampade all'ultimo fotogramma (quante a meta' forza, quante con l'ombra).</summary>
        static FadeRun SimulateShadowFade(List<PoolLight> lamps, System.Func<float, Vector3> path, float secs)
        {
            const float dt = 1f / 60f;
            LightPool.Tick(false, path(0f) + new Vector3(1000f, 0f, 0f));       // lampade spente, senza ombra e a forza piena: da qui in poi ogni cambio e' una dissolvenza
            var r = new FadeRun(); var was = new float[lamps.Count]; var wasOn = new bool[lamps.Count];
            float next = 0f;
            for (int f = 0; f * dt <= secs; f++)
            {
                float t = f * dt;
                if (t >= next) { LightPool.Tick(false, path(t), true); next += 0.2f; }
                LightPool.FadeShadows(dt);
                int shadowed = 0, half = 0;
                for (int i = 0; i < lamps.Count; i++)
                {
                    var l = lamps[i].l;
                    bool on = l.enabled, has = on && l.shadows != LightShadows.None;
                    float s = has ? l.shadowStrength : 0f;
                    if (on && wasOn[i]) r.worstStep = Mathf.Max(r.worstStep, Mathf.Abs(s - was[i]));       // una lampada che il pool spegne perche' e' lontana (piu' della sua portata e di 14 m) esce di scena: non si vede
                    was[i] = s; wasOn[i] = on;
                    if (has) { shadowed++; if (s < lamps[i].fullStrength - 0.001f) half++; }
                }
                r.maxShadowed = Mathf.Max(r.maxShadowed, shadowed);
                r.halfWay = half; r.shadowedAtEnd = shadowed;
            }
            return r;
        }

        IEnumerator LightShadowAudit()
        {
            const int Lamps = 12; const float Spacing = 4f;
            var root = new GameObject("LuciProva");
            Vector3 o = new Vector3(40000f, 50f, 40000f);                      // lontano da tutto: le lampade vere restano fuori da ogni raggio e si spengono per i giri di prova
            var lamps = new List<PoolLight>();
            for (int i = 0; i < Lamps; i++)
            {
                var g = new GameObject("Lampada" + i);
                g.transform.SetParent(root.transform, false);
                g.transform.position = o + new Vector3(i * Spacing, 3f, 0f);
                var l = g.AddComponent<Light>();
                l.type = LightType.Point; l.range = 12f; l.intensity = 2f;
                lamps.Add(LightPool.Register(l, true));
            }
            yield return null;
            float bob = 11.9f;                                                  // 1,9 passi al secondo
            // a) a piedi lungo la fila: 30 s a 1,4 m/s
            var walk = SimulateLightPool(lamps, t => o + new Vector3(1f + 1.4f * t, 1.6f + 0.03f * Mathf.Sin(t * bob), 1.5f), 30f);
            // b) fermo sotto la quinta lampada (a 20 m dall'inizio della fila), con l'oscillazione della testa e un filo di respiro: 10 s
            var stand = SimulateLightPool(lamps, t => o + new Vector3(5f * Spacing + 0.02f * Mathf.Sin(t * 7.3f), 1.6f + 0.03f * Mathf.Sin(t * bob), 1.5f + 0.02f * Mathf.Cos(t * 5.1f)), 10f);
            // c) fermo tra due lampade (a pari distanza): 10 s
            var between = SimulateLightPool(lamps, t => o + new Vector3(5f * Spacing + Spacing * 0.5f + 0.02f * Mathf.Sin(t * 7.3f), 1.6f + 0.03f * Mathf.Sin(t * bob), 1.5f + 0.02f * Mathf.Cos(t * 5.1f)), 10f);
            Debug.Log($"[PryingEyes] desertotest luci: a piedi lungo {walk.metres:F0} m {walk.toggles} cambi di ombra ({walk.toggles / Mathf.Max(1f, walk.metres):F2} al metro, al massimo {walk.maxLamp} per una lampada, mai piu' di {walk.maxCasters} lampade con l'ombra); fermo sotto una lampada per 10 s {stand.toggles} cambi (al massimo {stand.maxLamp} per una lampada); fermo tra due lampade per 10 s {between.toggles} cambi (al massimo {between.maxLamp})");
            Check("luci: lungo la fila non ci sono mai piu' ombre del massimo (4)", walk.maxCasters <= LightPool.MaxShadows && stand.maxCasters <= LightPool.MaxShadows && between.maxCasters <= LightPool.MaxShadows, $"{walk.maxCasters}, {stand.maxCasters}, {between.maxCasters} lampade con l'ombra");
            Check("luci: fermi sotto una lampada le ombre non lampeggiano (al massimo 2 cambi in 10 s)", stand.toggles <= 2, $"{stand.toggles} cambi, una lampada fino a {stand.maxLamp}");
            Check("luci: fermi tra due lampade le ombre non lampeggiano (al massimo 2 cambi in 10 s)", between.toggles <= 2, $"{between.toggles} cambi, una lampada fino a {between.maxLamp}");
            int halfInstant = 0;
            foreach (var e in lamps) if (e.l.shadows != LightShadows.None && Mathf.Abs(e.l.shadowStrength - e.fullStrength) > 0.001f) halfInstant++;
            Check("luci: un giro del pool senza dissolvenza (foto e prove) non lascia nessuna ombra a meta' forza", halfInstant == 0, $"{halfInstant} lampade a meta' forza");

            // d) le ombre cambiano piano: le stesse camminate come le fa il gioco (un giro ogni 0,2 s, dissolvenza di LightPool.ShadowFade, 60 fotogrammi al secondo), e un salto di 16 m lungo la fila (resta nel raggio in
            // cui le lampade sono accese: le quattro ombre di prima spariscono piano mentre le quattro di dopo compaiono, otto insieme)
            var fadeWalk = SimulateShadowFade(lamps, t => o + new Vector3(1f + 1.4f * t, 1.6f + 0.03f * Mathf.Sin(t * bob), 1.5f), 30f);
            var fadeJump = SimulateShadowFade(lamps, t => o + new Vector3((t < 1f ? 2.5f : 6.5f) * Spacing, 1.6f, 1.5f), 3f);
            float stepMax = 1f / (LightPool.ShadowFade * 60f);
            Debug.Log($"[PryingEyes] desertotest luci: dissolvenza di {LightPool.ShadowFade:F1} s a 60 fotogrammi al secondo: a piedi la forza d'ombra cambia al massimo di {fadeWalk.worstStep:F3} per fotogramma (limite {stepMax:F3}), fino a {fadeWalk.maxShadowed} lampade con un'ombra insieme; dopo un salto {fadeJump.worstStep:F3}, fino a {fadeJump.maxShadowed} insieme, alla fine {fadeJump.shadowedAtEnd} con l'ombra e {fadeJump.halfWay} a meta' forza");
            Check("luci: camminando o saltando da una parte all'altra le ombre compaiono e spariscono piano, mai di colpo (a 60 fotogrammi al secondo, di non piu' di 1/(60 x ShadowFade) per fotogramma)",
                fadeWalk.worstStep <= stepMax * 1.05f && fadeJump.worstStep <= stepMax * 1.05f, $"al massimo {Mathf.Max(fadeWalk.worstStep, fadeJump.worstStep):F3} per fotogramma, il limite e' {stepMax:F3}");
            Check("luci: dopo un salto da una parte all'altra le ombre si assestano (nessuna a meta' forza, al massimo 4 lampade con l'ombra)", fadeJump.halfWay == 0 && fadeJump.shadowedAtEnd <= LightPool.MaxShadows,
                $"{fadeJump.shadowedAtEnd} lampade con l'ombra, {fadeJump.halfWay} a meta' forza");

            // e) ogni lampada del pool chiede la stessa fetta dell'atlante delle ombre (quella media) e, con le lampade che stanno sparendo, ce ne stanno sempre: se ne servono piu' di quante ne tiene l'atlante, URP
            // rimpicciolisce le ombre di TUTTE le luci insieme (1024 -> 512 -> 256) e girando la testa cambiano di colpo di nitidezza e di scostamento
            int wrongTier = 0;
            foreach (var e in lamps) if (e.l.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier != UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium) wrongTier++;
            Check("luci: ogni lampada che puo' far ombra chiede la stessa fetta dell'atlante (il livello medio)", wrongTier == 0, $"{wrongTier} su {lamps.Count} con un altro livello");
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                int peak = Mathf.Max(fadeWalk.maxShadowed, fadeJump.maxShadowed), tier = urp.additionalLightsShadowResolutionTierMedium, atlas = urp.additionalLightsShadowmapResolution;
                int slices = peak * 6 + 1;                                        // ogni lampada a punto con ombra ne chiede sei, la torcia una
                Check("luci: le ombre delle lampade in vista, comprese quelle che stanno sparendo, e quella della torcia stanno nell'atlante senza rimpicciolirsi",
                    (long)slices * tier * tier <= (long)atlas * atlas, $"{slices} fette da {tier} px in un atlante da {atlas} px ({(long)atlas * atlas / ((long)tier * tier)} fette)");
            }

            // f) il tremolio dei lampadari non dipende dai fotogrammi al secondo: in un secondo i cali attesi sono gli stessi a 30, 60, 144 e 240 fotogrammi
            float lo = float.MaxValue, hi = 0f;
            foreach (float fps in new[] { 30f, 60f, 144f, 240f }) { float perSecond = LampFlicker.DropChance(1f / fps) * fps; lo = Mathf.Min(lo, perSecond); hi = Mathf.Max(hi, perSecond); }
            Check("luci: i cali improvvisi dei lampadari al secondo sono gli stessi a 30, 60, 144 e 240 fotogrammi al secondo", hi - lo < 1e-4f && Mathf.Abs(lo - LampFlicker.DropsPerSecond) < 1e-4f, $"da {lo:F3} a {hi:F3} al secondo");

            foreach (var e in lamps) LightPool.Remove(e);
            Object.Destroy(root);
            LightPool.Tick(true);                                               // le lampade vere tornano com'erano (il pool le ha spente per i giri di prova)
            yield return null;
        }
    }
}
#endif
