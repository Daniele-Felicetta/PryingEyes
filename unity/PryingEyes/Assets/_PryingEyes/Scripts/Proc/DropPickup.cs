using UnityEngine;
using PryingEyes.Proc;

namespace PryingEyes
{
    /// <summary>Un potenziamento a terra (vedi Drops): un oggetto che galleggia e gira con un bagliore del suo colore, tutto procedurale.
    /// Reliquiario: un forziere di legno con il coperchio a botte d'ottone e la serratura che brilla. Sguardo: un occhio che ti
    /// segue con l'iride rossa. Offerta: un calice d'ottone pieno d'oro fuso. Campana: una campana di bronzo con il battaglio che
    /// splende. Si prende passandoci a meno di due metri; dopo 30 s sparisce, lampeggiando gli ultimi otto.</summary>
    public sealed class DropPickup : MonoBehaviour
    {
        public DropKind kind;
        public const float PickRadius = 1.9f, Hover = 0.55f;

        float born, phase, spin;
        Transform body, beam;
        Light glow;
        bool shown = true;
        // fascio di luce e pozza sul pavimento: i modelli sono piccoli (20-30 cm), cosi' il potenziamento si nota anche da lontano
        Renderer[] beamRends;
        MaterialPropertyBlock beamMpb;
        Color beamColor;

        static Material wood, brass, bone, bronze, dark, emAmber, emRed, emGold, emWhite, poolMat;

        public float Age => Time.time - born;
        /// <summary>Cooperativa: identificativo di rete (lo da' l'ospite) e quando e' stata fatta l'ultima richiesta di raccolta.</summary>
        [System.NonSerialized] public int netId = -1;
        float claimAt = -99f;
        /// <summary>Cooperativa: un potenziamento nato da un po' (chi entra a partita in corso lo vede gia' invecchiato).</summary>
        public void SetAge(float age) { born = Time.time - Mathf.Max(0f, age); }
        /// <summary>Il centro dell'oggetto (per la distanza di raccolta e per le prove).</summary>
        public Vector3 Center => transform.position + Vector3.up * (Hover + 0.12f);

        public void Init(DropKind k)
        {
            kind = k;
            born = Time.time;
            phase = Random.value * 6.28f;
            Mats();
            var b = new GameObject("Corpo");
            b.transform.SetParent(transform, false);
            body = b.transform;
            body.localPosition = new Vector3(0f, Hover, 0f);
            switch (k)
            {
                case DropKind.Ammo: BuildChest(body); break;
                case DropKind.Insta: BuildEye(body); break;
                case DropKind.Double: BuildChalice(body); break;
                default: BuildBell(body); break;
            }
            var lg = new GameObject("Bagliore");
            lg.transform.SetParent(body, false);
            lg.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = k == DropKind.Ammo ? new Color(1f, 0.70f, 0.28f) : k == DropKind.Insta ? new Color(1f, 0.16f, 0.10f)
                : k == DropKind.Double ? new Color(1f, 0.84f, 0.30f) : new Color(0.72f, 0.86f, 1f);
            glow.intensity = 1.5f;
            glow.range = 6.5f;
            glow.shadows = LightShadows.None;
            var pulse = lg.AddComponent<LightPulse>();
            pulse.l = glow; pulse.baseI = 1.5f; pulse.amp = 0.28f; pulse.speed = 3.1f;
            body.localScale = Vector3.zero;
            BuildBeam(k);
        }

        /// <summary>Tre piani verticali incrociati (una colonna morbida che sale dal pavimento) e una pozza di luce a terra, nel colore
        /// del potenziamento: ambra il reliquiario, rosso lo sguardo, oro l'offerta, azzurro la campana. Sono figli della radice e non del
        /// corpo: l'occhio che ruota verso di te non deve inclinarli.</summary>
        void BuildBeam(DropKind k)
        {
            beamColor = k == DropKind.Ammo ? new Color(1f, 0.64f, 0.24f) : k == DropKind.Insta ? new Color(1f, 0.20f, 0.12f)
                : k == DropKind.Double ? new Color(1f, 0.86f, 0.34f) : new Color(0.60f, 0.80f, 1f);
            beamMpb = new MaterialPropertyBlock();
            beam = ShrineKit.Column(transform, 3, 0.62f, 2.3f, null, "Fascio");
            var pool = ShrineKit.Prim(beam, PrimitiveType.Quad, "Pozza", poolMat, new Vector3(0f, 0.025f, 0f), new Vector3(1.3f, 1.3f, 1f), new Vector3(90f, 0f, 0f));
            pool.GetComponent<MeshRenderer>().receiveShadows = false;
            beamRends = beam.GetComponentsInChildren<Renderer>();          // i tre piani, poi la pozza
            beam.localScale = Vector3.zero;
        }

