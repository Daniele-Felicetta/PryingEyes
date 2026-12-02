using Production.Weapons;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>Quake-style FPS controller: WASD, sprint, crouch/slide, jump (coyote+buffer), lean vero (Q/E), mouse look,
    /// rinculo della visuale con ritorno.
    /// Il lean e' un'inclinazione del busto attorno al bacino: la testa sporge di ~40 cm e si inclina di ~20 gradi, la
    /// collisione impedisce di entrare nei muri e i nemici vedono e colpiscono il corpo dove si trova davvero (LeanedPoint).</summary>
    [RequireComponent(typeof(CharacterController))]
    public partial class PlayerController : MonoBehaviour
    {
        [Header("Move")]
        // ritmo da COD Zombies: camminata lenta, sprint breve, poca inerzia
        public float walk = 3.9f, sprint = 5.9f, crouchSpeed = 2.2f;
        public float accelGround = 20f, accelAir = 6f, friction = 8.5f;
        public float jumpVel = 4.6f, gravity = 17.5f;
        public float heightStand = 1.75f, heightCrouch = 1.15f, eyeStand = 1.62f, eyeCrouch = 1.02f;
        // radianti per unità di "Mouse X" (= pixel x 0.1 nell'Input Manager): 0.021 = 0.0021 rad/pixel come nel web.
        // Prima era 1.2, cioè circa 57 volte più sensibile del web.
        public float sens = 0.021f;

        [Header("Lean")]
        public float leanAngle = 26f;          // inclinazione del busto a lean pieno (gradi)
        public float leanSlide = 0.11f;        // spostamento laterale in piu' (m): il corpo scivola oltre l'angolo
        public float leanRoll = 19f;           // inclinazione della visuale (gradi)
        public float leanPivot = 0.88f;        // altezza del bacino (m): il busto ruota attorno a questo punto
        public float leanSpeed = 9f;
        public float leanHeadRadius = 0.17f;   // la testa non entra nei muri

        [Header("Life")]
        public float hp = 100f, shield = 50f;
        public bool alive = true;
        /// <summary>Durante i cambi di piano: nessun danno.</summary>
        public bool invulnerable;
        /// <summary>Solo per il bot di prova: direzione del mondo in cui camminare (zero = fermo).</summary>
        public static Vector3 botDir;
        /// <summary>Solo per il bot rigoroso (-botstrict): se non e' zero il giocatore guarda in quella direzione (come chi mira a cio' che
        /// vuole usare), mentre botDir resta il movimento.</summary>
        public static Vector3 botLook;
        /// <summary>Solo per le prove (-autotest): tiene premuto il tasto per accovacciarsi (il passaggio basso della stanza segreta).</summary>
        public static bool botCrouch;
        /// <summary>Solo per le prove (-autotest): tiene premuto il tasto della corsa (le scale della cattedrale di corsa: -desertonly scale).</summary>
        public static bool botSprint;
        /// <summary>Solo per le prove: lean forzato (-1 sinistra, +1 destra); NaN = usa la tastiera.</summary>
        public static float debugLean = float.NaN;
        float lastDamage = -99f, respawnT = 0f;
        /// <summary>Vita massima: 100, 150 con Pelle di pietra (Perks.cs). I secondi che restano di tregua dopo una Rinascita sul posto.</summary>
        public PlayerPerks PerkState { get; } = new PlayerPerks();
        /// <summary>I due grimori della stanza segreta: magie, sigilli, essenza (MagicState; MagicCaster li usa).</summary>
        public MagicState Arcana { get; } = new MagicState();
        public float MaxHp => PerkState.MaxHp;
        float reviveInv;
        public bool Reviving => reviveInv > 0f;
        internal static bool DesertCheatsAvailable => Deserto.DesertMode.OnSurface && !Coop.Active;
        internal bool CheatFlight { get; private set; }
        internal bool CheatInvulnerability { get; set; }

        internal void SetCheatFlight(bool enabled)
        {
            if (CheatFlight == enabled) return;
            CheatFlight = enabled;
            ResetSwimming();
            CancelMantle();
            vel = Vector3.zero;
            slide = false;
            coyote = jumpBuf = 0f;
        }

        void ResetCheats()
        {
            SetCheatFlight(false);
            CheatInvulnerability = false;
        }

        [Header("Refs")]
        public Weapon weapon;
        public Transform cam;
        public HUD hud;

        CharacterController cc;
        public float BodyHeight => cc != null ? cc.height : heightStand;
        Vector3 vel;
        [SerializeField] Vector3 spawnPos = new Vector3(0, 0.1f, 19f);
        int lastStep;

        // rinculo della visuale (gradi): il bersaglio sale a ogni colpo e rientra; la visuale lo segue
        readonly ViewRecoil viewRecoil = new ViewRecoil();
        float simYaw, simPitch;

        /// <summary>Superficie sotto i piedi per il suono dei passi: 0 marmo, 1 moquette, 2 legno del soppalco.
        /// Le moquette non hanno collider (sono solo disegnate): si riconoscono dai rettangoli di HotelBuilder.</summary>
        int Surface()
        {
            Vector3 p = transform.position;
            if (GameManager.proc)
            {
                var fd = Proc.FloorDirector.I;
                var room = fd != null && fd.cur != null ? fd.cur.RoomAt(p) : null;
                if (room != null) return Proc.FloorBuilder.Surface(room, fd.cur.plan.theme);
                if (OnOutdoorTerrain(p))
                {
                    var biome = Deserto.DesertBiomes.At(p.x, p.z, Deserto.DesertWorld.Seed).Dominant;
                    return biome == Deserto.Biome.Desert ? 3 : biome == Deserto.Biome.Ice ? 5 : 4;
                }
                return 0;
            }
            if (p.y > 3.5f) return 2;
            bool In(float x0, float x1, float z0, float z1) => p.x > x0 && p.x < x1 && p.z > z0 && p.z < z1;
            if (In(-18f, -2f, -11f, 19f) || In(21f, 27f, -14f, 6f)) return 1;
            return 0;
        }

        static bool OnOutdoorTerrain(Vector3 p) => Deserto.DesertMode.Active &&
            Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var under, 1.2f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) &&
            Deserto.DesertTerrain.IsSand(under.collider);

        float GroundTraction()
        {
            if (!Deserto.DesertMode.Active) return 1f;
            var p = transform.position;
            int seed = Deserto.DesertWorld.Seed;
            var biome = Deserto.DesertBiomes.At(p.x, p.z, seed);
            if (biome.Ice < 0.42f) return 1f;
            float slick = Deserto.DesertBiomes.IceSheet(p.x, p.z, seed, biome);
            return slick > 0.38f && OnOutdoorTerrain(p) ? Mathf.Lerp(1f, 0.29f, Mathf.InverseLerp(0.38f, 0.90f, slick)) : 1f;
        }

        /// <summary>Footstep surface: stone, carpet, wood, sand, grass or snow.</summary>
        public int FootSurface => Surface();

        /// <summary>Sposta il giocatore senza cambiare il punto di rinascita.</summary>
        public void Teleport(Vector3 p)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
