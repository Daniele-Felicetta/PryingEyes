using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Pista
{
    /// <summary>The bikes drawn in Blender (modelli/moto/bike.py, Resources/Moto/moto0.fbx, moto1.fbx and moto2.fbx for the superbike, the supersport and the naked roadster): the chassis (wheels, fork, swing arm, frame, engine,
    /// exhaust) and the bodywork. Every part of the file is one object whose name says the node of the rig that moves it (body, swing, rear, steer, front, and screen: the windscreen is hidden in the first-person view), and the
    /// name of each material is its role (paint, paint2, frame, metal, steel, titan, engine, black, carbon, seat, glass, smoke, gold, caliper, grip, chain, radiator, tyre, rim, discF, discR, lens, taillight): this class turns each role into a material
    /// of the game and puts the part under its node, where it is.  The number plates, their backs and the rider are not in the file (PistaBikeMesh and PistaRiderModel make them). Without the file (a build that lacks it)
    /// the bike is the one PistaBikeMesh draws by code.</summary>
    public static class PistaBikeModel
    {
        internal const string NumberDecalNode = "number_decals";
        static readonly GameObject[] prefabs = new GameObject[3];
        static readonly bool[] looked = new bool[3];
        static readonly Dictionary<string, Material> shared = new Dictionary<string, Material>();
        static Texture2D chainPath;
        static Vector3 chainCounts;
        static bool chainPathLoaded;

        static void LoadChainPath()
        {
            if (chainPathLoaded) return;
            chainPathLoaded = true;
            var source = Resources.Load<TextAsset>("Moto/ChainPath");
            if (source == null || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat)) return;
            byte[] data = source.bytes;
            const int headerSize = 3, bytesPerPixel = 16;
            if (data.Length <= headerSize || (data.Length - headerSize) % bytesPerPixel != 0
                || data[0] == 0 || data[1] == 0 || data[2] == 0) return;
            chainCounts = new Vector3(data[0], data[1], data[2]);
            chainPath = new Texture2D((data.Length - headerSize) / bytesPerPixel, 1, TextureFormat.RGBAFloat, false, true)
            {
                name = "Chain path",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            byte[] pixels = new byte[data.Length - headerSize];
            System.Buffer.BlockCopy(data, headerSize, pixels, 0, pixels.Length);
            chainPath.LoadRawTextureData(pixels);
            chainPath.Apply(false, true);
        }
        /// <summary>Tests and comparisons: draw the bike by code even when the model is there.</summary>
        public static bool Disabled;

        static readonly string[] needed = { "body", "swing", "rear", "steer", "front" };

        /// <summary>The model of a style, or null: the file is read once, and a file without one of its nodes is as good as none.</summary>
        public static GameObject Prefab(int style)
        {
            style = Mathf.Clamp(style, 0, 2);
            if (!looked[style])
            {
                looked[style] = true;
                var pf = Resources.Load<GameObject>("Moto/moto" + style);
                if (pf != null)
                {
                    var have = new HashSet<string>();
                    foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true)) have.Add(mf.name);
                    foreach (var n in needed)
                        if (!have.Contains(n)) { Debug.LogWarning("[PistaBike] the model of style " + style + " has no part '" + n + "': the bike is drawn by code"); pf = null; break; }
                }
                prefabs[style] = pf;
            }
            return prefabs[style];
        }

        public static bool Available(int style) { return !Disabled && Prefab(style) != null; }
        internal static bool HasNumberDecals(int style) { return Prefab(style)?.transform.Find(NumberDecalNode) != null; }

        /// <summary>A plain part of the model: PistaTex.Plain with the occlusion of the file switched on (only the model of Blender wears these materials, and its vertices carry the occlusion in the red of their colour).</summary>
        static Material Plain(string name, Color c, float smooth, float metal)
        {
            var m = PistaTex.Plain(name, c, smooth, metal);
            if (m.HasProperty("_AO")) m.SetFloat("_AO", 1f);
            return m;
        }

        /// <summary>A brake disc with a concentric swept finish between two radii in metres from the axle.</summary>
        static Material Disc(string name, float r0, float r1)
        {
            var m = Plain(name, new Color(0.57f, 0.57f, 0.59f), 0.64f, 0.92f);
            var wear = Resources.Load<Texture2D>("Moto/SweptSteel");
            if (wear != null && m.HasProperty("_DetailMap")) m.SetTexture("_DetailMap", wear);
            m.SetFloat("_Part", 31f);
            m.SetFloat("_R0", r0);
            m.SetFloat("_R1", r1);
            return m;
        }

        static Material Header()
        {
            var m = Plain("Collettori", new Color(0.59f, 0.55f, 0.51f), 0.67f, 0.88f);
            var temper = Resources.Load<Texture2D>("Moto/TitaniumTemper");
            if (temper != null && m.HasProperty("_DetailMap"))
            {
                m.SetFloat("_Part", 32f);
                m.SetTexture("_DetailMap", temper);
            }
            return m;
        }

        static Material Carbon(bool wrapped)
        {
            var m = PistaTex.Detail(Plain("Carbonio", new Color(0.062f, 0.065f, 0.069f), 0.51f, 0.24f),
                "CarbonTwill", 0.055f, 0.00008f);
            if (m.HasProperty("_Part")) m.SetFloat("_Part", wrapped ? 34f : 33f);
            return m;
        }

        static Material Shared(string role)
        {
            if (shared.TryGetValue(role, out var m) && m != null) return m;
            switch (role)
            {
                case "engine": m = PistaTex.Detail(Plain("Blocco", new Color(0.22f, 0.21f, 0.20f), 0.43f, 0.75f), "CastAlloy", 0.14f, 0.00020f); break;
                case "headalloy": m = PistaTex.Detail(Plain("Testata", new Color(0.29f, 0.30f, 0.29f), 0.45f, 0.68f), "HeadAlloy", 0.095f, 0.00007f); break;
                case "casecoat": m = PistaTex.Detail(Plain("Carter", new Color(0.33f, 0.31f, 0.28f), 0.53f, 0.59f), "CeramicCoat", 0.12f, 0.00009f); break;
                case "header": m = Header(); break;
                case "tailpipe": m = Plain("Interno scarico", new Color(0.067f, 0.062f, 0.055f), 0.47f, 0.68f); break;
                case "black": m = Plain("Plastica", new Color(0.02f, 0.02f, 0.022f), 0.30f, 0f); break;
                case "lcd":
                    var dashShader = Shader.Find("PryingEyes/PistaDash");
                    m = dashShader != null && dashShader.isSupported
                        ? new Material(dashShader) { name = "Pista_Quadro strumenti" }
                        : PistaTex.Lit("Quadro spento", new Color(0.031f, 0.047f, 0.040f), 0.78f);
                    break;
                case "tachface":
                    m = PistaTex.Lit("Quadrante contagiri", Color.white, 0.28f, 0f, Resources.Load<Texture2D>("Moto/TachometerFace"));
                    break;
                case "tachneedle": m = Plain("Lancetta contagiri", new Color(0.58f, 0.030f, 0.013f), 0.58f, 0f); break;
                case "fuelcap": m = PistaTex.Detail(Plain("Tappo serbatoio", new Color(0.49f, 0.50f, 0.52f), 0.67f, 0.85f),
                    "BrushedAlloy", 0.10f, 0.000035f); break;
                case "mirrorglass": m = PistaTex.Plain("Retrovisore", new Color(0.63f, 0.65f, 0.68f), 0.94f, 0.98f); break;
                case "carbon": m = Carbon(false); break;
                case "fender": m = Carbon(true); break;
                case "forkcast": m = PistaTex.Detail(Plain("Piedino fuso", new Color(0.45f, 0.46f, 0.48f), 0.46f, 0.84f), "ForgedAlloy", 0.085f, 0.00010f); break;
                case "shockcoat": m = PistaTex.Detail(Plain("Molla ammortizzatore", new Color(0.67f, 0.35f, 0.015f), 0.50f, 0f), "CeramicCoat", 0.034f, 0.000045f); break;
                case "brakehose": m = PistaTex.Detail(Plain("Tubo freno", new Color(0.028f, 0.029f, 0.031f), 0.40f, 0f), "BrakeBraid", 0.034f, 0.00006f); break;
                case "coolant": m = PistaTex.Detail(Plain("Manicotto radiatore", new Color(0.026f, 0.027f, 0.027f), 0.31f, 0f), "TyreGrain", 0.077f, 0.000045f); break;
                case "tailglass": m = Plain("Lente fanale", new Color(0.20f, 0.008f, 0.014f), 0.68f, 0.08f); break;
                case "caliper": m = PistaTex.Detail(Plain("Pinza", new Color(0.49f, 0.042f, 0.032f), 0.53f, 0.40f), "CastAlloy", 0.08f, 0.00016f); break;
                case "grip": m = Plain("Manopola", new Color(0.02f, 0.02f, 0.022f), 0.20f, 0f); break;
                case "handgrip": m = PistaTex.Detail(Plain("Gomma manopola", new Color(0.028f, 0.028f, 0.030f), 0.28f, 0f), "GripRubber", 0.075f, 0.00027f); break;
                case "fluidwindow": m = Plain("Spia liquido freno", new Color(0.20f, 0.095f, 0.027f), 0.73f, 0.03f); break;
                case "chain": m = PistaTex.Detail(Plain("Catena", new Color(0.29f, 0.28f, 0.25f), 0.53f, 0.85f), "NitridedSteel", 0.09f, 0.00015f); break;
                case "chainpin": m = Plain("Rivetti catena", new Color(0.46f, 0.45f, 0.42f), 0.68f, 0.90f); break;
                case "sprocket": m = PistaTex.Detail(Plain("Acciaio corona e pignone", new Color(0.39f, 0.40f, 0.42f), 0.58f, 0.88f),
                    "BrushedAlloy", 0.18f, 0.00006f); break;
                case "radiator": m = PistaTex.Detail(Plain("Radiatore", new Color(0.076f, 0.079f, 0.084f), 0.34f, 0.76f), "RadiatorAlloy", 0.060f, 0.000025f); break;
                case "rim": m = Plain("Cerchio", new Color(0.62f, 0.63f, 0.66f), 0.42f, 0.85f); break;                       // when the bike gives none of its own
                case "rimlip": m = PistaTex.Detail(Plain("Bordo tornito", new Color(0.47f, 0.48f, 0.50f), 0.54f, 0.91f), "BrushedAlloy", 0.20f, 0.00012f); break;
                case "treaded":
                    m = PistaTex.Detail(Plain("Gomma stampata", new Color(0.051f, 0.049f, 0.05f), 0.25f, 0f), "TyreGrain", 0.20f, 0.00023f);
                    if (m.HasProperty("_Part"))
                    {
                        m.SetFloat("_Part", 35f);
                        var sidewallGrain = Resources.Load<Texture2D>("Moto/SidewallGrain");
                        var sidewallMarks = Resources.Load<Texture2D>("Moto/SidewallMarks");
                        if (sidewallGrain != null) m.SetTexture("_SidewallGrain", sidewallGrain);
                        if (sidewallMarks != null) m.SetTexture("_SidewallMarks", sidewallMarks);
                    }
                    break;
                case "discF": m = Disc("Disco davanti", 0.112f, 0.165f); break;
                case "discR": m = Disc("Disco dietro", 0.082f, 0.130f); break;
                default: m = PistaTex.Lit("Ruolo_" + role, new Color(0.8f, 0.1f, 0.8f), 0.3f); break;          // a role nobody knows: magenta, to be seen
            }
            shared[role] = m;
            return m;
        }

        /// <summary>The material of the game for a role of the file: the livery's own for the paint and the lights, the materials the kit made for the others, then the ones made here.</summary>
        static Material Role(PistaBikeRig rig, string name, System.Func<string, Material> kit)
        {
            string role = name.Replace(" (Instance)", "").Trim();
            switch (role)
            {
                case "paint": return rig.paint;
                case "paint2": return rig.paint2;
                case "lens": return rig.lensMat;
                case "taillight": return rig.tailMat;
                case "race_decal": return rig.plate;
            }
            return kit(role) ?? Shared(role);
        }

        /// <summary>Put the model of this style on the rig (its nodes exist, empty): false, and the rig untouched, when the model is not there. 'kit' gives the materials that the styles share (frame, metal, steel, titan, seat, glass, gold, tyre).</summary>
        public static bool TryAttach(PistaBikeRig rig, int style, System.Func<string, Material> kit)
        {
            var pf = Disabled ? null : Prefab(style);
            if (pf == null) return false;
            // the paint materials read the part of the livery from their own _Part (the model has no vertex tags): the paint is part 0, the accent paint 1, the tyres 9
            // and read the occlusion baked in the vertices (_AO = 1): the paint of the bike, its accent paint and the tyres; the plain materials of the kit are switched on by PistaBikeMesh.Build, the ones below by Plain
            rig.paint.SetFloat("_Part", 0f);
            rig.paint2.SetFloat("_Part", 1f);
            rig.paint.SetFloat("_AO", 1f);
            rig.paint2.SetFloat("_AO", 1f);
            var tyre = kit("tyre");
            if (tyre != null) { tyre.SetFloat("_Part", 9f); tyre.SetFloat("_AO", 1f); }
            var inst = Object.Instantiate(pf, rig.body);
            inst.name = "Modello";
            inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            var instrumentMount = style == 2 ? rig.steer : rig.body;
            var nodes = new Dictionary<string, Transform> { { "body", rig.body }, { "screen", instrumentMount }, { "needle", instrumentMount }, { "swing", rig.swing }, { "rear", rig.rearPivot }, { "steer", rig.steer }, { "front", rig.frontPivot }, { NumberDecalNode, rig.body } };
            if (rig.forkLower != null) nodes.Add("forklow", rig.forkLower);
            nodes.Add("shock_top", rig.body);
            nodes.Add("shock_rod", rig.body);
            nodes.Add("shock_spring", rig.body);
            nodes.Add("drive_chain", rig.swing);
            nodes.Add("drive_pin", rig.swing);
            Transform shockTop = null, shockRod = null, shockSpring = null;
            MeshRenderer chain = null;
            Transform pinion = null;
            foreach (var mr in new List<MeshRenderer>(inst.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!nodes.TryGetValue(mr.name, out var target)) continue;
                var ms = mr.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string role = ms[i] != null ? ms[i].name : "";
                    if (role == "treaded" && (mr.name == "front" || mr.name == "rear"))
                        rig.BindTyre(mr, i, mr.name == "front");
                    if (role == "brakehose") rig.BindBrakeHose(mr, i);
                    ms[i] = Role(rig, role, kit);
                    if (role == "lcd" && ms[i].HasProperty(PistaBikeRig.DashReading)) rig.BindDash(mr, i);
                }
                mr.sharedMaterials = ms;
                mr.shadowCastingMode = mr.name == NumberDecalNode ? ShadowCastingMode.Off : ShadowCastingMode.On;
                mr.transform.SetParent(target, true);
                if (mr.name == "screen") rig.screenParts.Add(mr);
                if (mr.name == "needle") rig.BindTachometer(mr.transform);
                switch (mr.name)
                {
                    case "shock_top": shockTop = mr.transform; break;
                    case "shock_rod": shockRod = mr.transform; break;
                    case "shock_spring": shockSpring = mr.transform; break;
                    case "drive_chain": chain = mr; break;
                    case "drive_pin": pinion = mr.transform; break;
                }
            }
            if (shockTop != null && shockRod != null && shockSpring != null)
                rig.BindRearShock(shockTop, shockRod, shockSpring);
            if (chain != null && pinion != null)
            {
                LoadChainPath();
                if (chainPath != null) rig.BindChain(chain, pinion, chainPath, chainCounts);
            }
            Object.Destroy(inst);
            return true;
        }
    }
}