        void Update()
        {
            float t = Time.time - born;
            // compare con un piccolo rimbalzo, poi galleggia
            float pop = Mathf.Clamp01(t / 0.35f);
            float sc = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.5f) * (1f + 0.22f * Mathf.Sin(pop * Mathf.PI)) : 1f;
            body.localScale = Vector3.one * sc;
            beam.localScale = Vector3.one * sc;
            body.localPosition = new Vector3(0f, Hover + 0.05f * Mathf.Sin(Time.time * 2.1f + phase), 0f);
            var pl = GameManager.I != null ? GameManager.I.player : null;
            if (kind == DropKind.Insta && pl != null)
            {
                var watched = Seats.Split ? Seats.NearestPlayer(body.position) ?? pl : pl;      // l'occhio segue chi gli e' piu' vicino
                Vector3 to = watched.cam.position - body.position;
                if (to.sqrMagnitude > 0.01f) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            else
            {
                spin += 75f * Time.deltaTime;
                body.localRotation = Quaternion.Euler(0f, spin, kind == DropKind.Nuke ? 6f * Mathf.Sin(Time.time * 2.4f + phase) : 0f);
            }

            float left = Drops.Life - t;
            if (left <= 0f) { Drops.statExpired++; Drops.Forget(this); Destroy(gameObject); return; }
            // gli ultimi otto secondi lampeggia, sempre piu' svelto
            bool vis = left > 8f || Mathf.Repeat(Time.time * (left > 3f ? 3f : 7f), 1f) < 0.62f;
            if (vis != shown) { shown = vis; body.gameObject.SetActive(vis); beam.gameObject.SetActive(vis); }
            if (shown)
            {
                // il fascio respira con la luce (stessa velocita' del bagliore)
                float br = 0.84f + 0.16f * Mathf.Sin(Time.time * 3.1f + phase);
                beamMpb.SetColor("_BaseColor", new Color(beamColor.r, beamColor.g, beamColor.b, 0.34f * br));
                for (int i = 0; i < 3; i++) beamRends[i].SetPropertyBlock(beamMpb);
                beamMpb.SetColor("_BaseColor", new Color(beamColor.r, beamColor.g, beamColor.b, 0.50f * br));
                beamRends[3].SetPropertyBlock(beamMpb);
            }

            if (pl != null && !GameMenu.Blocked && sc > 0.9f)
            {
                if (Seats.Split)
                {
                    // schermo condiviso: lo prende il primo giocatore vivo che ci passa vicino
                    foreach (var s in Seats.All)
                        if (Reaches(s.player)) { Drops.Take(this, s.index); break; }
                }
                else if (Reaches(pl))
                {
                    if (Coop.IsClient)
                    {
                        // ospitato: lo dice all'ospite, che decide chi l'ha preso e lo racconta a tutti (DropTaken)
                        if (Time.unscaledTime - claimAt > 1f) { claimAt = Time.unscaledTime; Coop.Game?.ClaimDrop(this); }
                    }
                    else Drops.Take(this, Coop.Slot);
                }
            }
        }

        bool Reaches(PlayerController p)
        {
            if (p == null || !p.alive) return false;
            Vector3 c = p.transform.position + Vector3.up * 1.0f;
            return (c - Center).sqrMagnitude < PickRadius * PickRadius;
        }

        void OnDestroy() { Drops.Forget(this); }

        // ------------------------------------------------------------------ materiali
        static Material Emit(string name, Color c, float k)
        {
            var m = ShrineKit.EmitOwn(c, k);
            m.name = name;
            return m;
        }

        static void Mats()
        {
            if (wood != null) return;
            wood = ShrineKit.Lit("Drop_Legno", new Color(0.16f, 0.085f, 0.045f), 0f, 0.35f);
            brass = ShrineKit.Lit("Drop_Ottone", new Color(0.78f, 0.56f, 0.18f), 0.92f, 0.72f, true);
            bone = ShrineKit.Lit("Drop_Osso", new Color(0.84f, 0.80f, 0.70f), 0f, 0.55f);
            bronze = ShrineKit.Lit("Drop_Bronzo", new Color(0.36f, 0.23f, 0.11f), 0.9f, 0.62f, true);
            dark = ShrineKit.Lit("Drop_Nero", new Color(0.015f, 0.012f, 0.012f), 0f, 0.8f);
            emAmber = Emit("Drop_Ambra", new Color(1f, 0.62f, 0.12f), 2.8f);
            emRed = Emit("Drop_Rosso", new Color(1f, 0.10f, 0.06f), 3.2f);
            emGold = Emit("Drop_Oro", new Color(1f, 0.78f, 0.24f), 2.4f);
            emWhite = Emit("Drop_Bianco", new Color(1f, 0.95f, 0.85f), 3.0f);
            // la pozza di luce a terra (la colonna e' quella di tutto cio' che si raccoglie: ShrineKit.ColumnMat)
            poolMat = ShrineKit.Additive(ShrineKit.SoftTex("DropPozza", 32, 32, (u, v) =>
            {
                float x = u * 2f - 1f, y = v * 2f - 1f;
                float e = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                return e * e;
            }));
        }