#if !PE_DISTRIBUTION_BUILD
            // diagnostica delle prove: un pilota gia' in sella da piu' di mezzo secondo non dovrebbe essere spostato di decine di metri; se succede, il registro dice da dove e chi l'ha chiamato
            if (Riding && Time.time - rideMountedAt > 0.5f && (p - transform.position).sqrMagnitude > 225f)
                Debug.Log($"[PryingEyes] teleporto in sella: da {transform.position:F1} a {p:F1}, chiamato da:\n{new System.Diagnostics.StackTrace(1, false)}");
#endif
            ResetSwimming();
            CancelMantle();
            cc.enabled = false;
            transform.position = p;
            cc.enabled = true;
            vel = Vector3.zero;
            Enemy.IgnorePlayerBodies();      // riaccendere il controller cancella le coppie che i volanti ignoravano
        }

        /// <summary>Sposta il punto di (ri)nascita e ci porta subito il giocatore (usato dal bot per il soppalco).</summary>
        public void SetSpawn(Vector3 p)
        {
            ResetCheats();
            spawnPos = p;
            spawnOnIsland = Deserto.DesertIslandBody.LocalIfOn(p);          // born on the flying island: the world place of the spawn moves with it (Respawn makes it again)
            if (cc == null) cc = GetComponent<CharacterController>();
            ResetSwimming();
            CancelMantle();
            cc.enabled = false;              // con il controller acceso la posizione impostata a mano non vale
            transform.position = p;
            cc.enabled = true;
            vel = Vector3.zero;
            Enemy.IgnorePlayerBodies();
        }

        /// <summary>Per la componente furtiva: come si muove il giocatore adesso (velocita' orizzontale, corsa, accovacciato).</summary>
        public float SpeedH { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsSliding => slide;

        public float yaw = Mathf.PI, pitch, lean, bobPhase;
        float coyote, jumpBuf, eyeH, fovKick;
        bool crouch;

        // ------------------------------------------------------------------ lean
        Vector3 Right() => new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));

        /// <summary>Spostamento laterale (m, verso destra) a quell'altezza dal suolo, col lean attuale: il bacino sta fermo,
        /// piu' su si sporge di piu'.</summary>
        float LeanLateral(float h)
        {
            float th = lean * leanAngle * Mathf.Deg2Rad;
            float arm = Mathf.Max(0f, h - leanPivot);
            return arm * Mathf.Sin(th) + lean * leanSlide * Mathf.Clamp01(arm / Mathf.Max(0.1f, eyeStand - leanPivot));
        }

        /// <summary>Dove si trova davvero il corpo del giocatore a quell'altezza (m dai piedi): usato dai nemici per vedere e
        /// colpire; con il lean la testa sporge dal riparo, il bacino no.</summary>
        public Vector3 LeanedPoint(float h) => LeanedPointFor(transform.position, yaw, lean, h);

        /// <summary>Lo stesso per un altro giocatore (un compagno in cooperativa: piedi, direzione e lean arrivano dalla rete), con le stesse misure.</summary>
        public Vector3 LeanedPointFor(Vector3 feet, float yawR, float leanV, float h)
        {
            Vector3 p = feet + Vector3.up * h;
            if (Mathf.Abs(leanV) < 0.001f) return p;
            float th = leanV * leanAngle * Mathf.Deg2Rad;
            float arm = Mathf.Max(0f, h - leanPivot);
            float lateral = arm * Mathf.Sin(th) + leanV * leanSlide * Mathf.Clamp01(arm / Mathf.Max(0.1f, eyeStand - leanPivot));
            Vector3 right = new Vector3(Mathf.Cos(yawR), 0f, -Mathf.Sin(yawR));
            return p + right * lateral - Vector3.up * (arm * (1f - Mathf.Cos(th)));
        }

        /// <summary>Quanto lean (0..1) si puo' fare dal lato 'sign' (+1 destra) senza che la testa entri in un muro.</summary>
        float LeanRoom(float sign)
        {
            float reach = (eyeStand - leanPivot) * Mathf.Sin(leanAngle * Mathf.Deg2Rad) + leanSlide;
            Vector3 start = transform.position + Vector3.up * Mathf.Max(eyeH, 1.0f);
            Vector3 dir = Right() * sign;
            if (Physics.SphereCast(start, leanHeadRadius, dir, out RaycastHit hit, reach + 0.04f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore))
                return Mathf.Clamp01((hit.distance - 0.01f) / reach);
            return 1f;
        }

        // ------------------------------------------------------------------ rinculo
        /// <summary>Scatto della visuale a ogni colpo (gradi: v verso l'alto, h verso destra) e velocita' con cui rientra.</summary>
        /// <summary>Scossone della visuale per un'esplosione vicina: piu' forte da vicino, nullo oltre 'radius' metri.</summary>
        public void Shake(Vector3 at, float strength = 1f, float radius = 12f)
        {
            if (cam == null || !alive) return;
            float d = Vector3.Distance(cam.position, at);
            if (d >= radius) return;
            float k = (1f - d / radius); k *= k * strength * GameSettings.Motion;
            Kick(2.4f * k, Random.Range(-1f, 1f) * 1.6f * k, 8f);
            fovKick += 4f * k;
        }

        /// <summary>Un colpo di campo visivo (gradi in piu' che rientrano da soli): il lancio di una magia, il Passo d'Ombra.</summary>
        public void FovPunch(float deg) { fovKick += deg * GameSettings.Motion; }

        public void Kick(float v, float h, float recover)
        {
            viewRecoil.Kick(v, h, recover);      // il tetto della salita (~20 gradi) e il limite laterale sono del pacchetto delle armi
        }

        public float ViewKickPitch => viewRecoil.Pitch;
        /// <summary>Solo per le prove: ferma la rotazione automatica dell'autotest (le foto devono guardare dove le voglio io).</summary>
        public static bool holdLook;
        public float LeanRoomPublic(float sign) => LeanRoom(sign);

        void Awake()
        {
            // riallinea i valori serializzati nella scena al ritmo lento da orda
            walk = 3.9f; sprint = 5.9f; crouchSpeed = 2.2f;
            accelGround = 20f; accelAir = 6f; friction = 8.5f;
            jumpVel = 4.6f; gravity = 17.5f;
            PerkState.Changed += OnPerksChanged;
            cc = GetComponent<CharacterController>();
            cc.minMoveDistance = 0f;       // con 10.000 fps (batchmode) 4 m/s sono 0,4 mm a fotogramma: sotto il minimo di default (1 mm) non ci si muoveva
            PlayerAvoidance.Bind(gameObject, Seats.TargetFor(this));       // nello split screen ogni corpo ha il suo bersaglio
            eyeH = eyeStand;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (GameManager.autoTest) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        // Split screen (Seats.cs): i punti d'ingresso di Unity girano a nome del posto del giocatore (per il posto 0 non cambia niente)
        void Start() { using (Seats.Enter(this)) StartBody(); }
        void Update() { using (Seats.Enter(this)) UpdateBody(); }

        void StartBody()
        {
            StartupTrace.Mark("giocatore: Start");
            Equipment.Ensure(this);          // acquasanta e carillon (Z, 4)
            StartupTrace.Mark("giocatore: equipaggiamento");
            MagicCaster.Ensure(this);        // la mano sinistra: magie (3, rotella) e sigilli sull'arma (3 tenuto)
            StartupTrace.Mark("giocatore: magie");
            Prove.Ensure(gameObject);        // le prove delle ondate
            Debug.Log("[PryingEyes] player boot: cam=" + (cam != null) + " weapon=" + (weapon != null)
                + " hud=" + (hud != null) + " gunBound=" + (weapon != null && weapon.IsBound));
            StartupTrace.Mark("giocatore pronto");
        }

        void UpdateBody()
        {
            if ((CheatFlight || CheatInvulnerability) && (!DesertCheatsAvailable || !alive || Downed)) ResetCheats();
            if (cam == null || weapon == null || (GameMenu.Blocked && !Coop.Active)) return;
            float dt = Time.deltaTime;
            TickSurvival(dt);
            if (Riding && (!alive || Downed)) AbortRide();          // a terra o morti si lascia la moto dov'e' (PlayerController.Ride.cs)
            if (!alive)
            {
                if (Swimming || swimHandsBlend > 0f) ResetSwimming();
                if (Mantling) EndMantle(false);
                if (OnRope) EndRope(RopeEnd.Fall);
                ResetSlide();
                if (ThirdPersonView.Count > 0) ThirdPersonView.Suspend(this);
                respawnT -= dt;
                if (respawnT <= 0f) Respawn();
                return;
            }
            bool inputEnabled = !GameMenu.Blocked;
            if (Downed && OnRope) EndRope(RopeEnd.Fall);          // a hand that cannot hold lets go (the island's rope, PlayerController.Rope.cs)
            if (Downed) { DownedTick(dt, inputEnabled); if (!alive || !Downed) return; }

            // --- mouse look (camera faces +z at yaw 0; movement basis must match) ---
            float ms = sens * GameSettings.Sensitivity * weapon.SensMult;
            float touchSens = 4f * GameSettings.Sensitivity * weapon.SensMult, padSens = GameSettings.PadSensitivity * weapon.SensMult * dt;
            float mouseY = SeatInput.GetAxis("Mouse Y") * (GameSettings.InvertMouseY ? -1f : 1f);          // Impostazioni > Comandi: asse Y invertito
            float padY = PadControls.LookRate.y * (GameSettings.InvertPadY ? -1f : 1f);
            float dYaw = inputEnabled ? SeatInput.GetAxis("Mouse X") * ms + TouchControls.Look.x * touchSens + PadControls.LookRate.x * padSens : 0f;
            float dPitch = inputEnabled ? -mouseY * ms - TouchControls.Look.y * touchSens - padY * padSens : 0f;
            yaw += dYaw;
            pitch += dPitch;
            pitch = Mathf.Clamp(pitch, -1.5f, 1.5f);
            Vector2 lookDelta = new Vector2(dYaw * Mathf.Rad2Deg, -dPitch * Mathf.Rad2Deg);

            // --- input ---
            float f = inputEnabled ? (SeatInput.GetKey(KeyCode.W) ? 1 : 0) - (SeatInput.GetKey(KeyCode.S) ? 1 : 0) + TouchControls.Move.y : 0f;
            float s = inputEnabled ? (SeatInput.GetKey(KeyCode.D) ? 1 : 0) - (SeatInput.GetKey(KeyCode.A) ? 1 : 0) + TouchControls.Move.x : 0f;
            if (inputEnabled && GameManager.autoTest && !holdLook)
            {
                var e = Enemy.Nearest(transform.position);
                if (e != null)
                {
                    Vector3 aim = (e.AimPoint - cam.position).normalized;
                    yaw = Mathf.Atan2(aim.x, aim.z);
                    pitch = -Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f));
                }
                else if (botLook.sqrMagnitude > 0.01f)
                {
                    yaw = Mathf.MoveTowardsAngle(yaw * Mathf.Rad2Deg, Mathf.Atan2(botLook.x, botLook.z) * Mathf.Rad2Deg, 220f * dt) * Mathf.Deg2Rad;
                    pitch = Mathf.MoveTowards(pitch, -Mathf.Asin(Mathf.Clamp(botLook.normalized.y, -1f, 1f)), 3f * dt);
                }
                else if (botDir.sqrMagnitude > 0.01f)
                    yaw = Mathf.MoveTowardsAngle(yaw * Mathf.Rad2Deg, Mathf.Atan2(botDir.x, botDir.z) * Mathf.Rad2Deg, 220f * dt) * Mathf.Deg2Rad;
                else { yaw += 0.8f * dt; }
                if (botDir.sqrMagnitude > 0.01f)
                {
                    f = Vector3.Dot(botDir, new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)));
                    s = Vector3.Dot(botDir, new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw)));
                }
            }
