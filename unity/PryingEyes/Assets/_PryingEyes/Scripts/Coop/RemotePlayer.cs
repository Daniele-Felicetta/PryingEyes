using UnityEngine;

namespace PryingEyes
{
    /// <summary>Quello che ogni giocatore dice di se' una quindicina di volte al secondo: dove sta, dove guarda, come si muove, se ha la torcia
    /// accesa e quanto e' illuminato. L'ospite lo gira agli altri e lo usa per far vedere (e colpire) i giocatori dai nemici.</summary>
    public struct PlayerNet
    {
        public int epoch;                       // piano in cui si trova (CoopGame.Epoch)
        public Vector3 pos;                     // ai piedi
        public float yaw, pitch;                // radianti, come PlayerController
        public float speedH, lum, shotAge, hp;  // m/s, luce 0..1, secondi dall'ultimo sparo, vita 0..1
        public bool alive, crouch, sprint, torch, shotQuiet, invulnerable, velo;
        public bool downed;                     // a terra (0.7.2): vivo ma fuori combattimento, da rialzare
        public float bleed;                     // a terra: secondi prima di morire dissanguato
        public int weapon;
        public float lean;                      // -1 sinistra .. +1 destra
        public float sight;                     // moltiplicatore della vista dei nemici (Perks.SightMult: 1, o 0.7 col Velo)
        public int gun;                         // arma in mano: indice in WeaponDefs.All (255 = nessuna), la impugna il corpo dei compagni (pe-coop-29)
        public bool ads, reloading;             // in mira, in ricarica (idem)
        public bool riding;                     // in sella a una moto del deserto (pe-coop-32): bit 4 del secondo byte dei flag
        public float heading;                   // verso dove punta la moto (radianti, come yaw); lo sguardo del pilota puo' essere altrove
        public int bike;                        // Vehicle code in bits 3–6: starter 0, track bikes 1–9, Libeccio 14 (ground) or 15 (air).
        public bool climbing, gliding, swimming;
        public bool sliding;
        public MantlePose mantle;
        public float swimPhase, swimEffort;
        public bool grappling, grappleAttached;
        public Vector3 grappleTip;

        public void Write(NetWriter w)
        {
            int flags = (alive ? 1 : 0) | (crouch ? 2 : 0) | (sprint ? 4 : 0) | (torch ? 8 : 0) | (shotQuiet ? 16 : 0) | (invulnerable ? 32 : 0) | (velo ? 64 : 0) | (downed ? 128 : 0);
            w.U8(epoch).V3(pos).U8(CoopProtocol.QuantYaw(yaw)).U8(CoopProtocol.QuantPitch(pitch)).U8(flags)
             .U8(Mathf.Clamp(Mathf.RoundToInt(speedH * 20f), 0, 255)).U8(Mathf.Clamp(Mathf.RoundToInt(lum * 255f), 0, 255))
             .U8(Mathf.Clamp(Mathf.RoundToInt(shotAge * 100f), 0, 255)).U8(Mathf.Clamp(Mathf.RoundToInt(hp * 255f), 0, 255)).U8(weapon)
             .U8(Mathf.Clamp(Mathf.RoundToInt((Mathf.Clamp(lean, -1f, 1f) + 1f) * 127.5f), 0, 255)).U8(Mathf.Clamp(Mathf.RoundToInt(sight * 100f), 0, 255))
             .U8(Mathf.Clamp(Mathf.RoundToInt(bleed * 8f), 0, 255)).U8(Mathf.Clamp(gun, 0, 255)).U8((ads ? 1 : 0) | (reloading ? 2 : 0) | (riding ? 4 : 0) | ((bike & 15) << 3) | (climbing ? 128 : 0))
             .U8(CoopProtocol.QuantYaw(heading)).U8((gliding ? 1 : 0) | (swimming ? 2 : 0) | (grappling ? 4 : 0) | (grappleAttached ? 8 : 0)
                | (sliding ? 16 : 0) | (mantle.active ? 32 : 0) | (mantle.vault ? 64 : 0) | (mantle.rightLeads ? 128 : 0));
            if (swimming)
                w.U8(Mathf.FloorToInt(Mathf.Repeat(swimPhase, 1f) * 256f)).U8(Mathf.RoundToInt(Mathf.Clamp01(swimEffort) * 255f));
            if (grappling) w.V3(grappleTip);
            if (mantle.active) w.U8(Mathf.RoundToInt(Mathf.Clamp01(mantle.phase) * 255f)).V3(mantle.edge);
        }

