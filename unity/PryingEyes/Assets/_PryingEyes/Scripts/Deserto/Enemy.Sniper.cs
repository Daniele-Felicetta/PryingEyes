using System.Collections.Generic;
using PryingEyes.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes
{
    /// <summary>The snipers on the towers of the desert (DesertSnipers puts them there). They keep to their post (a roof, with other places to step to, or the two ends of a
    /// balcony), watch outwards and, when a player is at the right distance and in sight, take aim with the timing of SniperAim: a red thread from the muzzle and the glint of the
    /// glass for a couple of seconds, a last instant in which the point stops following, then the shot. Someone close under the post gets the pistol. They never wander off.</summary>
    public partial class Enemy
    {
        readonly SniperAim sniperAim = new SniperAim();
        Vector3 post, postFacing, walkFrom, lockPoint, puppetAim;
        Pose home, walkTo;
        List<Pose> otherPosts;
        string longArm;
        float walkDrop, repickT, unseenT, repostT, sweepPhase, puppetRest, sightAge, sightLength, offShot = 1f;
        bool walkingPost, sightOn, sightLocked;
        // the sight: the thread and the glint
        LineRenderer sightLine;
        Transform sightGlint;
        static Material sightMat;
        static MaterialPropertyBlock glintTint;
        static bool sniperWarned;

        /// <summary>For the director and the checks.</summary>
        public Vector3 Post => post;
        public Vector3 PostFacing => postFacing;
        public SniperAim.Phase SniperPhase => sniperAim.State;
        public bool SightOn => sightOn;

        /// <summary>Takes a post: where to stand (facing the way to watch with nobody about) and the other places on the same roof or balcony that can be walked to from it;
        /// 'drop' is how far below the posts the floor between them is (the steps of a roof).</summary>
        public void TakePost(Pose at, List<Pose> others, float drop)
        {
            home = at;
            otherPosts = others;
            walkDrop = drop;
            Settle(at);
            transform.rotation = Quaternion.LookRotation(postFacing);
            relentless = true;                  // no wandering, no dozing: the director of the desert leaves them be
            alert = Alert.Patrol;
            sweepPhase = Random.value * 10f;
        }

        void Settle(Pose at)
        {
            post = at.position;
            postFacing = Flat(at.rotation * Vector3.forward).normalized;
            transform.position = at.position;
        }

        void UpdateSniper(float dt)
        {
            EnsureGun();
            longArm ??= arm.Id;
            shotAge += dt;
            shakenT -= dt;
            bool night = Deserto.DesertMode.Active && Deserto.DesertMode.Clock.IsNight;
            repickT -= dt;
            if (repickT <= 0f) { repickT = 0.25f + Random.value * 0.1f; PickPrey(night); }
            bool prey = tgt != null && tgt.Alive && InWatch(tgt, night);
            float flat = prey ? Flat(tgt.Feet - transform.position).magnitude : 999f;
            if (prey) Watch(dt, transform.position + Vector3.up * GunEyeHeight, true);
            else { gunSees = false; blindT += dt; }
            // hunting only once somebody has really been seen from the post: a tower nearby is not yet a fight (the music and the map go by this)
            if (gunSees) alert = Alert.Hunting;
            else if (blindT > 6f) alert = Alert.Patrol;
            seeing = gunSees;
            if (gunSees) lastKnown = tgt.Feet;
            unseenT = gunSees || !prey ? 0f : unseenT + dt;

            bool close = prey && flat < TowerSnipers.Closest;
            DrawWeapon(close);
            if (close) Trigger(dt, flat, true);
            else AimLong(dt, prey, flat, night);

            SniperLegs(dt, prey);
            SniperFace(dt, prey);
            crouched = !walkingPost && !close && !TakingAim && sniperAim.State == SniperAim.Phase.Resting;
            GunSteps(dt);
            FillBody(prey && (TakingAim || gunSees));
        }

        static bool InWatch(ITarget t, Vector3 from, bool night) =>
            !Sheltered(t) && Flat(t.Feet - from).magnitude <= (night ? TowerSnipers.FurthestAtNight : TowerSnipers.Furthest);

        bool InWatch(ITarget t, bool night) => InWatch(t, transform.position, night);

        /// <summary>Whom to watch: the one already in sight, otherwise the nearest that can be seen, otherwise the nearest.</summary>
        void PickPrey(bool night)
        {
            if (tgt != null && tgt.Alive && gunSees && InWatch(tgt, night)) return;
            ITarget best = null;
            float bd = float.MaxValue;
            bool bestSeen = false;
            Vector3 eye = transform.position + Vector3.up * GunEyeHeight;
            for (int i = 0, n = Targets.Count; i < n; i++)
            {
                var t = Targets.At(i);
                if (!t.Alive || !InWatch(t, night)) continue;
                bool seen = SeeTarget(eye, t, out _);
                float d = (t.Feet - transform.position).sqrMagnitude;
                if (best == null || (seen && !bestSeen) || (seen == bestSeen && d < bd)) { best = t; bd = d; bestSeen = seen; }
            }
            if (best != null) SwitchTarget(best);
        }

        /// <summary>The pistol for whoever comes close under the post, the long rifle again when they draw back.</summary>
        void DrawWeapon(bool close)
        {
            if (close == (arm.Id == Gunmen.Sidearm)) return;
            Equip(Gunmen.ArmOf(close ? Gunmen.Sidearm : longArm));
            sniperAim.Disturb();
            SniperSightOff();
            fireTurns.Release(gunKey);
            gunState = GunState.Ready;
            gunT = 0.6f;
            Sfx.At(SoundBank.Mech("draw"), transform.position + Vector3.up * 1.2f, 0.6f, 1f, 2f, 26f);
        }

        void AimLong(float dt, bool prey, float flat, bool night)
        {
            gunT -= dt;
            if (gunState == GunState.Reloading)
            {
                if (gunT <= 0f) { rounds = magSize; gunState = GunState.Ready; }
                return;
            }
            if (rounds <= 0) { SniperSightOff(); BeginReload(); return; }
            bool can = prey && gunSees && !walkingPost && gunT <= 0f && TowerSnipers.InRange(flat, night) && FacingTrack(30f);
            var state = sniperAim.State;
            if (can && (state == SniperAim.Phase.Watching || state == SniperAim.Phase.Aiming))
                can = fireTurns.Take(gunKey, tgt.Slot, true, Time.time, (state == SniperAim.Phase.Watching ? SniperAim.FirstAim : sniperAim.Left) + 0.7f);
            switch (sniperAim.Tick(dt, can, Random.value))
            {
                case SniperAim.Step.Raised:
                    gunState = GunState.Aiming;
                    SniperSightOn(sniperAim.Length);
                    SniperCue(tgt);
                    Coop.Game?.EnemyEvent(this, EnemyEvt.GunAim, TrackPoint(), sniperAim.Length);
                    break;
                case SniperAim.Step.Locked:
                    sightLocked = true;
                    lockPoint = TrackPoint();
                    LockCue();
                    Coop.Game?.EnemyEvent(this, EnemyEvt.GunLock, lockPoint, 0f);
                    break;
                case SniperAim.Step.Fired:
                    fireTurns.Release(gunKey);
                    SniperSightOff();
                    gunState = GunState.Ready;
                    Fire(lockPoint, Vector3.zero, Gunmen.SniperDamage, Gunmen.SniperSpread, 20f);
                    rounds--;
                    break;
                case SniperAim.Step.Lost:
                    fireTurns.Release(gunKey);
                    SniperSightOff();
                    gunState = GunState.Ready;
                    Coop.Game?.EnemyEvent(this, EnemyEvt.GunLower, Vector3.zero, 0f);
                    break;
            }
        }

        /// <summary>A walk to another place of the post when the player cannot be seen from here (along the roof, or from one end of the balcony to the other) and back.</summary>
        void SniperLegs(float dt, bool prey)
        {
            if (walkingPost)
            {
                Vector3 to = Flat(walkTo.position - transform.position);
                float left = to.magnitude, step = 2.2f * dt;
                if (left <= step) { Settle(walkTo); walkingPost = false; vel = Vector3.zero; return; }
                Vector3 next = transform.position + to / left * step;
                // off one stone step, across the roof, up on the other
                next.y = walkTo.position.y - walkDrop * Mathf.Clamp01(Mathf.Min(Flat(next - walkFrom).magnitude, left - step) / 0.45f);
                transform.position = next;
                vel = to / left * 2.2f;
                return;
            }
            vel = Vector3.zero;
            repostT -= dt;
            if (!prey || otherPosts == null || otherPosts.Count == 0 || sniperAim.State != SniperAim.Phase.Watching || repostT > 0f || unseenT < 1.5f) return;
            repostT = 2f;
            Vector3 chest = tgt.LeanedPoint(1.2f);
            if ((post - home.position).sqrMagnitude > 0.05f) { WalkTo(home); return; }        // only the way home is known from the other places
            Pose best = default;
            float nearest = float.MaxValue;
            foreach (var p in otherPosts)
            {
                float d = Flat(p.position - transform.position).magnitude;
                if (d < 0.3f || d >= nearest || !HotelNav.ClearLine(p.position + Vector3.up * GunEyeHeight, chest)) continue;
                nearest = d;
                best = p;
            }
            if (nearest < float.MaxValue) WalkTo(best);
        }

        void WalkTo(Pose to)
        {
            walkFrom = transform.position;
            walkTo = to;
            walkingPost = true;
            repostT = 5f;
        }

        void SniperFace(float dt, bool prey)
        {
            if (walkingPost)
            {
                if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vel), 1f - Mathf.Exp(-8f * dt));
                aimPitch = Mathf.Lerp(aimPitch, 0.1f, 1f - Mathf.Exp(-4f * dt));
                return;
            }
            if (prey && gunTrack.Has && (gunSees || blindT < 2.5f)) { FaceAt(dt, sightLocked ? lockPoint : TrackPoint(), 6f); return; }
            if (prey && blindT < 8f) { FaceAt(dt, lastKnown + Vector3.up * 1.2f, 2.5f); return; }
            // nobody: a slow sweep of the land, looking down at it
            sweepPhase += dt * 0.35f;
            Vector3 look = Quaternion.Euler(0f, Mathf.Sin(sweepPhase) * 55f, 0f) * postFacing;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-2f * dt));
            aimPitch = Mathf.Lerp(aimPitch, 0.22f, 1f - Mathf.Exp(-2f * dt));
        }

        /// <summary>The tilt of the rifle as shown. Off the shot it is held level, and up while crouched: pointed down at the sand from behind the battlements it would
        /// run through the stone.</summary>
        float SniperPitch()
        {
            offShot = Mathf.MoveTowards(offShot, TakingAim ? 0f : 1f, Time.deltaTime * 4f);
            return Mathf.Lerp(aimPitch, Mathf.Min(aimPitch, crouched ? -0.35f : 0f), offShot);
        }

        /// <summary>The rifle coming up: heard from the post, and a faint ring in the ears of whoever it has taken (the first time with a word of advice).</summary>
        void SniperCue(ITarget victim)
        {
            Sfx.At(SoundBank.Mech("boltup"), transform.position + Vector3.up * 1.4f, 1f, 0.9f, 6f, 200f);
            if (!(victim is LocalTarget)) return;
            Sfx.UI(SoundBank.ScopeTone, 0.22f, 1f);
            if (sniperWarned) return;
            sniperWarned = true;
            GameManager.I.hud?.Toast("Un cecchino ti ha preso di mira: muoviti o mettiti al riparo");
        }

        void LockCue()
        {
            if (tgt is LocalTarget) Sfx.UI(SoundBank.ScopeTone, 0.3f, 1.45f);
        }

        void SniperHit()
        {
            if (!sniperAim.Disturb()) return;
            fireTurns.Release(gunKey);
            SniperSightOff();
            gunState = GunState.Ready;
            Coop.Game?.EnemyEvent(this, EnemyEvt.GunLower, Vector3.zero, 0f);
        }

        void SniperDown() => SniperSightOff();

        // ------------------------------------------------------------------ the sight
        void SniperSightOn(float length)
        {
            if (sightLine == null) BuildSight();
            sightOn = true;
            sightLocked = false;
            sightAge = 0f;
            sightLength = length;
            sightLine.enabled = true;
            sightGlint.gameObject.SetActive(true);
        }

        void SniperSightOff()
        {
            sightOn = false;
            sightLocked = false;
            if (sightLine != null) sightLine.enabled = false;
            if (sightGlint != null) sightGlint.gameObject.SetActive(false);
        }

        void BuildSight()
        {
            if (sightMat == null)
            {
                sightMat = Fx.Unlit(Texture2D.whiteTexture, true);
                sightMat.SetColor("_BaseColor", new Color(3.2f, 0.08f, 0.05f, 0.5f));
            }
            var thread = new GameObject("MiraCecchino") { layer = HotelNav.EnemyLayer };
            thread.transform.SetParent(transform, false);
            sightLine = thread.AddComponent<LineRenderer>();
            sightLine.sharedMaterial = sightMat;
            sightLine.useWorldSpace = true;
            sightLine.positionCount = 2;
            sightLine.shadowCastingMode = ShadowCastingMode.Off;
            sightLine.receiveShadows = false;
            if (Fx.FlashMat == null) Fx.FlashMat = Fx.Unlit(Fx.StarTex(), true);
            if (glintTint == null) { glintTint = new MaterialPropertyBlock(); glintTint.SetColor("_BaseColor", new Color(3.6f, 1.2f, 0.9f, 1f)); }
            var glint = FlashQuad(transform, glintTint);
            glint.name = "Riflesso";
            sightGlint = glint.transform;
        }

        /// <summary>The thread runs from the muzzle to where the bullet will go (cut by whatever is in the way); the glint sits by the scope, turned to whoever looks, and
        /// grows as the shot nears, flickering once the point is locked.</summary>
        void DrawSight(float dt)
        {
            if (!sightOn || sightLine == null) return;
            sightAge += dt;
            Vector3 from = MuzzlePoint;
            Vector3 at = sightLocked ? lockPoint : puppet ? puppetAim : TrackPoint();
            Vector3 dir = at - from;
            float d = dir.magnitude;
            if (d < 0.5f) return;
            dir /= d;
            Vector3 end = Physics.Raycast(from, dir, out RaycastHit hit, d, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) ? hit.point : at;
            sightLine.SetPosition(0, from);
            sightLine.SetPosition(1, end);
            var eye = Targets.Local.LookAt;
            float far = eye != null ? Vector3.Distance(eye.position, from) : 30f;
            sightLine.startWidth = 0.006f + far * 0.00034f;
            sightLine.endWidth = 0.0025f;               // it arrives at the chest of whoever looks, a hand from their eyes: any thicker and it is a bar across the screen
            if (eye == null) return;
            float grow = Mathf.Clamp01(sightAge / Mathf.Max(0.1f, sightLength - SniperAim.LockTime));
            float pulse = sightLocked ? 1.35f + 0.35f * Mathf.Sin(sightAge * 55f) : 0.5f + 0.5f * grow + 0.08f * Mathf.Sin(sightAge * 11f);
            Vector3 scope = from - transform.forward * 0.3f + Vector3.up * 0.09f;
            Vector3 toEye = (eye.position - scope).normalized;
            sightGlint.position = scope + toEye * 0.15f;
            sightGlint.rotation = Quaternion.LookRotation(-toEye) * Quaternion.Euler(0f, 0f, sightAge * 40f);
            sightGlint.localScale = Vector3.one * ((0.05f + far * 0.0042f) * pulse);
        }

        // ------------------------------------------------------------------ co-op: the others' sniper
        ITarget PuppetPrey()
        {
            if (netTgt == Coop.Slot) return Targets.Local;
            var g = Coop.Game;
            return g != null && g.Players.TryGetValue(netTgt, out var other) && other != null ? other : null;
        }

        void SniperPuppet(float dt)
        {
            longArm ??= arm.Id;
            puppetRest -= dt;
            var t = PuppetPrey();
            if (t != null && alert == Alert.Hunting)
            {
                bool close = Flat(t.Feet - transform.position).magnitude < TowerSnipers.Closest;
                if (close != (arm.Id == Gunmen.Sidearm)) Equip(Gunmen.ArmOf(close ? Gunmen.Sidearm : longArm));
                puppetAim = Vector3.Lerp(puppetAim, t.LeanedPoint(1.15f), 1f - Mathf.Exp(-dt / 0.22f));
            }
            crouched = puppetRest > 0f && !TakingAim;
        }

        void SniperPuppetAim(float length)
        {
            var t = PuppetPrey();
            if (t != null) puppetAim = t.LeanedPoint(1.15f);
            SniperSightOn(length);
            SniperCue(t);
        }

        /// <summary>The host's sniper has fired: the thread goes and, after a shot of the long rifle, the picture ducks as the real one does while it rests.</summary>
        void SniperPuppetShot()
        {
            SniperSightOff();
            if (arm.Id != Gunmen.Sidearm) puppetRest = (SniperAim.RestMin + SniperAim.RestMax) * 0.5f;
        }

        void SniperPuppetLock(Vector3 at)
        {
            if (!sightOn) SniperSightOn(SniperAim.LockTime);
            sightLocked = true;
            lockPoint = at;
            if (netTgt == Coop.Slot) Sfx.UI(SoundBank.ScopeTone, 0.3f, 1.45f);
        }
    }
}