#if !PE_DISTRIBUTION_BUILD
            if (inputEnabled && GameManager.autoTest && parkourTestDirection is Vector3 testDirection)
            {
                f = Vector3.Dot(testDirection, new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)));
                s = Vector3.Dot(testDirection, Right());
            }
#endif
            // in sella (moto del deserto) il corpo non cammina: la guida, la camera e le collisioni stanno in PlayerController.Ride.cs
            if (Riding) { RideTick(dt, f, s, inputEnabled, lookDelta); return; }
            bool wading = UpdateWater(out float waterSurface, out float lakeDepth);
            bool crouchKey = SeatInput.GetKey(KeyCode.C) || SeatInput.GetKey(KeyCode.LeftControl);
            bool sprintKey = SeatInput.GetKey(KeyCode.LeftShift) || SeatInput.GetKey(KeyCode.RightShift);
            if (!CheatFlight && !Swimming) ToggleKeys(inputEnabled, f, ref crouchKey, ref sprintKey);
            bool diveHeld = inputEnabled && (crouchKey || SeatInput.GetKey(KeyCode.RightControl) || TouchControls.DescendHeld);
            bool wantCrouch = !CheatFlight && (inputEnabled ? crouchKey || TouchControls.Held(TouchControls.Action.Crouch) || (GameManager.autoTest && botCrouch) : crouch);
            bool sprintInput = !CheatFlight && !wading && inputEnabled && (sprintKey || TouchControls.Held(TouchControls.Action.Sprint) || (GameManager.autoTest && botSprint)) && f > 0;
            bool wantSprint = sprintInput && !wantCrouch
                              && !(weapon.Def.zoom >= 3.9f && weapon.ads > 0.5f);   // con l'ottica forte in mira Shift tiene il fiato
            bool jumpPressed = !CheatFlight && inputEnabled && (SeatInput.GetKeyDown(KeyCode.Space) || TouchControls.Down(TouchControls.Action.Jump));
            bool jumpHeld = !CheatFlight && inputEnabled && (SeatInput.GetKey(KeyCode.Space) || TouchControls.Held(TouchControls.Action.Jump));