        public static PlayerNet Read(ref NetReader r)
        {
            var s = new PlayerNet();
            s.epoch = r.U8();
            s.pos = r.V3();
            s.yaw = CoopProtocol.DequantYaw((byte)r.U8());
            s.pitch = CoopProtocol.DequantPitch((byte)r.U8());
            int f = r.U8();
            s.alive = (f & 1) != 0; s.crouch = (f & 2) != 0; s.sprint = (f & 4) != 0; s.torch = (f & 8) != 0; s.shotQuiet = (f & 16) != 0; s.invulnerable = (f & 32) != 0; s.velo = (f & 64) != 0;
            s.downed = (f & 128) != 0;
            s.speedH = r.U8() / 20f;
            s.lum = r.U8() / 255f;
            s.shotAge = r.U8() / 100f;
            s.hp = r.U8() / 255f;
            s.weapon = r.U8();
            s.lean = r.U8() / 127.5f - 1f;
            s.sight = r.U8() / 100f;
            s.bleed = r.U8() / 8f;
            s.gun = r.U8();
            int f2 = r.U8();
            s.ads = (f2 & 1) != 0; s.reloading = (f2 & 2) != 0; s.riding = (f2 & 4) != 0; s.bike = (f2 >> 3) & 15;
            s.climbing = (f2 & 128) != 0;
            s.heading = CoopProtocol.DequantYaw((byte)r.U8());
            int traversal = r.U8();
            s.gliding = (traversal & 1) != 0;
            s.swimming = (traversal & 2) != 0;
            s.grappling = (traversal & 4) != 0;
            s.grappleAttached = (traversal & 8) != 0;
            s.sliding = (traversal & 16) != 0;
            s.mantle.active = (traversal & 32) != 0;
            s.mantle.vault = (traversal & 64) != 0;
            s.mantle.rightLeads = (traversal & 128) != 0;
            if (s.swimming)
            {
                s.swimPhase = r.U8() / 256f;
                s.swimEffort = r.U8() / 255f;
            }
            if (s.grappling) s.grappleTip = r.V3();
            if (s.mantle.active)
            {
                s.mantle.phase = r.U8() / 255f;
                s.mantle.edge = r.V3();
            }
            return s;
        }
    }

    /// <summary>Un compagno vista da questa macchina: un pupazzo con la torcia che segue la posa ricevuta. Non ha collider (i compagni non si
    /// bloccano ne' si coprono la mira); la sua torcia entra nel LightPool, quindi illumina il piano e conta nella luce che ti rende visibile.</summary>
    public sealed class RemotePlayer : MonoBehaviour, ITarget
    {
        public int slot;
        public string playerName;
        /// <summary>Il personaggio del compagno: l'aspetto (vuoto = quello dello slot, come nelle prove) e il livello, che si legge sotto il nome.</summary>
        [System.NonSerialized] public string look;         // NonSerialized: la build solo-script rifiuta campi nuovi serializzati in un MonoBehaviour esistente
        [System.NonSerialized] public int level = 1;
        string Label => level > 1 ? playerName + " · liv. " + level : playerName;
        public PlayerNet last;                  // ultimo stato ricevuto
        /// <summary>La moto del compagno quando e' in sella (null prima della prima volta): per le prove.</summary>
        public Deserto.DesertBike Bike => bike;
        /// <summary>Il corpo vero del compagno (null senza i modelli: resta il manichino): per le prove.</summary>
        public SurvivorBody Body => body;
        public bool hasState;
        public float lastStateTime;
        /// <summary>Dove deve stare (ricevuto) e dove lo si disegna (liscio).</summary>
        Vector3 netPos;
        float netYaw, netPitch;
        GrappleVisual grappleVisual;
        Vector3 grappleTip;
        Transform visual, legL, legR, headT, torchT;
        SurvivorBody body;                      // il corpo vero (modelli/personaggi); null senza i modelli: resta il manichino
        new TextMesh tag;                      // il nome sopra la testa (nasconde Component.tag: qui non serve quello di Unity)
        Light beam;
        float torchNear = 1f;
        Proc.PoolLight pooled;
        float walkPhase;
        bool shown;
        // la moto del compagno (deserto, pe-coop-32): la fa vedere sotto di lui finche' e' in sella; lo sguardo e la rotta sono due angoli diversi
        Deserto.DesertBike bike;
        float bikeHeadingDeg, lookYawDeg;
        bool bikeHeadingInit, lookInit;

