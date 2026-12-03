using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>What glows on an electric lamp (bulbs, shades, neon tubes, the lift's ceiling panel: the kit's lit materials) and how
    /// brightly right now. LightPool drives it from the lamp: dim under emergency power, dark in the dip of a flicker, off when the
    /// lamp is broken or switched off. At full the part has its own material; in between it takes a dimmed copy (shared by every part
    /// that shows the same level, so the SRP batcher keeps working) and at zero the kit's unlit twin. Candle flames are not electric
    /// and stay out.</summary>
    public sealed class LampGlow
    {
        /// <summary>The kit's lit electric materials, the unlit twin a dark lamp shows (null: a black copy of the lit one) and whether
        /// it is a filament, which turns amber as it dims (tubes and the lift's panel keep their colour).</summary>
        static readonly (string lit, string dark, bool filament)[] Kit =
        {
            ("lampadina", "lampadina_spenta", true), ("paralume", "paralume_spento", true), ("neon", "neon_spento", false), ("pannello_luce", null, false),
        };

        const int Steps = 20;
        /// <summary>The colour a filament drifts towards as it dims.</summary>
        static readonly Color Ember = new Color(1f, 0.5f, 0.2f);
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly Dictionary<(Material, int), Material> dimmed = new Dictionary<(Material, int), Material>();

        struct Part { public Renderer r; public int slot; public Material lit, dark; public bool filament; }
        readonly List<Part> parts;
        int step = Steps;

        LampGlow(List<Part> p) { parts = p; }

        public int Count => parts.Count;
        /// <summary>The level shown now: 0 dark, 1 full (the tests read it).</summary>
        public float Level => step / (float)Steps;

        /// <summary>The unlit twin of a lit kit material; false when 'm' is not one of them.</summary>
        static bool IsLit(Material m, out Material dark, out bool filament)
        {
            dark = null; filament = false;
            if (m == null) return false;
            foreach (var k in Kit)
                if (ProcKit.HasMat(k.lit) && ProcKit.Mat(k.lit) == m)
                {
                    if (k.dark != null && ProcKit.HasMat(k.dark)) dark = ProcKit.Mat(k.dark);
                    filament = k.filament;
                    return true;
                }
            return false;
        }

        /// <summary>The lit parts under these roots (the lamp, and the model it belongs to when they are two objects); null when
        /// there are none.</summary>
        public static LampGlow Of(params Transform[] roots)
        {
            var list = new List<Part>();
            foreach (var root in roots)
                if (root != null)
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Collect(r, list);
            return list.Count > 0 ? new LampGlow(list) : null;
        }

        /// <summary>The lit parts of one renderer; null when it has none.</summary>
        public static LampGlow Single(Renderer r)
        {
            var list = new List<Part>();
            Collect(r, list);
            return list.Count > 0 ? new LampGlow(list) : null;
        }

        static void Collect(Renderer r, List<Part> list)
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
                if (IsLit(ms[i], out var dark, out bool filament)) list.Add(new Part { r = r, slot = i, lit = ms[i], dark = dark, filament = filament });
        }

        /// <summary>Adds to 'set' the renderers this lamp drives.</summary>
        public void Claim(HashSet<Renderer> set) { foreach (var p in parts) if (p.r != null) set.Add(p.r); }

        /// <summary>The emission falls faster than the light: on emergency power (40%) a bulb must read as weak, and a lit one is
        /// far past white anyway.</summary>
        public static float Curve(float lightRatio) { float r = Mathf.Clamp01(lightRatio); return r * r; }

        /// <summary>Shows the level 0..1; touches the renderers only when the step changes.</summary>
        public void Set(float level)
        {
            int s = Mathf.RoundToInt(Mathf.Clamp01(level) * Steps);
            if (s == step) return;
            step = s;
            foreach (var p in parts)
            {
                if (p.r == null) continue;
                var ms = p.r.sharedMaterials;
                if (p.slot >= ms.Length) continue;
                ms[p.slot] = s >= Steps ? p.lit : s <= 0 && p.dark != null ? p.dark : Dimmed(p, s);
                p.r.sharedMaterials = ms;
            }
        }

        static Material Dimmed(Part p, int s)
        {
            if (dimmed.TryGetValue((p.lit, s), out var m) && m != null) return m;
            m = new Material(p.lit) { name = p.lit.name };      // the name decides the surface a bullet hits (Surfaces)
            float level = s / (float)Steps;
            Color glow = p.lit.GetColor(Emission) * level;
            if (p.filament) glow *= Color.Lerp(Ember, Color.white, level);
            m.SetColor(Emission, glow);
            dimmed[(p.lit, s)] = m;
            return m;
        }
    }
}
