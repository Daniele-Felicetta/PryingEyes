#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using PryingEyes.Proc;
using PryingEyes.Testing;

namespace PryingEyes
{
    /// <summary>-autotest -nofire -noenemies -lamptest [-lampshots]: la luce che le lampade fanno vedere e le lampade che si rompono
    /// (BreakableLamps). I materiali delle lampade emettono; senza corrente bulbi, paralumi e tubi brillano fiochi, col quadro tornano
    /// pieni, e tornano piene anche le lampade lontane, spente per risparmiare; una accesa colpita con un'arma vera si rompe: la luce si
    /// spegne e lascia il pool, il bersaglio sparisce, niente di lei brilla piu'; un secondo colpo non fa niente; rotte tutte, nessuna
    /// brilla; le candele non sono fragili. I controlli leggono i materiali che i renderer hanno davvero, non i loro nomi.</summary>
    public sealed class LampTest : PlayerTest
    {
        protected override string Suite { get { return "lamptest"; } }
        protected override string PhotoFlag { get { return "-lampshots"; } }
        protected override string OutFolder { get { return "lampade"; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { InstallWhen<LampTest>("-lamptest"); }

        static readonly string[] KitGlows = { "lampadina", "paralume", "neon", "pannello_luce" };
        // la freccia dell'ascensore nasce nera e la accende ProcLift quando arriva la cabina: le basta la parola chiave
        const string LitAtRunTime = "indicatore";

        static void Face(PlayerController player, Vector3 target)
        {
            Vector3 d = target - player.cam.position;
            player.yaw = Mathf.Atan2(d.x, d.z);
            player.pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude);
        }

        /// <summary>Un punto del pavimento a 2-5 m da cui la lampada si vede, per mettercisi davanti.</summary>
        static bool Vantage(BreakableLamp l, out Vector3 stand)
        {
            Vector3 b = l.Bulb;
            for (int a = 0; a < 12; a++)
                foreach (float d in new[] { 3f, 4f, 2.2f, 5f })
                {
                    Vector3 q = b + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * d;
                    if (!HotelNav.Ground(q + Vector3.up * 1.5f, out Vector3 g) || Mathf.Abs(g.y - b.y) > 3f) continue;
                    if (!NavMesh.SamplePosition(g, out _, 0.4f, NavMesh.AllAreas)) continue;
                    if (Physics.Linecast(g + Vector3.up * 1.6f, b, out var h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        h.collider.GetComponentInParent<BreakableLamp>() != l) continue;
                    stand = g;
                    return true;
                }
            stand = Vector3.zero;
            return false;
        }

        /// <summary>Ferma i tremolii di una lampada e la rimette alla sua luce: una fotografia non deve cadere in un calo.</summary>
        static void Steady(BreakableLamp l)
        {
            var lf = l.GetComponent<LampFlicker>(); if (lf != null) lf.enabled = false;
            var nf = l.GetComponent<NeonFlicker>(); if (nf != null) nf.enabled = false;
            l.Light.l.intensity = l.Light.baseI * Power.Scale(l.Light.delay);
        }

        /// <summary>I renderer di una lampada: i suoi figli e quelli che il suo bagliore guida (il disco della scialitica sta a parte).</summary>
        static HashSet<Renderer> PartsOf(BreakableLamp l)
        {
            var parts = new HashSet<Renderer>(l.GetComponentsInChildren<Renderer>(true));
            l.Light.glow?.Claim(parts);
            return parts;
        }

        /// <summary>Con -nographics il colore dei materiali si legge nero: allora si guarda solo la parola chiave, che i gemelli spenti non
        /// hanno.</summary>
        static bool Emits(Material m) =>
            m != null && m.IsKeywordEnabled("_EMISSION") &&
            (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || m.GetColor("_EmissionColor").maxColorComponent > 0.05f);

        /// <summary>Quante superfici di questi renderer emettono davvero luce.</summary>
        static int Glowing(HashSet<Renderer> parts)
        {
            int n = 0;
            foreach (var r in parts)
                foreach (var m in r.sharedMaterials)
                    if (Emits(m)) n++;
            return n;
        }

        /// <summary>Che cosa ha davvero ogni superficie di una lampada, quando un controllo non torna: livello, luce, materiali.</summary>
        static string Describe(BreakableLamp l, HashSet<Renderer> parts)
        {
            var s = new System.Text.StringBuilder($"{l.name}: livello {(l.Light.glow != null ? l.Light.glow.Level : -1f):F2}, luce {l.Light.l.intensity / Mathf.Max(0.001f, l.Light.baseI):F2}");
            foreach (var r in parts)
                foreach (var m in r.sharedMaterials)
                    if (m != null) s.Append($"; {r.name} {m.name}{(m.IsKeywordEnabled("_EMISSION") ? " E " + m.GetColor("_EmissionColor").maxColorComponent.ToString("F2") : "")}");
            return s.ToString();
        }

        /// <summary>Il bagliore piu' alto che ogni lampada intatta raggiunge in 'seconds' (un tremolio puo' spegnerla per un attimo).</summary>
        static IEnumerator Peaks(BreakableLamps ls, float seconds, Dictionary<BreakableLamp, float> peak)
        {
            peak.Clear();
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                yield return null;
                foreach (var l in ls.List)
                    if (!l.Broken && l.Light.wanted && l.Light.glow != null)
                        peak[l] = Mathf.Max(peak.TryGetValue(l, out float v) ? v : 0f, l.Light.glow.Level);
            }
        }

        /// <summary>Se il piano ha almeno una lampada elettrica con un corpo che si rompe: certi piani d'albergo hanno solo lampadari e luci
        /// d'ambiente, e li' la prova non proverebbe niente.</summary>
        static bool AnyLampFixture()
        {
            foreach (var pl in LightPool.All)
                if (pl != null && pl.electric && pl.l != null && pl.l.transform.parent != null && BreakableLamps.IsKind(pl.l.transform.parent.name)) return true;
            return false;
        }

        protected override IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while ((FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Enemy.ClearAll();
            var gm = GameManager.I; var player = gm.player;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            player.invulnerable = true;
            var dull = new List<string>();
            foreach (var n in KitGlows)
                if (!ProcKit.HasMat(n) || !Emits(ProcKit.Mat(n))) dull.Add(n);
            if (!ProcKit.HasMat(LitAtRunTime) || !ProcKit.Mat(LitAtRunTime).IsKeywordEnabled("_EMISSION")) dull.Add(LitAtRunTime);
            Check("i materiali delle lampade emettono luce", dull.Count == 0, dull.Count == 0 ? "" : "senza emissione: " + string.Join(", ", dull));
            var ls = BreakableLamps.I;
            if (ls != null && ls.List.Count == 0 && !AnyLampFixture())
            {
                NotApplicable("il piano non ha lampade elettriche con un corpo visibile, solo lampadari e luci d'ambiente (cambia seme o piano)");
                yield break;
            }
            Check($"il piano ha lampade fragili ({(ls != null ? ls.List.Count : 0)})", ls != null && ls.List.Count > 0);
            if (ls == null || ls.List.Count == 0) yield break;
            int candles = 0, bare = 0;
            var kinds = new SortedDictionary<string, int>();
            foreach (var l in ls.List)
            {
                if (!l.Light.electric) candles++;
                if (l.Light.glow == null) bare++;
                kinds[l.name] = (kinds.TryGetValue(l.name, out int k) ? k : 0) + 1;
            }
            var list = new List<string>();
            foreach (var kv in kinds) list.Add(kv.Key + " " + kv.Value);
            Check("nessuna candela tra le fragili", candles == 0);
            Check($"ogni lampada fragile ha qualcosa che brilla ({bare} senza)", bare == 0, string.Join(", ", list));

            // una lampada accesa, vista da un punto del pavimento a 2-5 m
            BreakableLamp pick = null; Vector3 stand = Vector3.zero;
            foreach (var l in ls.List)
                if (l.Light.wanted && l.Light.glow != null && Vantage(l, out stand)) { pick = l; break; }
            Check("una lampada accesa si vede da vicino", pick != null);
            if (pick == null) yield break;
            player.Teleport(stand + Vector3.up * 0.05f);
            yield return null;
            Face(player, pick.Bulb);
            LightPool.Tick(true);
            yield return null; yield return null;

            // la corrente: il piano parte con le sole luci d'emergenza, e le lampade si vedono fioche
            Check("il piano parte senza corrente", !Power.On);
            var peak = new Dictionary<BreakableLamp, float>();
            yield return Peaks(ls, 1.2f, peak);
            int faint = 0;
            foreach (var v in peak.Values) if (v > 0f && v <= 0.5f) faint++;
            Check($"senza corrente brillano fioche ({faint}/{peak.Count})", peak.Count > 0 && faint == peak.Count);
            Photo("emergenza");
            Power.ForceOn();
            yield return Peaks(ls, 1.2f, peak);
            int full = 0;
            foreach (var v in peak.Values) if (v >= 0.8f) full++;
            Check($"con la corrente tornano piene ({full}/{peak.Count})", peak.Count > 0 && full == peak.Count);
            int far = 0, stuck = 0;
            foreach (var e in LightPool.All)
                if (e.electric && e.l != null && e.driven == 0 && !e.l.enabled) { far++; if (Mathf.Abs(e.l.intensity - e.baseI) > 0.001f * e.baseI) stuck++; }
            Check($"anche le lampade lontane tornano piene ({far - stuck}/{far})", far > 0 && stuck == 0);

            // una foto per ogni tipo di lampada del piano, dal punto di vista di chi gioca
            if (Photos)
            {
                var shot = new HashSet<string> { pick.name };
                foreach (var l in ls.List)
                {
                    if (shot.Contains(l.name) || !Vantage(l, out Vector3 at)) continue;
                    shot.Add(l.name);
                    player.Teleport(at + Vector3.up * 0.05f);
                    yield return null;
                    Steady(l);
                    Face(player, l.Bulb);
                    LightPool.Tick(true);
                    yield return new WaitForSeconds(0.3f);
                    Photo("tipo_" + l.name);
                }
                player.Teleport(stand + Vector3.up * 0.05f);
                yield return null;
                Face(player, pick.Bulb);
            }

            // il colpo
            Steady(pick);
            LightPool.Tick(true);
            yield return null; yield return null;
            var parts = PartsOf(pick);
            Check("prima e' accesa", pick.Light.l.enabled);
            Check($"e si vede brillare ({Glowing(parts)} superfici)", Glowing(parts) > 0, Describe(pick, parts));
            Photo("accesa");
            // colpo con l'arma vera: lo stesso raggio dei proiettili
            Vector3 eye = player.cam.position, dir = (pick.Bulb - eye).normalized;
            bool hit = Physics.Raycast(eye, dir, out var rh, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && rh.collider.GetComponentInParent<IShootable>() != null;
            Check("il raggio del proiettile la prende", hit);
            if (hit) rh.collider.GetComponentInParent<IShootable>().Shot(30f, rh.point, dir);
            yield return null; yield return null;
            LightPool.Tick(true);
            yield return null;
            Check("si rompe: luce spenta e fuori dal pool", pick.Broken && !pick.Light.wanted && (pick.Light.l == null || !pick.Light.l.enabled));
            var col = pick.GetComponent<SphereCollider>();
            Check("il bersaglio sparisce", col == null || !col.enabled);
            Check($"niente di lei brilla piu' ({Glowing(parts)} superfici)", Glowing(parts) == 0);
            yield return new WaitForSeconds(0.2f);
            Photo("rotta");
            pick.Shot(30f, pick.Bulb, dir);
            Check("un secondo colpo non fa niente", pick.Broken);
            foreach (var l in ls.List) l.Break(false);
            yield return null; yield return null;
            int still = 0;
            foreach (var l in ls.List) if (Glowing(PartsOf(l)) > 0) still++;
            Check($"rotte tutte, nessuna brilla ({still} su {ls.List.Count} brillano ancora)", still == 0);
            player.invulnerable = false;
        }
    }
}
#endif