        static readonly Color[] Coats =
        {
            new Color(0.24f, 0.27f, 0.18f), new Color(0.15f, 0.20f, 0.33f), new Color(0.36f, 0.14f, 0.15f), new Color(0.42f, 0.33f, 0.14f),
        };

        public Vector3 Feet => transform.position;
        /// <summary>La mano sinistra del pupazzo, protesa in avanti: le magie degli altri partono da qui (MagicReplay).</summary>
        public Vector3 HandPoint => body != null ? body.LeftHand.position : visual != null ? visual.TransformPoint(new Vector3(-0.20f, 1.28f, 0.44f)) : transform.position + Vector3.up * 1.3f;
        /// <summary>La mano destra (quella della torcia): li' brilla il sigillo sull'arma di un compagno.</summary>
        public Vector3 GunPoint => body != null ? body.RightHand.position : torchT != null ? torchT.position : transform.position + Vector3.up * 1.3f;
        /// <summary>Dove guarda (orizzontale e in alto/basso, come la sua visuale).</summary>
        public Vector3 Forward => Quaternion.Euler(last.pitch * Mathf.Rad2Deg, transform.eulerAngles.y, 0f) * Vector3.forward;
        /// <summary>Vivo e nel mio stesso piano (un compagno su un altro piano non e' un bersaglio per i miei nemici).</summary>
        public bool Alive => this != null && shown && last.alive && !last.downed;        // a terra i nemici lo ignorano
        /// <summary>Il pupazzo e' disegnato (compagno nello stesso piano, gia' costruito).</summary>
        public bool Shown => shown;

        // ---- ITarget: quello che un nemico (sull'ospite) deve sapere di lui
        public int Slot => slot;
        public float Lean => last.lean;
        public Transform LookAt => headT;
        public Transform BeamT => beam != null && beam.enabled ? beam.transform : null;

        public Vector3 LeanedPoint(float h)
        {
            var pl = GameManager.I != null ? GameManager.I.player : null;
            return pl != null ? pl.LeanedPointFor(transform.position, netYaw, last.lean, h) : transform.position + Vector3.up * h;
        }

        public float SightRange(Enemy e)
        {
            return Stealth.SightRange(e, new Stealth.SightProfile
            {
                lum = last.lum, torch = last.torch, crouch = last.crouch, sprint = last.sprint, speedH = last.speedH,
                sightMult = last.sight > 0.01f ? last.sight : 1f, velo = last.velo,
                shotAge = last.shotAge + (Time.unscaledTime - lastStateTime), shotQuiet = last.shotQuiet,
            });
        }

        public float BodyHeight => last.crouch ? 1.15f : 1.75f;
        public void Hurt(float dmg, Vector3? origin = null) { if (!last.invulnerable) CoopGame.I?.HurtRemote(slot, dmg, origin); }
        public void Sedate(float seconds) { CoopGame.I?.SedateRemote(slot, seconds); }