        // ------------------------------------------------------------------ forme (primitive e solidi di rotazione: ShrineKit)
        /// <summary>Reliquiario: forziere di legno (30 x 15 x 18 cm), coperchio a botte d'ottone, due fasce, serratura d'ambra.</summary>
        static void BuildChest(Transform p)
        {
            ShrineKit.Prim(p, PrimitiveType.Cube, "Cassa", wood, new Vector3(0f, 0.04f, 0f), new Vector3(0.32f, 0.15f, 0.20f));
            // cilindro coricato lungo X: la scala y e' mezza lunghezza (33 cm in tutto)
            ShrineKit.Prim(p, PrimitiveType.Cylinder, "Coperchio", brass, new Vector3(0f, 0.115f, 0f), new Vector3(0.19f, 0.165f, 0.19f), new Vector3(0f, 0f, 90f));
            foreach (float x in new[] { -0.105f, 0.105f })
                ShrineKit.Prim(p, PrimitiveType.Cube, "Fascia", brass, new Vector3(x, 0.04f, 0f), new Vector3(0.024f, 0.158f, 0.208f));
            ShrineKit.Prim(p, PrimitiveType.Cube, "Serratura", emAmber, new Vector3(0f, 0.07f, 0.103f), new Vector3(0.05f, 0.06f, 0.012f));
            ShrineKit.Prim(p, PrimitiveType.Cube, "Gancio", brass, new Vector3(0f, 0.115f, 0.104f), new Vector3(0.034f, 0.028f, 0.014f));
        }

        /// <summary>Sguardo: bulbo d'osso di 22 cm con l'iride rossa che brilla e la pupilla verticale; guarda sempre il giocatore.</summary>
        static void BuildEye(Transform p)
        {
            ShrineKit.Prim(p, PrimitiveType.Sphere, "Bulbo", bone, new Vector3(0f, 0.11f, 0f), Vector3.one * 0.23f);
            ShrineKit.Prim(p, PrimitiveType.Sphere, "Iride", emRed, new Vector3(0f, 0.11f, 0.092f), new Vector3(0.135f, 0.135f, 0.05f));
            ShrineKit.Prim(p, PrimitiveType.Sphere, "Pupilla", dark, new Vector3(0f, 0.11f, 0.116f), new Vector3(0.036f, 0.095f, 0.022f));
        }

        /// <summary>Offerta: calice d'ottone (22 cm) con l'oro fuso che luccica nella coppa.</summary>
        static void BuildChalice(Transform p)
        {
            ShrineKit.LatheObj(p, "Calice", brass, ShrineKit.Lathe("dropCalice", new[]
            {
                0.000f, 0.000f, 0.065f, 0.000f, 0.070f, 0.008f, 0.060f, 0.020f, 0.020f, 0.032f, 0.011f, 0.050f, 0.011f, 0.100f,
                0.022f, 0.118f, 0.055f, 0.145f, 0.072f, 0.185f, 0.074f, 0.215f, 0.068f, 0.218f, 0.064f, 0.190f, 0.050f, 0.150f, 0.000f, 0.140f,
            }, 28)).transform.localPosition = new Vector3(0f, -0.01f, 0f);
            ShrineKit.LatheObj(p, "Oro", emGold, ShrineKit.Lathe("dropOro", new[] { 0.062f, 0.186f, 0.000f, 0.186f }, 28)).transform.localPosition = new Vector3(0f, -0.01f, 0f);
            for (int i = 0; i < 3; i++)       // tre monete sul bordo, di taglio
            {
                float a = i * 2.094f + 0.4f;
                ShrineKit.Prim(p, PrimitiveType.Cylinder, "Moneta", emGold, new Vector3(Mathf.Cos(a) * 0.052f, 0.215f, Mathf.Sin(a) * 0.052f),
                    new Vector3(0.05f, 0.004f, 0.05f), new Vector3(70f, a * 57.3f, 0f));
            }
        }

        /// <summary>Campana: bronzo di 23 cm con la spalla larga, battaglio bianco che splende, anello in cima.</summary>
        static void BuildBell(Transform p)
        {
            ShrineKit.LatheObj(p, "Campana", bronze, ShrineKit.Lathe("dropCampana", new[]
            {
                0.115f, 0.000f, 0.112f, 0.012f, 0.100f, 0.045f, 0.080f, 0.095f, 0.062f, 0.140f, 0.048f, 0.178f, 0.036f, 0.205f, 0.024f, 0.222f, 0.012f, 0.230f, 0.000f, 0.232f,
                0.000f, 0.215f, 0.022f, 0.208f, 0.035f, 0.190f, 0.050f, 0.160f, 0.068f, 0.120f, 0.088f, 0.075f, 0.104f, 0.030f, 0.108f, 0.000f, 0.115f, 0.000f,
            }, 30)).transform.localPosition = new Vector3(0f, -0.01f, 0f);
            ShrineKit.Prim(p, PrimitiveType.Sphere, "Battaglio", emWhite, new Vector3(0f, 0.012f, 0f), Vector3.one * 0.05f);
            ShrineKit.Prim(p, PrimitiveType.Cylinder, "Anello", bronze, new Vector3(0f, 0.24f, 0f), new Vector3(0.034f, 0.014f, 0.034f), new Vector3(0f, 0f, 90f));
        }
    }
}
