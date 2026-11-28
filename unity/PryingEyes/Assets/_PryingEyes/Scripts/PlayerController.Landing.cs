using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>Landing in the desert (the numbers are in Rules/Desert/DesertLanding.cs). Until now a body that came down from a leap or a fall just stopped: no sound, no dust, no movement of the view, and a
    /// leap off a bike at 100 km/h was braked to a walk in a quarter of a second. Now:
    /// <list type="bullet">
    /// <item>a landing from a real drop is <b>felt</b>: a thud as loud as the fall is hard, a puff of sand where there is sand, the eye dips and the view nods and both come back in a moment;</item>
    /// <item>the speed is <b>carried</b>: for a few tenths of a second the body brakes ten times more softly than a walking one, so a leap goes on as a run, and Crouch pressed at the landing starts the slide
    /// (the one the run key starts) at the speed the body had;</item>
    /// <item>the first landing after a leap off a bike (BikeJump) is a <b>roll</b>: the slide starts by itself, at the speed of the leap, in a trail of dust.</item>
    /// </list>
    /// A glide is time in the air like any other and ends in a landing too. Only in the desert (the hotel and the floors keep what they had), and never while swimming, climbing, mantling, grappling or flying by cheat.</summary>
    public partial class PlayerController
    {
        bool landAir, landRolling;
        float landAirT, landFall, landCarryT, landRollArmed, landDrop, landNod, landTilt, landDustT, landSide = 1f;
        /// <summary>For the tests: how many landings were felt, the fall speed (m/s) of the last one, whether it was a roll, and how fast the body was going when it touched.</summary>
        public int LandingCount { get; private set; }
        public float LastLandingFall { get; private set; }
        public bool LastLandingRolled { get; private set; }
        public float LastLandingSpeed { get; private set; }
        /// <summary>The seconds left in which the speed is carried (for the tests), and whether the roll that a leap off a bike arms is still waiting for the landing.</summary>
        public float LandingCarry => landCarryT;
        public bool LandingRollArmed => landRollArmed > 0f;
        /// <summary>Rolling: the slide that the landing after a leap off a bike starts, until it ends.</summary>
        public bool Rolling => landRolling && slide;

        /// <summary>Forget what was going on (a teleport, a respawn, getting on a bike): no landing is waiting and nothing is carried.</summary>
        void ResetLanding()
        {
            landAir = landRolling = false;
            landAirT = landFall = landCarryT = landRollArmed = landDrop = landNod = landTilt = 0f;
        }

        /// <summary>The leap off a bike has just been made: the next landing rolls.</summary>
        void ArmLandingRoll()
        {
            landRollArmed = BikeJump.RollWindow;
            landAir = false; landAirT = 0f; landFall = 0f;
        }

        /// <summary>Every frame of a body on foot or in the air, after it moved (a glide is time in the air: it ends in a landing like a leap). 'onFoot' is false while swimming, climbing, mantling, grappling or
        /// flying by cheat: then nothing is being tracked and the roll that a leap off a bike armed is forgotten.</summary>
        void LandingTick(float dt, bool onFoot)
        {
            float ease = Mathf.Exp(-DesertLanding.Recovery * dt);
            landDrop *= ease; landNod *= ease; landTilt *= ease;
            if (landCarryT > 0f) landCarryT -= dt;
            if (landRollArmed > 0f) landRollArmed -= dt;
            if (landRolling && !slide) landRolling = false;
            if (!DesertMode.Active || !onFoot)
            {
                landAir = false; landAirT = 0f; landFall = 0f; landRollArmed = 0f;
                return;
            }
            if (landRolling) RollDust(dt);
            if (!cc.isGrounded)
            {
                landAirT += dt;
                if (landAirT > 0.12f) landAir = true;               // a step down a stair or a bump of the sand is not a leap
                landFall = Mathf.Max(0f, -vel.y);                   // the downward speed of the last frame in the air: that is how fast the ground is met
                return;
            }
            if (landAir) OnLanded(Mathf.Max(landFall, -vel.y));     // (a wingsuit that touches the ground sets vel.y itself before this: then the last frame in the air says it)
            landAir = false; landAirT = 0f; landFall = 0f;
        }

        void OnLanded(float fall)
        {
            bool felt = DesertLanding.Felt(fall);
            Vector3 hv = new Vector3(vel.x, 0f, vel.z);
            float hs = hv.magnitude;
            bool roll = DesertLanding.Rolls(landRollArmed > 0f, hs);
            if (roll) landRollArmed = 0f;
            float k = DesertLanding.Strength(fall);
            // a flight that ends faster than a sprint (a glide that comes in flat, a long leap) goes on as a run even when the fall is too soft to be felt
            if (DesertLanding.Carries(hs)) landCarryT = Mathf.Max(landCarryT, DesertLanding.CarrySeconds(k, hs));
            if (!felt && !roll) return;
            float motion = GameSettings.Motion;
            LandingCount++;
            LastLandingFall = fall; LastLandingRolled = roll; LastLandingSpeed = hs;
            Synth.Step(Surface(), DesertLanding.Volume(k));
            if (OnOutdoorTerrain(transform.position)) DesertDust.Landing(transform.position, Mathf.Max(k, roll ? 0.6f : 0f), hs);
            landDrop = Mathf.Max(landDrop, DesertLanding.Dip(k) * motion);
            landNod = Mathf.Max(landNod, DesertLanding.Nod(k) * motion);
            fovKick = Mathf.Max(fovKick, 2f + 4f * k);
            landCarryT = Mathf.Max(landCarryT, DesertLanding.CarrySeconds(k, hs));
            if (roll) StartLandingRoll(hv);
        }

        /// <summary>The slide of the run key, started by the landing: at the speed the body has, crouched, for DesertLanding.RollSeconds; the speed is carried for a little after it too.</summary>
        void StartLandingRoll(Vector3 hv)
        {
            slide = true; crouch = true;
            slideT = DesertLanding.RollSeconds;
            slideDir = hv.sqrMagnitude > 0.01f ? hv.normalized : new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            landRolling = true;
            landDustT = 0f;
            landSide = -landSide;
            landTilt = 7f * landSide * GameSettings.Motion;
            landNod = Mathf.Max(landNod, 5f * GameSettings.Motion);
            fovKick = Mathf.Max(fovKick, 7f);
            landCarryT = Mathf.Max(landCarryT, DesertLanding.RollSeconds + 0.6f);
        }

        /// <summary>The trail of sand a roll throws up, every seventh of a second.</summary>
        void RollDust(float dt)
        {
            landDustT -= dt;
            if (landDustT > 0f || !cc.isGrounded) return;
            float hs = new Vector2(vel.x, vel.z).magnitude;
            if (hs < 3f || !OnOutdoorTerrain(transform.position)) return;
            landDustT = 0.14f;
            DesertDust.Footstep(transform.position, hs, true);
        }
    }
}
