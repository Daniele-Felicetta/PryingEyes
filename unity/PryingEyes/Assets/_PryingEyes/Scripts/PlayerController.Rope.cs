using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>The rope of the flying island (<see cref="DesertIslandBody"/>): the only way up from the sand, and a way down from the jetty. It is a line one hooks onto, as with the grappling hook:
    /// the winch of the harness clamps on the rope and takes the player along it by itself (<see cref="DesertIsland.LineSpeed"/>, the reel of the grapple), with the weapon in his hands. The
    /// controller is switched off and the body is put beside the rope every frame, on the side it took it from: it goes where the island goes, sways with the rope, and looking about does not
    /// swing it round.
    ///
    /// F takes it where one looks at it (up or down along it), and so does the grapple's key aimed at it from afar (<see cref="LaunchGrapple"/>). From the island it goes down, from anywhere else
    /// up. W and S (the stick) choose the way and it stays chosen; C held (B on the pad, which switches) holds still; Space or the grapple's key let go with a hop. At the top the player is swung
    /// onto the jetty; at the bottom he is set down on his feet.</summary>
    public partial class PlayerController
    {
        enum RopePhase { None, Grab, Hang, ExitTop }
        enum RopeEnd { Ground, Top, Jump, Fall, Cancel }

        /// <summary>Where the body hangs beside the rope, as seen from where it took it (m): behind it and to its right, so that the rope runs in front on the left, clear of the weapon.</summary>
        const float RopeBehind = 0.35f, RopeBesideRight = 0.23f;
        const float RopeExitTime = 0.50f;
        /// <summary>How far under the hands the winch is clamped on the rope (m): at the belt, so that it is seen when one looks down and is never in the way of the sights.</summary>
        const float RopeWinchBelowHands = 0.82f;
        RopePhase ropePhase;
        DesertIslandBody ropeIsland;
        float ropeDepth, ropeSpeed, ropeBlend, ropeGrabTime, ropeExitT;
        int ropeWay, ropeStick;
        bool ropeFresh, ropeHoldIgnored;
        /// <summary>Taken from the island: the winch first brings the player over to the rope and only then goes (going down while still coming from the deck would cross the rock).</summary>
        bool ropeFromIsland;
        /// <summary>From the rope to the feet (horizontal), and the offset the body had from there when it took the rope: the island moves (4.4 m/s with twelve men) while the winch takes hold, so
        /// these are offsets, not places. Where the body leaves the rope at the top is kept in the frame of the island for the same reason.</summary>
        Vector3 ropeSide, ropeFrom, ropeExitFrom;
        GrappleVisual ropeVisual;
        AudioSource ropeWinchLoop;
        /// <summary>Where the player is reborn if he was born on the island (island frame): the island has moved by then, so the world position is made again.</summary>
        Vector3? spawnOnIsland;

        /// <summary>Hooked on the rope of the flying island (being pulled onto it, riding it, or swung onto the jetty).</summary>
        public bool OnRope => ropePhase != RopePhase.None;
        /// <summary>How far under the pulley the hands are (m).</summary>
        public float RopeDepth => ropeDepth;
        /// <summary>The speed along the rope (m/s, positive up).</summary>
        public float RopeClimbSpeed => ropeSpeed;
        /// <summary>For the tests: what the rope is doing (none, grab, hang, exit).</summary>
        public string RopeStateName => ropePhase.ToString();
        /// <summary>For the tests: the winch is heard, and its pitch (it rises with the speed).</summary>
        public bool RopeWinchPlaying => ropeWinchLoop != null && ropeWinchLoop.isPlaying;
        public float RopeWinchPitch => ropeWinchLoop != null ? ropeWinchLoop.pitch : 0f;

        /// <summary>The island moved 'delta' this frame and this player stands on it (or is in the air over it): he goes with it. A character controller is not moved by what it stands on, so it
        /// is moved by hand, keeping its contact with the deck (a step down while it was on the ground, so that <c>isGrounded</c> stays true).</summary>
        public void CarryBy(Vector3 delta, bool glue = true)
        {
            if (cc == null) return;
            if (!cc.enabled) { transform.position += delta; return; }
            // 'glue': the extra step down that keeps the contact with a deck that moves away under the feet; not when the deck comes up to meet them
            cc.Move(glue && cc.isGrounded ? delta + Vector3.down * 0.05f : delta);
        }

        /// <summary>The player hooks onto the rope of the island at 'depth' metres under its pulley (from the island: just under the jetty, whatever the depth). Vero if he has it.</summary>
        public bool BeginRope(DesertIslandBody island, float depth)
        {
            if (island == null || OnRope || !alive || Downed || Riding || CheatFlight || cc == null || !DesertMode.Active) return false;
            ropeFromIsland = island.OnTopOf(transform.position);
            ResetSwimming();
            if (Mantling) EndMantle(false);
            ClearGrapple();
            ResetSlide();
            ResetParkour();
            ResetLanding();
            ropeIsland = island;
            ropePhase = RopePhase.Grab;
            float top = DesertIslandBody.RopeDeckHands + 0.1f;
            ropeDepth = ropeFromIsland ? top + 0.3f : Mathf.Clamp(depth, top, Mathf.Max(top + 0.1f, island.RopeLowestHands - 0.4f));
            ropeWay = ropeFromIsland ? -1 : 1;
            ropeFresh = true;
            ropeSpeed = 0f;
            // beside the rope on the side one comes from
            Vector3 rope = island.RopePointAt(ropeDepth);
            Vector3 toward = rope - transform.position;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 0.04f ? toward.normalized : new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            ropeSide = -toward * RopeBehind + new Vector3(toward.z, 0f, -toward.x) * RopeBesideRight;
            ropeFrom = transform.position - RopeBodyAt(ropeDepth);
            ropeBlend = 0f;
            ropeGrabTime = Mathf.Max(0.28f, ropeFrom.magnitude * 1.6f / GrappleReel.TopSpeed);          // from afar the pull is no faster than the grapple's
            vel = Vector3.zero;
            jumpBuf = coyote = mantleWindow = 0f;
            slide = crouch = crouchToggled = false;
            lean = 0f;
            cc.enabled = false;
            cc.height = heightStand;
            cc.center = Vector3.up * (heightStand * 0.5f);
            FovPunch(2.2f);
            Sfx.UI(SoundBank.Impact(PryingEyes.Surface.Metal), 0.38f, 1.32f);          // the clank of the grapple's hook
            Sfx.At(SoundBank.Impact(PryingEyes.Surface.Metal), rope, 0.45f, 1.08f);
            return true;
        }

        /// <summary>Where the feet are when the hands are 'depth' metres under the pulley: beside the rope.</summary>
        Vector3 RopeBodyAt(float depth) => ropeIsland.RopePointAt(depth) + ropeSide + Vector3.down * DesertIslandBody.HandsAboveFeet;

        /// <summary>One frame on the rope (called by UpdateBody, with the keys already read). Letting go takes the jump and the grapple's key of this frame with it: they do nothing else.</summary>
        void RopeStep(float dt, float forward, bool hold, bool inputEnabled, ref bool jumpPressed, ref bool grapplePressed)
        {
            var isl = ropeIsland;
            if (isl == null || !DesertIslandBody.Active || !alive || Downed) { EndRope(RopeEnd.Fall); return; }
            SoundRopeWinch(dt);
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
            if (inputEnabled && (jumpPressed || grapplePressed))
            {
                jumpPressed = grapplePressed = false;
                EndRope(RopeEnd.Jump);
                return;
            }

            // the keys: only a push made on the rope counts (not one held from before, as when one walks to the jetty with W and takes it)
            int stick = !inputEnabled ? 0 : forward > 0.5f ? 1 : forward < -0.5f ? -1 : 0;
            hold &= inputEnabled;
            if (ropeFresh) { ropeFresh = false; ropeHoldIgnored = hold; }
            else if (stick != 0 && stick != ropeStick) ropeWay = stick;
            ropeStick = stick;
            ropeHoldIgnored &= hold;
            int way = hold && !ropeHoldIgnored ? 0 : ropeWay;

            if (ropePhase == RopePhase.Grab)
            {
                ropeBlend = Mathf.MoveTowards(ropeBlend, 1f, dt / ropeGrabTime);
                if (ropeBlend >= 1f) ropePhase = RopePhase.Hang;
                else if (ropeFromIsland) way = 0;
            }
            float lowest = isl.RopeLowestHands, highest = DesertIslandBody.RopeDeckHands - 0.3f;
            ropeSpeed = DesertIsland.LineSpeed(ropeSpeed, way, way > 0 ? ropeDepth - highest : lowest - ropeDepth, dt);
            ropeDepth -= ropeSpeed * dt;                                          // up is towards the pulley: the depth falls
            if (ropeDepth <= highest + DesertIsland.LineEnd)
            {
                ropeDepth = Mathf.Max(ropeDepth, highest);
                if (ropeSpeed > 0f) ropeSpeed = 0f;
                if (way > 0 && ropePhase == RopePhase.Hang)
                {
                    // the feet are level with the jetty: the winch swings the player onto it
                    transform.position = RopeBodyAt(ropeDepth);
                    ropeExitFrom = isl.LocalOf(transform.position);
                    ropeExitT = 0f;
                    ropePhase = RopePhase.ExitTop;
                    return;
                }
            }
            // the feet are on the ground (going down, or the ground has risen under a body that is held still); on the way up a rising ground just carries it
            bool landed = ropeDepth >= lowest - DesertIsland.LineEnd && (way < 0 || (way == 0 && ropeDepth > lowest + DesertIsland.LineEnd));
            ropeDepth = Mathf.Min(ropeDepth, lowest);
            Vector3 grab = ropePhase == RopePhase.Grab ? ropeFrom * (1f - Mathf.SmoothStep(0f, 1f, ropeBlend)) : Vector3.zero;
            transform.position = RopeBodyAt(ropeDepth) + grab;
            if (landed) EndRope(RopeEnd.Ground);
        }

        void EndRope(RopeEnd how)
        {
            if (!OnRope) return;
            // let go with a hop away from the rope; while the winch is still pulling the player in from afar, he keeps going the way it pulls (as when the grapple is released)
            Vector3 off = ropePhase == RopePhase.Grab && ropeFrom.sqrMagnitude > 1f ? -ropeFrom * (6f * ropeBlend * (1f - ropeBlend) / ropeGrabTime)
                : ropeSide.sqrMagnitude > 1e-4f ? ropeSide.normalized * 2.8f : -new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 2.8f;
            float speed = ropeSpeed;
            ropePhase = RopePhase.None;
            ropeIsland = null;
            ropeSpeed = 0f;
            ropeVisual?.Hide();
            if (ropeWinchLoop != null) { ropeWinchLoop.Stop(); ropeWinchLoop.volume = 0f; }
            // letting go: the swish of the grapple's release, the feet on the sand, or the clunk of the winch coming off the jetty's pulley
            if (how == RopeEnd.Jump) Sfx.UI(SoundBank.KnifeSwish, 0.4f, 1.26f);
            else if (how == RopeEnd.Ground) Sfx.UI(SoundBank.Step(3), 0.9f, 0.8f);
            else if (how == RopeEnd.Top) Sfx.UI(SoundBank.Impact(PryingEyes.Surface.Metal), 0.24f, 0.9f);
            Vector3 p = transform.position;
            if (how == RopeEnd.Ground && Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var floor, 4f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore))
                transform.position = new Vector3(p.x, floor.point.y + 0.04f, p.z);
            bool room = StandFree(transform.position, heightStand, cc.radius);
            cc.height = room ? heightStand : heightCrouch;
            cc.center = Vector3.up * (cc.height * 0.5f);
            cc.enabled = true;
            Enemy.IgnorePlayerBodies();
            crouch = !room;
            // going up some of the speed goes with the hop, going down a little of the fall
            vel = how == RopeEnd.Jump ? new Vector3(off.x, Mathf.Clamp(3.2f + 0.3f * speed, -3f, 7.5f), off.z) : Vector3.zero;
            jumpBuf = coyote = mantleWindow = 0f;
        }

        /// <summary>The winch is heard while the player is on the rope: faster, higher and louder with the speed; held still it only hums, and it is silent while the player is swung onto the jetty.</summary>
        void SoundRopeWinch(float dt)
        {
            if (ropeWinchLoop == null) ropeWinchLoop = Sfx.Loop(gameObject, SoundBank.RopeWinch, 0f, 2.5f, 40f);
            if (ropeWinchLoop == null) return;
            if (!ropeWinchLoop.isPlaying) { ropeWinchLoop.volume = 0f; ropeWinchLoop.Play(); }
            float run = Mathf.Clamp01(Mathf.Abs(ropeSpeed) / GrappleReel.TopSpeed);
            float want = ropePhase == RopePhase.ExitTop ? 0f : 0.07f + 0.55f * Mathf.Sqrt(run);
            ropeWinchLoop.volume = Mathf.MoveTowards(ropeWinchLoop.volume, want * GameSettings.Effects, dt * 3f);
            ropeWinchLoop.pitch = Mathf.MoveTowards(ropeWinchLoop.pitch, 0.6f + 0.65f * run, dt * 3f);
        }

        /// <summary>The winch of the harness clamped on the rope, with the strap to it (the grapple's own winch).</summary>
        void DrawRopeClamp()
        {
            if (!OnRope || ropePhase == RopePhase.ExitTop) { ropeVisual?.Hide(); return; }
            ropeVisual ??= new GrappleVisual(transform);
            Vector3 toward = -ropeSide;
            toward.y = 0f;
            ropeVisual.DrawClamped(transform.position + Vector3.up * (DesertIslandBody.HandsAboveFeet - RopeWinchBelowHands) + toward.normalized * 0.16f, ropeIsland.RopePointAt(ropeDepth + RopeWinchBelowHands));
        }

        bool RopePrompt()
        {
            hud?.SetPrompt(PadControls.Preferred ? "STICK  SU E GIÙ   /   B  FERMATI   /   A  SGANCIATI" : "W S  SU E GIÙ   /   C  FERMATI   /   SPAZIO  SGANCIATI");
            return true;
        }
    }
}
