using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PryingEyes.Proc
{
    /// <summary>Una lampada gestita dal pool: 'wanted' dice se dovrebbe essere accesa (candelabri non accesi, lampade rotte).</summary>
    public sealed class PoolLight
    {
        public Light l;
        public bool canShadow;
        public float range;
        public bool wanted = true;
        /// <summary>Lampada elettrica: senza corrente sta al 40%, poi si riaccende a ondata dal quadro (Power).</summary>
        public bool electric;
        /// <summary>Intensita' con la corrente piena e ritardo dell'ondata (distanza dal quadro / velocita').</summary>
        public float baseI, delay;
        /// <summary>-1 da vedere; 1 se un tremolio (LampFlicker, LightPulse, NeonFlicker) la riscrive a ogni fotogramma.</summary>
        public int driven = -1;
        /// <summary>Faceva ombra all'ultimo giro del pool: chi la fa gia' parte avvantaggiato (LightPool.ShadowKeep), cosi' due lampade a pari distanza non si danno il cambio a ogni giro.</summary>
        public bool casting;
        /// <summary>Quanta della sua ombra si vede, da 0 a 1: sale e scende piano (LightPool.ShadowFade) quando la lampada entra nel gruppo di quelle che fanno ombra o ne esce. Con 0 la luce non fa ombra del tutto.</summary>
        public float shadowK;
        /// <summary>La forza d'ombra della luce quando e' piena (Light.shadowStrength letta alla prima volta che accende l'ombra: le applique ne hanno una loro).</summary>
        public float fullStrength = 1f;
        /// <summary>What glows on the lamp (bulb, shade, tube), following this light; null when nothing does.</summary>
        public LampGlow glow;
    }

    /// <summary>Con la luce in tempo reale ogni stanza ha le sue lampade, ma solo quelle vicine al giocatore servono:
    /// le lontane si spengono e solo le piu' vicine tra le "buone" (lampadari, candelabri, applique) fanno ombra.
    /// Si aggiorna 5 volte al secondo.</summary>
    public class LightPool : MonoBehaviour
    {
        static readonly List<PoolLight> all = new List<PoolLight>();
        static Transform target;
        float t;
        const float CullExtra = 14f;
        public static int MaxShadows = 4;
        public static float ShadowDist = 11f;
        /// <summary>Quanto (m) una lampada che gia' fa ombra ha di vantaggio sulle altre, e di quanto puo' superare ShadowDist prima di perderla. Senza, chi sta sotto una lampada (due altre a pari distanza per il
        /// quarto posto) o a un passo da ShadowDist vedeva accendersi e spegnersi le ombre a ogni giro del pool, cinque volte al secondo, per l'oscillazione della testa (-desertonly luci: 48 cambi in 10 s).</summary>
        public const float ShadowKeep = 1.5f;
        /// <summary>Secondi che l'ombra di una lampada impiega per comparire o sparire quando la lampada entra nel gruppo di quelle che fanno ombra o ne esce (si cammina: ogni tre o quattro metri ne cambia una).
        /// Accesa e spenta di colpo, in una sala col soffitto a travi, faceva comparire e sparire di botto tutte le strisce d'ombra delle travi, dei fili del lampadario: "strisce nere che lampeggiano".</summary>
        public const float ShadowFade = 0.4f;
        /// <summary>Scala di tutte le luci del piano create dopo (le ricette di arredo la leggono in RoomKits.AddLight): piu' si scende, piu' buio.
        /// Con 1 i piani restano come nelle foto in editor.</summary>
        public static float Dim = 1f;
        /// <summary>Se impostato, il pool tiene accese le luci attorno a questo punto invece che attorno alla camera (RoomProbes mentre
        /// fotografa le stanze).</summary>
        public static Vector3? HoldPoint;

        public static PoolLight Register(Light l, bool canShadow, bool wanted = true, bool electric = false)
        {
            var e = new PoolLight { l = l, canShadow = canShadow, range = l.range, wanted = wanted, electric = electric, baseI = l.intensity };
            all.Add(e);
            l.shadows = LightShadows.None;
            l.enabled = wanted;
            // Ogni luce con ombra chiede la stessa fetta dell'atlante (512, il livello medio): con quella di base (1024) bastavano piu' di 16 fette (tre lampade a punto con ombra e la torcia, e quante ne vedeva la
            // camera) a far rimpicciolire a 512 le ombre di TUTTE le luci, e meno di 16 a rifarle grandi: girando la testa in una sala cambiavano di colpo di nitidezza e di scostamento tutte le ombre insieme.
            if (canShadow) l.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            Stealth.SetLightLayers(l, 3u);     // mondo + arma in mano (la torcia invece illumina solo il mondo)
            return e;
        }

        public static void Clear() { all.Clear(); loose.Clear(); }

        /// <summary>Glowing parts that no light owns (footlight bulbs, a mirror without its lamp): they follow the power, with the
        /// delay of the nearest electric lamp.</summary>
        static readonly List<(LampGlow glow, PoolLight near)> loose = new List<(LampGlow, PoolLight)>();
        public static int LooseGlows => loose.Count;

        /// <summary>After a floor is built: every lit electric part that no lamp claimed goes to the power.</summary>
        public static void AdoptLooseGlows(Transform root)
        {
            loose.Clear();
            if (root == null) return;
            var taken = new HashSet<Renderer>();
            foreach (var e in all) e.glow?.Claim(taken);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (taken.Contains(r)) continue;
                var g = LampGlow.Single(r);
                if (g == null) continue;
                PoolLight near = null;
                float best = float.PositiveInfinity;
                foreach (var e in all)
                {
                    if (!e.electric || e.l == null) continue;
                    float d = (e.l.transform.position - r.bounds.center).sqrMagnitude;
                    if (d < best) { best = d; near = e; }
                }
                loose.Add((g, near));
            }
        }

        /// <summary>Le lampade del pool (le prove della corrente le leggono).</summary>
        public static IReadOnlyList<PoolLight> All => all;

        /// <summary>La corrente torna dal quadro in 'origin': ogni lampada elettrica si riaccende quando l'ondata (speed m/s) la
        /// raggiunge, con un filo di caso. Ritorna quanto ci mette ad arrivare all'ultima (tremolio compreso).</summary>
        public static float PowerCascade(Vector3 origin, float speed)
        {
            float last = 0f;
            foreach (var e in all)
            {
                if (!e.electric || e.l == null) continue;
                e.delay = Vector3.Distance(e.l.transform.position, origin) / speed + Random.Range(0f, 0.12f);
                last = Mathf.Max(last, e.delay);
            }
            return last + 0.45f;
        }

        /// <summary>Toglie una lampada dal pool (la torcia di un compagno, in cooperativa, mentre il piano si costruisce).</summary>
        public static void Remove(PoolLight e) { if (e != null) all.Remove(e); }

        /// <summary>Stima la luce diretta sul giocatore, tenendo conto di distanza, coni e ostacoli.</summary>
        public static float Exposure(Vector3 p)
        {
            float sum = 0f;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (!e.wanted || e.l == null || !e.l.isActiveAndEnabled) continue;
                float rg = e.range;
                Vector3 origin = e.l.transform.position;
                Vector3 toPoint = p - origin;
                float d = toPoint.magnitude;
                if (d >= rg) continue;
                float f = 1f - d / rg;
                if (e.l.type == LightType.Spot && d > 0.001f)
                {
                    float angle = Vector3.Angle(e.l.transform.forward, toPoint);
                    float outer = e.l.spotAngle * 0.5f;
                    if (angle >= outer) continue;
                    float inner = e.l.innerSpotAngle * 0.5f;
                    if (angle > inner) f *= 1f - Stealth.Smooth(inner, outer, angle);
                }
                if (f <= 0f || !HotelNav.ClearLine(p, origin)) continue;
                sum += e.l.intensity * f * f / (1f + d * d);
            }
            return sum;
        }
        public static int Count => all.Count;
        public static int Active { get { int n = 0; foreach (var e in all) if (e.l != null && e.l.enabled) n++; return n; } }

        bool lastFull;

        /// <summary>Dopo i tremolii (Update): prima la corrente sulle luci, poi quello che si vede sulle lampadine.</summary>
        void LateUpdate()
        {
            ApplyPower();
            ShowGlows();
        }

        /// <summary>Le lampade elettriche alla scala della corrente. Con la corrente piena e l'ondata finita basta un ultimo passaggio,
        /// poi non si tocca piu' niente. Anche le lampade spente perche' lontane: senza, quelle viste al buio restavano al 40% per
        /// tutto il piano. Le sole saltate da spente sono quelle riscritte da un tremolio (la corrente le moltiplica: da spente il
        /// tremolio non le riscrive e si scurirebbero a ogni fotogramma).</summary>
        void ApplyPower()
        {
            bool full = Power.On && Time.time - Power.OnTime > Power.CascadeTime + 0.5f;
            if (full && lastFull) return;
            lastFull = full;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (!e.electric || e.l == null) continue;
                if (e.driven < 0)
                {
                    var go = e.l.gameObject;
                    e.driven = go.GetComponent<LampFlicker>() != null || go.GetComponent<LightPulse>() != null || go.GetComponent<NeonFlicker>() != null ? 1 : 0;
                }
                float s = Power.Scale(e.delay);
                if (e.driven == 1) { if (s != 1f && e.l.enabled) e.l.intensity *= s; }
                else
                {
                    float v = e.baseI * s;
                    if (e.l.intensity != v) e.l.intensity = v;
                }
            }
        }

        /// <summary>Every lamp shows on its bulbs what its light is doing.</summary>
        static void ShowGlows()
        {
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e.glow != null) e.glow.Set(GlowOf(e));
            }
            for (int i = 0; i < loose.Count; i++)
                loose[i].glow.Set(LampGlow.Curve(Power.Scale(loose[i].near != null ? loose[i].near.delay : 0f)));
        }

        /// <summary>The level of a lamp's glow: dark when broken or switched off; a lamp culled because it is far is not being written,
        /// so the power decides.</summary>
        static float GlowOf(PoolLight e)
        {
            if (!e.wanted || e.l == null) return 0f;
            float ratio = e.l.enabled ? (e.baseI > 0f ? e.l.intensity / e.baseI : 1f) : e.electric ? Power.Scale(e.delay) : 1f;
            return LampGlow.Curve(ratio);
        }

        void Update()
        {
            t -= Time.unscaledDeltaTime;
            if (t <= 0f)
            {
                t = 0.2f;
                if (HoldPoint.HasValue) Tick(false, HoldPoint.Value); else Tick(true, null, true);
            }
            FadeShadows(Time.unscaledDeltaTime);
        }

        /// <summary>Porta l'ombra di ogni lampada verso quello che il pool ha deciso (casting): in 'dt' secondi di tempo si muove di dt / ShadowFade. Un 'dt' infinito la porta subito a destinazione.
        /// L'ombra piena e' quella di prima (Light.shadowStrength), una lampada a meta' strada ha la sua forza moltiplicata per shadowK, e a zero la luce non fa ombra del tutto (niente fetta nell'atlante).</summary>
        public static void FadeShadows(float dt)
        {
            float step = dt / ShadowFade;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                var l = e.l;
                if (l == null || !e.canShadow) continue;
                float k = l.enabled ? Mathf.MoveTowards(e.shadowK, e.casting ? 1f : 0f, step) : 0f;
                bool has = l.shadows != LightShadows.None;
                if (k == e.shadowK && (k > 0f) == has) continue;
                e.shadowK = k;
                if (k > 0f)
                {
                    if (!has) { e.fullStrength = l.shadowStrength; l.shadows = LightShadows.Soft; }
                    l.shadowStrength = e.fullStrength * k;
                }
                else
                {
                    l.shadows = LightShadows.None;
                    l.shadowStrength = e.fullStrength;
                }
            }
        }

        /// <summary>Aggiorna subito. Senza giocatore (foto in editor) si passa un punto. 'fade' lascia le ombre a FadeShadows (ogni fotogramma, piano piano); senza, le ombre cambiano subito (foto e prove).</summary>
        public static void Tick(bool useCamera, Vector3? at = null, bool fade = false)
        {
            Vector3 p;
            if (at.HasValue) p = at.Value;
            else
            {
                if (target == null)
                {
                    var c = Camera.main;
                    if (c == null) return;
                    target = c.transform;
                }
                p = target.position;
            }
            all.RemoveAll(e => e.l == null);
            // con un punto da tenere (le sonde dei riflessi) restano accese anche le luci attorno a chi gioca: rifacendo i riflessi a
            // partita in corso le lampade vicine non si spengono per un fotogramma
            Vector3? cam = null;
            if (at.HasValue && useCamera == false && Camera.main != null && HoldPoint.HasValue) cam = Camera.main.transform.position;
            // schermo condiviso: restano accese le luci attorno a ogni giocatore (la distanza e' quella dall'occhio piu' vicino)
            int viewN = 0;
            if (!at.HasValue && Seats.Split)
            {
                var eyes = Seats.Eyes();
                for (int v = 0; v < eyes.Count && v < views.Length; v++) views[viewN++] = eyes[v].position;
            }
            if (viewN == 0) { views[0] = p; viewN = 1; }
            var near = new List<(float d, int i)>();
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                Vector3 lp = e.l.transform.position;
                float d = (lp - views[0]).magnitude;
                for (int v = 1; v < viewN; v++) d = Mathf.Min(d, (lp - views[v]).magnitude);
                bool on = e.wanted && (d < e.range + CullExtra || (cam.HasValue && (lp - cam.Value).magnitude < e.range + CullExtra));
                if (e.l.enabled != on) e.l.enabled = on;
                if (!e.canShadow) e.l.shadows = LightShadows.None;
                else if (on && d < ShadowDist + (e.casting ? ShadowKeep : 0f)) near.Add((e.casting ? d - ShadowKeep : d, i));
            }
            near.Sort((a, b) => a.d.CompareTo(b.d));
            int shadowMax = viewN > 1 ? MaxShadows + viewN - 1 : MaxShadows;       // a schermo condiviso un'ombra in piu' per giocatore
            for (int i = 0; i < all.Count; i++) all[i].casting = false;
            for (int k = 0; k < near.Count && k < shadowMax; k++) all[near[k].i].casting = true;
            if (!fade) FadeShadows(float.PositiveInfinity);
            Enemy.UpdateBudgets(p);      // ombre e dettaglio dei corpi in base alla distanza e alla folla (Enemy.Budget.cs)
        }

        static readonly Vector3[] views = new Vector3[Seats.MaxSeats];
    }
}
