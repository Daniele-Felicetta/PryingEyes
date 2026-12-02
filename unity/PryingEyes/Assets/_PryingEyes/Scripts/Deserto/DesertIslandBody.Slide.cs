using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>How the slide of the flying island works (the rules are <see cref="DesertSlide"/>, what it is made of is <c>DesertIslandBody.SlideBuild.cs</c>). It is the way DOWN: a long chute that is let down
    /// from the east edge of the rock to the sand, with walls on both sides, that a bike (or a person) goes down in about half a minute.
    ///
    /// <b>One use.</b> The lever on the apron is pulled. The island is held (its men let go and the brakes of the gantry stop it). When it is still the chute is planned from the ground under it
    /// (<see cref="DesertSlide.Choose"/>: it picks a direction, goes on until it meets the sand, and refuses where it would end in a lake, under a building or against a wall of sand), the sand at its foot is
    /// kept built (<see cref="DesertTerrain.Pins"/>), and it comes out from the rim piece by piece, with a barrier across its mouth; when it is all out the barrier goes up. It stays out as long as somebody
    /// is on it or near it; with nobody for <see cref="IdleOut"/> s (or with the lever) it goes back: the barrier comes down, the chute goes back piece by piece from the foot and the island is let go.
    ///
    /// <b>Safety.</b> Nobody can get on it while it comes out or goes back (the barrier); it goes back only when nobody is on it (and goes out again if somebody gets on while it goes back); a bike that comes at
    /// it fast is brought down to the limit before the rim and held to it on the chute (<see cref="DesertSlide.LimitAlong"/>, never harder than the brakes); a bike left on it is carried to the sand before it goes
    /// back; the lift and the slide never both are out.</summary>
    public sealed partial class DesertIslandBody
    {
        public enum SlideState { Retracted, Deploying, Out, Retracting }

        /// <summary>How fast the head of the chute goes out and back (m/s of its length), and how long it stays with nobody near before it goes back by itself (s).</summary>
        const float SlideOutSpeed = 45f, SlideBackSpeed = 60f, IdleOut = 25f;

        SlideState slideState;
        bool slideAsked, slideRetractAsked, slidePlanned;
        DesertSlide.Plan slidePlan;
        float slideX0, slideZ0, slideBaseY, slideTotal, slideHead, slideIdle, slideGate, slideLeverAngle = 38f, slideToastT, slideDirX = 1f, slideDirZ, slideHeading;

        // ------------------------------------------------------------------ what the rest of the game reads
        public SlideState SlideStateNow => slideState;
        /// <summary>The slide is asked for or out (or going out or back): the lift is blocked and the island holds still.</summary>
        public bool SlideOut => slideAsked || slideState != SlideState.Retracted;
        bool SlideHolds => SlideOut;
        public bool SlideAsked => slideAsked;
        /// <summary>All out, and the barrier up: it can be gone down.</summary>
        public bool SlideReady => slideState == SlideState.Out && slideGate > 0.95f;
        public DesertSlide.Plan SlidePlan => slidePlan;
        /// <summary>The length of the chute (horizontal, with its buried foot) and how far its head has come out (m).</summary>
        public float SlideTotal => slideTotal;
        public float SlideHead => slideHead;
        public float SlideGate => slideGate;
        public IslandPost SlideLeverSpot => slideLeverPost;
        public Vector3 SlideMountWorld => position + new Vector3(DesertSlide.MountX, DesertIsland.DeckY, DesertSlide.MountZ);
        /// <summary>The direction down the chute (horizontal unit vector, world).</summary>
        public Vector3 SlideDirection => new Vector3(slideDirX, 0f, slideDirZ);
        /// <summary>The surface of the chute (world y) at s metres from the rim along its axis.</summary>
        public float SlideSurfaceY(float s) => slideBaseY + DesertSlide.SurfaceLift + DesertSlide.Drop(s);
        public Vector3 SlideSurfacePoint(float s, float lateral = 0f) => new Vector3(slideX0 + slideDirX * s - slideDirZ * lateral, SlideSurfaceY(s), slideZ0 + slideDirZ * s + slideDirX * lateral);
        /// <summary>The foot of the chute: where it meets the sand (world).</summary>
        public Vector3 SlideFootWorld => SlideSurfacePoint(slidePlan.length);

        bool LiftBusy => liftAsked || liftState != DesertLift.State.Docked || RailBusy;

        // ------------------------------------------------------------------ where things are
        /// <summary>Where a world point is on the chute: s metres along its axis from the rim (negative before it) and t metres to its left.</summary>
        public void SlideFrame(Vector3 world, out float s, out float t) => DesertSlide.ToChute(world.x, world.z, slideX0, slideZ0, slidePlan.yaw, out s, out t);

        /// <summary>Is the world point on the chute (or on its entrance pad, or in its mouth), within 'grow' metres of its sides and up to 'height' m over its surface?</summary>
        public bool OnSlide(Vector3 world, float grow, float height)
        {
            if (slideState == SlideState.Retracted) return false;
            SlideFrame(world, out float s, out float t);
            if (s < -DesertSlide.PadBack || s > slideTotal + 1f || Mathf.Abs(t) > DesertSlide.Width * 0.5f + grow) return false;
            float y = SlideSurfaceY(Mathf.Max(0f, s));
            return world.y >= y - 1.2f && world.y <= y + height;
        }

        /// <summary>The corridor over the rim that a bike may ride into (island frame): the chute, when it is all out and the barrier is up.</summary>
        bool SlideOpenAt(float x, float z)
        {
            if (slideState != SlideState.Out || slideGate < 0.5f) return false;
            DesertSlide.ToChute(x, z, DesertSlide.MountX, DesertSlide.MountZ, slidePlan.yaw, out float s, out float t);
            return s >= -3.5f && s <= slideTotal + 1f && Mathf.Abs(t) <= DesertSlide.Width * 0.5f + 0.2f;
        }

        /// <summary>The velocity of a bike (world, horizontal) after the slide has had its say: the funnel before the rim and the chute hold it to the limit (<see cref="DesertSlide.LimitAlong"/>).</summary>
        Vector3 SlideLimited(Vector3 world, Vector3 velocity, float dt)
        {
            SlideFrame(world, out float s, out float t);
            float along = velocity.x * slideDirX + velocity.z * slideDirZ;
            float to = DesertSlide.LimitAlong(s, t, slideTotal, along, dt);
            if (to == along) return velocity;
            velocity.x += (to - along) * slideDirX; velocity.z += (to - along) * slideDirZ;
            return velocity;
        }

        /// <summary>Somebody (a player: the bikes they ride are theirs) is on the chute or in its mouth.</summary>
        public bool SlideOccupied()
        {
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (!p.alive || p.OnRope) continue;
                if (OnSlide(p.transform.position, 0.8f, 3.5f)) return true;
            }
            return false;
        }

        /// <summary>The bikes that are parked (or rolling) on the chute are put on the sand at its foot, a few metres apart, before it goes back: a bike must not be left hanging where the chute was. One on
        /// the pad in front of the rim stays on the island: it only comes down onto the paving under the pad.</summary>
        void SlideRelocateBikes()
        {
            int n = 0;
            foreach (var b in DesertBike.All)
            {
                if (b == null || b.InUse || b.puppet) continue;
                if (!OnSlide(b.transform.position, 1.2f, 4f)) continue;
                SlideFrame(b.transform.position, out float onAxis, out _);
                if (onAxis < -0.2f)
                {
                    Vector3 down = b.transform.position; down.y = position.y + DesertIsland.DeckY + 0.01f;
                    b.Park(down, b.Heading);
                    continue;
                }
                float s = slidePlan.length + 10f + 3.2f * n++;
                Vector3 at = SlideSurfacePoint(s, ((n & 1) == 0 ? 1f : -1f) * 1.6f);
                at.y = DesertWorld.Height(at.x, at.z) + 0.05f;
                b.Park(at, Mathf.Atan2(slideDirX, slideDirZ));
            }
        }

        // ------------------------------------------------------------------ what the player asks for
        /// <summary>Let the slide down. Null when it goes; otherwise why not.</summary>
        public string SlideRequestDeploy()
        {
            if (slideState == SlideState.Out || slideState == SlideState.Deploying) return "Lo scivolo è già calato.";
            if (slideState == SlideState.Retracting) return "Lo scivolo si sta ritirando: aspetta che sia su.";
            if (slideAsked) return "Lo scivolo si sta già preparando: l'isola si ferma.";
            if (liftAsked || liftState != DesertLift.State.Docked) return SlideBlockedByLift;
            if (RailBusy) return "L'ascensore sta correndo lungo il bordo: aspetta un attimo.";
            slideAsked = true; slideRetractAsked = false; slidePlanned = false;
            return null;
        }

        /// <summary>Take the slide back. Null when it goes; otherwise why not.</summary>
        public string SlideRequestRetract()
        {
            if (slideState != SlideState.Out) return slideState == SlideState.Deploying ? "Lo scivolo si sta calando: aspetta che sia giù." : "Lo scivolo non è calato.";
            if (slideRetractAsked) return "Lo scivolo si sta già ritirando.";
            if (SlideOccupied()) return "Sullo scivolo (o sotto l'arco) c'è qualcuno: aspetta che scenda.";
            slideRetractAsked = true;
            return null;
        }

        public string SlideLeverPrompt()
        {
            switch (slideState)
            {
                case SlideState.Retracted:
                    if (slideAsked) return "L'ISOLA SI STA FERMANDO…\nPoi lo scivolo si cala fino alla sabbia";
                    if (liftAsked || liftState != DesertLift.State.Docked) return "LO SCIVOLO È BLOCCATO: L'ASCENSORE È FUORI\nQuando la piattaforma è di nuovo al molo potrai calare lo scivolo";
                    return "CALA LO SCIVOLO\nUn lungo scivolo scende dal bordo est fino alla sabbia (200-400 m): vai giù in moto o a piedi, in mezzo minuto\nL'isola si ferma finché lo scivolo è giù";
                case SlideState.Deploying: return $"LO SCIVOLO SI CALA… {Mathf.RoundToInt(slideHead)} m di {Mathf.RoundToInt(slideTotal)}";
                case SlideState.Out:
                    if (slideRetractAsked) return "LO SCIVOLO SI RITIRA…";
                    if (slideGate < 0.95f) return "LO SCIVOLO È QUASI PRONTO…";
                    return SlideOccupied()
                        ? "LO SCIVOLO È IN USO\nSopra c'è qualcuno: non si può ritirare"
                        : "RITIRA LO SCIVOLO\nL'isola riparte quando è su (si ritira da solo dopo " + Mathf.RoundToInt(IdleOut) + " s senza nessuno)";
                default: return "LO SCIVOLO SI RITIRA…";
            }
        }

        public void SlideLeverUse()
        {
            string no = slideState == SlideState.Out ? SlideRequestRetract() : SlideRequestDeploy();
            if (no != null) { Refuse(no); return; }
            Sfx.At(SoundBank.Doors, SlideMountWorld, 0.7f, 1.2f, 6f, 90f);
            Say(slideState == SlideState.Out ? "Lo scivolo si ritira: l'isola riparte appena è su." : "L'isola si ferma, poi lo scivolo si cala fino alla sabbia.");
        }

        /// <summary>One line about the slide for the objective text, or null when nothing is going on with it.</summary>
        string SlideOneLiner(Vector3 from, bool onIsland)
        {
            switch (slideState)
            {
                case SlideState.Retracted:
                    return slideAsked ? (speed > 0.05f ? "Scivolo: l'isola si ferma, poi lo scivolo si cala" : "Scivolo: si prepara a calarsi") : null;
                case SlideState.Deploying: return $"Scivolo in discesa ({Mathf.RoundToInt(slideHead)} m di {Mathf.RoundToInt(slideTotal)})  ·  l'isola resta ferma";
                case SlideState.Out:
                    if (slideRetractAsked) return "Scivolo in ritirata  ·  l'isola riparte appena è su";
                    if (onIsland) return $"Scivolo giù: entra dal bordo est, sotto l'arco  ·  {Mathf.RoundToInt(slidePlan.length)} m fino alla sabbia  ·  leva: ritiralo";
                    Vector3 d = SlideFootWorld - from; d.y = 0f;
                    return $"Scivolo giù, a {DesertHome.Distance(d.magnitude)} verso {FloorDirector.Rose16(d.x, d.z)}  ·  l'isola resta ferma finché non si ritira";
                default: return "Scivolo in ritirata  ·  l'isola riparte appena è su";
            }
        }

        // ------------------------------------------------------------------ every frame
        void TickSlide(float dt)
        {
            dt = Mathf.Min(dt, 0.1f);
            slideLeverAngle = Mathf.MoveTowards(slideLeverAngle, SlideOut ? -38f : 38f, 160f * dt);
            if (slideLeverPivot != null) slideLeverPivot.localRotation = Quaternion.Euler(slideLeverAngle, 0f, 0f);
            slideToastT -= dt;
            switch (slideState)
            {
                case SlideState.Retracted: TickSlideRetracted(); break;
                case SlideState.Deploying: TickSlideDeploying(dt); break;
                case SlideState.Out: TickSlideOut(dt); break;
                default: TickSlideRetracting(dt); break;
            }
            PoseSlideGate(dt);
            TickSlideSound(dt);
        }

        void TickSlideRetracted()
        {
            if (!slideAsked) return;
            if (speed > 0.001f) return;                          // the island is still braking
            if (LiftBusy) { slideAsked = false; News("Lo scivolo è bloccato: l'ascensore è fuori."); return; }
            if (!slidePlanned)          // once: the island holds still while it waits, so the plan stays good (it was made again at every frame while somebody stood in the mouth)
            {
                if (!PlanSlide(out string why)) { slideAsked = false; News(why); return; }
                slidePlanned = true;
            }
            if (SlideMouthOccupied())
            {
                if (slideToastT <= 0f) { slideToastT = 4f; News("Libera l'imbocco dello scivolo: c'è qualcuno sotto l'arco."); }
                return;
            }
            BeginSlide();
            slideState = SlideState.Deploying; slideAsked = false; slideHead = 0f; slideIdle = 0f; slideGate = 0f;
            Sfx.At(SoundBank.Doors, SlideMountWorld, 0.9f, 0.8f, 6f, 90f);
        }

        public const string SlideBlockedByLift = "Lo scivolo è bloccato: l'ascensore è fuori. Aspetta che la piattaforma sia di nuovo al molo.";
        public static string NoSlideLine(string why) => "Qui lo scivolo non si cala: " + why + ". Fai avanzare l'isola, o usa l'ascensore o la corda.";
        public static string SlideDownLine(float length) => $"Lo scivolo è giù ({Mathf.RoundToInt(length)} m): entra dal bordo est, sotto l'arco. Si va a {Mathf.RoundToInt(DesertSlide.HorizontalLimit * 3.6f)} km/h al massimo.";

        /// <summary>Somebody stands where the arch and the barrier will be (they would come up under his feet).</summary>
        bool SlideMouthOccupied()
        {
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (!p.alive || p.OnRope) continue;
                SlideFrame(p.transform.position, out float s, out float t);
                if (s >= -DesertSlide.PadBack - 1f && s <= 3f && Mathf.Abs(t) <= DesertSlide.Width * 0.5f + 1.2f && Mathf.Abs(p.transform.position.y - slideBaseY) < 3f) return true;
            }
            return false;
        }

        /// <summary>Plans the chute from the ground under the island where it stands (the same search the lab runs along the whole path of the island).</summary>
        bool PlanSlide(out string why)
        {
            why = null;
            Vector3 mount = SlideMountWorld;
            var plan = DesertSlide.Choose(mount.x, mount.z, mount.y, DesertWorld.Height, SlideBuildingTop, SlideWater);
            if (!plan.ok)
            {
                why = NoSlideLine(plan.why);
                return false;
            }
            slidePlan = plan;
            slideX0 = mount.x; slideZ0 = mount.z; slideBaseY = mount.y;
            double a = plan.yaw * System.Math.PI / 180.0;
            slideDirX = (float)System.Math.Cos(a); slideDirZ = (float)System.Math.Sin(a);
            slideHeading = Mathf.Atan2(slideDirX, slideDirZ) * Mathf.Rad2Deg;
            slideTotal = DesertSlide.BuriedLength(plan.length);
            return true;
        }

        static readonly List<Site> slideSitesNear = new List<Site>();

        /// <summary>The top of what is built within a few metres of a point (a very low number where nothing is): the pad of the site and the height of its tower, or 12 m for a ruin, with a margin of 5 m.</summary>
        static float SlideBuildingTop(float x, float z)
        {
            DesertWorld.SitesNear(x, z, 6f, slideSitesNear);
            float top = -1e9f;
            for (int q = 0; q < slideSitesNear.Count; q++) top = Mathf.Max(top, slideSitesNear[q].padY + (slideSitesNear[q].IsTower ? slideSitesNear[q].Height : 12f) + 5f);
            return top;
        }

        static bool SlideWater(float x, float z) => DesertWorld.LakeAt(x, z, out _, out _);

        void TickSlideDeploying(float dt)
        {
            slideHead = Mathf.Min(slideTotal, slideHead + SlideOutSpeed * dt);
            RevealSlide(slideHead);
            if (slideHead < slideTotal - 1e-3f) return;
            slideState = SlideState.Out; slideIdle = 0f;
            Sfx.At(SoundBank.Creak, SlideMountWorld, 0.8f, 0.7f, 6f, 120f);
            News(SlideDownLine(slidePlan.length));
        }

        void TickSlideOut(float dt)
        {
            if (SlideOccupied() || AnyoneNear(SlideMountWorld, 40f)) slideIdle = 0f;
            else slideIdle += dt;
            if (!slideRetractAsked && slideIdle >= IdleOut) slideRetractAsked = true;
            if (!slideRetractAsked) return;
            if (SlideOccupied()) { slideRetractAsked = false; slideIdle = 0f; return; }          // somebody got on: it stays
            if (slideGate > 0.02f) return;                       // the barrier comes down first (PoseSlideGate)
            SlideRelocateBikes();
            slideState = SlideState.Retracting;
            Sfx.At(SoundBank.Doors, SlideMountWorld, 0.8f, 0.8f, 6f, 90f);
        }

        void TickSlideRetracting(float dt)
        {
            if (SlideOccupied())
            {
                // somebody got on while it was going back: it goes out again, the barrier goes up, nothing is left hanging under him
                slideState = SlideState.Deploying; slideRetractAsked = false;
                News("Qualcuno è salito sullo scivolo: lo scivolo torna fuori.");
                return;
            }
            slideHead = Mathf.Max(0f, slideHead - SlideBackSpeed * dt);
            RevealSlide(slideHead);
            if (slideHead > 0f) return;
            EndSlide();
            Sfx.At(SoundBank.Creak, SlideMountWorld, 0.8f, 0.9f, 6f, 120f);
            News("Lo scivolo è su: l'isola riparte.");
        }

        void PoseSlideGate(float dt)
        {
            if (slideArm == null) return;
            float target = slideState == SlideState.Out && !slideRetractAsked ? 1f : 0f;
            slideGate = Mathf.MoveTowards(slideGate, target, dt / 0.8f);
            slideArm.localRotation = Quaternion.Euler(0f, 0f, 85f * Smooth(slideGate));
            if (slideArmCollider != null) slideArmCollider.enabled = slideGate < 0.5f;
        }

        float slideHumBlend;

        void TickSlideSound(float dt)
        {
            bool moving = slideState == SlideState.Deploying || slideState == SlideState.Retracting;
            slideHumBlend = Mathf.MoveTowards(slideHumBlend, moving ? 1f : 0f, dt * 2f);
            if (slideHum == null) return;
            slideHum.volume = 0.9f * GameSettings.Effects * slideHumBlend;
            slideHum.pitch = 0.7f + 0.2f * slideHumBlend;
        }
    }
}