#if !PE_DISTRIBUTION_BUILD
            jumpPressed |= inputEnabled && GameManager.autoTest && parkourTestJump;
            jumpHeld |= inputEnabled && GameManager.autoTest && parkourTestGlide;
            parkourTestJump = false;
#endif
            if (jumpPressed && !Swimming) jumpBuf = OnClimbWall ? 0.26f : 0.15f; else jumpBuf -= dt;
            if (Downed) { wantCrouch = true; sprintInput = false; wantSprint = false; jumpBuf = 0f; }      // a terra: niente corsa ne' salto
            bool grapplePressed = ReadGrappleKey(inputEnabled);
            // la corda dell'isola volante (PlayerController.Rope.cs): il verricello porta su o giu'; se la lascia, da qui in poi si cammina o si cade come sempre
            if (OnRope) RopeStep(dt, f, wantCrouch, inputEnabled, ref jumpPressed, ref grapplePressed);

            ReadGrapple(inputEnabled, grapplePressed, jumpPressed, dt);
            bool grappleMovement = GrappleAttached;
            Vector3 hv = new Vector3(vel.x, 0, vel.z);
            bool jumpFromSlide = slide && jumpBuf > 0f && (cc.isGrounded || coyote > 0f);
            UpdateSlide(dt, !Downed && !Swimming && !wading && !CheatFlight && !grappleMovement &&
                !Mantling && !OnClimbWall && !Gliding && !OnRope, cc.isGrounded, wantCrouch, sprintInput, hv.magnitude);
            // Non espandere la capsula se il soffitto impedisce di rialzarsi.
            if (!crouch && !slide && !OnRope && cc.height < heightStand - 0.01f)
            {
                float radius = Mathf.Max(0.01f, cc.radius - cc.skinWidth);
                Vector3 bottom = transform.position + Vector3.up * (cc.height - radius);
                Vector3 top = transform.position + Vector3.up * (heightStand - radius);
                if (Physics.CheckCapsule(bottom, top, radius, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) crouch = true;
            }

            var wd = weapon.Def;
            float maxSpeed = (crouch && !slide) ? crouchSpeed : (wantSprint && !slide ? sprint : walk);
            maxSpeed *= wd.moveMult;
            if (wading) maxSpeed *= 0.72f;
            maxSpeed *= Mathf.Lerp(1f, wd.adsMoveMult, weapon.ads);
            if (weapon.reloading && wd.style != ReloadStyle.Tube) maxSpeed *= 0.92f;
            if (sedT > 0f) maxSpeed *= 0.55f;       // sedativo dell'infermiere
            if (Downed) maxSpeed = Mathf.Min(maxSpeed, CrawlSpeed);

            // wish dir (yaw plane): forward = (sin yaw, 0, cos yaw) to match camera
            float sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
            Vector3 wish = new Vector3(sin * f + cos * s, 0, cos * f - sin * s);
            float wishAmount = Mathf.Clamp01(wish.magnitude);
            wish = wish.normalized;
            maxSpeed *= wishAmount; // lo stick regola la velocità, non la lunghezza della base usata dall'accelerazione

            float dive = jumpHeld ? -1f : diveHeld ? 1f : 0f;
#if !PE_DISTRIBUTION_BUILD
            if (GameManager.autoTest && swimTestVertical != 0f) dive = swimTestVertical;
#endif
            if (grappleMovement) MoveGrapple(dt, wish * wishAmount);
            else if (Swimming) SwimMove(waterSurface, lakeDepth, wish, wishAmount, dive, dt);
            else if (CheatFlight)
            {
                bool up = inputEnabled && (SeatInput.GetKey(KeyCode.Space) || TouchControls.Held(TouchControls.Action.Jump));
                bool down = inputEnabled && (SeatInput.GetKey(KeyCode.LeftControl) || SeatInput.GetKey(KeyCode.RightControl) || TouchControls.DescendHeld);
                Vector3 flight = wish * wishAmount + Vector3.up * ((up ? 1f : 0f) - (down ? 1f : 0f));
                vel = Vector3.ClampMagnitude(flight, 1f) * 12f;
            }
            else if (OnRope || Mantling || jumpFromSlide) { } // Preserve the entry velocity until the traversal moves the body (on the rope, the rope moves it).
            else if (slide) MoveSlide(hv, wish, wishAmount, dt);
            else if (cc.isGrounded)
            {
                float grip = GroundTraction();
                float speed = hv.magnitude;
                if (wish.sqrMagnitude < 0.01f)
                {
                    float ns = Mathf.Max(0f, speed - speed * friction * (landCarryT > 0f ? Deserto.DesertLanding.CarryFriction : 1f) * grip * dt);          // atterrato di corsa si rallenta piano (PlayerController.Landing.cs)
                    if (speed > 0.01f) { vel.x *= ns / speed; vel.z *= ns / speed; }
                }
                else
                {
                    float cur = vel.x * wish.x + vel.z * wish.z;
                    float add = maxSpeed - cur;
                    if (add > 0f)
                    {
                        float acc = Mathf.Min(accelGround * grip * dt * maxSpeed, add);
                        vel.x += wish.x * acc; vel.z += wish.z * acc;
                    }
                    else if (add < 0f)
                    {
                        float brake = Mathf.Min(-add, (landCarryT > 0f ? Deserto.DesertLanding.CarryBrake : accelGround * maxSpeed) * grip * dt);
                        vel.x -= wish.x * brake; vel.z -= wish.z * brake;
                    }
                    Vector3 lat = new Vector3(-wish.z, 0, wish.x);
                    float latV = vel.x * lat.x + vel.z * lat.z;
                    float k = Mathf.Min(1f, 10f * grip * dt);
                    vel.x -= lat.x * latV * k; vel.z -= lat.z * latV * k;
                }
            }
            else
            {
                float cur = vel.x * wish.x + vel.z * wish.z;
                float add = maxSpeed * 0.9f - cur;
                if (add > 0f && wish.sqrMagnitude > 0.01f)
                {
                    float acc = Mathf.Min(accelAir * dt * maxSpeed, add);
                    vel.x += wish.x * acc; vel.z += wish.z * acc;
                }
                vel.x *= 1f - 0.08f * dt; vel.z *= 1f - 0.08f * dt;
            }

            if (CheatFlight) MoveBody(dt);
            else if (!Swimming && !grappleMovement && !OnRope)
            {
                vel.y -= gravity * dt;
                vel.y = Mathf.Max(vel.y, -22f);
                if (cc.isGrounded) coyote = 0.13f; else coyote -= dt;
                // scavalcare (PlayerController.Mantle.cs): Salto davanti a un ostacolo basso lo supera; dopo un salto normale, contro il
                // bordo di uno appena piu' alto andando avanti, ci si aggrappa
                Vector3 facing = new Vector3(sin, 0f, cos);
                bool dropPressed = OnClimbWall && (SeatInput.GetKeyDown(KeyCode.C) || SeatInput.GetKeyDown(KeyCode.LeftControl) || TouchControls.Down(TouchControls.Action.Crouch));
                parkourHurry = inputEnabled && (sprintKey || TouchControls.Held(TouchControls.Action.Sprint));          // il tasto della corsa tenuto: ci si arrampica piu' in fretta (ParkourPace.HurryScale)
#if !PE_DISTRIBUTION_BUILD
                parkourHurry |= GameManager.autoTest && parkourTestHurry;
#endif
                bool climbMovement = ParkourStep(dt, inputEnabled, dropPressed, f, s, wish, facing);
                UpdateWingsuit(dt, jumpHeld && !wading && !GrappleLive, wantCrouch, facing);
                if (!climbMovement)
                {
                    Vector3 approach = wishAmount > 0.15f ? wish : facing;
                    if (!Gliding && !Mantling && inputEnabled && jumpBuf > 0f && TryMantle(approach)) { }
                    else if (!Gliding && !Mantling && inputEnabled && jumpBuf > 0f && (cc.isGrounded || coyote > 0f))
                    {
                        vel.y = jumpVel * (crouch ? 0.92f : 1f);
                        coyote = 0f; jumpBuf = 0f; slide = false;
                        mantleWindow = Deserto.DesertMode.Active ? 0.4f : 0f;
                    }
                    else if (!Gliding && !Mantling && inputEnabled && jumpBuf > 0f && TryAirJump(wish)) { }
                    else if (!Gliding && !Mantling && mantleWindow > 0f && !Downed)
                    {
                        mantleWindow -= dt;
                        if (!cc.isGrounded && f > 0.1f) TryMantle(approach);
                    }

                    if (Mantling) MantleTick(dt);
                    else MoveBody(dt);
                }
            }
            // atterraggi del deserto: si sentono, la velocita' si porta dietro, dopo il salto dalla moto si rotola (PlayerController.Landing.cs)
            LandingTick(dt, !CheatFlight && !Swimming && !grappleMovement && !Mantling && !OnClimbWall && !OnRope);

            // --- lean: Q a sinistra, E a destra; non in corsa ne' in scivolata, non nei muri ---
            float leanWant = 0f;
            if (inputEnabled && !Swimming && !slide && !wantSprint && !Downed && !OnClimbWall && !Gliding && !OnRope) leanWant = float.IsNaN(debugLean) ? (SeatInput.GetKey(KeyCode.E) || TouchControls.Held(TouchControls.Action.Right) ? 1f : 0f) - (SeatInput.GetKey(KeyCode.Q) || TouchControls.Held(TouchControls.Action.Left) ? 1f : 0f) : debugLean;
            float room = leanWant != 0f ? LeanRoom(leanWant) : 1f;
            float leanTarget = leanWant * room;
            // se la testa e' gia' contro un muro rientra piu' in fretta
            float ls = Mathf.Abs(leanTarget) < Mathf.Abs(lean) ? leanSpeed * 1.4f : leanSpeed;
            lean += (leanTarget - lean) * Mathf.Min(1f, ls * dt);
            if (Mathf.Abs(lean) < 0.0005f) lean = 0f;

            // --- rinculo della visuale ---
            viewRecoil.Advance(dt);

            // --- camera ---
            float hs = new Vector2(vel.x, vel.z).magnitude;
            Vector3 right = new Vector3(cos, 0f, -sin);
            float slideFov = SlideView(hs, right, dt);
            SpeedH = hs;
            IsSprinting = wantSprint && !slide && !grappleMovement && hs > 1f;
            IsCrouching = crouch || slide;
            float motion = GameSettings.Motion;
            float bobAmp = (Swimming || Mantling || OnClimbWall || OnRope ? 0f : crouch ? 0.45f : 1f)
                * (1f - slideView) * (1f - weapon.ads * 0.8f) * Mathf.Min(1f, hs / 6f) * motion;
            bobPhase += dt * (4f + hs * 1.35f) * (cc.isGrounded ? 1f : 0.15f);
            // un passo per ogni ciclo del dondolio (bobY = sin(2*fase): un ciclo ogni pi greco di fase)
            int stepIdx = Mathf.FloorToInt(bobPhase / Mathf.PI);
            if (stepIdx != lastStep)
            {
                lastStep = stepIdx;
                if (!Swimming && !slide && !Mantling && !OnClimbWall && cc.isGrounded && hs > 1.2f)
                {
                    int surf = Surface();
                    float stepVol = Mathf.Lerp(0.16f, 0.38f, Mathf.Clamp01(hs / 8f)) * (crouch ? 0.5f : 1f);
                    // nelle pozze delle saline (un velo d'acqua sul sale) il passo e' uno sciacquio: niente polvere e niente impronte
                    bool wetStep = wading || (surf == 3 && Deserto.DesertWorld.Brine(transform.position.x, transform.position.z) > 0.5f);
                    if (wading) Deserto.DesertLakeSurface.Contact(SurfacePoint(transform.position, waterSurface), -wish, stepVol, true);
                    else if (wetStep) Sfx.UI(SoundBank.Splash, stepVol * 1.6f, Random.Range(0.92f, 1.08f));
                    else Synth.Step(surf, stepVol);
                    if (surf == 3 && !crouch && !wetStep) Deserto.DesertDust.Footstep(transform.position, hs, wantSprint);       // sulla sabbia ogni passo alza un po' di polvere
                    if (surf == 3 && !wetStep) Deserto.DesertPrints.Stamp(transform.position, new Vector3(vel.x, 0f, vel.z));      // e lascia la sua impronta, che il vento cancella in un minuto
                    // i preti sentono i passi: piu' lontano di corsa, quasi niente accovacciati o sulla moquette
                    float surfK = surf == 1 ? 0.6f : surf == 2 ? 1.1f : surf == 3 ? 1.0f : 1.15f;
                    float loud = crouch || slide ? 0.4f : wantSprint ? 1.6f : 0.95f;
                    Noise.Emit(transform.position, 6.8f * loud * surfK * PerkState.StepNoise, NoiseKind.Step);     // Passi di cenere: -40%
                }
            }
            float bobY = Mathf.Sin(bobPhase * 2f) * 0.032f * bobAmp;
            float bobX = Mathf.Cos(bobPhase) * 0.026f * bobAmp;
            float targetEye = Swimming ? Mathf.Lerp(eyeStand, 1.14f, SwimSubmersion) : Downed ? EyeDowned :
                Mathf.Lerp(crouch ? eyeCrouch : eyeStand, eyeCrouch, MantleTuck) - 0.12f * slideView * motion;
            eyeH += (targetEye - eyeH) * Mathf.Min(1f, 11f * dt);
            if (Mantling || slide || slideView > 0.01f) ClampTraversalEye();

            Camera c = cam.GetComponent<Camera>();
            // the chosen field of view, held under the ceiling across the picture (ViewField: nothing changes on 16:9, a very wide monitor gets a shorter angle top to bottom); in a window of
            // the split screen the shape is the one of its part on ITS monitor
            float viewAspect = SplitScreen.Active ? Seats.ViewAspect(Seats.Current, c.aspect) : c.aspect;
            float baseFov = ViewField.Standing(GameSettings.Fov, viewAspect);
            float grappleFov = grappleMovement || OnRope ? Mathf.InverseLerp(3f, 20f, OnRope ? Mathf.Abs(ropeSpeed) : vel.magnitude) * 5f : 0f;
            float moveFov = 7f * Mathf.Max(IsSprinting ? 1f : 0f, slideFov);
            // a sprint, a slide, the wings, the grapple and the kicks open the view a few degrees, up to a ceiling of their own; aiming never opens it and keeps the zoom of the weapon
            float targetFov = ViewField.Moving(baseFov, (moveFov + 5f * WingAmount + grappleFov + fovKick) * motion, viewAspect)
                - weapon.ads * (baseFov - ViewField.Aimed(wd.adsFov, GameSettings.Fov, baseFov));
            fovKick *= Mathf.Max(0f, 1f - 6f * dt);
            c.fieldOfView += (targetFov - c.fieldOfView) * Mathf.Min(1f, 10f * dt);

            float strafeLean = Mathf.Clamp(-(vel.x * cos - vel.z * sin) * 0.0035f, -0.035f, 0.035f);
            // lean: la testa si sposta davvero (busto che ruota attorno al bacino) e la visuale si inclina
            float th = lean * leanAngle * Mathf.Deg2Rad;
            float arm = Mathf.Max(0.1f, eyeH - leanPivot);
            float latOff = arm * Mathf.Sin(th) + lean * leanSlide;
            float drop = arm * (1f - Mathf.Cos(th));
            Vector3 stableEye = transform.position + right * latOff + Vector3.up * (eyeH - drop - landDrop) + ClimbEyeOffset;
            UpdateSwimAudio(stableEye.y);
            cam.position = stableEye + right * bobX + Vector3.up * bobY;
            float tilt = -lean * leanRoll + (Downed ? 9f : 0f) + mantleRoll + WingsuitRoll + landTilt;
            float lookPitch = pitch * Mathf.Rad2Deg - viewRecoil.Pitch + mantlePitch + landNod;
            float lookYaw = yaw * Mathf.Rad2Deg + viewRecoil.Yaw;
            float swimRoll = swimHandsBlend * (Mathf.Sin(SwimPhase * 2f * Mathf.PI) * SwimEffort * 1.65f - SwimTurn * 1.1f);
            float roll = (strafeLean * Mathf.Rad2Deg + 2.2f * slideView + slideBank + swimRoll) * motion + tilt;
            cam.rotation = Quaternion.Euler(lookPitch, lookYaw, roll);
            if (GameSettings.ThirdPerson || ThirdPersonView.Count > 0)
                ThirdPersonView.AfterEyePose(this, stableEye, new Vector3(lookPitch, lookYaw, tilt));

            // perk attivabile: il tempo degli effetti scorre in TickSurvival, anche nel menu cooperativo
            if (alive && !Downed && !GameMenu.Blocked && PerkState.Has(PerkId.Velo) && (SeatInput.GetKeyDown(KeyCode.H) || TouchControls.Down(TouchControls.Action.Velo)) && PerkState.TryVelo())
            {
                hud?.Toast("Il Velo ti avvolge: per cinque secondi ti vedono solo da vicino.");
                Sfx.UI(SoundBank.PerkVelo, 0.65f);
            }

            if (launchGrapple) LaunchGrapple();
            DrawParkourHands(dt);
            DrawGrapple();
            DrawRopeClamp();
            weapon.Tick(dt, (f > 0 && wantSprint && !OnClimbWall && !GrappleLive && !OnRope) || Mantling, hs, cc.isGrounded || Mantling || OnClimbWall || OnRope, crouch, lookDelta);
            hud?.SetBars(hp, shield);

            // --- armi sui muri: prompt + acquisto con F ---
            if (inputEnabled && !GameManager.autoTest && cam != null && !Downed)
            {
                bool onWall = WallBuy.Tick(cam);
                bool onThing = !onWall && Proc.Interact.Tick(cam);
                // con un compagno a terra qui vicino Usa serve a rialzarlo: niente acquisti per sbaglio
                bool parkourPrompt = ParkourPrompt();
                if (!ParkourHandsBusy && !OnRope && (SeatInput.GetKeyDown(KeyCode.F) || TouchControls.Down(TouchControls.Action.Use)) && FindDownedMate(out _, out _) == null)
                { if (onWall) WallBuy.TryBuy(); else if (onThing) Proc.Interact.TryUse(); }
                // dopo gli altri prompt (che cancellano la riga a ogni fotogramma): la presa alle spalle
                if (!onWall && !onThing && !parkourPrompt) Knife.I?.PromptTick();
            }
            // un compagno a terra qui vicino: tenendo Usa lo si rialza (la sua riga vince sugli altri prompt)
            if (!Downed && !ParkourHandsBusy && !OnRope && inputEnabled && (!GameManager.autoTest || testHoldUse))
                ReviveOthersTick(dt, testHoldUse || SeatInput.GetKey(KeyCode.F) || TouchControls.Held(TouchControls.Action.Use));
        }

        CollisionFlags MoveBody(float dt)
        {
            float targetHeight = Swimming ? Mathf.Lerp(heightStand, heightCrouch, SwimSubmersion) : crouch || slide ? heightCrouch : heightStand;
            cc.height = slide ? targetHeight : Mathf.Lerp(cc.height, targetHeight, 11f * dt);
            cc.center = new Vector3(0, cc.height / 2f, 0);
            Vector3 from = transform.position;
            var hit = cc.Move(vel * dt);
            SlideContact(from, hit, dt);
            WingsuitContact(hit);
            if (Deserto.DesertMode.Active && vel.y > 0f && (hit & CollisionFlags.Above) != 0) vel.y = 0f;
            return hit;
        }

        /// <summary>Secondi di sedativo rimasti: finché dura ti muovi al 55%. Lo dà la puntura dell'infermiere.</summary>
        public float sedT;

        void TickSurvival(float dt)
        {
            PerkState.Tick(dt);
            reviveInv = Mathf.Max(0f, reviveInv - dt);
            sedT = Mathf.Max(0f, sedT - dt);
            if (!alive || Downed) return;
            if (Time.time - lastDamage > 6f && shield < 50f) shield = Mathf.Min(50f, shield + 8f * dt);
            if (Time.time - lastDamage > 10f && hp < MaxHp) hp = Mathf.Min(MaxHp, hp + 3f * PerkState.MaxHpMult * dt);
        }

        public void Sedate(float seconds)
        {
            if (!alive || invulnerable || (CheatInvulnerability && DesertCheatsAvailable)) return;
            if (sedT <= 0f) hud?.Toast("Il sedativo ti appesantisce le gambe.");
            sedT = Mathf.Max(sedT, seconds);
        }

        public void Hurt(float dmg, Vector3? origin = null)
        {
            // in cooperativa la pausa non ferma il mondo, quindi non rende nemmeno immuni
            if (!alive || Downed || (GameMenu.Blocked && !Coop.Active) || invulnerable || reviveInv > 0f || (CheatInvulnerability && DesertCheatsAvailable)) return;
            lastDamage = Time.time;
            dmg *= 1.5f * Arcana.DamageTakenMult;          // Pelle di Runa: -35% per 2,5 s dopo una magia
            float absorbed = Mathf.Min(shield, dmg * 0.6f);
            shield -= absorbed;
            hp -= dmg - absorbed;
            hud?.DamageFlash(origin);
            hud?.SetBars(hp, shield);
            Synth.Hurt();
            Prove.OnHurt();
            Medals.OnHurt();
            // il colpo scuote la visuale
            Kick(1.2f, Random.Range(-1f, 1f) * 1.2f, 10f);
            if (hp <= 0f && PerkState.TakeRevive())
            {
                // Rinascita: ti rialzi sul posto con meta' vita e tre secondi di tregua; il libro si riaprira' al piano (o al giorno) dopo
                hp = MaxHp * 0.5f; shield = 50f; reviveInv = 3f;
                hud?.SetBars(hp, shield);
                hud?.Banner("Rinascita", $"Il libro ti rialza: {FloorAllowances.Once}.");
                hud?.Flash(new Color(0.55f, 1f, 0.62f), 0.9f, 0.65f);
                Sfx.UI(SoundBank.PerkRevive, 0.85f);
                return;
            }
            // a zero non si muore subito: si va a terra (PlayerController.Downed.cs) e un compagno, o tu stesso una volta per piano, ti rialza
            if (hp <= 0f) GoDown();
        }

        /// <summary>Un perk e' arrivato o e' andato perso: la vita massima puo' essere cambiata. Pelle di pietra riempie la vita nuova.</summary>
        public void OnPerksChanged(bool healToFull)
        {
            hp = healToFull ? MaxHp : Mathf.Min(hp, MaxHp);
            hud?.SetBars(hp, shield);
        }

        /// <summary>Cura (Sete di sangue): fino alla vita massima.</summary>
        public void Heal(float n)
        {
            if (!alive || n <= 0f) return;
            hp = Mathf.Min(MaxHp, hp + n);
            hud?.SetBars(hp, shield);
        }

        void Respawn()
        {
            alive = true; Downed = false; hp = MaxHp; shield = 50f; reviveInv = sedT = 0f;
            if (spawnOnIsland.HasValue && Deserto.DesertIslandBody.Active) spawnPos = Deserto.DesertIslandBody.I.WorldOf(spawnOnIsland.Value);
            SetSpawn(spawnPos);
            if (GameManager.proc) Proc.FloorDirector.I?.OnRespawn(); else yaw = Mathf.PI;
            pitch = 0f;
            lean = 0f; viewRecoil.Clear();
            // mantieni le armi comprate, con caricatore pieno e riserva almeno quella di partenza
            weapon.RespawnAmmo();
            Torch.I?.OnRespawn();
            Deserto.DesertBikes.ReturnHome(this);          // nel deserto la moto lasciata lontano torna dov'era nata
            hud?.SetBars(hp, shield);
            if (Seats.Split) return;
            Cursor.lockState = GameMenu.Blocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = GameMenu.Blocked;
            if (GameManager.autoTest) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