        public static RemotePlayer Create(int slot, string name, string look = null, int level = 1)
        {
            var go = new GameObject("Compagno " + slot);
            var rp = go.AddComponent<RemotePlayer>();
            rp.slot = slot; rp.playerName = string.IsNullOrEmpty(name) ? "Giocatore " + (slot + 1) : name;
            rp.look = look; rp.level = Mathf.Max(1, level);
            rp.Build();
            PlayerAvoidance.Bind(go, rp);
            if (Coop.IsHost) Targets.Add(rp);       // solo l'ospite fa girare i nemici: gli altri non hanno bisogno di bersagli
            return rp;
        }

        internal static Material Lit(Color c, float smooth = 0.2f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = c;
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static Transform Part(PrimitiveType t, string n, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = n;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g.transform;
        }

        void Build()
        {
            body = SurvivorBody.Create(transform, slot, gameObject.layer, look);
            if (body != null) { visual = body.transform; headT = body.Eye; torchT = body.RightHand; }
            else visual = BuildBody(transform, slot, out legL, out legR, out headT, out torchT);
            BuildBeamAndName();
        }

        /// <summary>Il manichino (gambe che oscillano, busto, testa, braccia in avanti, torcia in mano) sotto 'parent', col cappotto del
        /// colore dello slot: lo usano i compagni della cooperativa e, dalla 0.7.1, i giocatori dello schermo condiviso visti dagli altri
        /// (SeatAvatar). Senza collider.</summary>
        internal static Transform BuildBody(Transform parent, int slot, out Transform legL, out Transform legR, out Transform headT, out Transform torchT)
        {
            var visual = new GameObject("Corpo").transform;
            visual.SetParent(parent, false);
            var coat = Lit(Coats[slot % Coats.Length]);
            var dark = Lit(new Color(0.08f, 0.08f, 0.09f));
            var skin = Lit(new Color(0.62f, 0.50f, 0.42f), 0.35f);
            // gambe: due perni all'anca che oscillano quando cammina
            legL = new GameObject("GambaS").transform; legL.SetParent(visual, false); legL.localPosition = new Vector3(-0.11f, 0.90f, 0f);
            legR = new GameObject("GambaD").transform; legR.SetParent(visual, false); legR.localPosition = new Vector3(0.11f, 0.90f, 0f);
            Part(PrimitiveType.Capsule, "Gamba", legL, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), dark);
            Part(PrimitiveType.Capsule, "Gamba", legR, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), dark);
            Part(PrimitiveType.Capsule, "Busto", visual, new Vector3(0f, 1.18f, 0f), new Vector3(0.42f, 0.40f, 0.26f), coat);
            headT = Part(PrimitiveType.Sphere, "Testa", visual, new Vector3(0f, 1.68f, 0f), new Vector3(0.24f, 0.27f, 0.25f), skin);
            // braccia in avanti verso la torcia
            var armL = Part(PrimitiveType.Capsule, "Braccio", visual, new Vector3(-0.27f, 1.25f, 0.16f), new Vector3(0.11f, 0.26f, 0.11f), coat);
            var armR = Part(PrimitiveType.Capsule, "Braccio", visual, new Vector3(0.27f, 1.25f, 0.16f), new Vector3(0.11f, 0.26f, 0.11f), coat);
            armL.localRotation = Quaternion.Euler(70f, 0f, 8f);
            armR.localRotation = Quaternion.Euler(70f, 0f, -8f);
            torchT = Part(PrimitiveType.Cylinder, "Torcia", visual, new Vector3(0.20f, 1.28f, 0.42f), new Vector3(0.06f, 0.11f, 0.06f), dark);
            torchT.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return visual;
        }

