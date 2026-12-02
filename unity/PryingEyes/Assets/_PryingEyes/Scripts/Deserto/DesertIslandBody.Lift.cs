using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>How the lift of the flying island works (the rules are <see cref="DesertLift"/>, what it is made of is <c>DesertIslandBody.LiftBuild.cs</c>). It is the way UP for the vehicles of the
    /// player, and a way down with them.
    ///
    /// <b>One trip.</b> Somebody asks for it (the lever on the platform, the bell-pull at the foot of the rope, or the pedestal on the apron, when the platform is down). The island is held: its men let
    /// go and the brakes of the gantry stop it. When it is still, the platform looks for the place along its rail where the sand under it is good (flat enough, no water, no building: <see cref="DesertLift.Ground"/>),
    /// the west leaf stands up, the trolley runs there, and the platform goes down, gently (<see cref="DesertLift.Advance"/>), with whatever stands on it. On the sand its legs come down, the east leaf lies
    /// down as the top of a ramp and a telescopic piece reaches the sand. When it is called up (the lever, the pedestal; or by itself, after <see cref="DesertLift.IdleOnTheSand"/> s with nobody near) the ramp has
    /// to be clear: the legs go up, the leaf stands up, and the platform rises; at the top the west leaf lies down and the island is let go. A platform that has come up away from the pedestal's lane runs back to it
    /// when nobody is near.
    ///
    /// <b>Safety.</b> The platform never comes down on somebody who stands under it (it hovers over him); never rises while somebody is on its ramp; a bike on the deck is stopped softly before a gate and the
    /// rails (<see cref="DesertLift.LimitOnDeck"/>); the people and bikes on the deck are carried by hand by the platform's own motion (a character controller is not moved by what it stands on).</summary>
    public sealed partial class DesertIslandBody
    {
        DesertLift.State liftState = DesertLift.State.Docked;
        float liftDrop, liftSpeed, liftTarget;
        float railZ = DesertLift.DockZ, railTargetZ = DesertLift.DockZ, railSpeed;
        bool liftAsked, liftPlanned, raiseAsked;
        float westT, eastT = 1f, legsT, rampTail, humBlend, liftIdle, homeIdle, hoverToastT, liftHoverAim;
        bool liftHovering;
        DesertLift.Site liftSite;
        Vector3 liftClearFrom, liftClearTo;
        /// <summary>For the tests: the strip of sand kept clear under the platform and its ramp (world).</summary>
        public Vector3 LiftClearFrom => liftClearFrom;
        public Vector3 LiftClearTo => liftClearTo;
        readonly float[] legLen = new float[4];
        static readonly List<Site> liftSitesNear = new List<Site>();

        // ------------------------------------------------------------------ what the rest of the game reads
        public DesertLift.State LiftState => liftState;
        public bool LiftAsked => liftAsked;
        public bool RaiseAsked => raiseAsked;
        /// <summary>How far the deck hangs under its dock (m), where the platform runs along the rail (z, island frame), and the place it has chosen to land.</summary>
        public float LiftDrop => liftDrop;
        public float LiftRailZ => railZ;
        public DesertLift.Site LiftLanding => liftSite;
        public bool RailBusy => Mathf.Abs(railZ - railTargetZ) > 0.01f;
        public static float LiftHomeZ => DesertLift.DockZ;
        /// <summary>The island does not move while the platform is away from its dock or somebody has asked for it, nor while the slide is out.</summary>
        public bool HoldIsland => liftAsked || liftState != DesertLift.State.Docked || SlideHolds;
        /// <summary>The west end of the deck is open (the platform is docked, at rest, the leaf lies flat) and the east end (the platform is on the sand, the ramp is down).</summary>
        public bool LiftWestOpen => liftState == DesertLift.State.Docked && !liftAsked && !RailBusy && westT < 0.2f;
        public bool LiftEastOpen => liftState == DesertLift.State.Grounded && !raiseAsked && eastT < 0.2f;
        public Transform LiftPlatform => liftPlatformT;
        public float LiftSpeed => liftSpeed;
        public float LiftTargetDrop => liftTarget;
        /// <summary>For the tests: the three places where the lift is used, one of its cables, the tip of its ramp (world), and how far the bottom of a leg is over the sand under it.</summary>
        public IslandPost LiftConsoleSpot => liftConsolePost;
        public IslandPost LiftConsoleEastSpot => liftConsoleEastPost;
        public IslandPost LiftCallSpot => liftCallPost;
        public IslandPost LiftBellSpot => liftBellPost;
        public LineRenderer LiftCable(int i) => liftCables[i];
        public Vector3 LiftRampTip => liftTail != null ? liftTail.TransformPoint(new Vector3(1f, -0.05f, 0f)) : Vector3.zero;
        public float LiftLegGap(int i)
        {
            Vector3 p = liftLegs[i].position;
            return p.y - liftLegs[i].localScale.y - DesertWorld.Height(p.x, p.z);
        }
        /// <summary>The centre of the deck, world.</summary>
        public Vector3 LiftDeckWorld => position + new Vector3(DesertLift.PlatformX0 + DesertLift.Length * 0.5f, DesertIsland.DeckY - liftDrop, railZ);

        /// <summary>Is this world point on the deck of the platform, wherever it is (within 'grow' metres of it, and up to 'height' m over it)?</summary>
        public bool OnLiftDeck(Vector3 world, float grow = 0.3f, float height = 3.2f)
        {
            if (liftPlatformT == null) return false;
            Vector3 l = world - position;
            float u = l.x - DesertLift.PlatformX0, v = l.z - railZ, h = l.y - (DesertIsland.DeckY - liftDrop);
            return u >= -grow && u <= DesertLift.Length + grow && Mathf.Abs(v) <= DesertLift.Width * 0.5f + grow && h >= -0.6f && h <= height;
        }

        static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        public const string MoveAway = "Spostati: la piattaforma dell'ascensore sta scendendo proprio sopra di te.";
        public const string LiftUpLine = "L'ascensore è su: l'isola riparte.";
        public const string LiftBlockedBySlide = "L'ascensore è bloccato: lo scivolo è calato. Ritiralo con la leva dello scivolo, poi potrai usare l'ascensore.";
        public const string NoLanding = "Qui sotto non c'è un posto piano per la piattaforma (acqua, edifici o pendii): fai avanzare l'isola, o scendi con lo scivolo o la corda.";
        public const string BellPulled = "Tiri la maniglia: l'isola si ferma e l'ascensore scende. Cerca la sua luce rossa sotto il bordo est dell'isola.";
        public static string LandedLine(bool readerOnTheSand) => "L'ascensore è a terra" + (readerOnTheSand ? ": sali in moto sulla rampa e usa la leva sulla piattaforma." : ": la rampa è giù.");

        readonly List<PlayerController> liftRiders = new List<PlayerController>(4);

        // ------------------------------------------------------------------ every frame
        void TickLift(float dt)
        {
            if (liftPlatformT == null) return;
            dt = Mathf.Min(dt, 0.1f);
            bool idleDocked = liftState == DesertLift.State.Docked && !liftAsked && !RailBusy;
            westT = Mathf.MoveTowards(westT, idleDocked ? 0f : 1f, dt / 0.7f);
            bool eastShut = liftState != DesertLift.State.Grounded || raiseAsked;
            eastT = Mathf.MoveTowards(eastT, eastShut ? 1f : 0f, dt / 1.4f);
            bool legsWanted = (liftState == DesertLift.State.Grounded && !raiseAsked) || (liftState == DesertLift.State.Lowering && liftTarget - liftDrop < 5f);
            legsT = Mathf.MoveTowards(legsT, legsWanted ? 1f : 0f, dt / 1.2f);
            switch (liftState)
            {
                case DesertLift.State.Docked: TickLiftDocked(dt); break;
                case DesertLift.State.Lowering:
                case DesertLift.State.Raising: TickLiftTravel(dt); break;
                default: TickLiftGrounded(dt); break;
            }
            PoseLift();
            DrawCables();
            TickLiftSound(dt);
            TickLiftLamps(dt);
        }

        void TickLiftDocked(float dt)
        {
            if (liftAsked)
            {
                if (speed > 0.001f) return;                         // the island is still braking
                if (!liftPlanned)
                {
                    if (!PlanLanding(out string why)) { liftAsked = false; News(why); return; }
                    liftPlanned = true;
                }
                if (westT < 0.98f) return;                          // the bridge goes up first
                if (RailBusy) { RunRail(dt); return; }
                liftState = DesertLift.State.Lowering; liftSpeed = 0f; liftAsked = false; liftPlanned = false; liftIdle = 0f;
                Sfx.At(SoundBank.Doors, LiftDeckWorld, 0.8f, 0.8f, 6f, 90f);
                return;
            }
            if (RailBusy) { if (westT >= 0.98f) RunRail(dt); return; }
            if (Mathf.Abs(railZ - LiftHomeZ) > 0.05f)
            {
                // it came up away from its lane: when nobody is near it goes back
                homeIdle = AnyoneNear(LiftDeckWorld, 9f) ? 0f : homeIdle + dt;
                if (homeIdle >= 10f && !SlideOut) { railTargetZ = LiftHomeZ; homeIdle = 0f; }          // (not while the chute is out: the platform would run through its mouth)
            }
            else homeIdle = 0f;
        }

        void RunRail(float dt)
        {
            float dist = railTargetZ - railZ, dir = dist >= 0f ? 1f : -1f;
            float want = dir * Mathf.Max(0.5f, Mathf.Min(DesertLift.RailSpeed, Mathf.Sqrt(2f * 1.6f * 0.9f * Mathf.Abs(dist))));
            railSpeed = Mathf.MoveTowards(railSpeed, want, 1.6f * dt);
            float next = railZ + railSpeed * dt;
            if ((next - railTargetZ) * dir >= 0f || Mathf.Abs(dist) < 0.02f) { next = railTargetZ; railSpeed = 0f; }
            MovePlatform(liftDrop, next);
        }

        void TickLiftTravel(float dt)
        {
            bool down = liftState == DesertLift.State.Lowering;
            float aim = down ? liftTarget : 0f;
            hoverToastT -= dt;
            // somebody on the sand under it: it hovers over him until he moves away. From full speed it needs 28 m to stop, so it looks from far. The place where it stops is chosen once, when it first sees him
            // (10 m over the landing, or, if it cannot stop there any more, as soon as it can): a mark that moved with the platform would never be reached
            if (down && liftTarget - liftDrop < 48f && SomeoneUnderPlatform(3f))
            {
                if (!liftHovering)
                {
                    liftHovering = true;
                    float stopsIn = liftSpeed * liftSpeed / (2f * DesertLift.Accel * 0.8f) + 0.5f;
                    liftHoverAim = Mathf.Min(liftTarget, Mathf.Max(liftTarget - 10f, liftDrop + stopsIn));
                }
                aim = Mathf.Min(aim, liftHoverAim);
                WarnUnderPlatform(3f);
            }
            else liftHovering = false;
            float d = liftDrop, sp = liftSpeed;
            DesertLift.Advance(ref d, ref sp, aim, dt);
            // somebody who steps under it in its last metres (too late for it to hover): it stops where it is, with the deck still over his head, until he has gone
            if (down && liftTarget - liftDrop < 8f && SomeoneUnderPlatform(0.3f, 2.6f, d))
            {
                WarnUnderPlatform(0.3f, 2.6f, d);
                d = liftDrop; sp = 0f;
            }
            liftSpeed = sp;
            MovePlatform(d, railZ);
            if (liftDrop == aim && liftSpeed == 0f && aim == (down ? liftTarget : 0f))
            {
                if (down) LiftLanded();
                else LiftDocked();
            }
        }

        void LiftLanded()
        {
            liftState = DesertLift.State.Grounded; liftIdle = 0f; raiseAsked = false;
            LiftClearBikes(railZ, position.y + DesertIsland.DeckY - liftDrop);
            Sfx.At(SoundBank.Creak, LiftDeckWorld, 0.8f, 0.7f, 6f, 120f);
            // each one reads what to do from where they are: down on the sand there is a ramp to ride up, up on the island it is only down
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) Tell(ps[i], LandedLine(ps[i].transform.position.y < position.y - 20f));
        }

        void LiftDocked()
        {
            liftState = DesertLift.State.Docked; liftSpeed = 0f; liftDrop = 0f;
            DesertTerrain.Pins.Remove(liftPinKey);
            Sfx.At(SoundBank.Doors, LiftDeckWorld, 0.8f, 0.9f, 6f, 90f);
            News(LiftUpLine);
        }

        void TickLiftGrounded(float dt)
        {
            if (raiseAsked)
            {
                if (eastT >= 0.98f && legsT <= 0.02f) { liftState = DesertLift.State.Raising; liftSpeed = 0f; }
                return;
            }
            // nobody near for a while: it goes back up by itself and the island is let go
            liftIdle = AnyoneNear(LiftDeckWorld, 45f) ? 0f : liftIdle + dt;
            if (liftIdle >= DesertLift.IdleOnTheSand && RampClear()) raiseAsked = true;
        }

        // ------------------------------------------------------------------ the move of the platform, and who goes with it
        /// <summary>The platform goes to this depth and this place on the rail. What stands on its deck goes with it: the people first when it goes up (the deck would run into them), after it when it goes down
        /// (they follow it to the deck).</summary>
        void MovePlatform(float newDrop, float newZ)
        {
            float dy = -(newDrop - liftDrop), dz = newZ - railZ;
            if (Mathf.Abs(dy) < 1e-7f && Mathf.Abs(dz) < 1e-7f) return;
            var riders = liftRiders;
            Seats.Players(riders);
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var p = riders[i];
                if (!p.alive || p.OnRope || (p.Riding && !p.RideGrounded) || !OnLiftDeck(p.transform.position, 0.25f)) riders.RemoveAt(i);
            }
            Vector3 d = new Vector3(0f, dy, dz);
            bool deckFirst = dy < 0f;
            if (!deckFirst) for (int i = 0; i < riders.Count; i++) riders[i].CarryBy(d, glue: dy <= 0f);
            liftDrop = newDrop; railZ = newZ;
            PlaceLift();
            Physics.SyncTransforms();
            if (deckFirst) for (int i = 0; i < riders.Count; i++) riders[i].CarryBy(d, glue: true);
        }

        void PlaceLift()
        {
            liftPlatformT.localPosition = new Vector3(DesertLift.PlatformX0, DesertIsland.DeckY - liftDrop, railZ);
            liftTrolleyT.localPosition = new Vector3(DesertLift.PlatformX0 + DesertLift.Length * 0.5f, DesertIsland.DeckY + LiftRailY, railZ);
        }

        void PoseLift()
        {
            float we = Smooth(westT), ee = Smooth(eastT);
            liftWestHinge.localRotation = Quaternion.Euler(0f, 0f, -90f * we);
            liftEastHinge.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-DesertLift.RampAngleDeg, 90f, ee));
            float tail = rampTail * (1f - ee);
            liftTail.localScale = new Vector3(Mathf.Max(0.001f, tail), 1f, 1f);
            liftTailCollider.enabled = tail > 0.05f;
            float lg = Smooth(legsT);
            for (int i = 0; i < 4; i++) liftLegs[i].localScale = new Vector3(1f, Mathf.Max(0.001f, legLen[i] * lg), 1f);
        }

        // ------------------------------------------------------------------ the landing
        static bool LiftBlocked(float x, float z)
        {
            if (DesertWorld.LakeAt(x, z, out _, out _)) return true;
            DesertWorld.SitesNear(x, z, 3f, liftSitesNear);
            return liftSitesNear.Count > 0;
        }

        /// <summary>Looks along the rail for the nearest place where the platform can land (the same search the lab runs along the whole path of the island), and gets everything ready for it.</summary>
        bool PlanLanding(out string why)
        {
            why = null;
            float cx = DesertLift.PlatformX0 + DesertLift.Length * 0.5f;
            DesertLift.Site best = default; float bestZ = 0f, bestCost = float.MaxValue;
            for (float z = DesertLift.RailZ0; z <= DesertLift.RailZ1 + 1e-3f; z += DesertLift.RailStep)
            {
                if (!DesertLift.Parkable(z)) continue;
                DesertIsland.ToWorld(cx, z, path, out float wx, out float wz);
                var s = DesertLift.Ground(wx, wz, DesertWorld.Height, LiftBlocked);
                if (!s.ok) continue;
                float cost = Mathf.Abs(z - railZ);
                if (cost < bestCost) { best = s; bestZ = z; bestCost = cost; }
            }
            if (!best.ok)
            {
                why = NoLanding;
                return false;
            }
            liftSite = best; railTargetZ = bestZ;
            liftTarget = position.y + DesertIsland.DeckY - best.plateY;
            rampTail = Mathf.Max(0f, best.rampLength - LeafLength + 0.25f);
            // the legs: from under the corners of the deck to the sand
            float plateY = best.plateY;
            for (int i = 0; i < 4; i++)
            {
                Vector3 leg = LegAt(i);
                DesertIsland.ToWorld(DesertLift.PlatformX0 + leg.x, bestZ + leg.z, path, out float lx, out float lz);
                legLen[i] = Mathf.Clamp(plateY - 0.3f - DesertWorld.Height(lx, lz) + 0.06f, 0.15f, 3.6f);
            }
            DesertIsland.ToWorld(cx, bestZ, path, out float px, out float pz);
            DesertTerrain.Pins[liftPinKey] = new Vector3(px, plateY, pz);          // the sand under it and its ramp is built, with its collider, even if nobody is near
            // the sand under the platform and ahead of its ramp is kept clear of rocks and bushes while it is down (KeepSandClear)
            float rampEnd = DesertLift.PlatformX1 + best.rampLength * Mathf.Cos(DesertLift.RampAngleDeg * Mathf.Deg2Rad) + 3f;
            DesertIsland.ToWorld(DesertLift.PlatformX0 - 0.5f, bestZ, path, out float ax, out float az);
            DesertIsland.ToWorld(rampEnd, bestZ, path, out float bx, out float bz);
            liftClearFrom = new Vector3(ax, plateY, az); liftClearTo = new Vector3(bx, plateY, bz);
            LiftClearBikes(bestZ, plateY);
            return true;
        }

        /// <summary>The bikes left on the sand where the platform comes down (under its deck, or where its ramp will lie) are put aside, so that it does not come down through them: looked for when the
        /// place is chosen and again when it has landed. A bike on its deck rides with it; a bike that somebody rides keeps it up (it hovers).</summary>
        void LiftClearBikes(float z, float plateY)
        {
            float x1 = DesertLift.PlatformX1 + (liftSite.rampLength * Mathf.Cos(DesertLift.RampAngleDeg * Mathf.Deg2Rad)) + 1.2f;
            int moved = 0;
            foreach (var b in DesertBike.All)
            {
                if (b == null || b.InUse || b.transform.parent == liftPlatformT) continue;
                Vector3 l = b.transform.position - position;
                float half = b.Def.IsPlane ? 3.2f : 0.9f;
                if (l.x < DesertLift.PlatformX0 - half || l.x > x1 + half || Mathf.Abs(l.z - z) > DesertLift.Width * 0.5f + half) continue;
                if (b.transform.position.y > plateY + 1.5f || b.transform.position.y < plateY - 6f) continue;
                float side = (moved & 1) == 0 ? 1f : -1f;
                float aside = DesertLift.Width * 0.5f + half + 1.8f + 2f * (moved / 2);
                Vector3 at = position + new Vector3(Mathf.Clamp(l.x, DesertLift.PlatformX0, x1), 0f, z + side * aside);
                at.y = DesertWorld.Height(at.x, at.z) + 0.05f;
                b.Park(at, b.Heading);
                moved++;
            }
            if (moved > 0) News(moved == 1 ? "La moto che era dove si posa l'ascensore è stata spostata di lato." : $"{moved} mezzi che erano dove si posa l'ascensore sono stati spostati di lato.");
        }

        /// <summary>Is this player on the ground (or anywhere under the deck, up to 'within' metres below it) in the footprint of the platform, grown by 'grow' m? 'drop' is the depth the deck would have (NaN: the one it has).</summary>
        bool IsUnderPlatform(PlayerController p, float grow, float within = 220f, float drop = float.NaN)
        {
            if (p == null || !p.alive) return false;
            float deckY = position.y + DesertIsland.DeckY - (float.IsNaN(drop) ? liftDrop : drop);
            Vector3 l = p.transform.position - position;
            float u = l.x - DesertLift.PlatformX0, v = l.z - railZ, y = p.transform.position.y;
            return u >= -grow && u <= DesertLift.Length + grow && Mathf.Abs(v) <= DesertLift.Width * 0.5f + grow && y < deckY - 0.4f && y > deckY - within;
        }

        /// <summary>Is any of the players under the platform (<see cref="IsUnderPlatform"/>)?</summary>
        bool SomeoneUnderPlatform(float grow, float within = 220f, float drop = float.NaN)
        {
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) if (IsUnderPlatform(ps[i], grow, within, drop)) return true;
            return false;
        }

        /// <summary>Whoever is under the platform is told to move, each on their own screen, every few seconds while it waits for them.</summary>
        void WarnUnderPlatform(float grow, float within = 220f, float drop = float.NaN)
        {
            if (hoverToastT > 0f) return;
            hoverToastT = 4f;
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) if (IsUnderPlatform(ps[i], grow, within, drop)) Tell(ps[i], MoveAway);
        }

        /// <summary>Nobody (and no bike) stands on the ramp or on its leaf: the platform may rise.</summary>
        public bool RampClear()
        {
            if (liftState != DesertLift.State.Grounded) return true;
            float x0 = DesertLift.PlatformX1 + 0.1f, x1 = DesertLift.PlatformX1 + liftSite.rampLength * Mathf.Cos(DesertLift.RampAngleDeg * Mathf.Deg2Rad) + 1.2f;
            bool Inside(Vector3 world)
            {
                Vector3 l = world - position;
                return l.x >= x0 && l.x <= x1 && Mathf.Abs(l.z - railZ) <= TailWidth * 0.5f + 0.4f && l.y <= DesertIsland.DeckY - liftDrop + 2.8f && l.y >= DesertIsland.DeckY - liftDrop - 5f;
            }
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) if (ps[i].alive && Inside(ps[i].transform.position)) return false;
            foreach (var b in DesertBike.All) if (b != null && !b.InUse && Inside(b.transform.position)) return false;
            return true;
        }

        // ------------------------------------------------------------------ what the player asks for
        /// <summary>Send the platform down. Null when it goes; otherwise why not.</summary>
        public string LiftRequestDescent()
        {
            if (SlideOut) return LiftBlockedBySlide;
            if (liftState == DesertLift.State.Grounded) return "L'ascensore è già a terra.";
            if (liftState != DesertLift.State.Docked) return "L'ascensore è già in moto.";
            if (liftAsked) return "L'ascensore si sta già preparando: l'isola si ferma.";
            liftAsked = true; liftPlanned = false; homeIdle = 0f;
            return null;
        }

        /// <summary>Bring the platform up. Null when it goes; otherwise why not.</summary>
        public string LiftRequestRaise()
        {
            if (liftState != DesertLift.State.Grounded) return "L'ascensore non è a terra.";
            if (raiseAsked) return "L'ascensore sta già per salire.";
            if (!RampClear()) return "Libera la rampa: c'è qualcuno (o una moto) sopra, e la piattaforma non può salire.";
            raiseAsked = true;
            return null;
        }

        public string LiftConsolePrompt()
        {
            switch (liftState)
            {
                case DesertLift.State.Docked:
                    if (SlideOut) return "L'ASCENSORE È BLOCCATO: LO SCIVOLO È CALATO\nRitira lo scivolo con la sua leva, poi potrai usare l'ascensore";
                    if (liftAsked) return "L'ISOLA SI STA FERMANDO…\nPoi la piattaforma scende fino alla sabbia";
                    return "SCENDI CON L'ASCENSORE\nPorta giù la piattaforma con tutto ciò che c'è sopra (moto, aereo, persone): circa 25 s\nL'isola si ferma finché la piattaforma è giù";
                case DesertLift.State.Lowering: return $"L'ASCENSORE SCENDE… ancora {Mathf.RoundToInt(Mathf.Max(0f, liftTarget - liftDrop))} m";
                case DesertLift.State.Raising: return $"L'ASCENSORE SALE… ancora {Mathf.RoundToInt(liftDrop)} m";
                default:
                    if (raiseAsked) return "L'ASCENSORE SI PREPARA A SALIRE…";
                    if (!RampClear()) return "LIBERA LA RAMPA\nC'è qualcuno (o una moto) sopra: la piattaforma non può salire";
                    return "SALI CON L'ASCENSORE\nPorta su la piattaforma con tutto ciò che c'è sopra: circa 20 s\nL'isola riparte quando la piattaforma è su";
            }
        }

        public void LiftConsoleUse()
        {
            string no = liftState == DesertLift.State.Grounded ? LiftRequestRaise() : liftState == DesertLift.State.Docked ? LiftRequestDescent() : "L'ascensore è già in moto.";
            if (no != null) { Refuse(no); return; }
            Sfx.At(SoundBank.Doors, LiftDeckWorld, 0.7f, 1.2f, 6f, 90f);
            Say(liftState == DesertLift.State.Docked
                ? "L'isola si ferma, poi la piattaforma scende fino alla sabbia: resta sopra con la moto."
                : "La piattaforma sale: resta sopra con la moto.");
        }

        public string LiftCallPrompt()
        {
            switch (liftState)
            {
                case DesertLift.State.Docked:
                    if (SlideOut) return "L'ASCENSORE È BLOCCATO: LO SCIVOLO È CALATO";
                    if (liftAsked) return "L'ASCENSORE SI STA PREPARANDO…";
                    return Mathf.Abs(railZ - LiftHomeZ) < 0.5f
                        ? "L'ASCENSORE È QUI, AL MOLO EST\nPorta la moto sulla piattaforma, scendi e usa la sua leva"
                        : Mathf.Abs(railTargetZ - LiftHomeZ) < 0.5f ? "L'ASCENSORE STA TORNANDO AL MOLO EST…"
                        : "RICHIAMA L'ASCENSORE\nÈ fermo più avanti lungo il bordo est: torna qui";
                case DesertLift.State.Grounded:
                    if (raiseAsked) return "L'ASCENSORE STA PER SALIRE…";
                    return RampClear() ? "RICHIAMA L'ASCENSORE\nLa piattaforma è a terra: sale vuota e l'isola riparte" : "L'ASCENSORE È A TERRA\nLa sua rampa non è libera: non può salire";
                default: return "L'ASCENSORE È IN MOTO";
            }
        }

        public void LiftCallUse()
        {
            if (liftState == DesertLift.State.Docked && !liftAsked && !SlideOut && Mathf.Abs(railTargetZ - LiftHomeZ) > 0.5f)
            {
                // docked, but further along the edge: it runs back to the pedestal now (by itself it would only when nobody is near it)
                railTargetZ = LiftHomeZ; homeIdle = 0f;
                Sfx.At(SoundBank.Doors, LiftCallPosition + position, 0.7f, 1.2f, 6f, 90f);
                Say("Richiami l'ascensore: la piattaforma corre di nuovo al molo est.");
                return;
            }
            if (liftState != DesertLift.State.Grounded) { Say(LiftCallPrompt().Replace("\n", ": ")); return; }
            string no = LiftRequestRaise();
            if (no != null) { Refuse(no); return; }
            Sfx.At(SoundBank.Doors, LiftCallPosition + position, 0.7f, 1.2f, 6f, 90f);
            Say("Richiami l'ascensore: la piattaforma sale e l'isola riparte.");
        }

        public string LiftBellPrompt(Vector3 from)
        {
            switch (liftState)
            {
                case DesertLift.State.Docked:
                    if (SlideOut) return "L'ASCENSORE È BLOCCATO: LO SCIVOLO È CALATO";
                    if (liftAsked) return "L'ASCENSORE SI STA PREPARANDO…\nL'isola si ferma, poi la piattaforma scende";
                    return "CHIAMA L'ASCENSORE\nL'isola si ferma e la piattaforma scende a terra, in un punto piano sotto il bordo est (circa 35 s)\nPoi porta la moto sulla rampa e usa la leva sulla piattaforma";
                case DesertLift.State.Grounded:
                    Vector3 d = LiftDeckWorld - from; d.y = 0f;
                    return $"L'ASCENSORE È GIÀ A TERRA\nA {DesertHome.Distance(d.magnitude)} verso {FloorDirector.Rose16(d.x, d.z)}";
                default: return "L'ASCENSORE È IN MOTO";
            }
        }

        public void LiftBellUse()
        {
            string no = LiftRequestDescent();
            if (no != null) { Refuse(no); return; }
            Sfx.UI(SoundBank.Toll, 0.7f, 1.3f);
            Say(BellPulled);
        }

        /// <summary>One line about the lift for the objective text, or null when nothing is going on with it. 'from' is where the reader stands; 'onIsland': he stands on the island.</summary>
        string LiftOneLiner(Vector3 from, bool onIsland)
        {
            switch (liftState)
            {
                case DesertLift.State.Docked:
                    if (!liftAsked) return null;
                    return speed > 0.05f ? "Ascensore: l'isola si ferma, poi la piattaforma scende" : "Ascensore: la piattaforma si prepara a scendere";
                case DesertLift.State.Lowering: return $"Ascensore in discesa ({Mathf.RoundToInt(Mathf.Max(0f, liftTarget - liftDrop))} m)  ·  l'isola resta ferma";
                case DesertLift.State.Raising: return $"Ascensore in salita ({Mathf.RoundToInt(liftDrop)} m)  ·  l'isola riparte appena è su";
                default:
                    if (raiseAsked) return "Ascensore: la piattaforma sta per salire";
                    Vector3 d = LiftDeckWorld - from; d.y = 0f;
                    string where = $"a {DesertHome.Distance(d.magnitude)} verso {FloorDirector.Rose16(d.x, d.z)}";
                    return onIsland ? $"Ascensore a terra, {where}  ·  richiamalo dal piedistallo al molo est"
                        : $"Ascensore a terra, {where}  ·  sali in moto sulla rampa e usa la leva";
            }
        }

        // ------------------------------------------------------------------ sound and light
        void TickLiftSound(float dt)
        {
            bool moving = ((liftState == DesertLift.State.Lowering || liftState == DesertLift.State.Raising) && Mathf.Abs(liftSpeed) > 0.05f) || (RailBusy && westT >= 0.98f && Mathf.Abs(railSpeed) > 0.05f);
            humBlend = Mathf.MoveTowards(humBlend, moving ? 1f : 0f, dt * 1.5f);
            if (humBlend > 0.01f && liftHum == null && liftPlatformT != null) liftHum = IslandLoop(liftPlatformT.gameObject, SoundBank.LiftRide, 1f, 7f, 140f);
            if (liftHum != null)
            {
                float v = Mathf.Clamp01(Mathf.Abs(liftSpeed) / 6f + (RailBusy ? 0.5f : 0f));
                liftHum.volume = 0.85f * GameSettings.Effects * humBlend * Mathf.Max(0.35f, v);
                liftHum.pitch = 0.78f + 0.5f * Mathf.Clamp01(Mathf.Abs(liftSpeed) / DesertLift.MaxSpeed);
            }
        }

        /// <summary>For the tests: the motor of the platform is playing (it stays on its object, silent while the platform stands).</summary>
        public bool LiftHumPlaying => liftHum != null && liftHum.isPlaying;
