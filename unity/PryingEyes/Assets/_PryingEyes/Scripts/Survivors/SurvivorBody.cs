using System.Collections.Generic;
using Production.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes
{
    /// <summary>Quello che il corpo di un sopravvissuto deve sapere a ogni fotogramma (lo riempie chi lo possiede: RemotePlayer dalla
    /// rete, SeatAvatar dal giocatore del posto).</summary>
    public struct SurvivorInput
    {
        public Vector3 velocity;            // m/s nel mondo
        public float pitch;                 // radianti, positivo = guarda in basso (come PlayerController)
        public float lean;                  // -1 sinistra .. +1 destra
        public bool crouch, sprint, alive, downed, grounded, sliding;
        public int weapon;                  // indice in WeaponDefs.All, -1 = niente in mano
        public float shotAge;               // secondi dall'ultimo sparo
        public float ads;                   // 0..1 in mira
        public bool reloading;
        public float climb;                 // 0..1 mentre si arrampica
        public MantlePose mantle;
        public bool gliding, swimming;
        public float swimPhase, swimEffort, swimSurface, swimTurn, swimSubmersion, swimDivePitch;
        public bool seated;                 // in sella a una moto: bacino sulla sella, piedi sulle pedane, mani sulle manopole (la radice del corpo sta sulla moto, girata come il suo telaio)
        public Vector3 gripLeft, gripRight; // nel mondo: le manopole, a sinistra e a destra di chi guarda avanti (valgono se seated)
        // la sella della moto (valgono se seated; a zero quella di sempre, la moto arrangiata): dove sta il bacino e dove poggiano i piedi (nel sistema della moto, x e' il lato) e quanto si china il busto (gradi)
        public Vector3 seatHips, seatPegs;
        public float seatLean;
        public float haul;                  // 0..1: hauls a rope laid over the right shoulder (the men of the flying island): bent forward, a short heavy step, both hands on the rope before the chest (the body says where it runs: HaulBehind and the rest)

        public static SurvivorInput Idle => new SurvivorInput { alive = true, grounded = true, weapon = -1, shotAge = 99f };
    }

    /// <summary>Strati di luce dei corpi: il bit 2 (come arma e mani: le luci del mondo, 3u, li illuminano) piu' un bit per posto
    /// (4u &lt;&lt; posto). La torcia del posto N non include il suo bit: non brucia la propria arma e le proprie mani da pochi
    /// centimetri, ma illumina i corpi degli altri posti.</summary>
    public static class SurvivorLight
    {
        public const int Slots = 4;
        public static uint BodyMask(int slot) => 2u | (4u << Mathf.Clamp(slot, 0, Slots - 1));
        public static uint TorchMask(int slot)
        {
            uint m = 1u;
            for (int s = 0; s < Slots; s++) if (s != slot) m |= 4u << s;
            return m;
        }
        /// <summary>La luce di riempimento della terza persona: solo il bit del posto, cioe' solo quel corpo (non il mondo, non le mani della prima persona).</summary>
        public static uint FillMask(int slot) => 4u << Mathf.Clamp(slot, 0, Slots - 1);
    }

    /// <summary>Il corpo di un sopravvissuto (modelli/personaggi, Resources/Survivors/&lt;id&gt;): scheletro animato interamente da
    /// codice. Le pose si calcolano come rotazioni rispetto alla posa di riposo nel riferimento della radice, quindi non dipendono dagli
    /// assi delle ossa dell'FBX. Gambe e braccia sono a due ossa (IK analitica con polo), il passo e' un ciclo procedurale con i piedi
    /// sul terreno, il busto segue la mira e l'arma (lo stesso prefab dell'arma in prima persona) sta in mano con la presa modellata
    /// per quell'arma (GripPoses: la stessa che usa la mano in prima persona). Chi lo possiede mette la radice (ai piedi, girata come
    /// il corpo) e riempie 'input'; il resto lo fa LateUpdate (o Step, per le prove).</summary>
    [DefaultExecutionOrder(1000)]
    public sealed partial class SurvivorBody : MonoBehaviour
    {
        public static readonly string[] Ids = { "custode", "dottoressa", "reporter", "cacciatrice" };
        public static string IdOf(int slot) => Ids[((slot % Ids.Length) + Ids.Length) % Ids.Length];

        public SurvivorInput input = SurvivorInput.Idle;
        public bool autoStep = true;
        public float debugPhase = -1f;       // prove: blocca il ciclo del passo

        public int Slot { get; private set; }
        public string Id { get; private set; }
        public Transform Hips => hips;
        public Transform Head => head;
        public Transform RightHand => handR;
        public Transform LeftHand => handL;
        public Transform Model => model;
        /// <summary>Un punto fisso tra gli occhi (figlio della testa): dove guarda e da dove vede.</summary>
        public Transform Eye => eyeT;
        public Transform Muzzle => weaponRig != null && weaponRig.muzzle != null ? weaponRig.muzzle : handR;
        public Transform WeaponRoot => weaponGo != null ? weaponGo.transform : null;
        public bool HasWeapon => weaponGo != null;
        public Vector3 EyeWorld => head != null ? head.TransformPoint(eyeLocal) : transform.position + Vector3.up * 1.6f;
        /// <summary>Per le prove: quanto la posa in sella e' completa (0 a piedi, 1 seduto) e di quanto le due mani (somma) mancano le manopole, in metri: l'IK non arriva se il braccio e' troppo corto.</summary>
        public float SeatAmount => seatAmt;
        public float RideHandsOff { get; private set; }

        Transform model, hips, spine, chest, uchest, neck, head, eyeT;
        Transform thighL, shinL, footL, thighR, shinR, footR;
        float swimAmount;
        Transform uarmL, larmL, handL, uarmR, larmR, handR;
        readonly Transform[] fingL = new Transform[15], fingR = new Transform[15];      // pollice, indice, medio, anulare, mignolo x 3 falangi
        Vector3[] fingDirL, fingDirR;        // direzione di ogni falange a riposo, nel riferimento locale dell'osso
        struct Rest { public Vector3 lpos; public Quaternion lrot; public Quaternion rs; public Vector3 prs; }
        readonly Dictionary<Transform, Rest> rest = new Dictionary<Transform, Rest>();
        Transform[] bones;
        Vector3 modelRestPos; Quaternion modelRestRot;
        Vector3 eyeLocal;
        float legL1, legL2, armL1, armL2;
        float xLeft = -1f;                   // la x (nella radice) del lato sinistro: -1 se la sinistra sta a -x
        Quaternion frameRsL, frameRsR;       // sistema della mano a riposo (dita avanti, dorso su), nella radice
        Vector3 curlAxisL, curlAxisR;        // asse attorno a cui le dita si chiudono (radice)

        // stato liscio
        Vector3 velLocal;
        float phase, gait, crouchAmt, sprintAmt, adsAmt, leanAmt, airAmt, fallAmt, slideAmt, landing, fallSpeed, pitchSmooth, reloadT;
        float lieAmt, downAmt;               // 0..1: disteso (morto), seduto a terra (ferito)
        float seatAmt;                       // 0..1: in sella a una moto
        float glideAmt;
        float haulAmt;                       // 0..1: hauls the rope
        /// <summary>While hauling (<see cref="SurvivorInput.haul"/>): where the rope runs, in the world, as of the last pose: behind the shoulder, over it, in the high hand and in the low one.</summary>
        public Vector3 HaulBehind { get; private set; }
        public Vector3 HaulOver { get; private set; }
        public Vector3 HaulHigh { get; private set; }
        public Vector3 HaulLow { get; private set; }
        public bool Hauling => haulAmt > 0.5f;
        /// <summary>For whoever moves many bodies together: the point of the stride this one starts from (0..1), so that they do not all march on the same foot.</summary>
        public void Stagger(float share) => phase = Frac(share);
        readonly WingsuitFabric[] wings = new WingsuitFabric[2];
        // in sella (sistema della radice = quello della moto: avanti +z, la sella a 0,885 m e z -0,28, le pedane a x 0,20, y 0,36): il bacino sopra la sella, il busto molto in avanti (le manopole
        // stanno a 0,45 m davanti: con meno busto il braccio non ci arriva), le caviglie sulle pedane
        static readonly Vector3 SeatHips = new Vector3(0f, 1.06f, -0.24f);
        const float SeatLean = 52f, PegX = 0.20f, PegY = 0.45f, PegZ = -0.15f;
        readonly float[] footY = new float[2];
        readonly Vector3[] footN = { Vector3.up, Vector3.up };
        readonly Vector3[] legTarget = new Vector3[2];
        readonly float[] legOff = new float[2], legLift = new float[2];
        readonly Vector3[] footContact = new Vector3[2];
        readonly bool[] planted = new bool[2];

        // arma
        GameObject weaponGo;
        WeaponRig weaponRig;
        WeaponDef weaponDef;
        int weaponIndex = -2;
        Grips grips = Grips.None;

        sealed class Grips
        {
            public static readonly Grips None = new Grips();
            public bool hasR, hasL;
            public Vector3 wristR = new Vector3(0f, -0.04f, -0.02f), wristL = new Vector3(0f, -0.03f, 0.28f);   // nel riferimento dell'arma
            public Quaternion frameR = Quaternion.identity, frameL = Quaternion.identity;
            public Vector3[][] fingR, fingL;        // indice, medio, anulare, mignolo: nocca, PIP, DIP, punta
            public Vector3[] thumbR, thumbL;
            public Vector3[] triggerR;              // PIP, DIP e punta dell'indice destro sul grilletto
        }
        static readonly Dictionary<string, Grips> gripCache = new Dictionary<string, Grips>();
        static readonly float[] TipCurl = { 0f, 22f, 24f, 26f, 26f };   // piegatura dell'ultima falange (genera_personaggi: body.HAND_CURL)

        // ------------------------------------------------------------------ creazione
        /// <summary>Un corpo sotto 'parent' (coordinate locali azzerate), sullo strato 'layer'. Nullo se il prefab manca (build senza i modelli).</summary>
        public static SurvivorBody Create(Transform parent, int slot, int layer, string look = null)
        {
            // 'look': l'aspetto del personaggio (Characters.CharacterLooks); senza, o se non esiste, quello dello slot
            string id = !string.IsNullOrEmpty(look) && System.Array.IndexOf(Ids, look) >= 0 ? look : IdOf(slot);
            var prefab = Resources.Load<GameObject>("Survivors/" + id);
            if (prefab == null) { id = Ids[0]; prefab = Resources.Load<GameObject>("Survivors/" + id); }
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = "Sopravvissuto " + id;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return Finish(go, slot, id, layer, SurvivorLight.BodyMask(slot));
        }

        /// <summary>The body of a human enemy (Resources/Gunmen/&lt;id&gt;, 'predone' or 'soldato'), under 'parent' on 'layer': the survivors' skeleton and
        /// animation, lit like the rest of the world (so that the players' torches fall on it). Null if the model is missing.</summary>
        public static SurvivorBody CreateGunman(Transform parent, string id, int layer)
        {
            var prefab = Resources.Load<GameObject>("Gunmen/" + id);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = "Gunman " + id;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return Finish(go, 0, id, layer, 1u);
        }

        static SurvivorBody Finish(GameObject go, int slot, string id, int layer, uint light)
        {
            var b = go.AddComponent<SurvivorBody>();
            b.Slot = slot; b.Id = id; b.lightMask = light;
            if (!b.Setup())
            {
                if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
                return null;
            }
            b.Retag(layer);
            return b;
        }

        uint lightMask;
        /// <summary>The weapon in hand: lets go of it (it becomes a loose object under 'to', or is returned as it stands), or null.</summary>
        public GameObject DropWeapon(Transform to)
        {
            var w = weaponGo;
            if (w == null) return null;
            w.transform.SetParent(to, true);
            weaponGo = null; weaponRig = null; weaponDef = null; grips = Grips.None;
            return w;
        }

        bool Setup()
        {
            foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false;
            model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            modelRestPos = model.localPosition; modelRestRot = model.localRotation;
            var map = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) map[t.name] = t;
            Transform B(string n) { map.TryGetValue(n, out var t); return t; }
            hips = B("Hips"); spine = B("Spine"); chest = B("Chest"); uchest = B("UpperChest"); neck = B("Neck"); head = B("Head");
            thighL = B("Thigh_L"); shinL = B("Shin_L"); footL = B("Foot_L"); thighR = B("Thigh_R"); shinR = B("Shin_R"); footR = B("Foot_R");
            uarmL = B("UpperArm_L"); larmL = B("LowerArm_L"); handL = B("Hand_L"); uarmR = B("UpperArm_R"); larmR = B("LowerArm_R"); handR = B("Hand_R");
            if (hips == null || head == null || thighL == null || thighR == null || handL == null || handR == null || uarmL == null || uarmR == null)
            {
                Debug.LogWarning("[Survivor] scheletro incompleto");
                return false;
            }
            string[] fn = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            for (int f = 0; f < 5; f++)
                for (int i = 0; i < 3; i++)
                {
                    fingL[f * 3 + i] = B($"{fn[f]}{i + 1}_L");
                    fingR[f * 3 + i] = B($"{fn[f]}{i + 1}_R");
                }
            foreach (var t in fingL) if (t == null) { Debug.LogWarning("[Survivor] dita incomplete"); return false; }
            foreach (var t in fingR) if (t == null) { Debug.LogWarning("[Survivor] dita incomplete"); return false; }
            bones = hips.GetComponentsInChildren<Transform>(true);
            foreach (var t in bones)
                rest[t] = new Rest { lpos = t.localPosition, lrot = t.localRotation, rs = Quaternion.Inverse(transform.rotation) * t.rotation, prs = transform.InverseTransformPoint(t.position) };
            xLeft = Mathf.Sign(rest[uarmL].prs.x);
            legL1 = (rest[shinL].prs - rest[thighL].prs).magnitude; legL2 = (rest[footL].prs - rest[shinL].prs).magnitude;
            armL1 = (rest[larmL].prs - rest[uarmL].prs).magnitude; armL2 = (rest[handL].prs - rest[larmL].prs).magnitude;
            frameRsL = HandFrame(handL, fingL, out curlAxisL, out var palmL);
            frameRsR = HandFrame(handR, fingR, out curlAxisR, out var palmR);
            fingDirL = FingerDirs(fingL, curlAxisL, palmL);
            fingDirR = FingerDirs(fingR, curlAxisR, palmR);
            // l'occhio: dove le due sfere degli occhi stanno nella testa
            eyeLocal = head.InverseTransformPoint(head.position + transform.up * 0.10f + transform.forward * 0.09f);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("eyes")) { eyeLocal = head.InverseTransformPoint(r.bounds.center); break; }
            eyeT = new GameObject("Occhi").transform;          // creato dopo 'bones': ResetPose non lo tocca
            eyeT.SetParent(head, false);
            eyeT.localPosition = eyeLocal;
            return true;
        }

        /// <summary>Sistema della mano a riposo nella radice (dita avanti, dorso su), l'asse che chiude le dita e la direzione del palmo.</summary>
        Quaternion HandFrame(Transform hand, Transform[] fing, out Vector3 curlAxis, out Vector3 palm)
        {
            Vector3 w = rest[hand].prs;
            Vector3 f = (rest[fing[6]].prs - w).normalized;                  // verso la nocca del medio
            Vector3 v = rest[fing[5]].prs - rest[fing[3]].prs;               // indice, dalla nocca alla seconda articolazione: verso il palmo (a riposo le dita sono mezze chiuse)
            Vector3 c = Vector3.ProjectOnPlane(v, f);
            if (c.sqrMagnitude < 1e-8f) c = Vector3.ProjectOnPlane(-Vector3.up, f);
            c.Normalize();
            curlAxis = Vector3.Cross(f, c).normalized;
            // il verso: ruotando f di un angolo positivo attorno all'asse deve avvicinarsi al palmo
            if (Vector3.Dot(Quaternion.AngleAxis(20f, curlAxis) * f, c) < Vector3.Dot(f, c)) curlAxis = -curlAxis;
            palm = c;
            return Quaternion.LookRotation(f, -c);
        }

        /// <summary>La direzione di ogni falange a riposo, nel riferimento locale del suo osso (l'ultima non ha figlio: continua la
        /// precedente piegata come nel modello).</summary>
        Vector3[] FingerDirs(Transform[] fing, Vector3 curlAxis, Vector3 palm)
        {
            var d = new Vector3[15];
            for (int f = 0; f < 5; f++)
                for (int i = 0; i < 3; i++)
                {
                    var b = fing[f * 3 + i];
                    Vector3 dir;
                    if (i < 2) dir = (rest[fing[f * 3 + i + 1]].prs - rest[b].prs).normalized;
                    else
                    {
                        Vector3 prev = (rest[b].prs - rest[fing[f * 3 + i - 1]].prs).normalized;
                        dir = f == 0 ? Vector3.Slerp(prev, palm, 0.28f).normalized : (Quaternion.AngleAxis(TipCurl[f], curlAxis) * prev).normalized;
                    }
                    d[f * 3 + i] = Quaternion.Inverse(rest[b].rs) * dir;
                }
            return d;
        }

        /// <summary>Strato e luci: il corpo sullo strato indicato, illuminato come arma e mani piu' il bit del suo posto.</summary>
        public void Retag(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = lightMask;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        // ------------------------------------------------------------------ arma
        void SetWeapon(int idx)
        {
            if (idx == weaponIndex) return;
            weaponIndex = idx;
            if (weaponGo != null) { if (Application.isPlaying) Destroy(weaponGo); else DestroyImmediate(weaponGo); }
            weaponGo = null; weaponRig = null; weaponDef = null; grips = Grips.None;
            if (idx < 0 || idx >= WeaponDefs.All.Length) return;
            weaponDef = WeaponDefs.All[idx];
            var prefab = Resources.Load<GameObject>("Armi/" + weaponDef.id);
            if (prefab == null) return;
            weaponGo = new GameObject("Arma " + weaponDef.id);
            weaponGo.transform.SetParent(transform, false);
            var m = Instantiate(prefab, weaponGo.transform);
            m.name = "Modello";
            m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            weaponRig = m.GetComponent<WeaponRig>();
            if (weaponRig != null) weaponRig.Setup();
            grips = GripsFor(weaponDef.id, weaponGo.transform);
            int layer = gameObject.layer;
            foreach (var t in weaponGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in weaponGo.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = lightMask;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        /// <summary>Le prese della mano destra e della sinistra nel riferimento dell'arma: polso, sistema del palmo e articolazioni delle
        /// dita (presa_destra.json / presa_sinistra.json, le stesse della prima persona), lette sul prefab delle mani una volta per arma.</summary>
        static Grips GripsFor(string id, Transform holder)
        {
            if (gripCache.TryGetValue(id, out var g)) return g;
            g = new Grips();
            var hp = Resources.Load<GameObject>("ManiArmi/" + id);
            if (hp != null)
            {
                var inst = Instantiate(hp, holder);
                inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                Transform md = null, ms = null;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) { if (t.name == "mano_d") md = t; else if (t.name == "mano_s") ms = t; }
                Vector3[] noTrigger = null;
                if (md != null) g.hasR = ReadSide(id, md, true, holder, ref g.wristR, ref g.frameR, ref g.fingR, ref g.thumbR, ref g.triggerR);
                if (ms != null) g.hasL = ReadSide(id, ms, false, holder, ref g.wristL, ref g.frameL, ref g.fingL, ref g.thumbL, ref noTrigger);
                if (Application.isPlaying) Destroy(inst); else DestroyImmediate(inst);
            }
            gripCache[id] = g;
            return g;
        }

        static bool ReadSide(string id, Transform mano, bool right, Transform holder, ref Vector3 wrist, ref Quaternion frame,
                             ref Vector3[][] fing, ref Vector3[] thumb, ref Vector3[] trig)
        {
            wrist = holder.InverseTransformPoint(mano.position);
            if (!GripPoses.TryGet(id, mano, right, out var gr)) return true;      // solo il punto: la presa generica
            Vector3 P(Vector3 v) => holder.InverseTransformPoint(mano.TransformPoint(v));
            wrist = P(gr.wrist);
            frame = HandRig.PalmFrame(wrist, P(gr.fingers[1][0]), P(gr.dorsal) - P(gr.palm));
            fing = new Vector3[4][];
            for (int f = 0; f < 4; f++)
            {
                fing[f] = new Vector3[4];
                for (int i = 0; i < 4; i++) fing[f][i] = P(gr.fingers[f][i]);
            }
            thumb = new Vector3[4];
            for (int i = 0; i < 4; i++) thumb[i] = P(gr.thumb[i]);
            if (gr.trigger != null) trig = new[] { P(gr.trigger[0]), P(gr.trigger[1]), P(gr.trigger[2]) };
            return true;
        }

        // ------------------------------------------------------------------ fotogramma
        void LateUpdate() { if (autoStep) Step(Time.deltaTime); }

        static float K(float rate, float dt) => dt > 0f ? 1f - Mathf.Exp(-rate * dt) : 1f;
        static float Frac(float x) => x - Mathf.Floor(x);
        Vector3 Right => transform.right;
        Vector3 Out(bool left) => transform.right * (left ? xLeft : -xLeft);       // verso l'esterno del corpo, dal lato dato
        float Inward(bool left) => left ? -xLeft : xLeft;                           // segno della rotazione attorno all'avanti che porta il braccio verso il corpo

        void ResetPose()
        {
            foreach (var t in bones) { var r = rest[t]; t.localPosition = r.lpos; t.localRotation = r.lrot; }
        }

        void Bend(Transform b, float deg, Vector3 axis)
        {
            if (b != null && Mathf.Abs(deg) > 0.001f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }

        public void Step(float dt)
        {
            if (hips == null) return;
            var inp = input;
            SetWeapon(inp.alive && !inp.downed && !inp.gliding && !inp.swimming && !inp.mantle.active &&
                (!inp.seated || inp.shotAge < 1.4f) ? inp.weapon : -1);
            Vector3 vLoc = Quaternion.Inverse(transform.rotation) * new Vector3(inp.velocity.x, 0f, inp.velocity.z);
            velLocal = Vector3.Lerp(velLocal, vLoc, K(14f, dt));
            float spd = velLocal.magnitude;
            crouchAmt = Mathf.Lerp(crouchAmt, inp.crouch ? 1f : 0f, K(9f, dt));
            sprintAmt = Mathf.Lerp(sprintAmt, inp.sprint && spd > 2.2f ? 1f : 0f, K(8f, dt));
            adsAmt = Mathf.Lerp(adsAmt, Mathf.Clamp01(inp.ads), K(12f, dt));
            leanAmt = Mathf.Lerp(leanAmt, Mathf.Clamp(inp.lean, -1f, 1f), K(9f, dt));
            airAmt = Mathf.Lerp(airAmt, inp.grounded ? 0f : 1f, K(10f, dt));
            fallAmt = Mathf.Lerp(fallAmt, Mathf.InverseLerp(0.8f, -3f, inp.velocity.y), K(12f, dt));
            BlendTraversal(inp, spd, dt);
            landing *= 1f - K(12f, dt);
            if (inp.grounded && fallSpeed > 2.5f)
                landing = Mathf.Max(landing, Mathf.InverseLerp(2.5f, 11f, fallSpeed));
            fallSpeed = inp.grounded ? 0f : Mathf.Max(0f, -inp.velocity.y);
            lieAmt = Mathf.Lerp(lieAmt, !inp.alive ? 1f : 0f, K(7f, dt));
            downAmt = Mathf.Lerp(downAmt, inp.alive && inp.downed ? 1f : 0f, K(7f, dt));
            seatAmt = Mathf.Lerp(seatAmt, inp.seated && inp.alive && !inp.downed ? 1f : 0f, K(12f, dt));
            glideAmt = Mathf.MoveTowards(glideAmt, inp.gliding && inp.alive && !inp.downed ? 1f : 0f, dt * 5f);
            haulAmt = Mathf.Lerp(haulAmt, inp.alive && !inp.downed && !inp.seated ? Mathf.Clamp01(inp.haul) : 0f, K(5f, dt));
            swimAmount = Mathf.MoveTowards(swimAmount, inp.swimming && inp.alive ? 1f : 0f, dt * 5f);
            pitchSmooth = Mathf.Lerp(pitchSmooth, inp.pitch * (1f - 0.75f * swimAmount), K(18f, dt));
            bool walking = inp.grounded && inp.alive && !inp.downed && !inp.seated && !inp.sliding &&
                !inp.swimming && !inp.mantle.active && inp.climb <= 0f;
            float gaitGoal = walking ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.7f, spd)) : 0f;
            gait = Mathf.Lerp(gait, gaitGoal, K(10f, dt));
            float stepLen = (0.60f + 0.16f * Mathf.Min(spd, 6f)) * Mathf.Lerp(1f, 0.62f, crouchAmt) * Mathf.Lerp(1f, 0.84f, haulAmt);
            if (walking && spd > 0.15f) phase = Frac(phase + dt * spd / (2f * stepLen));
            if (debugPhase >= 0f) phase = debugPhase;
            ResetPose();
            // morto: il corpo cade all'indietro intero (rotazione del modello attorno ai piedi)
            if (model != transform)
            {
                model.localRotation = Quaternion.Euler(-88f * lieAmt, 0f, 0f) * modelRestRot;
                model.localPosition = modelRestPos + new Vector3(0f, 0.12f * lieAmt, 0f);
            }
            if (lieAmt > 0.02f) { wings[0]?.Hide(); wings[1]?.Hide(); return; }
            PoseTorso(inp);
            if (inp.mantle.active) FitMantleReach(inp.mantle);
            if (!inp.swimming && glideAmt > 0.02f && uarmL != null && uarmR != null && handL != null && handR != null)
            {
                PoseWingsuit();
                return;
            }
            wings[0]?.Hide();
            wings[1]?.Hide();
            if (swimAmount > 0.02f && !inp.seated)
            {
                PoseSwim(inp);
                return;
            }
            PoseLegs(inp, spd, stepLen, dt, walking);
            PoseArms(inp, dt);
        }

        void PoseSwim(SurvivorInput inp)
        {
            float effort = inp.swimEffort;
            float submerged = inp.swimSubmersion;
            float cycle = inp.swimPhase * 2f * Mathf.PI;
            Vector3 forward = transform.forward;
            float tilt = Mathf.Lerp(Mathf.Lerp(21f, 81f, effort), Mathf.Lerp(65f, 83f, effort) + inp.swimDivePitch, submerged);
            float roll = (Mathf.Sin(cycle - 0.6f) * 14f * effort * (1f - submerged * 0.74f) - inp.swimTurn * 14f) * swimAmount;
            Vector3 afloat = transform.position;
            afloat.y = Mathf.Lerp(inp.swimSurface + Mathf.Lerp(-0.40f, -0.065f, effort),
                transform.position.y + 0.67f, submerged) + 0.022f * Mathf.Cos(cycle * 2f);
            hips.position = Vector3.Lerp(hips.position, afloat, swimAmount);
            Bend(hips, tilt * swimAmount, Right);
            Bend(hips, roll * 0.42f, forward);
            Bend(chest, roll * 0.70f, forward);
            Bend(neck, -Mathf.Lerp(tilt, tilt - inp.swimDivePitch * 0.9f, submerged) * 0.19f * swimAmount, Right);
            Bend(head, -Mathf.Lerp(tilt, tilt - inp.swimDivePitch * 0.9f, submerged) * 0.67f * swimAmount, Right);
            Bend(head, -roll * 0.66f, forward);
            Bend(head, Mathf.Sin(cycle - 0.8f) * 12f * effort * swimAmount, Vector3.up);

            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float armPhase = SwimStroke.ArmPhase(inp.swimPhase, i);
                float treadCycle = cycle + i * Mathf.PI, kickCycle = cycle * 3f + i * Mathf.PI;
                float kick = Mathf.Lerp(Mathf.Sin(treadCycle), Mathf.Sin(kickCycle), effort);
                Bend(left ? thighL : thighR, kick * Mathf.Lerp(10f, 11f, effort) * swimAmount, Right);
                float kneeWave = Mathf.Lerp(Mathf.Sin(treadCycle - 0.75f), Mathf.Sin(kickCycle - 0.75f), effort);
                Bend(left ? shinL : shinR, (Mathf.Lerp(22f, 6f, effort) + 14f * Mathf.Max(0f, kneeWave)) * swimAmount, Right);
                Bend(left ? footL : footR, (20f + Mathf.Sin(kickCycle - 1.4f) * 10f) * effort * swimAmount, Right);

                var upper = left ? uarmL : uarmR;
                var lower = left ? larmL : larmR;
                var hand = left ? handL : handR;
                if (upper == null || lower == null || hand == null) continue;
                Vector3 outward = Out(left);
                // The same numbers as the first-person hands: sculling, the crawl at the surface, the breaststroke under it (SwimStroke).
                SwimArm top = SwimArm.Lerp(SwimStroke.Tread(armPhase), SwimStroke.Crawl(armPhase), SwimStroke.Stroking(effort));
                SwimArm deep = SwimStroke.Pull(inp.swimPhase);
                Quaternion tipped = Quaternion.AngleAxis(inp.swimDivePitch, Right);
                Vector3 diveForward = tipped * forward, diveUp = tipped * Vector3.up;
                Vector3 target = Vector3.Lerp(upper.position + outward * top.Wrist.Out + forward * top.Wrist.Forward,
                    upper.position + outward * deep.Wrist.Out + diveForward * deep.Wrist.Forward + diveUp * deep.Wrist.Up, submerged);
                target.y = Mathf.Lerp(inp.swimSurface + top.Wrist.Up, target.y, submerged);
                Vector3 elbow = Vector3.Lerp(outward * top.Elbow.Out + Vector3.up * top.Elbow.Up + forward * top.Elbow.Forward,
                    outward * deep.Elbow.Out + diveUp * deep.Elbow.Up + diveForward * deep.Elbow.Forward, submerged);
                SolveLimb(upper, lower, hand, Vector3.Lerp(hand.position, target, swimAmount), elbow, armL1, armL2);
                Vector3 normal = Vector3.Lerp(outward * top.Palm.Out + Vector3.up * top.Palm.Up + forward * top.Palm.Forward,
                    outward * deep.Palm.Out + diveUp * deep.Palm.Up + diveForward * deep.Palm.Forward, submerged).normalized;
                AimHand(hand, ParkourHands.SwimHand((hand.position - lower.position).normalized, normal,
                    Mathf.Lerp(0.10f, 0.35f, top.Air * (1f - submerged))), left ? frameRsL : frameRsR);
                AimFingers(left ? fingL : fingR, left ? fingDirL : fingDirR, hand, left ? curlAxisL : curlAxisR,
                    null, null, null, null, Mathf.Lerp(0.2f, 0.7f, top.Air * (1f - submerged)));
            }
        }

        void PoseWingsuit()
        {
            float lean = Mathf.Lerp(64f, 85f, Mathf.InverseLerp(-0.25f, 0.7f, pitchSmooth)) * glideAmt;
            if (model != transform)
            {
                Vector3 pivot = hips.position;
                Bend(model, lean, Right);
                model.position += pivot - hips.position;
            }
            else Bend(hips, lean, Right);
            Bend(head, -36f * glideAmt, Right);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var upper = left ? uarmL : uarmR;
                var fore = left ? larmL : larmR;
                var hand = left ? handL : handR;
                Vector3 outward = Out(left);
                Vector3 extended = upper.position + outward * 0.49f + transform.forward * 0.13f - Vector3.up * 0.09f;
                SolveLimb(upper, fore, hand, Vector3.Lerp(hand.position, extended, glideAmt), -transform.forward - Vector3.up * 0.25f, armL1, armL2);
                AimHand(hand, Quaternion.LookRotation(outward + transform.forward * 0.24f, Vector3.up), left ? frameRsL : frameRsR);
                wings[i] ??= WingsuitFabric.Build(transform, gameObject.layer, SurvivorLight.BodyMask(Slot), true);
                wings[i].Pose(upper.position, hand.position, hips.position + outward * 0.11f, Vector3.up, i * 1.4f);
            }
        }

        // ------------------------------------------------------------------ busto, testa
        void PoseTorso(SurvivorInput inp)
        {
            float cyc = phase * 2f * Mathf.PI;
            float pitch = Mathf.Clamp(pitchSmooth * Mathf.Rad2Deg, -75f, 70f);
            float strideBob = -Mathf.Cos(2f * cyc) * Mathf.Lerp(0.012f, 0.025f, sprintAmt) * gait;
            float movingLean = 10f * sprintAmt + 14f * crouchAmt + 2f * gait + 9f * landing;
            float fwdLean = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(movingLean, -34f, slideAmt), -34f, downAmt), inp.seatLean > 0f ? inp.seatLean : SeatLean, seatAmt);
            fwdLean = Mathf.Lerp(fwdLean, inp.mantle.vault ? 59f : 45f, tuckAmt) + 11f * mantleRecovery;
            // a hauler throws his weight on the rope, with a tug at every step
            float heave = Mathf.Sin(2f * cyc + 0.9f) * gait;
            fwdLean = Mathf.Lerp(fwdLean, Mathf.Lerp(23f, 33f, gait) + 5f * heave, haulAmt);
            float drop = 0.024f + 0.40f * crouchAmt + 0.06f * airAmt + 0.12f * landing + 0.26f * slideAmt
                + 0.32f * tuckAmt + 0.12f * mantleRecovery + haulAmt * (0.05f + 0.018f * heave);
            Vector3 slideDrift = -velLocal.normalized * (0.09f * slideAmt);
            Vector3 stand = rest[hips].prs + slideDrift +
                new Vector3(Mathf.Sin(cyc) * 0.020f * gait, strideBob - drop, -0.09f * crouchAmt * (1f - slideAmt) + 0.19f * tuckAmt + 0.08f * haulAmt);
            Vector3 sit = new Vector3(0f, 0.15f, -0.20f);
            hips.position = transform.TransformPoint(Vector3.Lerp(Vector3.Lerp(stand, sit, downAmt), inp.seatHips.y > 0f ? inp.seatHips : SeatHips, seatAmt));
            Vector3 r = Right, fw = transform.forward;
            Bend(hips, Mathf.Sin(cyc) * 5f * gait, Vector3.up);
            Bend(hips, Mathf.Cos(cyc) * 2.5f * gait, fw);
            float twist = -Mathf.Sin(cyc) * 6f * gait;
            float breath = Mathf.Sin(Time.time * 1.7f + Slot) * 0.6f;
            Bend(spine, fwdLean * 0.4f + pitch * 0.18f, r);
            Bend(spine, twist * 0.5f, Vector3.up);
            Bend(spine, -leanAmt * 6f - Mathf.Clamp(velLocal.x * 1.2f, -5f, 5f) * gait, fw);
            Bend(chest, fwdLean * 0.3f + pitch * 0.28f + breath, r);
            Bend(chest, twist * 0.5f, Vector3.up);
            Bend(chest, -leanAmt * 5f - Mathf.Clamp(velLocal.x * 3f, -12f, 12f) * slideAmt, fw);
            Bend(uchest, fwdLean * 0.3f + pitch * 0.24f + breath * 0.5f, r);
            Bend(uchest, -leanAmt * 3f, fw);
            // la testa guarda dove guarda il giocatore: compensa il busto
            Bend(neck, pitch * 0.12f - fwdLean * 0.55f, r);
            Bend(head, pitch * 0.18f - fwdLean * 0.45f + 15f * haulAmt, r);          // a hauler looks at the ground ahead of him
            Bend(head, leanAmt * 3f, fw);
        }

        // ------------------------------------------------------------------ gambe
        void PoseLegs(SurvivorInput inp, float spd, float stepLen, float dt, bool walking)
        {
            Vector3 md = spd > 0.05f ? velLocal / spd : Vector3.forward;
            float stance = Mathf.Lerp(Mathf.Lerp(0.6f, 0.46f, sprintAmt), 0.69f, haulAmt);                  // frazione del ciclo con il piede a terra
            // During stance the foot travels backwards at the body's speed.
            float amp = stepLen * stance * gait;
            float L = (legL1 + legL2) * 0.985f;                                  // la gamba non si distende mai del tutto
            float lowerBy = 0f;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                float ph = Frac(phase + (left ? 0f : 0.5f));
                float off, lifted = 0f;
                if (ph < stance) off = Mathf.Lerp(1f, -1f, ph / stance);          // a terra: il piede scorre indietro rispetto al corpo
                else
                {
                    float t = (ph - stance) / (1f - stance);
                    off = Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, t));
                    lifted = Mathf.Sin(t * Mathf.PI);
                }
                Transform th = left ? thighL : thighR, ft = left ? footL : footR;
                Vector3 target = rest[ft].prs + md * (off * amp);
                target.y += lifted * Mathf.Lerp(0.085f, 0.18f, sprintAmt) * gait * (1f - 0.35f * haulAmt);
                // standing with the rope in his hands: one foot ahead and one behind, braced
                target.z += haulAmt * (1f - gait) * (left ? 0.20f : -0.27f);
                Vector3 air = rest[ft].prs + new Vector3(Mathf.Sign(rest[ft].prs.x) * 0.07f * fallAmt,
                    Mathf.Lerp(left ? 0.16f : 0.26f, 0.12f, fallAmt), Mathf.Lerp(left ? 0.22f : -0.21f, 0.12f, fallAmt));
                target = Vector3.Lerp(target, air, airAmt);
                target = TraversalFoot(inp, target, left, md);
                PlantFoot(ref target, side, ph, stance, walking && spd > 0.2f);
                // seduto: gambe distese in avanti sul pavimento, un po' aperte
                Vector3 sit = new Vector3(rest[ft].prs.x * 1.25f, 0.09f, 0.52f + (left ? 0f : 0.07f));
                target = Vector3.Lerp(target, sit, downAmt);
                // in sella: la caviglia sulla pedana della moto (nel riferimento della radice, che sta sulla moto)
                Vector3 peg = inp.seatPegs.y > 0f ? inp.seatPegs : new Vector3(PegX, PegY, PegZ);
                target = Vector3.Lerp(target, new Vector3(Mathf.Sign(rest[ft].prs.x) * peg.x, peg.y, peg.z), seatAmt);
                // terreno sotto il piede: scale e dislivelli
                float gy = 0f; Vector3 n = Vector3.up;
                if (inp.grounded && !inp.mantle.active && seatAmt < 0.5f && Physics.Raycast(transform.TransformPoint(target) + Vector3.up * 0.6f, Vector3.down, out var hit, 1.2f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore))
                {
                    gy = Mathf.Clamp(hit.point.y - transform.position.y, -0.5f, 0.45f);
                    n = hit.normal;
                }
                if (seatAmt > 0.5f) n = transform.up;          // in sella il piede segue la moto, non il terreno
                footY[side] = Mathf.Lerp(footY[side], gy, K(22f, dt));
                footN[side] = Vector3.Slerp(footN[side], n, K(14f, dt));
                target.y += footY[side];
                legTarget[side] = target; legOff[side] = off; legLift[side] = lifted;
                // quanto puo' stare alto il bacino perche' questa gamba arrivi a terra
                Vector3 tw = transform.TransformPoint(target), thW = th.position;
                float dh = new Vector2(tw.x - thW.x, tw.z - thW.z).magnitude;
                float maxY = tw.y + Mathf.Sqrt(Mathf.Max(0f, L * L - dh * dh));
                lowerBy = Mathf.Max(lowerBy, thW.y - maxY);
            }
            if (lowerBy > 0f && seatAmt < 0.5f) hips.position -= Vector3.up * lowerBy;
            SolveLeg(thighL, shinL, footL, 0, true);
            SolveLeg(thighR, shinR, footR, 1, false);
        }

        void PlantFoot(ref Vector3 target, int side, float ph, float stance, bool walking)
        {
            if (!walking || ph >= stance)
            {
                planted[side] = false;
                return;
            }

            Vector3 proposed = transform.TransformPoint(target);
            proposed.y = 0f;
            if (!planted[side] || (footContact[side] - proposed).sqrMagnitude > 0.65f * 0.65f)
                footContact[side] = proposed;
            planted[side] = true;
            Vector3 correction = Vector3.ClampMagnitude(footContact[side] - proposed, 0.18f);
            float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stance, stance * 0.78f, ph));
            target += transform.InverseTransformDirection(correction) * (release * gait);
        }

        void SolveLeg(Transform th, Transform sh, Transform ft, int side, bool left)
        {
            Vector3 target = transform.TransformPoint(legTarget[side]);
            Vector3 pole = transform.forward + Out(left) * (0.15f + 0.75f * tuckAmt + 0.35f * slideAmt) + Vector3.up * 0.25f * downAmt;
            SolveLimb(th, sh, ft, target, pole, legL1, legL2);
            // piede: parallelo al terreno, punta in giu' alla spinta e un po' in su all'appoggio del tallone
            float off = legOff[side], pitch = (off < 0f ? -off * 22f : -off * 8f) * gait - legLift[side] * 8f * gait;
            Vector3 nl = transform.InverseTransformDirection(footN[side]);
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, nl);
            float heading = 0f;
            if (slideAmt > 0.001f)
            {
                pitch = Mathf.Lerp(pitch, SlideLead(left) ? -12f : 15f, slideAmt);
                heading = Mathf.Clamp(Mathf.Atan2(velLocal.x, velLocal.z) * Mathf.Rad2Deg, -55f, 55f) * slideAmt;
            }
            ft.rotation = transform.rotation * tilt * Quaternion.Euler(pitch, heading, 0f) * rest[ft].rs;
        }

        /// <summary>Due ossa a posizione raggiunta: l'estremo (polso, caviglia) va su 'target' (mondo), il gomito o il ginocchio verso 'pole'.</summary>
        void SolveLimb(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float l1, float l2)
        {
            Vector3 a = upper.position;
            Vector3 d = target - a;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : -transform.up;
            float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 pp = pole - dir * Vector3.Dot(pole, dir);
            if (pp.sqrMagnitude < 1e-6f) pp = Vector3.Cross(dir, transform.right);
            pp.Normalize();
            Vector3 joint = a + dir * (l1 * cosA) + pp * (l1 * sinA);
            Vector3 tip = a + dir * dist;
            Quaternion rot = transform.rotation;
            Vector3 restUpper = rot * (rest[lower].prs - rest[upper].prs).normalized;
            upper.rotation = Quaternion.FromToRotation(restUpper, joint - a) * (rot * rest[upper].rs);
            Vector3 restLower = rot * (rest[end].prs - rest[lower].prs).normalized;
            lower.rotation = Quaternion.FromToRotation(restLower, tip - joint) * (rot * rest[lower].rs);
        }

        // ------------------------------------------------------------------ braccia
        void PoseArms(SurvivorInput inp, float dt)
        {
            if (inp.downed && downAmt > 0.02f)
            {
                SwingArm(true, 0f, inp); SwingArm(false, 0f, inp);
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR, h = left ? handL : handR;
                    Quaternion u0 = u.rotation, l0 = l.rotation;
                    Vector3 hand = transform.TransformPoint(new Vector3((left ? xLeft : -xLeft) * 0.30f, 0.05f, -0.30f));
                    SolveLimb(u, l, h, hand, Out(left) * 0.5f - transform.forward * 0.6f + Vector3.up * 0.1f, armL1, armL2);
                    u.rotation = Quaternion.Slerp(u0, u.rotation, downAmt);
                    l.rotation = Quaternion.Slerp(l0, l.rotation, downAmt);
                }
                return;
            }
            if (haulAmt > 0.02f && inp.alive) { PoseHaulArms(inp); return; }
            if (seatAmt > 0.02f && inp.alive) { PoseRideArms(inp); return; }
            if (weaponGo != null && inp.alive) { PoseWeapon(inp, dt); return; }
            float swing = 26f * gait * Mathf.Lerp(1f, 0.5f, crouchAmt) * Mathf.Lerp(1f, 1.35f, sprintAmt);
            // le braccia contro le gambe: la sinistra va avanti quando e' avanti il piede destro. They swing on a smooth curve that trails the leg a little, and the forearm trails
            // the arm: the offset of a foot (legOff) is a ramp with a corner at the toe-off, and an arm that copied it stopped dead at the end of every backswing
            SwingArm(true, ArmWave(true, 0f) * swing, inp, 0.8f * swing * (0.5f + 0.5f * ArmWave(true, 0.1f)));
            SwingArm(false, ArmWave(false, 0f) * swing, inp, 0.8f * swing * (0.5f + 0.5f * ArmWave(false, 0.1f)));
            PoseMantleHand(true, plantLeft);
            PoseMantleHand(false, plantRight);
        }

        /// <summary>In sella: le due mani sulle manopole (che gli passa chi possiede il corpo, in coordinate del mondo), il gomito in fuori e un po' in basso, le dita in un pugno morbido. Dentro e fuori
        /// dalla sella si sfuma con seatAmt (le rotazioni della posa libera sono gia' state date dal ciclo del passo). Se ha appena sparato (c'e' l'arma in mano) la destra impugna l'arma e la sinistra
        /// resta sul manubrio.</summary>
        void PoseRideArms(SurvivorInput inp)
        {
            SwingArm(true, 0f, inp); SwingArm(false, 0f, inp);
            float off = 0f;
            bool gun = weaponGo != null && inp.shotAge < 1.4f;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if (gun && !left) continue;                    // la destra sta sull'arma (PoseRideGun)
                Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR, h = left ? handL : handR;
                Quaternion u0 = u.rotation, l0 = l.rotation, h0 = h.rotation;
                // la manopola del lato in cui sta la spalla (nel sistema della radice, che guarda avanti come la moto)
                Vector3 grip = rest[u].prs.x < 0f ? inp.gripLeft : inp.gripRight;
                SolveLimb(u, l, h, grip, Out(left) * 0.8f + Vector3.down * 0.45f - transform.forward * 0.2f, armL1, armL2);
                AimHand(h, transform.rotation * Quaternion.Euler(8f, 0f, 0f), left ? frameRsL : frameRsR);
                u.rotation = Quaternion.Slerp(u0, u.rotation, seatAmt);
                l.rotation = Quaternion.Slerp(l0, l.rotation, seatAmt);
                h.rotation = Quaternion.Slerp(h0, h.rotation, seatAmt);
                off += Vector3.Distance(h.position, grip);
            }
            RideHandsOff = off;
            if (gun) PoseRideGun(inp); else AimFingers(fingR, fingDirR, handR, curlAxisR, null, null, null, null);
            AimFingers(fingL, fingDirL, handL, curlAxisL, null, null, null, null);
        }

        /// <summary>Seduto con l'arma in mano: la destra la impugna davanti a se', un poco in basso, puntata dove punta la moto e alta o bassa come guarda il giocatore (l'imbardata dello sguardo non
        /// arriva agli altri, il beccheggio si'). La sinistra e' sul manubrio e non la tocca.</summary>
        void PoseRideGun(SurvivorInput inp)
        {
            var g = grips;
            float pitchDeg = Mathf.Clamp(pitchSmooth * Mathf.Rad2Deg, -60f, 50f);
            float kick = Mathf.Exp(-Mathf.Max(0f, inp.shotAge) * 13f);
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            Quaternion yawQ = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward, Vector3.up);
            Quaternion aimQ = yawQ * Quaternion.Euler(pitchDeg - kick * 4f, 0f, 0f);
            Quaternion bodyQ = yawQ * Quaternion.Euler(pitchDeg * 0.45f, 0f, 0f);
            Vector3 shR = uarmR.position;
            Vector3 hipOff = new Vector3(-0.03f * -xLeft, -0.27f, 0.36f);
            Vector3 wPos = shR + bodyQ * hipOff - aimQ * g.wristR - aimQ * Vector3.forward * (kick * 0.04f);
            Vector3 toWrist = wPos + aimQ * g.wristR - shR;
            float maxReach = (armL1 + armL2) * 0.97f;
            if (toWrist.magnitude > maxReach) wPos -= toWrist.normalized * (toWrist.magnitude - maxReach);
            weaponGo.transform.SetPositionAndRotation(wPos, aimQ);
            Transform wt = weaponGo.transform;
            Quaternion u0 = uarmR.rotation, l0 = larmR.rotation, h0 = handR.rotation;
            SolveLimb(uarmR, larmR, handR, wt.TransformPoint(g.wristR), Out(false) * 0.55f + Vector3.down * 0.75f - transform.forward * 0.1f, armL1, armL2);
            AimHand(handR, wt.rotation * g.frameR, frameRsR);
            uarmR.rotation = Quaternion.Slerp(u0, uarmR.rotation, seatAmt);
            larmR.rotation = Quaternion.Slerp(l0, larmR.rotation, seatAmt);
            handR.rotation = Quaternion.Slerp(h0, handR.rotation, seatAmt);
            bool trig = g.triggerR != null && inp.shotAge < 0.35f;
            AimFingers(fingR, fingDirR, handR, curlAxisR, g.fingR, g.thumbR, trig ? g.triggerR : null, wt);
        }

        /// <summary>Hauls a rope laid over the right shoulder: the right hand grips it high before that shoulder, the left one lower across the chest, the elbows down and out. The points of the rope
        /// (in the world) are worked out from the shoulders as this pose leaves them and stay in HaulBehind, HaulOver, HaulHigh and HaulLow for whoever draws it.</summary>
        void PoseHaulArms(SurvivorInput inp)
        {
            SwingArm(true, 0f, inp); SwingArm(false, 0f, inp);
            Vector3 fwd = transform.forward, up = Vector3.up, right = Out(false), shoulder = uarmR.position;
            HaulOver = shoulder + up * 0.09f - right * 0.05f;
            HaulBehind = HaulOver - fwd * 0.12f + up * 0.13f;          // the rope comes down from behind and above
            HaulHigh = HaulOver + fwd * 0.23f - up * 0.19f - right * 0.03f;
            HaulLow = HaulOver + fwd * 0.27f - up * 0.38f - right * 0.18f;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR, h = left ? handL : handR;
                Quaternion u0 = u.rotation, l0 = l.rotation, h0 = h.rotation;
                Vector3 wrist = (left ? HaulLow : HaulHigh) + Out(left) * 0.055f - fwd * 0.02f;
                SolveLimb(u, l, h, wrist, Out(left) * 0.8f + Vector3.down * 0.9f - fwd * 0.25f, armL1, armL2);
                AimHand(h, Quaternion.LookRotation((fwd * 0.25f - Out(left)).normalized, (fwd + up * 0.35f).normalized), left ? frameRsL : frameRsR);
                u.rotation = Quaternion.Slerp(u0, u.rotation, haulAmt);
                l.rotation = Quaternion.Slerp(l0, l.rotation, haulAmt);
                h.rotation = Quaternion.Slerp(h0, h.rotation, haulAmt);
            }
            AimFingers(fingR, fingDirR, handR, curlAxisR, null, null, null, null, 1.5f * haulAmt);
            AimFingers(fingL, fingDirL, handL, curlAxisL, null, null, null, null, 1.5f * haulAmt);
        }

        /// <summary>The swing of an arm against the legs, -1 (fully back) to 1 (fully forward): the left arm is forward when the right foot is (the leg's phase is <c>phase</c> for the left
        /// and half a cycle later for the right), a sine that trails the foot by 6% of a stride, and <paramref name="lag"/> (a share of the stride) later still for the forearm.</summary>
        float ArmWave(bool left, float lag) => Mathf.Cos(2f * Mathf.PI * (Frac(phase + (left ? 0.5f : 0f)) - 0.06f - lag));

        /// <summary>Braccio libero lungo il fianco: oscilla avanti/indietro (gradi, avanti positivo), gomito mezzo piegato, piu' chiuso di corsa. <paramref name="forearmDeg"/> is the bend the
        /// stride adds to the elbow (the default follows the forward swing).</summary>
        void SwingArm(bool left, float forwardDeg, SurvivorInput inp, float forearmDeg = float.NaN)
        {
            Transform u = left ? uarmL : uarmR, l = left ? larmL : larmR;
            float flex = 12f + (float.IsNaN(forearmDeg) ? Mathf.Max(0f, forwardDeg) * 0.8f : forearmDeg) + 38f * sprintAmt;
            Bend(u, Inward(left) * 17f, transform.forward);
            Bend(u, -forwardDeg - 6f * sprintAmt, Right);
            Bend(l, -flex, Right);
            if (inp.climb > 0f) { Bend(u, -150f * inp.climb, Right); Bend(l, -20f * inp.climb, Right); }
        }

        // ------------------------------------------------------------------ arma in mano
        void PoseWeapon(SurvivorInput inp, float dt)
        {
            var g = grips;
            float pitchDeg = Mathf.Clamp(pitchSmooth * Mathf.Rad2Deg, -75f, 70f);
            float kick = Mathf.Exp(-Mathf.Max(0f, inp.shotAge) * 13f);              // 1 al colpo, poi cala
            Quaternion yaw = transform.rotation;
            Quaternion aimQ = yaw * Quaternion.Euler(pitchDeg + 34f * sprintAmt - kick * 4f, 0f, -leanAmt * 6f);
            Quaternion bodyQ = yaw * Quaternion.Euler(pitchDeg * 0.45f, 0f, 0f);
            Vector3 shR = uarmR.position, shL = uarmL.position;
            // posizione di marcia (polso destro rispetto alla spalla destra), di corsa piu' bassa e vicina; x positivo = verso la destra
            Vector3 hipOff = Vector3.Lerp(new Vector3(-0.03f, -0.33f, 0.30f), new Vector3(-0.05f, -0.40f, 0.20f), sprintAmt);
            hipOff.x *= -xLeft;
            Vector3 wPosHip = shR + bodyQ * hipOff - aimQ * g.wristR;
            // in mira: il punto di mira dell'arma sulla linea dell'occhio, adsDist davanti
            Vector3 adsLocal = weaponRig != null ? weaponRig.AdsLocal : new Vector3(0f, 0.07f, 0.15f);
            Vector3 wPosAds = EyeWorld + aimQ * Vector3.forward * weaponDef.adsDist - aimQ * adsLocal;
            Vector3 wPos = Vector3.Lerp(wPosHip, wPosAds, adsAmt) - aimQ * Vector3.forward * (kick * 0.04f);
            // il polso destro deve stare a portata di braccio
            Vector3 toWrist = wPos + aimQ * g.wristR - shR;
            float maxReach = (armL1 + armL2) * 0.97f;
            if (toWrist.magnitude > maxReach) wPos -= toWrist.normalized * (toWrist.magnitude - maxReach);
            weaponGo.transform.SetPositionAndRotation(wPos, aimQ);
            Transform wt = weaponGo.transform;

            // mano destra
            Vector3 poleR = Vector3.Lerp(Out(false) * 0.55f + Vector3.down * 0.75f, Out(false) * 0.85f + Vector3.down * 0.45f, adsAmt) - transform.forward * 0.1f;
            SolveLimb(uarmR, larmR, handR, wt.TransformPoint(g.wristR), poleR, armL1, armL2);
            AimHand(handR, wt.rotation * g.frameR, frameRsR);

            // mano sinistra: sull'astina, o (ricarica) al caricatore
            bool two = weaponDef.hand > 0.5f;
            if (two)
            {
                Vector3 wristL = wt.TransformPoint(g.wristL);
                if (inp.reloading) wristL = ReloadWrist(wristL, shL, bodyQ, dt); else reloadT = 0f;
                SolveLimb(uarmL, larmL, handL, wristL, Out(true) * 0.45f + Vector3.down * 0.8f, armL1, armL2);
                AimHand(handL, wt.rotation * g.frameL, frameRsL);
            }
            else SwingArm(true, 0f, inp);
            PoseFingers(inp, g, two, wt);
        }

        /// <summary>Ricarica: la sinistra lascia l'astina, va al marsupio, poi al vano del caricatore e torna.</summary>
        Vector3 ReloadWrist(Vector3 grip, Vector3 shL, Quaternion bodyQ, float dt)
        {
            reloadT += dt;
            float t = Frac(reloadT / 1.5f);
            Vector3 pouch = shL + bodyQ * new Vector3(0.02f * xLeft, -0.50f, 0.14f);
            Vector3 well = weaponRig != null && weaponRig.mag != null ? weaponRig.mag.position : grip;
            if (t < 0.30f) return Vector3.Lerp(grip, pouch, Mathf.SmoothStep(0f, 1f, t / 0.30f));
            if (t < 0.70f) return Vector3.Lerp(pouch, well, Mathf.SmoothStep(0f, 1f, (t - 0.30f) / 0.40f));
            return Vector3.Lerp(well, grip, Mathf.SmoothStep(0f, 1f, (t - 0.70f) / 0.30f));
        }

        void AimHand(Transform hand, Quaternion targetWorld, Quaternion frameRs)
        {
            Quaternion restFrame = transform.rotation * frameRs;
            hand.rotation = targetWorld * Quaternion.Inverse(restFrame) * (transform.rotation * rest[hand].rs);
        }

        // ------------------------------------------------------------------ dita
        void PoseFingers(SurvivorInput inp, Grips g, bool two, Transform wt)
        {
            bool trig = g.triggerR != null && (adsAmt > 0.5f || inp.shotAge < 0.35f);
            AimFingers(fingR, fingDirR, handR, curlAxisR, g.fingR, g.thumbR, trig ? g.triggerR : null, wt);
            if (two) AimFingers(fingL, fingDirL, handL, curlAxisL, g.fingL, g.thumbL, null, wt);
        }

        /// <summary>Without a recorded grip the fingers close into a soft fist; <paramref name="soft"/> scales how far (1 the fist, 0.2 a hand with the fingers together, as a swimmer's in the water).</summary>
        void AimFingers(Transform[] fing, Vector3[] dirs, Transform hand, Vector3 curlAxisRs, Vector3[][] jf, Vector3[] jt, Vector3[] trigger, Transform wt, float soft = 1f)
        {
            if (jf == null || jt == null)
            {
                // senza presa registrata: un pugno morbido
                Vector3 axis = hand.rotation * (Quaternion.Inverse(transform.rotation * rest[hand].rs) * (transform.rotation * curlAxisRs));
                for (int f = 0; f < 5; f++)
                    for (int i = 0; i < 3; i++) Bend(fing[f * 3 + i], ((f == 0 ? 14f : 34f) + 10f * i) * soft, axis);
                return;
            }
            for (int f = 0; f < 5; f++)
            {
                Vector3[] j = f == 0 ? jt : jf[f - 1];
                if (f == 1 && trigger != null) j = new[] { jf[0][0], trigger[0], trigger[1], trigger[2] };
                for (int i = 0; i < 3; i++)
                {
                    var b = fing[f * 3 + i];
                    Vector3 want = wt.TransformPoint(j[i + 1]) - wt.TransformPoint(j[i]);
                    if (want.sqrMagnitude < 1e-10f) continue;
                    Vector3 cur = b.rotation * dirs[f * 3 + i];
                    b.rotation = Quaternion.FromToRotation(cur, want) * b.rotation;
                }
            }
        }
    }
}
