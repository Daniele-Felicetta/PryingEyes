using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>What hangs under the rock (where, <see cref="DesertIslandGen.Roots"/> and <see cref="DesertIslandGen.Lanterns"/>): the roots torn out of the earth of the edge, which move a little in
    /// the wind, and iron lanterns on chains whose glass and light come on at night, so that from the sand, by night too, the island is a place and not a lump. Nothing here is solid.</summary>
    public sealed partial class DesertIslandBody
    {
        Material rootMaterial, glassMaterial;
        Mesh rootMesh, chainMesh, glassMesh;
        readonly List<Light> underLights = new List<Light>();
        bool underLit;
        float underT;

        static readonly Color RootDark = new Color(0.15f, 0.095f, 0.055f), RootPale = new Color(0.25f, 0.175f, 0.095f), ChainIron = new Color(0.10f, 0.095f, 0.09f), Amber = new Color(0.60f, 0.38f, 0.13f);

        /// <summary>For the tests: how many lanterns hang under the island, and how many of them are lit.</summary>
        public int UnderLanterns => underLights.Count;
        public int UnderLanternsLit { get { int n = 0; foreach (var l in underLights) if (l != null && l.enabled) n++; return n; } }

        void BuildUnder()
        {
            rootMaterial = DesertScatter.PropMaterial(true);
            rootMaterial.SetFloat("_Paving", 0f);          // the alpha of the roots is how much the wind bends them
            rootMaterial.SetFloat("_FogMul", IslandFogMul);
            rootMaterial.SetFloat("_Bounce", 0.45f);
            var roots = new IslandMesh { surf = IslandMesh.Organic };
            var all = DesertIslandGen.Roots(seed);
            for (int i = 0; i < all.Count; i++) Hang(roots, all[i], i);
            rootMesh = roots.ToMesh("Isola: radici");
            HungMesh("Radici", rootMesh, rootMaterial);

            glassMaterial = DesertScatter.PropMaterial(true);
            glassMaterial.SetFloat("_Paving", 0f);
            glassMaterial.SetFloat("_FogMul", IslandFogMul);
            glassMaterial.SetFloat("_Smooth", 0.55f);
            glassMaterial.SetFloat("_NightGlow", 6f);
            var iron = new IslandMesh { surf = IslandMesh.Smooth };
            var glass = new IslandMesh { surf = IslandMesh.Smooth, emit = 0.46f };
            foreach (var l in DesertIslandGen.Lanterns(seed)) HangLantern(iron, glass, l);
            chainMesh = iron.ToMesh("Isola: catene e lanterne");
            glassMesh = glass.ToMesh("Isola: vetri delle lanterne");
            HungMesh("Catene e lanterne", chainMesh, propMaterial);
            HungMesh("Vetri delle lanterne", glassMesh, glassMaterial);
        }

        void HungMesh(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        /// <summary>A root: tapering pieces along its line, bent by the wind more the further they are from the rock, with a thin shoot here and there.</summary>
        void Hang(IslandMesh m, DesertIslandGen.Root r, int i)
        {
            int n = r.x.Length, s = seed + 73;
            Color bark = Color.Lerp(RootDark, RootPale, DesertNoise.Hash01(i, 3, s));
            for (int k = 0; k + 1 < n; k++)
            {
                float s0 = k / (float)(n - 1), s1 = (k + 1) / (float)(n - 1);
                Vector3 a = new Vector3(r.x[k], r.y[k], r.z[k]), b = new Vector3(r.x[k + 1], r.y[k + 1], r.z[k + 1]);
                float ra = Mathf.Lerp(r.thick, r.thin, s0), rb = Mathf.Lerp(r.thick, r.thin, s1);
                m.pave = s1 * s1 * 0.85f;          // the alpha: how much the wind bends it
                m.Frustum(a, b, ra, rb, k < 3 ? 6 : 4, bark, k == 0, k + 2 == n);
                if (k == 0 || k + 2 >= n || DesertNoise.Hash01(i, 30 + k, s) < 0.55f) continue;
                float turn = DesertNoise.Hash01(i, 50 + k, s) * 6.283f, reach = 0.5f + 1.8f * DesertNoise.Hash01(i, 70 + k, s);
                Vector3 way = new Vector3(Mathf.Cos(turn) * 0.8f, -0.75f, Mathf.Sin(turn) * 0.8f).normalized;
                Vector3 knee = a + way * reach * 0.55f, end = knee + (way + Vector3.down * 0.9f).normalized * reach * 0.5f;
                m.pave = Mathf.Min(1f, s1 * s1 + 0.25f);
                m.Frustum(a, knee, ra * 0.55f, ra * 0.32f, 3, bark, false, false);
                m.Frustum(knee, end, ra * 0.32f, 0.008f, 3, bark, false, false);
            }
            m.pave = 0f;
        }

        /// <summary>A lantern on its chain: a staple in the rock, links turned one against the other, a roof, eight posts round the amber glass, a foot with a drop, and its light.</summary>
        void HangLantern(IslandMesh iron, IslandMesh glass, DesertIslandGen.Lantern l)
        {
            Vector3 At(float y) => new Vector3(l.x, y, l.z);
            iron.Frustum(At(l.y + 0.6f), At(l.y - 0.2f), 0.6f, 0.3f, 8, ChainIron);
            float top = l.y - l.chain;
            int link = 0;
            for (float y = l.y - 0.1f; y > top; y -= 0.46f, link++)
            {
                float low = Mathf.Max(y - 0.6f, top - 0.06f);
                Vector3 side = (link & 1) == 0 ? Vector3.right : Vector3.forward, hi = At(y), lo = At(low);
                iron.Beam(hi + side * 0.14f, lo + side * 0.14f, 0.075f, 0.075f, ChainIron);
                iron.Beam(hi - side * 0.14f, lo - side * 0.14f, 0.075f, 0.075f, ChainIron);
                iron.Beam(hi - side * 0.175f, hi + side * 0.175f, 0.075f, 0.075f, ChainIron);
                iron.Beam(lo - side * 0.175f, lo + side * 0.175f, 0.075f, 0.075f, ChainIron);
            }
            iron.Frustum(At(top + 0.04f), At(top - 0.18f), 0.12f, 0.12f, 8, ChainIron);
            iron.Frustum(At(top - 0.16f), At(top - 0.48f), 0.14f, 0.74f, 8, ChainIron);          // the roof
            iron.Frustum(At(top - 0.48f), At(top - 0.57f), 0.78f, 0.70f, 8, ChainIron);
            for (int k = 0; k < 8; k++)
            {
                float a = (k + 0.5f) * Mathf.PI / 4f;
                Vector3 post = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.56f;
                iron.Beam(At(top - 0.52f) + post, At(top - 1.36f) + post, 0.07f, 0.07f, ChainIron);
            }
            iron.Frustum(At(top - 0.92f), At(top - 0.98f), 0.59f, 0.59f, 8, ChainIron, false, false);
            iron.Frustum(At(top - 1.33f), At(top - 1.48f), 0.66f, 0.50f, 8, ChainIron);
            iron.Frustum(At(top - 1.48f), At(top - DesertIslandGen.LanternHeight - 0.12f), 0.28f, 0.03f, 8, ChainIron);
            glass.Frustum(At(top - 0.57f), At(top - 1.33f), 0.45f, 0.45f, 8, Amber, false, false);

            var lg = new GameObject("Lanterna sotto l'isola");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = At(top - DesertIslandGen.LanternHeight - 0.45f);          // under its foot: inside the cage it would burn the iron white
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point; light.range = 32f; light.intensity = 38f; light.color = new Color(1f, 0.64f, 0.30f); light.shadows = LightShadows.None; light.enabled = false;
            Stealth.SetLightLayers(light, 3u);          // a climber's body and arms too
            underLights.Add(light);
        }

        void TickUnder(float dt)
        {
            underT -= dt;
            if (underT > 0f) return;
            underT = 0.5f;
            var sky = DesertSky.I;
            bool dark = sky != null && sky.Night > 0.28f;
            if (dark == underLit) return;
            underLit = dark;
            foreach (var l in underLights) if (l != null) l.enabled = dark;
        }

        void ClearUnder()
        {
            if (rootMaterial != null) Destroy(rootMaterial);
            if (glassMaterial != null) Destroy(glassMaterial);
            if (rootMesh != null) Destroy(rootMesh);
            if (chainMesh != null) Destroy(chainMesh);
            if (glassMesh != null) Destroy(glassMesh);
            underLights.Clear();
        }
    }
}