        void BuildBeamAndName()
        {
            // il fascio parte dalla testa e guarda dove guarda lui (come la torcia vera, senza le ombre: ne bastano quelle del giocatore)
            var bg = new GameObject("Fascio");
            bg.transform.SetParent(transform, false);
            beam = bg.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.range = Torch.BeamRange; beam.spotAngle = Torch.BeamFullAngle; beam.innerSpotAngle = Torch.BeamFullAngle * 0.72f;
            beam.color = new Color(1f, 0.93f, 0.80f);
            beam.intensity = Torch.BeamIntensity;
            beam.shadows = LightShadows.None;
            beam.cookie = Torch.Cookie();
            beam.bounceIntensity = 0f;
            pooled = Proc.LightPool.Register(beam, false, false);
            Stealth.SetLightLayers(beam, SurvivorLight.TorchMask(slot));      // il mondo e i corpi degli altri, non il suo (la torcia dalla testa brucerebbe l'arma)

            var tg = new GameObject("Nome");
            tg.transform.SetParent(transform, false);
            tg.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            tag = tg.AddComponent<TextMesh>();
            tag.font = HUD.Serif();
            tg.GetComponent<MeshRenderer>().sharedMaterial = tag.font.material;
            tag.text = Label; tag.fontSize = 64; tag.characterSize = 0.045f;
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center;
            tag.color = new Color(0.95f, 0.92f, 0.82f, 0.95f);
            SetShown(false);
        }

        /// <summary>Toglie la torcia dal LightPool: mentre il piano si costruisce non deve contare tra le sue luci (la firma del piano e'
        /// uguale su tutte le macchine solo cosi'), e prima di sparire non deve restare li' dentro.</summary>
        public void DropLight()
        {
            if (pooled != null) { Proc.LightPool.Remove(pooled); pooled = null; }
            if (beam != null) beam.enabled = false;
        }

        /// <summary>Piano costruito: la torcia torna nel LightPool (una volta sola).</summary>
        public void ReRegisterLight()
        {
            if (beam == null) return;
            DropLight();
            pooled = Proc.LightPool.Register(beam, false, last.torch && last.alive && shown);
            Stealth.SetLightLayers(beam, SurvivorLight.TorchMask(slot));
        }

        public void SetName(string n)
        {
            playerName = string.IsNullOrEmpty(n) ? "Giocatore " + (slot + 1) : n;
            if (tag != null) tag.text = Label;
        }

        void SetShown(bool on)
        {
            shown = on;
            if (!on) grappleVisual?.Hide();
            if (!on && bike != null && bike.puppet) bike.SetPuppet(false);
            if (visual != null) visual.gameObject.SetActive(on);
            if (tag != null) tag.gameObject.SetActive(on);
            if (beam != null) beam.enabled = on && last.torch && last.alive;
            if (pooled != null) pooled.wanted = on && last.torch && last.alive;
        }

        /// <summary>Un nuovo stato dalla rete. Se il compagno e' su un altro piano (epoca diversa) non lo si vede.</summary>
        public void Apply(PlayerNet s)
        {
            bool first = !hasState;
            float grappleLimit = PlayerController.GrappleRange + 5f;
            s.grappling &= (s.grappleTip - s.pos).sqrMagnitude < grappleLimit * grappleLimit;
            if (s.mantle.active && !(Deserto.DesertMode.Active && (s.mantle.edge - s.pos).sqrMagnitude < 16f))
                s.mantle = default;
            if (s.grappling && (!last.grappling || s.epoch != last.epoch || (grappleTip - s.grappleTip).sqrMagnitude > 18f * 18f))
                grappleTip = s.grappleTip;
            last = s; hasState = true; lastStateTime = Time.unscaledTime;
            netPos = s.pos; netYaw = s.yaw; netPitch = s.pitch;
            bool visible = CoopGame.I != null && CoopGame.I.FloorBuilt && s.epoch == CoopGame.I.EpochByte;
            if (visible != shown || first) SetShown(visible);
            if (visible && (first || (transform.position - netPos).sqrMagnitude > 36f)) { transform.position = netPos; transform.rotation = Quaternion.Euler(0f, netYaw * Mathf.Rad2Deg, 0f); lookYawDeg = netYaw * Mathf.Rad2Deg; lookInit = true; bikeHeadingInit = false; }
            if (visible)
            {
                if (beam != null) beam.enabled = s.torch && s.alive;
                if (pooled != null) pooled.wanted = s.torch && s.alive;
            }
        }

