using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>The climbing rope of the flying island (<see cref="DesertIslandBody"/>): the only way up from the sand, and a way down from the jetty. Like a mantle it is a scripted move: the
    /// controller is switched off and the body is put where the hands are, on the rope, every frame (so that the body goes where the island goes, and sways with the rope); the camera and the
    /// hands are the usual ones (<see cref="DrawParkourHands"/> puts the hands on the rope, one over the other).
    ///
    /// Controls: W / S (stick) up and down, the run key makes it faster, Space lets go with a hop. At the top, with the feet level with the jetty, the climber steps off onto it by himself;
    /// at the bottom, with the feet on the ground, he lets go.</summary>
    public partial class PlayerController
    {
        enum RopePhase { None, Grab, Hang, ExitTop }
        enum RopeEnd { Ground, Top, Jump, Fall, Cancel }

        const float RopeGrabTime = 0.30f, RopeExitTime = 0.50f, RopeHandStep = 0.55f;
        RopePhase ropePhase;
        DesertIslandBody ropeIsland;
        float ropeDepth, ropeSpeed, ropeBlend, ropeCycle, ropeExitT, ropeDirSign = 1f;
        /// <summary>Where the hands came from and where the feet leave the rope, in the frame of the island: the island moves (4.4 m/s with twelve men) while the hands take hold or let go, and
        /// a point of the world would have left the climber behind and then pulled him back with a jerk.</summary>
        Vector3 ropeFrom, ropeExitFrom;
        /// <summary>Where the player is reborn if he was born on the island (island frame): the island has moved by then, so the world position is made again.</summary>
        Vector3? spawnOnIsland;

        /// <summary>Hanging from the rope of the flying island (taking it, climbing it, or stepping off it onto the jetty).</summary>
        public bool OnRope => ropePhase != RopePhase.None;
        /// <summary>How far under the pulley the hands are (m).</summary>
        public float RopeDepth => ropeDepth;
        public float RopeClimbSpeed => ropeSpeed;
        /// <summary>For the tests: what the hands are doing (none, grab, hang, exit).</summary>
        public string RopeStateName => ropePhase.ToString();

        /// <summary>The island moved 'delta' this frame and this player stands on it (or is in the air over it): he goes with it. A character controller is not moved by what it stands on, so it
        /// is moved by hand, keeping its contact with the deck (a step down while it was on the ground, so that <c>isGrounded</c> stays true).</summary>
        public void CarryBy(Vector3 delta, bool glue = true)
        {
            if (cc == null) return;
            if (!cc.enabled) { transform.position += delta; return; }
            // 'glue': the extra step down that keeps the contact with a deck that moves away under the feet; not when the deck comes up to meet them
            cc.Move(glue && cc.isGrounded ? delta + Vector3.down * 0.05f : delta);
        }

        /// <summary>The player takes the rope of the island at 'depth' metres under its pulley. Vero if he has it.</summary>
        public bool BeginRope(DesertIslandBody island, float depth)
        {
            if (island == null || OnRope || !alive || Downed || Riding || cc == null || !DesertMode.Active) return false;
            ResetSwimming();
            if (Mantling) EndMantle(false);
            ClearGrapple();
            ResetSlide();
            ResetParkour();
            ResetLanding();
            ropeIsland = island;
            ropePhase = RopePhase.Grab;
            float top = DesertIslandBody.RopeDeckHands + 0.1f;
            ropeDepth = Mathf.Clamp(depth, top, Mathf.Max(top + 0.1f, island.RopeLowestHands - 0.4f));
            ropeFrom = island.LocalOf(transform.position);
            ropeBlend = 0f; ropeSpeed = 0f; ropeCycle = 0f; ropeDirSign = 1f;
            vel = Vector3.zero;
            jumpBuf = coyote = 0f;
            slide = false; crouch = false; lean = 0f;
            cc.enabled = false;
            weapon?.BeginParkour();
            return true;
        }

        /// <summary>Where the feet are when the hands are 'depth' metres under the pulley: the body hangs straight under the hands, a little behind the rope (the side one is looking from).</summary>
        Vector3 RopeBodyAt(float depth)
        {
            Vector3 hands = ropeIsland.RopePointAt(depth);
            Vector3 back = new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
            return hands + back * 0.34f + Vector3.down * DesertIslandBody.HandsAboveFeet;
        }

        /// <summary>One frame on the rope (called by UpdateBody, with the movement keys already read).</summary>
        void RopeStep(float dt, float forward, bool inputEnabled, bool fast, bool jumpPressed)
        {
            var isl = ropeIsland;
            if (isl == null || !DesertIslandBody.Active || !alive || Downed) { EndRope(RopeEnd.Fall); return; }
            if (ropePhase == RopePhase.Grab)
            {
                ropeBlend = Mathf.MoveTowards(ropeBlend, 1f, dt / RopeGrabTime);
                transform.position = Vector3.Lerp(isl.WorldOf(ropeFrom), RopeBodyAt(ropeDepth), Mathf.SmoothStep(0f, 1f, ropeBlend));
                if (ropeBlend >= 1f) ropePhase = RopePhase.Hang;
                return;
            }
            if (ropePhase == RopePhase.ExitTop)
            {
                ropeExitT = Mathf.Min(1f, ropeExitT + dt / RopeExitTime);
                Vector3 to = isl.WorldOf(new Vector3(DesertIsland.RopeX, DesertIsland.DeckY + 0.05f, DesertIsland.LandingZ));
                Vector3 p = Vector3.Lerp(isl.WorldOf(ropeExitFrom), to, Mathf.SmoothStep(0f, 1f, ropeExitT));
                p.y += Mathf.Sin(ropeExitT * Mathf.PI) * 0.55f;
                transform.position = p;
                if (ropeExitT >= 1f) { transform.position = to; EndRope(RopeEnd.Top); }
                return;
            }

            // hanging: Space lets go with a hop; W and S climb
            if (inputEnabled && jumpPressed) { EndRope(RopeEnd.Jump); return; }
            float input = inputEnabled ? Mathf.Clamp(forward, -1f, 1f) : 0f;
            ropeSpeed = DesertIsland.ClimbSpeed(ropeSpeed, input, fast && inputEnabled, dt);
            if (Mathf.Abs(ropeSpeed) > 0.05f) ropeDirSign = Mathf.Sign(ropeSpeed);
            float lowest = isl.RopeLowestHands, topDepth = DesertIslandBody.RopeDeckHands - 0.3f;
            float next = ropeDepth - ropeSpeed * dt;                         // up is towards the pulley: the depth falls
            ropeCycle += Mathf.Abs(ropeDepth - next);
            if (next <= topDepth)
            {
                // the feet are level with the jetty: the climber steps off onto it
                ropeDepth = topDepth;
                ropeSpeed = 0f;
                Vector3 leaving = RopeBodyAt(ropeDepth);
                ropeExitFrom = isl.LocalOf(leaving);
                ropeExitT = 0f;
                ropePhase = RopePhase.ExitTop;
                transform.position = leaving;
                return;
            }
            ropeDepth = next;
            if (ropeDepth >= lowest - 0.001f && (ropeSpeed < -0.05f || ropeDepth > lowest + 0.05f))
            {
                // the feet are on the ground (or the ground has risen under them): let go
                ropeDepth = Mathf.Min(ropeDepth, lowest);
                transform.position = RopeBodyAt(ropeDepth);
                EndRope(RopeEnd.Ground);
                return;
            }
            transform.position = RopeBodyAt(ropeDepth);
        }

        void EndRope(RopeEnd how)
        {
            if (!OnRope) return;
            Vector3 back = new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
            ropePhase = RopePhase.None;
            ropeIsland = null;
            ropeSpeed = 0f;
            if (how == RopeEnd.Ground)
            {
                Vector3 p = transform.position;
                if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var floor, 4f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) p.y = floor.point.y + 0.04f;
                transform.position = p;
            }
            cc.height = heightCrouch;
            cc.center = Vector3.up * (heightCrouch * 0.5f);
            cc.enabled = true;
            Enemy.IgnorePlayerBodies();
            crouch = true;
            vel = how == RopeEnd.Jump ? back * 3.4f + Vector3.up * 3.2f : Vector3.zero;
            coyote = 0f;
        }

        /// <summary>The hands on the rope: one over the other, taking turns every <see cref="RopeHandStep"/> metres of rope, in the direction the climber goes.</summary>
        void DrawRopeHands(float dt)
        {
            var isl = ropeIsland;
            if (isl == null || climbHands == null) { climbHands?.Hide(); return; }
            float cycle = ropeCycle / RopeHandStep;
            int step = Mathf.FloorToInt(cycle);
            float progress = cycle - step;
            Vector3 hold = isl.RopePointAt(ropeDepth - ropeDirSign * 0.30f), previous = isl.RopePointAt(ropeDepth + ropeDirSign * 0.30f);
            Vector3 normal = transform.position - hold;
            normal.y = 0f;
            normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
            climbHands.Tick(previous, hold, normal, normal, (step & 1) == 0, true, progress, true, parkourStow, dt);
        }

        bool RopePrompt()
        {
            hud?.SetPrompt(PadControls.Preferred ? "STICK  SALI E SCENDI  (CORSA: IN FRETTA)   /   A  LASCIA LA CORDA" : "W S  SALI E SCENDI  (MAIUSC: IN FRETTA)   /   SPAZIO  LASCIA LA CORDA");
            return true;
        }
    }
}
