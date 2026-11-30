using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    // A vault needs safe floor on the far side. A mantle needs a top that supports the player.
    public partial class PlayerController
    {
        public const float MantleMin = 0.42f, MantleMax = 1.35f;
        const int MantlePathSteps = 12;
        float mantleT = -1f, mantleDur, mantleWindow, mantleSide = 1f;
        float mantleCrest, mantleExitSpeed, mantleCarry;
        Vector3 mantleFrom, mantleTo, mantleDir, mantleHand;
        bool mantleVault, mantleCrouch;
        float mantlePitch, mantleRoll;

        /// <summary>Sta scavalcando o salendo.</summary>
        public bool Mantling => mantleT >= 0f;
        /// <summary>L'ultimo superamento: vero se scavalcato (dall'altra parte), falso se salito sopra.</summary>
        public bool LastMantleVault => mantleVault;
        float MantleProgress => Mantling ? Mathf.Clamp01(mantleT / mantleDur) : 0f;
        float MantleTuck => ParkourPace.MantleTuck(MantleProgress);
        internal float MantleYaw => Mathf.Atan2(mantleDir.x, mantleDir.z);
        internal MantlePose MantleVisual => Mantling ? new MantlePose
        {
            active = true, vault = mantleVault, rightLeads = mantleSide > 0f, phase = MantleProgress, edge = mantleHand
        } : default;

        /// <summary>Cerca davanti (direzione orizzontale) un ostacolo da superare; se c'e' parte e torna vero.</summary>
        public bool TryMantle(Vector3 dir)
        {
            if (!DesertMode.Active || Mantling || !alive || Downed || OnClimbWall || cc == null || !cc.enabled) return false;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return false;
            dir.Normalize();
            Vector3 feet = transform.position;
            float bodyR = Mathf.Max(0.05f, cc.radius - cc.skinWidth);
            // 1) qualcosa davanti, sopra il gradino, quasi di fronte
            if (!Physics.SphereCast(feet + Vector3.up * 0.36f - dir * 0.05f, bodyR * 0.8f, dir, out var front, 0.9f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 fn = front.normal; fn.y = 0f;
            if (front.rigidbody != null || fn.sqrMagnitude < 1e-4f || Vector3.Dot(fn.normalized, -dir) < 0.55f) return false;
            // 2) la cima, cercata dall'alto appena oltre la faccia
            Vector3 probe = front.point + dir * 0.16f;
            probe.y = feet.y + MantleMax + 0.4f;
            if (!Physics.Raycast(probe, Vector3.down, out var top, MantleMax + 0.4f - MantleMin + 0.03f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) return false;
            float h = top.point.y - feet.y;
            if (h < MantleMin || h > MantleMax || top.normal.y < 0.75f || top.rigidbody != null) return false;

            // A vault needs stable ground on the far side, even where the enemy navmesh has not streamed in.
            for (int i = 0; i < 3; i++)
            {
                float d = 0.45f + 0.25f * i;
                Vector3 beyond = front.point + dir * (d + bodyR + 0.05f);
                Vector3 from = new Vector3(beyond.x, top.point.y + 0.3f, beyond.z);
                if (!Physics.Raycast(from, Vector3.down, out var fl, h + 0.3f + 0.5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(fl.point.y - feet.y) > 0.35f || fl.normal.y < 0.75f || fl.rigidbody != null) continue;
                if (!StandFree(fl.point, heightStand, bodyR)) continue;
                Vector3 across = Vector3.Cross(Vector3.up, dir) * (bodyR * 0.7f);
                if (!VaultSupport(fl.point + across) || !VaultSupport(fl.point - across) ||
                    !VaultSupport(fl.point + dir * bodyR)) continue;
                if (StartMantle(true, dir, fl.point, top.point, 0.32f + 0.15f * h, false)) return true;
            }
            // 3b) salire sopra: c'e' una superficie piana e posto in piedi (o accovacciati)
            Vector3 land = new Vector3(top.point.x, top.point.y, top.point.z) + dir * (bodyR + 0.12f);
            if (!Physics.Raycast(land + Vector3.up * 0.4f, Vector3.down, out var lt, 0.7f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(lt.point.y - top.point.y) > 0.12f || lt.normal.y < 0.75f) return false;
            bool stand = StandFree(lt.point, heightStand, bodyR);
            if (!stand && !StandFree(lt.point, heightCrouch, bodyR)) return false;
            return StartMantle(false, dir, lt.point, top.point, 0.38f + 0.16f * h, !stand);
        }

        static bool VaultSupport(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 0.16f, Vector3.down, out var floor, 0.34f,
                HotelNav.EnvMask, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.75f && floor.rigidbody == null;

        /// <summary>Teletrasporto, rinascita: lo scavalco in corso si interrompe (il chiamante rimette a posto il controller).</summary>
        void CancelMantle()
        {
            if (OnRope) EndRope(RopeEnd.Cancel);
            if (Mantling) EndMantle(false);
            ClearGrapple();
            ResetParkour();
            ResetLanding();
            ResetSlide();
            mantleT = -1f;
            mantleWindow = 0f;
            mantlePitch = mantleRoll = 0f;
        }

        bool StandFree(Vector3 at, float height, float r)
        {
            return !Physics.CheckCapsule(at + Vector3.up * (r + 0.03f), at + Vector3.up * (height - r), r, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
        }

        bool StartMantle(bool vault, Vector3 dir, Vector3 to, Vector3 hand, float duration, bool crouchAfter)
        {
            mantleFrom = transform.position;
            mantleTo = to;
            mantleCrest = Mathf.Max(hand.y, to.y) + (vault ? 0.10f : 0.065f);
            float entry = Mathf.Max(0f, Vector3.Dot(vel, dir));
            float exitSpeed = vault ? entry : Mathf.Min(entry * 0.75f, walk);
            if (crouchAfter) exitSpeed = Mathf.Min(exitSpeed, crouchSpeed);
            float seconds = duration * Mathf.Lerp(1f, vault ? 0.78f : 0.88f, Mathf.InverseLerp(2f, sprint, entry));
            float distance = Vector3.ProjectOnPlane(to - mantleFrom, Vector3.up).magnitude;
            mantleCarry = distance > 0.01f ? ParkourPace.MantleCarry(exitSpeed, seconds, distance) : 0f;
            Vector3 at = mantleFrom;
            for (int i = 1; i <= MantlePathSteps; i++)
            {
                Vector3 next = MantleAt((float)i / MantlePathSteps);
                if (!ClimbClear(at, next, heightCrouch)) return false;
                at = next;
            }

            mantleVault = vault;
            mantleDir = dir;
            mantleHand = hand;
            mantleExitSpeed = exitSpeed;
            mantleDur = seconds;
            mantleCrouch = crouchAfter;
            mantleT = 0f;
            mantleSide = -mantleSide;
            mantleWindow = 0f;
            jumpBuf = 0f; coyote = 0f; slide = false;
            cc.enabled = false;
            grip = lastGrip = default;
            lean = 0f;
            weapon?.BeginParkour();
            return true;
        }

        Vector3 MantleAt(float t)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.36f, t));
            float across = ParkourPace.MantleAcross(t, mantleCarry);
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.81f, 1f, t));
            Vector3 position = Vector3.Lerp(mantleFrom, mantleTo, across);
            position.y = Mathf.Lerp(Mathf.Lerp(mantleFrom.y, mantleCrest, rise), mantleTo.y, drop);
            return position;
        }

        void MantleTick(float dt)
        {
            float progress = MantleProgress;
            float end = Mathf.Min(1f, progress + dt / mantleDur);
            bool plant = progress < 0.28f && end >= 0.28f;
            // Recheck the path so a door or another moving obstacle can interrupt a mantle.
            while (progress < end)
            {
                progress = Mathf.Min(end, progress + 1f / MantlePathSteps);
                Vector3 next = MantleAt(progress);
                if (!ClimbClear(transform.position, next, heightCrouch))
                {
                    EndMantle(false);
                    return;
                }
                transform.position = next;
            }
            mantleT = end * mantleDur;
            if (plant) Synth.Step(Surface(), 0.28f);
            float bump = Mathf.Sin(end * Mathf.PI) * GameSettings.Motion;
            mantlePitch = Mathf.Lerp(-3f, 6f, Mathf.InverseLerp(0.12f, 0.65f, end)) * bump;
            mantleRoll = (mantleVault ? 4f : 2.6f) * bump * mantleSide;
            if (end >= 1f) EndMantle(true);
        }

        void EndMantle(bool completed)
        {
            cc.height = heightCrouch;
            cc.center = Vector3.up * (heightCrouch * 0.5f);
            cc.enabled = true;
            Enemy.IgnorePlayerBodies();
            mantleT = -1f;
            mantlePitch = mantleRoll = 0f;
            vel = completed ? mantleDir * mantleExitSpeed + Vector3.down : Vector3.zero;
            crouch = !completed || mantleCrouch || crouch;
            if (completed)
            {
                if (mantleExitSpeed > walk) landCarryT = Mathf.Max(landCarryT, 0.18f);
                Synth.Step(Surface(), mantleVault ? 0.46f : 0.35f);
            }
            else slideBufferT = 0f;
        }
    }
}