#if !PE_DISTRIBUTION_BUILD
        /// <summary>For the tests: the motor is made now (it is made the first time the platform moves), silent.</summary>
        public void TestMakeLiftHum() { if (liftHum == null && liftPlatformT != null) liftHum = IslandLoop(liftPlatformT.gameObject, SoundBank.LiftRide, 0f, 7f, 140f); }
#endif

        float liftLampT;
        bool liftLampsOn;

        void TickLiftLamps(float dt)
        {
            liftLampT -= dt;
            if (liftLampT > 0f) return;
            liftLampT = 0.5f;
            var sky = DesertSky.I;
            bool dark = sky != null && sky.Night > 0.28f;
            if (dark == liftLampsOn) return;
            liftLampsOn = dark;
            foreach (var l in liftLamps) if (l != null) l.enabled = dark;
        }

        // ------------------------------------------------------------------ for the tests
        /// <summary>For the tests: the platform, docked and at rest, is put at once somewhere else along its rail (as if it had come up there, where the sand was good). False where it cannot be put.</summary>
        public bool TestRailTo(float z)
        {
            if (liftState != DesertLift.State.Docked || liftAsked || !DesertLift.Parkable(z)) return false;
            railTargetZ = z; railSpeed = 0f; homeIdle = 0f;
            MovePlatform(0f, z);
            PoseLift(); DrawCables();
            Physics.SyncTransforms();
            return true;
        }

        /// <summary>For the tests: the platform in travel jumps to 'left' metres from the end of its run (down: over the landing; up: under the deck); what is left of it, and the landing or the
        /// docking, are the game's own.</summary>
        public void TestAlmostThere(float left)
        {
            if (liftState != DesertLift.State.Lowering && liftState != DesertLift.State.Raising) return;
            liftSpeed = 0f;
            MovePlatform(liftState == DesertLift.State.Lowering ? Mathf.Max(liftDrop, liftTarget - left) : Mathf.Min(liftDrop, left), railZ);
        }

        /// <summary>For the tests: the platform goes down at once and lands where the lift would land it (the island must be still): the same planning, no travel. Null when it is down; the reason otherwise.</summary>
        public string TestLandNow()
        {
            if (liftState != DesertLift.State.Docked) return "not docked";
            if (!PlanLanding(out string why)) return why;
            liftAsked = false; liftPlanned = false;
            MovePlatform(liftTarget, railTargetZ);
            liftSpeed = 0f; westT = 1f; eastT = 0f; legsT = 1f;
            liftState = DesertLift.State.Grounded; liftIdle = 0f;
            PoseLift(); DrawCables();
            Physics.SyncTransforms();
            return null;
        }
    }
}
