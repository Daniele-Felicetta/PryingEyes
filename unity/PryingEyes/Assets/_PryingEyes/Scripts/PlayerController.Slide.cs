using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes
{
    public partial class PlayerController
    {
        const float SlideSeconds = 0.85f, SlideMinSpeed = 2.5f, SlideBuffer = 0.16f;
        bool slide, slideCrouchHeld;
        float slideT, slideAirT, slideView, slideBank, slideDuration, slideDustT, slideBufferT;

        void StartSlide(float duration)
        {
            slide = crouch = true;
            slideT = slideDuration = duration;
            slideAirT = slideDustT = slideBufferT = 0f;
            slideBank = 0f;
            int surface = Surface();
            float speed = new Vector2(vel.x, vel.z).magnitude;
            Sfx.UI(SoundBank.Slide(surface), Mathf.Lerp(0.23f, 0.48f, Mathf.InverseLerp(4f, 12f, speed)));
            Noise.Emit(transform.position, (surface == 1 ? 3f : 5f) * PerkState.StepNoise, NoiseKind.Step);
        }

        void ResetSlide()
        {
            slide = slideCrouchHeld = false;
            slideView = slideBank = slideBufferT = 0f;
        }

        void UpdateSlide(float dt, bool allowed, bool grounded, bool wantCrouch, bool sprintInput, float speed)
        {
            bool canBuffer = allowed || (Mantling && mantleVault);
            if (!canBuffer || !wantCrouch || jumpBuf > 0f) slideBufferT = 0f;
            else if (!slideCrouchHeld) slideBufferT = SlideBuffer;
            else slideBufferT -= dt;
            slideCrouchHeld = wantCrouch;
            if (allowed && grounded && slideBufferT > 0f && !slide &&
                (IsSprinting || sprintInput || landCarryT > 0f) && speed > 4.4f)
                StartSlide(SlideSeconds);

            if (slide)
            {
                slideAirT = grounded ? 0f : slideAirT + dt;
                slideT -= dt;
                if (!allowed || slideAirT > 0.085f || slideT <= 0f || speed < SlideMinSpeed || jumpBuf > 0f)
                    slide = false;
            }
            crouch = slide || (!Swimming && !OnRope && (wantCrouch || (Mantling && mantleCrouch)));          // on the island's rope C holds still
        }

        void MoveSlide(Vector3 horizontal, Vector3 wish, float amount, float dt)
        {
            Vector3 direction = horizontal.normalized;
            if (amount > 0.01f) direction = Vector3.RotateTowards(direction, wish, amount * 1.05f * dt, 0f);
            float speed = horizontal.magnitude;
            if (cc.isGrounded)
            {
                float slope = 0f, downhillGrade = 0f;
                if (Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, out var ground,
                    0.65f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) &&
                    ground.normal.y >= Mathf.Max(0.2f, Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad)))
                {
                    float along = Vector3.Dot(direction, ground.normal);
                    downhillGrade = Mathf.Max(0f, along / ground.normal.y);
                    slope = along * ground.normal.y;
                }

                // Keep the entry speed, then let drag build as the player settles onto the ground.
                float progress = 1f - Mathf.Clamp01(slideT / slideDuration);
                speed = ParkourPace.SlideSpeed(speed, progress, GroundTraction(), slope, gravity, sprint, dt);
                // Follow descents at the actual travel speed. The controller resolves uphill movement along the surface.
                vel.y = -Mathf.Max(2.5f, speed * downhillGrade + 1.15f);
            }
            vel.x = direction.x * speed;
            vel.z = direction.z * speed;
        }

        void SlideContact(Vector3 from, CollisionFlags hit, float dt)
        {
            if (!slide || dt <= 0f) return;
            if ((hit & CollisionFlags.Sides) != 0)
            {
                // CharacterController has already resolved the wall. Carry only the movement that got through.
                Vector3 travel = (transform.position - from) / dt;
                travel.y = 0f;
                travel = Vector3.ClampMagnitude(travel, new Vector2(vel.x, vel.z).magnitude);
                vel.x = travel.x;
                vel.z = travel.z;
                if (travel.sqrMagnitude < SlideMinSpeed * SlideMinSpeed) slide = false;
            }
            if (!slide || Rolling || !cc.isGrounded) return;
            slideDustT -= dt;
            if (slideDustT <= 0f)
            {
                slideDustT = 0.14f;
                if (OnOutdoorTerrain(transform.position))
                    DesertDust.Footstep(transform.position, new Vector2(vel.x, vel.z).magnitude, true);
            }
        }

        float SlideView(float speed, Vector3 right, float dt)
        {
            float target = slide ? Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(SlideMinSpeed, sprint, speed)) : 0f;
            slideView = Mathf.Lerp(slideView, target, 1f - Mathf.Exp(-dt * (slide ? 17f : 10f)));
            float bank = slide ? Mathf.Clamp(Vector3.Dot(vel, right) * -0.65f, -2.2f, 2.2f) : 0f;
            slideBank = Mathf.Lerp(slideBank, bank, 1f - Mathf.Exp(-dt * 12f));
            return slide ? target : slideView;
        }

        void ClampTraversalEye()
        {
            const float start = 0.76f, radius = 0.12f;
            if (eyeH > start && Physics.SphereCast(transform.position + Vector3.up * start, radius, Vector3.up,
                out var ceiling, eyeH - start, HotelNav.EnvMask, QueryTriggerInteraction.Ignore))
                eyeH = start + ceiling.distance;
        }
    }
}