        void Update()
        {
            if (!hasState) return;
            // epoca cambiata sotto i piedi (siamo scesi noi, lui no): sparisce finche' non ci raggiunge
            bool visible = CoopGame.I != null && CoopGame.I.FloorBuilt && last.epoch == CoopGame.I.EpochByte;
            if (visible != shown) SetShown(visible);
            if (!shown) return;
            float dt = Time.deltaTime;
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(before, netPos, 1f - Mathf.Exp(-14f * dt));
            if (!lookInit) { lookYawDeg = transform.eulerAngles.y; lookInit = true; }
            lookYawDeg = Mathf.LerpAngle(lookYawDeg, netYaw * Mathf.Rad2Deg, 1f - Mathf.Exp(-16f * dt));
            float yawDeg = lookYawDeg;
            float v = dt > 0f ? new Vector2(transform.position.x - before.x, transform.position.z - before.z).magnitude / dt : 0f;
            TickBike(dt, before);
            // in sella il corpo guarda dove punta la moto (lo sguardo, e con lui il fascio della torcia, puo' essere altrove)
            transform.rotation = Quaternion.Euler(0f, last.riding && bikeHeadingInit ? bikeHeadingDeg :
                last.climbing || last.mantle.active || last.swimming ? last.heading * Mathf.Rad2Deg : yawDeg, 0f);
            if (last.alive && !last.downed && !last.riding && last.grappling)
            {
                grappleTip = Vector3.Lerp(grappleTip, last.grappleTip, 1f - Mathf.Exp(-28f * dt));
                grappleVisual ??= new GrappleVisual(transform);
                Vector3 mount = GrappleVisual.HarnessMount(transform.position, transform.right, transform.forward, last.crouch ? 1.15f : 1.75f);
                grappleVisual.Draw(mount, transform.forward, grappleTip, last.grappleAttached);
            }
            else grappleVisual?.Hide();
            if (body != null)
            {
                // in sella la radice dello scheletro segue il telaio della sua moto (rollio e beccheggio compresi): bacino, piedi e mani sono relativi alla moto
                var pb = last.riding && bike != null && bike.puppet ? bike : null;
                if (pb != null) visual.SetPositionAndRotation(pb.Body.position, pb.BodyRotation);
                else { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
                DriveBody(dt, before);
            }
            else AnimateMannequin(dt, last.riding ? 0f : v);
            if (beam != null)
            {
                Vector3 head = body != null ? body.EyeWorld : transform.position + Vector3.up * (last.crouch ? 1.2f : 1.62f);
                beam.transform.position = head + transform.forward * 0.25f;
                beam.transform.rotation = Quaternion.Euler(netPitch * Mathf.Rad2Deg, yawDeg, 0f);      // come la camera di PlayerController: pitch positivo = guarda in basso
                if (beam.enabled)
                {
                    torchNear = Torch.AdaptProximity(torchNear, Torch.ProximityScale(beam.transform), dt);
                    beam.intensity = Torch.BeamIntensity * torchNear;
                    beam.spotAngle = Torch.BeamAngle(Torch.BeamFullAngle, torchNear); beam.innerSpotAngle = beam.spotAngle * 0.72f;
                }
                else torchNear = 1f;
            }
            if (tag != null)
            {
                var pc = GameManager.I != null && GameManager.I.player != null ? GameManager.I.player.cam : null;
                if (pc != null)
                {
                    tag.transform.rotation = Quaternion.LookRotation(tag.transform.position - pc.position);
                    float d = Vector3.Distance(pc.position, tag.transform.position);
                    tag.gameObject.SetActive(last.alive && (d < 28f || (last.downed && d < 60f)));     // chi e' a terra si trova da piu' lontano
                    string want = last.downed ? Label + "\nA TERRA " + Mathf.CeilToInt(last.bleed) + " s" : Label;
                    if (tag.text != want) tag.text = want;
                    tag.color = last.downed ? new Color(1f, 0.42f, 0.36f, 1f) : new Color(0.95f, 0.92f, 0.82f, 0.95f);
                }
            }
        }

        /// <summary>La moto del compagno in sella: la si crea la prima volta, la si posa dove sta lui, inclinata e con le ruote che girano come la sua guida; a piedi sparisce.</summary>
        void TickBike(float dt, Vector3 before)
        {
            if (!last.riding || !last.alive)
            {
                if (bike != null && bike.puppet) bike.SetPuppet(false);
                bikeHeadingInit = false;
                return;
            }
            float target = last.heading * Mathf.Rad2Deg;
            if (!bikeHeadingInit) { bikeHeadingDeg = target; bikeHeadingInit = true; }
            float prev = bikeHeadingDeg;
            bikeHeadingDeg = Mathf.LerpAngle(bikeHeadingDeg, target, 1f - Mathf.Exp(-12f * dt));
            // la moto che guida adesso (cambia quando scende e sale su un'altra del suo garage): quella costruita sotto il pupazzo deve essere la sua
            var def = Deserto.DesertBikeDefs.FromNet(last.bike);
            if (bike != null && bike.Def != def) { Destroy(bike.gameObject); bike = null; }
            if (bike == null) bike = Deserto.DesertBike.Create(transform, transform.position, bikeHeadingDeg * Mathf.Deg2Rad, def.IsPlane ? "Libeccio - " + playerName : "Moto di " + playerName, def);
            if (!bike.puppet) bike.SetPuppet(true);
            Vector3 vel = dt > 0f ? (transform.position - before) / dt : Vector3.zero;
            if (vel.sqrMagnitude > (def.IsPlane ? 3600f : 900f)) vel = Vector3.zero;          // un teletrasporto non e' una corsa
            float turnRate = dt > 0f ? Mathf.DeltaAngle(prev, bikeHeadingDeg) * Mathf.Deg2Rad / dt : 0f;
            float hs = new Vector2(vel.x, vel.z).magnitude;
            bool grounded = last.bike != Deserto.DesertBikeDefs.PlaneAirNetCode;
            bike.Pose(transform.position, bikeHeadingDeg * Mathf.Deg2Rad, grounded, vel, Mathf.Clamp(turnRate * 0.8f, -1f, 1f), Mathf.Clamp01(hs / 8f), !def.IsPlane && hs > 25f, false, false, dt);
        }

        /// <summary>Il corpo vero (SurvivorBody): gli si dice dove va, dove guarda e cosa fa; passo, braccia e arma li fa lui.</summary>
        void DriveBody(float dt, Vector3 before)
        {
            Vector3 vel = dt > 0f ? (transform.position - before) / dt : Vector3.zero;
            if (vel.sqrMagnitude > (last.grappling ? 784f : 64f) || last.riding) vel = Vector3.zero;
            var inp = body.input;
            inp.velocity = vel;
            inp.pitch = netPitch; inp.lean = last.lean;
            var pb = last.riding && bike != null && bike.puppet ? bike : null;
            inp.seated = pb != null;                                          // in sella: seduto, i piedi sulle pedane e le mani sulle manopole (SurvivorBody)
            if (pb != null) { inp.gripLeft = pb.GripWorld(0); inp.gripRight = pb.GripWorld(1); pb.FillSeat(ref inp); }
            inp.crouch = last.crouch && !last.riding; inp.sprint = last.sprint && !last.riding;
            inp.alive = last.alive; inp.downed = last.downed;
            inp.grounded = last.climbing || last.mantle.active || (!last.grappleAttached && Mathf.Abs(vel.y) < 2.5f);
            inp.climb = last.climbing ? 1f : 0f;
            inp.sliding = last.sliding && !last.riding;
            float priorPhase = inp.mantle.active ? inp.mantle.phase : last.mantle.phase;
            inp.mantle = last.mantle;
            if (inp.mantle.active) inp.mantle.phase = Mathf.MoveTowards(priorPhase, last.mantle.phase, dt * 4.6f);
            inp.gliding = last.gliding;
            bool wasSwimming = inp.swimming;
            inp.swimming = last.swimming;
            if (inp.swimming)
            {
                inp.swimEffort = Mathf.Lerp(inp.swimEffort, last.swimEffort, 1f - Mathf.Exp(-9f * dt));
                float rate = SwimStroke.Rate(inp.swimEffort);
                float goal = last.swimPhase + Mathf.Min(Time.unscaledTime - lastStateTime, 0.18f) * rate;
                float beforePhase = inp.swimPhase, phase = beforePhase + rate * dt;
                float correction = Mathf.DeltaAngle(phase * 360f, goal * 360f) / 360f;
                inp.swimPhase = Mathf.Repeat(wasSwimming ? phase + correction * (1f - Mathf.Exp(-12f * dt)) : goal, 1f);
                Vector3 p = transform.position;
                inp.swimSurface = Deserto.DesertWorld.LakeAt(p.x, p.z, out var lake, out _) ? lake.Surface : p.y + 1.32f;
                inp.swimSubmersion = Mathf.Lerp(inp.swimSubmersion, Mathf.InverseLerp(1.42f, 2.20f, inp.swimSurface - p.y), 1f - Mathf.Exp(-10f * dt));
                float grade = Mathf.Atan2(-vel.y, Mathf.Max(0.65f, last.speedH)) * Mathf.Rad2Deg;
                inp.swimDivePitch = Mathf.Lerp(inp.swimDivePitch, Mathf.Clamp(grade, -45f, 59f) * inp.swimSubmersion, 1f - Mathf.Exp(-7f * dt));
                if (wasSwimming && last.alive && inp.swimSubmersion < 0.36f)
                    Deserto.DesertLakeSurface.StrokeContacts(p, last.heading, inp.swimSurface, inp.swimEffort, beforePhase, inp.swimPhase);
            }
            inp.weapon = last.gun < WeaponDefs.All.Length ? last.gun : -1;
            inp.shotAge = last.shotAge + (Time.unscaledTime - lastStateTime);
            inp.ads = last.ads ? 1f : 0f;
            inp.reloading = last.reloading;
            body.input = inp;
        }

        /// <summary>Il manichino di riserva (senza i modelli dei personaggi): gambe che oscillano, accovacciato, a terra, morto.</summary>
        void AnimateMannequin(float dt, float v)
        {
            walkPhase += dt * (3f + v * 1.6f);
            float swing = Mathf.Sin(walkPhase) * 32f * Mathf.Clamp01(v / 2.5f);
            if (legL != null) { legL.localRotation = Quaternion.Euler(swing, 0f, 0f); legR.localRotation = Quaternion.Euler(-swing, 0f, 0f); }
            // accovacciato: piu' basso; morto: a terra
            float targetScale = last.crouch ? 0.72f : 1f;
            var vs = visual.localScale;
            visual.localScale = new Vector3(1f, Mathf.Lerp(vs.y, targetScale, 1f - Mathf.Exp(-10f * dt)), 1f);
            // a terra: semisdraiato sul fianco, il busto ancora su; morto: disteso
            Quaternion pose = !last.alive ? Quaternion.Euler(-88f, 0f, 0f) : last.downed ? Quaternion.Euler(-62f, 0f, 14f) : Quaternion.identity;
            Vector3 lift = !last.alive ? new Vector3(0f, 0.18f, 0f) : last.downed ? new Vector3(0f, 0.12f, -0.15f) : Vector3.zero;
            visual.localRotation = Quaternion.Slerp(visual.localRotation, pose, 1f - Mathf.Exp(-8f * dt));
            visual.localPosition = Vector3.Lerp(visual.localPosition, lift, 1f - Mathf.Exp(-8f * dt));
        }

        void OnDestroy()
        {
            Targets.Remove(this);
            Enemy.OnTargetGone(this);            // chi lo seguiva sceglie un altro bersaglio
            if (pooled != null) pooled.wanted = false;
        }
    }
}
