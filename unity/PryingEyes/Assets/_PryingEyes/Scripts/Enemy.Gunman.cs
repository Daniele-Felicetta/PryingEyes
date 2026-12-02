using System.Collections.Generic;
using Production.Weapons;
using PryingEyes.Combat;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace PryingEyes
{
    /// <summary>The people who shoot back (2026-12-02): desert raiders and soldiers in powered suits, and the snipers of the same two kinds that stand on the towers
    /// (Deserto/Enemy.Sniper.cs). Their body is the survivors' skeleton under another skin (SurvivorBody over Resources/Gunmen/&lt;id&gt;), posed by code from what this
    /// component tells it, and the weapon in their hands is one of the player's. How they use it is numbers in Rules/Combat, checked by tools/combatlab: which weapon,
    /// a wind-up the player can see before the shot, the volley and the pause, the cone of every bullet, an aim that runs late behind a target on the move, and turns
    /// (only a couple fire at the same player at once). In co-op the host decides every shot; the others see the body aim and fire and hear it (Coop/Enemy.Net.cs).</summary>
    public partial class Enemy
    {
        public static bool IsGunman(EnemyType t) => t >= EnemyType.Predone && t <= EnemyType.SoldatoCecchino;
        public static bool IsSniper(EnemyType t) => t == EnemyType.PredoneCecchino || t == EnemyType.SoldatoCecchino;
        public static GunmanKind KindOf(EnemyType t) => t == EnemyType.Predone || t == EnemyType.PredoneCecchino ? GunmanKind.Predone : GunmanKind.Soldato;
        public static EnemyType GunmanType(GunmanKind kind, bool sniper = false) => kind == GunmanKind.Predone
            ? (sniper ? EnemyType.PredoneCecchino : EnemyType.Predone)
            : (sniper ? EnemyType.SoldatoCecchino : EnemyType.Soldato);

        /// <summary>A gunman's eyes over their feet, standing and crouched: they look and shoot from here.</summary>
        const float GunEyeHeight = 1.52f, CrouchedEyeHeight = 1.12f;
        const float ReloadSeconds = 2.2f;

        enum GunState { Ready, Aiming, Firing, Reloading }

        static readonly FireTurns fireTurns = new FireTurns();
        static int gunKeys;
        static readonly List<ITarget> struckWho = new List<ITarget>();
        static readonly List<float> struckHurt = new List<float>();

        SurvivorBody body;                      // only a gunman has one: the others walk with an Animator or a rig of their own
        Arm arm;
        WeaponDef gunDef;
        int gunIndex = -1, gunKey, rounds, magSize = 1, burstLeft;
        GunState gunState;
        readonly AimTrack gunTrack = new AimTrack(0.22f, 0.10f);
        ITarget trackedWho;                     // whose movements gunTrack follows
        float gunT, burstT, seenT, blindT = 9f, lookT, footT, shakenT, shotAge = 99f, aimPitch, gunStepT, seenHeight = 1.25f;
        bool gunSees, sawLast, crouched, gunFalls;
        Footwork footwork = Footwork.Hold;
        Vector3 footGoal;
        // the flash at the muzzle, made anew when the weapon in hand changes
        Transform flashHost;
        GameObject flashA, flashB;
        WeaponRig flashRig;
        float flashLeft;

        /// <summary>For the checks: how many shots this gunman has fired, and with what.</summary>
        public int ShotsFired { get; private set; }
        public string GunId => arm?.Id;
        public SurvivorBody GunBody => body;
        /// <summary>The rifle is up: taking aim or shooting.</summary>
        public bool TakingAim => gunState == GunState.Aiming || gunState == GunState.Firing;

        float EyeUp => crouched ? CrouchedEyeHeight : GunEyeHeight;

        // ------------------------------------------------------------------ birth
        /// <summary>A new root with the body of the kind under it: a capsule for the bullets and the ground, a sphere on the head for the head shot, the materials the hit
        /// flash whitens (not the lamps of the soldier's suit). A build without the model makes a monk instead.</summary>
        static GameObject BuildGunman(EnemyType t, out Material glow, out List<Material> flashes)
        {
            string id = KindOf(t) == GunmanKind.Predone ? "predone" : "soldato";
            var go = new GameObject(t.ToString());
            var made = SurvivorBody.CreateGunman(go.transform, id, HotelNav.EnemyLayer);
            if (made == null)
            {
                Debug.LogWarning("[PryingEyes] corpo del nemico armato mancante: " + id);
                Object.Destroy(go);
                return BuildMonaco(out glow, out flashes);
            }
            made.autoStep = false;                                  // posed from LateUpdate below, and no more once the body falls
            glow = null;
            flashes = new List<Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (!r.name.Contains("glow"))
                    foreach (var m in r.materials) flashes.Add(m);
            var trunk = go.AddComponent<CapsuleCollider>();
            trunk.radius = 0.30f; trunk.height = 1.62f; trunk.center = new Vector3(0f, 0.81f, 0f);
            if (made.Head != null)
            {
                var h = new GameObject("Testa") { tag = "Head" };
                h.transform.SetParent(made.Head, false);
                h.transform.position = made.Head.position + Vector3.up * 0.08f;
                h.AddComponent<SphereCollider>().radius = 0.135f / Mathf.Max(0.01f, h.transform.lossyScale.x);
            }
            return go;
        }

        void SetGunmanStats()
        {
            var kind = KindOf(type);
            hp = maxHp = Gunmen.Health(kind, IsSniper(type));
            speed = Gunmen.Speed(kind, Random.value);
            basePitch = Random.Range(0.97f, 1.08f);
            gunKey = ++gunKeys;
            body = GetComponentInChildren<SurvivorBody>();
            if (body != null) anim = null;                          // the survivors' prefab carries a stopped Animator: nothing to drive
        }

        /// <summary>The weapon, chosen at the first thought: in co-op from the network number, so that every machine puts the same one in their hands.</summary>
        void EnsureGun()
        {
            if (arm != null) return;
            Equip(Gunmen.ArmOf(Gunmen.Weapon(KindOf(type), IsSniper(type), netId >= 0 ? netId : Random.Range(0, 4096))));
        }

        void Equip(Arm a)
        {
            arm = a;
            gunIndex = WeaponDefs.IndexOf(a.Id);
            gunDef = gunIndex >= 0 ? WeaponDefs.All[gunIndex] : null;
            magSize = gunDef != null ? Mathf.Clamp(gunDef.mag, 5, 30) : 8;
            rounds = magSize;
        }

        // ------------------------------------------------------------------ on foot (alone, or on the host)
        void UpdateGunman(float dt, Vector3 gp)
        {
            EnsureGun();
            shotAge += dt;
            shakenT -= dt;
            bool hunting = alert == Alert.Hunting && !dormant && tgt.Alive;
            Vector3 feet = tgt.Feet;
            float hd = Flat(feet - gp).magnitude;
            Watch(dt, gp + Vector3.up * EyeUp, hunting);
            GunLegs(dt, gp, feet, hd, hunting);
            bool engaged = hunting && gunTrack.Has && (gunSees || blindT < 2.5f);
            GunFace(dt, engaged);
            Trigger(dt, hd, hunting);
            GunSteps(dt);
            FillBody(engaged);
        }

        /// <summary>Their own eyes, apart from what the rules of stealth say (awake in the desert they always know where the player is): to shoot there must be a clear line
        /// from the height of the weapon to the chest or the head, and the aim follows what it sees with a delay.</summary>
        void Watch(float dt, Vector3 eye, bool hunting)
        {
            if (trackedWho != tgt) { trackedWho = tgt; gunTrack.Reset(); seenT = 0f; gunSees = false; lookT = 0f; }
            lookT -= dt;
            if (lookT <= 0f)
            {
                lookT = 0.1f + Random.value * 0.05f;
                gunSees = hunting && SeeTarget(eye, tgt, out seenHeight);
            }
            if (!hunting) gunSees = false;
            if (gunSees)
            {
                seenT += dt; blindT = 0f;
                Vector3 p = tgt.LeanedPoint(seenHeight);
                gunTrack.Follow(p.x, p.y, p.z, dt);
                return;
            }
            blindT += dt;
            if (blindT > 0.35f) seenT = 0f;
            if (blindT > 1.5f) gunTrack.Reset();
        }

        static bool SeeTarget(Vector3 from, ITarget t, out float height)
        {
            float h = Mathf.Max(0.3f, t.BodyHeight);
            height = h * 0.72f;
            if ((t.Feet - from).sqrMagnitude > 185f * 185f) return false;
            if (HotelNav.ClearLine(from, t.LeanedPoint(height))) return true;
            height = h * 0.92f;
            return HotelNav.ClearLine(from, t.LeanedPoint(height));
        }

        /// <summary>Where the legs take them: patrolling and searching as everyone; hunting, closer until the weapon reaches and sees, back when too close, and otherwise
        /// standing or stepping aside. They plant their feet to aim and shoot.</summary>
        void GunLegs(float dt, Vector3 gp, Vector3 feet, float hd, bool hunting)
        {
            if (!hunting) { footT = 0f; GunWalk(moveGoal, speed * moveMul, moveHold); return; }
            footT -= dt;
            if (footT <= 0f || gunSees != sawLast)
            {
                sawLast = gunSees;
                footT = 0.8f + Random.value;
                footwork = Tactics.Choose(arm, hd, gunSees, Random.value);
                footGoal = FootGoal(footwork, gp, feet);
                repathT = 0f;
            }
            if (TakingAim) GunWalk(gp, 0f, true);
            else if (footwork == Footwork.Advance) GunWalk(moveGoal, speed * 1.35f, moveHold);
            else GunWalk(footGoal, speed * (footwork == Footwork.Retreat ? 1.15f : 0.85f), footwork == Footwork.Hold || Flat(footGoal - gp).magnitude < 0.45f);
        }

        Vector3 FootGoal(Footwork f, Vector3 gp, Vector3 feet)
        {
            if (f != Footwork.Retreat && f != Footwork.Strafe) return gp;
            Vector3 away = Flat(gp - feet);
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? 1f : -1f);
            Vector3 want = f == Footwork.Retreat ? gp + away * 4f + side * Random.Range(-1.5f, 1.5f) : gp + side * Random.Range(2f, 3.5f);
            return NavMesh.SamplePosition(want, out NavMeshHit h, 2f, HotelNav.EnemyMask) ? h.position : gp;
        }

        void GunWalk(Vector3 dest, float spd, bool hold)
        {
            if (!OnNav) { vel = Vector3.zero; return; }
            agent.speed = spd;
            agent.areaMask = HotelNav.EnemyMask;
            agent.isStopped = hold;
            if (hold) agent.velocity = Vector3.zero;
            else if (repathT <= 0f) { agent.SetDestination(dest); repathT = 0.25f; }
            vel = agent.velocity;
        }

        Vector3 TrackPoint()
        {
            gunTrack.Point(out float x, out float y, out float z);
            return new Vector3(x, y, z);
        }

        bool FacingTrack(float degrees) => Vector3.Angle(Flat(transform.forward), Flat(TrackPoint() - transform.position)) < degrees;

        void GunFace(float dt, bool engaged)
        {
            if (!engaged)
            {
                FaceCalm(dt, 5f);
                aimPitch = Mathf.Lerp(aimPitch, 0.1f, 1f - Mathf.Exp(-4f * dt));
                return;
            }
            FaceAt(dt, TrackPoint(), 9f);
        }

        /// <summary>Turns the body towards a point and tilts the aim at it.</summary>
        void FaceAt(float dt, Vector3 point, float rate)
        {
            Vector3 to = point - (transform.position + Vector3.up * EyeUp);
            Vector3 flat = Flat(to);
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-rate * dt));
            aimPitch = Mathf.Atan2(-to.y, Mathf.Max(0.1f, flat.magnitude));
        }

        /// <summary>The rifle up (a wind-up the player sees and hears), the volley, the pause; the magazine when it runs out.</summary>
        void Trigger(float dt, float hd, bool hunting)
        {
            switch (gunState)
            {
                case GunState.Ready:
                    gunT -= dt;
                    if (rounds <= 0) { BeginReload(); return; }
                    if (gunT > 0f || !hunting || !gunSees || seenT < 0.2f || !Tactics.MayShoot(arm, hd, true) || !gunTrack.Has || !FacingTrack(25f) || Sheltered(tgt)) return;
                    float windup = arm.Windup * (shakenT > 0f ? 1.3f : 1f);
                    if (!fireTurns.Take(gunKey, tgt.Slot, false, Time.time, windup + arm.Burst * arm.Gap + 0.6f)) { gunT = 0.15f + Random.value * 0.25f; return; }
                    gunState = GunState.Aiming; gunT = windup;
                    GunCue();
                    Coop.Game?.EnemyEvent(this, EnemyEvt.GunAim, TrackPoint(), windup);
                    return;
                case GunState.Aiming:
                    if (!hunting || blindT > 0.35f || Sheltered(tgt)) { Lower(0.3f); return; }
                    gunT -= dt;
                    if (gunT > 0f) return;
                    gunState = GunState.Firing; burstLeft = arm.Burst; burstT = 0f;
                    return;
                case GunState.Firing:
                    burstT -= dt;
                    while (burstT <= 0f)
                    {
                        Vector3 drift = new Vector3(gunTrack.VX, gunTrack.VY, gunTrack.VZ);
                        Fire(TrackPoint(), drift, arm.Damage, arm.Spread, seenT);
                        rounds--; burstLeft--;
                        if (burstLeft <= 0 || rounds <= 0) { Lower(arm.Rest + Random.value * arm.RestSpread); return; }
                        burstT += Mathf.Max(0.02f, arm.Gap);
                    }
                    return;
                default:
                    gunT -= dt;
                    if (gunT <= 0f) { rounds = magSize; gunState = GunState.Ready; gunT = 0.25f; }
                    return;
            }
        }

        void Lower(float rest)
        {
            if (gunState == GunState.Aiming) Coop.Game?.EnemyEvent(this, EnemyEvt.GunLower, Vector3.zero, 0f);
            gunState = GunState.Ready;
            gunT = rest;
            fireTurns.Release(gunKey);
        }

        void BeginReload()
        {
            gunState = GunState.Reloading;
            gunT = ReloadSeconds;
            fireTurns.Release(gunKey);
            Sfx.At(SoundBank.Mech("magout"), transform.position + Vector3.up * 1.2f, 0.5f, 1f, 1.5f, 20f);
        }

        /// <summary>The bolt going home as the rifle comes up: the warning for whoever is not looking.</summary>
        void GunCue() => Sfx.At(SoundBank.Mech("boltfwd"), transform.position + Vector3.up * EyeUp, 0.75f, Random.Range(0.92f, 1.05f), 2.5f, 38f);

        /// <summary>Nothing hunts in the sanctuary of the cathedral of the desert, bullets included.</summary>
        static bool Sheltered(ITarget t) => Deserto.DesertMode.Active && Deserto.DesertDirector.InSanctuary(t.Feet);

        // ------------------------------------------------------------------ the shot
        /// <summary>One shot (all the pellets of a shotgun): from the eyes towards where the aim says the target is, inside the cone of this moment.</summary>
        void Fire(Vector3 at, Vector3 drift, float damage, float spread, float aimedFor)
        {
            Vector3 from = transform.position + Vector3.up * EyeUp;
            Vector3 to = at - from;
            float d = to.magnitude;
            if (d < 0.05f) return;
            Vector3 dir = to / d;
            float lateral = Vector3.ProjectOnPlane(drift, dir).magnitude;
            bool night = Deserto.DesertMode.Active && Deserto.DesertMode.Clock.IsNight;
            float cone = Marksmanship.Cone(spread, aimedFor, lateral, d, vel.sqrMagnitude > 0.2f, night, shakenT > 0f);
            Marksmanship.InCone(dir.x, dir.y, dir.z, cone, Random.value, Random.value, out float x, out float y, out float z);
            Volley(from, new Vector3(x, y, z), damage);
        }

        /// <summary>The bullets fly: walls stop them, and the first player's body each one meets takes it. Alone or on the host.</summary>
        void Volley(Vector3 from, Vector3 main, float damage)
        {
            ShotsFired++;
            ShotEffects();
            struckWho.Clear(); struckHurt.Clear();
            // a sniper's long rifle carries over the whole distance they watch, whichever model it is
            float range = IsSniper(type) && arm.Id != Gunmen.Sidearm ? TowerSnipers.Furthest * 1.2f : arm.Range * 1.15f;
            Vector3 first = from + main * range;
            for (int p = 0; p < arm.Pellets; p++)
            {
                Vector3 dir = main;
                if (arm.Pellets > 1)
                {
                    Marksmanship.InCone(main.x, main.y, main.z, arm.PelletSpread, Random.value, Random.value, out float x, out float y, out float z);
                    dir = new Vector3(x, y, z);
                }
                bool wall = Physics.Raycast(from, dir, out RaycastHit hit, range, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
                float reach = wall ? hit.distance : range;
                var struck = FirstBody(from, dir, reach, out float along);
                Vector3 end = from + dir * (struck != null ? along : reach);
                if (p == 0) first = end;
                if (struck != null) AddHurt(struck, damage);
                else
                {
                    if (wall) Fx.Impact(hit, arm.Pellets > 1 ? 0.45f : 0.9f, dir);
                    if (p == 0) NearMiss(from, dir, reach);
                }
                if (p < 3) ShotTracer(end);
            }
            for (int i = 0; i < struckWho.Count; i++)
            {
                struckWho[i].Hurt(struckHurt[i], from);
                Seats.CountDamageTaken(struckWho[i]);
            }
            Coop.Game?.EnemyEvent(this, EnemyEvt.GunShot, first, arm.Pellets);
        }

        static ITarget FirstBody(Vector3 from, Vector3 dir, float reach, out float along)
        {
            ITarget best = null;
            along = reach;
            for (int i = 0, n = Targets.Count; i < n; i++)
            {
                var t = Targets.At(i);
                if (!t.Alive) continue;
                float h = Mathf.Max(0.75f, t.BodyHeight);
                Vector3 a = t.LeanedPoint(Marksmanship.BodyRadius), b = t.LeanedPoint(h - Marksmanship.BodyRadius);
                if (Marksmanship.Meets(from.x, from.y, from.z, dir.x, dir.y, dir.z, reach, a.x, a.y, a.z, b.x, b.y, b.z, Marksmanship.BodyRadius, out float s) && s < along)
                {
                    along = s;
                    best = t;
                }
            }
            return best;
        }

        static void AddHurt(ITarget t, float damage)
        {
            int i = struckWho.IndexOf(t);
            if (i < 0) { struckWho.Add(t); struckHurt.Add(damage); }
            else struckHurt[i] += damage;
        }

        /// <summary>A bullet that goes by close to the ears is heard.</summary>
        static void NearMiss(Vector3 from, Vector3 dir, float reach)
        {
            var ear = Targets.Local.LookAt;
            if (ear == null) return;
            float along = Vector3.Dot(ear.position - from, dir);
            if (along < 4f || along > reach) return;
            Vector3 closest = from + dir * along;
            if ((closest - ear.position).sqrMagnitude < Marksmanship.WhizzRadius * Marksmanship.WhizzRadius)
                Sfx.At(SoundBank.Whizz, closest, 0.85f, Random.Range(0.9f, 1.15f), 1.5f, 14f);
        }

        Vector3 MuzzlePoint => body != null ? body.Muzzle.position : transform.position + Vector3.up * 1.3f;

        /// <summary>What a shot looks and sounds like, on every machine: the flash and its light at the muzzle, the casing, the bang (from far away it comes late, as sound does).</summary>
        void ShotEffects()
        {
            shotAge = 0f;
            if (gunDef == null) return;
            Vector3 at = MuzzlePoint;
            var ear = Targets.Local.LookAt;
            float dist = ear != null ? Vector3.Distance(ear.position, at) : 0f;
            bool longRifle = IsSniper(type) && arm.Id != Gunmen.Sidearm;
            if (!gunDef.suppressed)
            {
                MuzzleFlash();
                // the long rifle of a tower lights its parapet, so that the shot shows where it came from; the others only tint who fires (stronger, it turned them gold)
                if (dist < 70f || longRifle) MagicFx.Flash(at + transform.forward * 0.4f, gunDef.flashColor.ToColor(), (longRifle ? 2.2f : 0.9f) * gunDef.flash, longRifle ? 7f : 4.5f, 0.06f);
                if (dist < 22f && flashRig != null && flashRig.eject != null && gunDef.casing != "none")
                    Fx.Casing(flashRig.eject.position, transform.right * Random.Range(1.2f, 2.2f) + Vector3.up * Random.Range(1f, 1.8f),
                        transform.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), gunDef.casing);
            }
            var bang = Sfx.At(SoundBank.Gun(gunDef.snd), at, gunDef.suppressed ? 0.4f : 0.9f, Random.Range(0.94f, 1.05f), longRifle ? 18f : 7f, longRifle ? 420f : 170f);
            if (bang != null && dist > 30f) bang.PlayDelayed(dist / 343f);
        }

        void ShotTracer(Vector3 end)
        {
            if (gunDef != null) Fx.Tracer(MuzzlePoint, end, 230f, Mathf.Max(0.014f, gunDef.tracerWidth * 1.6f), gunDef.tracerColor.ToColor());
        }

        void MuzzleFlash()
        {
            var w = body != null ? body.WeaponRoot : null;
            if (w == null) return;
            if (flashHost != w || flashA == null) BuildGunFlash(w);
            Vector3 at = w.InverseTransformPoint(MuzzlePoint);
            float s = 0.17f * gunDef.flash * Random.Range(0.85f, 1.15f);
            flashA.transform.localPosition = flashB.transform.localPosition = at;
            flashA.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            flashA.transform.localScale = Vector3.one * s;
            flashB.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, Random.Range(-8f, 8f));
            flashB.transform.localScale = new Vector3(s * 2.1f, s * 0.9f, 1f);
            flashA.SetActive(true); flashB.SetActive(true);
            flashLeft = 0.06f;
        }

        void BuildGunFlash(Transform w)
        {
            if (flashA != null) Destroy(flashA);
            if (flashB != null) Destroy(flashB);
            flashHost = w;
            flashRig = w.GetComponentInChildren<WeaponRig>();
            if (Fx.FlashMat == null) Fx.FlashMat = Fx.Unlit(Fx.StarTex(), true);
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", Color.Lerp(Color.white, gunDef.flashColor.ToColor(), 0.7f));
            flashA = FlashQuad(w, tint);
            flashB = FlashQuad(w, tint);
        }

        static GameObject FlashQuad(Transform parent, MaterialPropertyBlock tint)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Flash";
            var c = q.GetComponent<Collider>();
            if (c != null) { c.enabled = false; Destroy(c); }
            q.transform.SetParent(parent, false);
            q.layer = HotelNav.EnemyLayer;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = Fx.FlashMat;
            r.SetPropertyBlock(tint);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            q.SetActive(false);
            return q;
        }

        // ------------------------------------------------------------------ the body
        void GunSteps(float dt)
        {
            float v = vel.magnitude;
            if (v < 0.4f) return;
            gunStepT -= dt * v;
            if (gunStepT > 0f) return;
            gunStepT = 1.5f;
            Sfx.At(SoundBank.Step(Deserto.DesertMode.Active ? 3 : 0), transform.position + Vector3.up * 0.1f, 0.45f, Random.Range(0.8f, 0.93f), 1.5f, 22f);
        }

        void FillBody(bool engaged)
        {
            var inp = SurvivorInput.Idle;
            inp.velocity = vel;
            inp.pitch = IsSniper(type) ? SniperPitch() : aimPitch;
            inp.weapon = gunIndex;
            inp.shotAge = shotAge;
            inp.ads = TakingAim ? 1f : engaged ? 0.2f : 0f;
            inp.reloading = gunState == GunState.Reloading;
            inp.sprint = engaged && !TakingAim && footwork == Footwork.Advance && vel.magnitude > 2.4f;
            inp.crouch = crouched;
            body.input = inp;
        }

        /// <summary>The body of a gunman is posed here, after Update has told it what it is doing (and before EnemyFlinch bends it).</summary>
        void LateUpdate()
        {
            if (body == null) return;
            float dt = Time.deltaTime;
            if (flashLeft > 0f && (flashLeft -= dt) <= 0f)
            {
                if (flashA != null) flashA.SetActive(false);
                if (flashB != null) flashB.SetActive(false);
            }
            if (!dead || gunFalls) body.Step(dt);
            if (sightOn) DrawSight(dt);                 // the sniper's thread starts at the muzzle, so after the pose
        }

        // ------------------------------------------------------------------ hit and down
        /// <summary>A hit that does not kill spoils the aim.</summary>
        void GunHit()
        {
            shakenT = 1f;
            if (IsSniper(type)) SniperHit();
            else if (gunState == GunState.Aiming) gunT += 0.15f;
        }

        /// <summary>A gunman is down: the weapon leaves their hands and falls as a thing of its own, and in the desert what they carried may be left behind.</summary>
        void GunDown(Vector3 carried)
        {
            fireTurns.Release(gunKey);
            if (IsSniper(type)) SniperDown();
            if (flashA != null) flashA.SetActive(false);
            if (flashB != null) flashB.SetActive(false);
            var weapon = body.DropWeapon(null);
            if (weapon != null) LetFall(weapon, carried);
            body.input.alive = false;
            body.input.weapon = -1;
            body.input.velocity = Vector3.zero;
            DropAmmo();
        }

        static void LetFall(GameObject weapon, Vector3 carried)
        {
            var box = new Bounds();
            bool any = false;
            foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name == "Flash" || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    Vector3 p = weapon.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (any) box.Encapsulate(p);
                    else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            foreach (var t in weapon.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;      // bullets and eyes go through it
            var col = weapon.AddComponent<BoxCollider>();
            col.center = any ? box.center : new Vector3(0f, 0.03f, 0.1f);
            col.size = any ? Vector3.Max(box.size, Vector3.one * 0.04f) : new Vector3(0.08f, 0.16f, 0.6f);
            Seats.Players(bodyList);
            foreach (var pl in bodyList)
            {
                var cc = pl != null ? pl.GetComponent<CharacterController>() : null;
                if (cc != null && cc.enabled) Physics.IgnoreCollision(col, cc, true);
            }
            var rb = weapon.AddComponent<Rigidbody>();
            rb.mass = 3f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearVelocity = carried * 0.6f + Vector3.up * 1.4f + Random.insideUnitSphere * 0.6f;
            rb.angularVelocity = Random.insideUnitSphere * 4f;
            Destroy(weapon, 25f);
        }

        /// <summary>In the desert a gunman may leave a box of ammunition (a sniper always does, up where they stood). Each machine draws its own, as for the other finds.</summary>
        void DropAmmo()
        {
            if (!Deserto.DesertMode.Active || (!IsSniper(type) && Random.value > 0.35f)) return;
            var at = transform.position + new Vector3(Random.Range(-0.5f, 0.5f), 0.02f, Random.Range(-0.5f, 0.5f));
            var found = Deserto.DesertPickup.Spawn(null, at, Deserto.PickKind.Ammo, 1, 0L);
            if (found != null) Destroy(found.gameObject, 150f);
        }

        // ------------------------------------------------------------------ co-op: the others' picture of a gunman
        void UpdateGunPuppet(float dt, Vector3 moved)
        {
            EnsureGun();
            shotAge += dt;
            vel = Vector3.Lerp(vel, moved, 1f - Mathf.Exp(-10f * dt));
            aimPitch = Mathf.Lerp(aimPitch, net.pitch, 1f - Mathf.Exp(-12f * dt));
            if (gunState != GunState.Ready && (gunT -= dt) <= 0f) gunState = GunState.Ready;
            if (IsSniper(type)) SniperPuppet(dt);
            GunSteps(dt);
            FillBody(alert == Alert.Hunting && (seeing || TakingAim));
        }

        void PuppetGun(EnemyEvt evt, Vector3 pos, float extra)
        {
            if (body == null) return;
            EnsureGun();
            switch (evt)
            {
                case EnemyEvt.GunAim:
                    gunState = GunState.Aiming; gunT = extra + 1.5f;
                    if (IsSniper(type)) SniperPuppetAim(extra);
                    else GunCue();
                    break;
                case EnemyEvt.GunLock:
                    if (IsSniper(type)) SniperPuppetLock(pos);
                    break;
                case EnemyEvt.GunLower:
                    gunState = GunState.Ready;
                    if (IsSniper(type)) SniperSightOff();
                    break;
                case EnemyEvt.GunShot:
                {
                    gunState = GunState.Firing; gunT = 0.45f;
                    if (IsSniper(type)) SniperPuppetShot();
                    ShotEffects();
                    Vector3 from = transform.position + Vector3.up * EyeUp;
                    Vector3 to = pos - from;
                    float d = to.magnitude;
                    if (d < 0.05f) break;
                    Vector3 dir = to / d;
                    int pellets = Mathf.Clamp(Mathf.RoundToInt(extra), 1, 3);
                    for (int p = 0; p < pellets; p++) ShotTracer(p == 0 ? pos : pos + Random.insideUnitSphere * (0.05f * d));
                    NearMiss(from, dir, d);
                    if (Physics.Raycast(from, dir, out RaycastHit hit, d + 0.2f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) Fx.Impact(hit, 0.8f, dir);
                    break;
                }
            }
        }
    }
}
