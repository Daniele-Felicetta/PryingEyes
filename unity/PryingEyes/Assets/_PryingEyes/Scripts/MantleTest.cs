#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using PryingEyes.Deserto;
using UnityEngine;
using PryingEyes.Proc;
using PryingEyes.Testing;

namespace PryingEyes
{
    /// <summary>Traversal against real colliders. Run with and without -deserto to verify parkour and slides in both modes.</summary>
    public sealed class MantleTest : PlayerTest
    {
        SeatAvatar avatar;
        protected override string Suite { get { return "mantletest"; } }
        protected override string PhotoFlag { get { return "-mantleshots"; } }
        protected override string OutFolder { get { return "scavalco"; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { InstallWhen<MantleTest>("-mantletest"); }

        static GameObject Box(string name, Vector3 baseCenter, Vector3 size, Vector3 forward)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = baseCenter + Vector3.up * size.y * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = ProcKit.Mat("mur_pietra");
            Physics.SyncTransforms();
            return go;
        }

        IEnumerator Over(PlayerController player, Action<float> done)
        {
            float t0 = Time.time;
            while (player.Mantling && Time.time - t0 < 2f) yield return null;
            done(Time.time - t0);
        }

        protected override IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while ((FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Enemy.ClearAll(); Enemy.debugFreeze = false; Enemy.debugNoSense = false;
            var gm = GameManager.I; var player = gm.player;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            bool desert = TestRun.Has("-deserto");
            if (!Check("the requested game mode is active", DesertMode.Active == desert)) yield break;
            Vector3 arena, forward;
            bool found = desert ? FindCathedralLane(out arena, out forward) : MeleeTest.FindArena(out arena, out forward);
            if (!Check("there is room for the traversal lane", found)) yield break;
            player.invulnerable = true;
            float yawF = Mathf.Atan2(forward.x, forward.z);
            player.yaw = yawF;
            avatar = SeatAvatar.CreateOwn(player, 0);
            Check("the traversal test has an articulated avatar", avatar.Body != null);
            WireTraversal();
            if (desert) yield return DesertMantles(player, arena, forward, yawF);
            else yield return StandardJump(player, arena, forward);
            yield return Slides(player, arena, forward);
            Destroy(avatar.gameObject);
            player.invulnerable = false;
        }

        void WireTraversal()
        {
            var pose = new MantlePose { active = true, vault = true, rightLeads = true, phase = 0.41f, edge = new Vector3(7f, 2f, -4f) };
            var writer = new NetWriter();
            new PlayerNet { sliding = true, speedH = 5.3f }.Write(writer);
            new PlayerNet { mantle = pose, heading = 0.65f }.Write(writer);
            new PlayerNet { gun = 19 }.Write(writer);
            var reader = new NetReader(writer.ToArray());
            var slide = PlayerNet.Read(ref reader);
            var mantle = PlayerNet.Read(ref reader);
            var next = PlayerNet.Read(ref reader);
            Check("the slide and mantle poses round-trip without consuming the next snapshot", reader.Ok && reader.Left == 0 &&
                slide.sliding && !slide.mantle.active && mantle.mantle.active && mantle.mantle.vault && mantle.mantle.rightLeads &&
                Mathf.Abs(mantle.mantle.phase - pose.phase) < 0.005f && mantle.mantle.edge == pose.edge && next.gun == 19);
        }

        void BodyPhoto(string name, PlayerController player, Vector3 forward)
        {
            if (!Photos || avatar.Body == null) return;
            var review = new GameObject("Traversal review camera").AddComponent<Camera>();
            review.CopyFrom(player.cam.GetComponent<Camera>());
            review.enabled = false;
            review.cullingMask = (review.cullingMask & ~(1 << Seats.ViewLayer)) | (1 << avatar.Layer);
            review.fieldOfView = 44f;
            Vector3 feet = player.transform.position;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 focus = feet + Vector3.up * 0.78f;
            Vector3 offset = side * 3.1f + forward * 0.32f + Vector3.up * 0.37f;
            if (Physics.SphereCast(focus, 0.18f, offset.normalized, out _, offset.magnitude,
                HotelNav.EnvMask, QueryTriggerInteraction.Ignore))
                offset -= side * 6.2f;
            review.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            GameManager.CamShot(PhotoPath(name), review, false);
            DestroyImmediate(review.gameObject);
        }

        static bool FindCathedralLane(out Vector3 arena, out Vector3 forward)
        {
            forward = Vector3.forward;
            for (int x = 9; x <= 27; x += 2)
            for (int z = 5; z <= 12; z++)
            {
                Vector3 above = new Vector3(x, 1f, z);
                if (!Physics.Raycast(above, Vector3.down, out var ground, 1.4f,
                    HotelNav.EnvMask, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.95f) continue;
                Vector3 point = ground.point;
                Vector3 start = point - forward * 3f;
                Vector3 end = point + forward * 4f;
                if (Physics.CheckCapsule(start + Vector3.up * 0.49f, end + Vector3.up * 0.49f,
                        0.43f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(start + Vector3.up * 1.37f, end + Vector3.up * 1.37f,
                        0.43f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                arena = point;
                return true;
            }
            arena = Vector3.zero;
            return false;
        }

        IEnumerator StandardJump(PlayerController player, Vector3 arena, Vector3 forward)
        {
            var wall = Box("Standard jump barrier", arena + forward * 1.2f, new Vector3(2.2f, 1f, 0.25f), forward);
            player.Teleport(arena + forward * 0.35f + Vector3.up * 0.05f);
            yield return new WaitForSeconds(0.1f);
            Check("Standard cannot start a vault", !player.TryMantle(forward));
            player.parkourTestDirection = forward;
            player.parkourTestJump = true;
            float high = player.transform.position.y;
            bool parkour = false;
            float end = Time.time + 0.65f;
            while (Time.time < end)
            {
                high = Mathf.Max(high, player.transform.position.y);
                parkour |= player.Mantling || player.OnClimbWall;
                yield return null;
            }
            Check("Standard still jumps and stays on the near side of the barrier", !parkour &&
                high - arena.y > 0.3f && high - arena.y < 0.8f &&
                Vector3.Dot(player.transform.position - arena, forward) < 1f);
            player.parkourTestDirection = null;
            DestroyImmediate(wall);
            Physics.SyncTransforms();
        }

        IEnumerator DesertMantles(PlayerController player, Vector3 arena, Vector3 forward, float yawF)
        {
            // 1) tavolo da 90 cm, profondo 1,4 m: ci si sale sopra
            var table = Box("Tavolo di prova", arena + forward * 1.5f, new Vector3(1.6f, 0.9f, 1.4f), forward);
            player.Teleport(arena + forward * 0.2f + Vector3.up * 0.05f);
            player.yaw = yawF; player.pitch = 0.15f;
            yield return null; yield return null;
            bool ok = player.TryMantle(forward);
            Check("davanti al tavolo da 90 cm si sale sopra", ok && !player.LastMantleVault);
            yield return new WaitForSeconds(0.18f);
            Photo("tavolo");
            BodyPhoto("mantle_body", player, forward);
            float took = 9f;
            yield return Over(player, t => took = t + 0.18f);
            Vector3 p = player.transform.position;
            float along = Vector3.Dot(p - (arena + forward * 1.5f), forward);
            Check($"in {took:F2} s, in piedi sul tavolo (quota {p.y - arena.y:F2} m, {along:F2} m dal centro)",
                  took < 0.7f && Mathf.Abs(p.y - arena.y - 0.9f) < 0.1f && Mathf.Abs(along) < 0.7f);
            yield return new WaitForSeconds(0.2f);
            Check("poi la visuale torna dritta e si sta fermi", !player.Mantling && (Mathf.Abs(player.cam.eulerAngles.z) < 0.5f || Mathf.Abs(player.cam.eulerAngles.z - 360f) < 0.5f));
            DestroyImmediate(table);
            Physics.SyncTransforms();

            // 2) muretto da 1 m spesso 25 cm: si scavalca e si atterra dall'altra parte
            var wall = Box("Muretto di prova", arena + forward * 1.2f, new Vector3(2.2f, 1.0f, 0.25f), forward);
            player.Teleport(arena + forward * 0.35f + Vector3.up * 0.05f);
            player.yaw = yawF; player.pitch = 0.1f;
            yield return null; yield return null;
            ok = player.TryMantle(forward);
            Check("davanti al muretto da 1 m (25 cm) si scavalca", ok && player.LastMantleVault);
            float start = Time.time;
            float reach = 10f;
            bool plantedUnarmed = false;
            while (player.Mantling && player.MantleVisual.phase < 0.47f)
            {
                var body = avatar.Body;
                var pose = player.MantleVisual;
                if (body != null && pose.phase > 0.28f && body.input.mantle.active)
                {
                    var hand = pose.rightLeads ? body.RightHand : body.LeftHand;
                    Vector3 edge = ParkourHands.LedgePalm(pose.edge, (pose.rightLeads ? 1f : -1f) * avatar.transform.right);
                    reach = Mathf.Min(reach, Vector3.Distance(hand.position, edge));
                    plantedUnarmed |= !body.HasWeapon;
                }
                yield return null;
            }
            Check("the avatar frees its hands and reaches the vault edge", plantedUnarmed && reach < 0.21f, $"{reach:F2} m from the edge");
            Photo("muretto");
            BodyPhoto("vault_body", player, forward);
            float elapsed = Time.time - start;
            took = 9f;
            yield return Over(player, t => took = t + elapsed);
            p = player.transform.position;
            along = Vector3.Dot(p - (arena + forward * 1.2f), forward);
            Check($"in {took:F2} s, a terra dall'altra parte (quota {p.y - arena.y:F2} m, {along:F2} m oltre)",
                  took < 0.7f && Mathf.Abs(p.y - arena.y) < 0.12f && along > 0.3f);
            yield return SprintIn(player, arena, forward);
            float approachEnd = Time.time + 0.7f;
            while (Vector3.Dot(player.transform.position - arena, forward) < 0.20f && Time.time < approachEnd)
                yield return null;
            float entrySpeed = player.SpeedH;
            player.parkourTestJump = true;
            yield return null;
            ok = player.Mantling && player.LastMantleVault;
            while (player.Mantling && player.MantleVisual.phase < 0.74f) yield return null;
            PlayerController.botSprint = false;
            PlayerController.botCrouch = true;
            yield return Over(player, _ => { });
            Check("a sprint vault carries momentum into its landing", ok && entrySpeed > 4.4f &&
                player.SpeedH > entrySpeed * 0.85f && Vector3.Dot(player.transform.position - arena, forward) > 1.5f);
            float slideDeadline = Time.time + 0.16f;
            while (!player.IsSliding && Time.time < slideDeadline) yield return null;
            Check("crouch during a fast vault starts a slide on landing", ok && player.IsSliding && player.SpeedH > 4.4f);
            PlayerController.botCrouch = false;
            player.parkourTestDirection = null;
            DestroyImmediate(wall);
            Physics.SyncTransforms();

            // 3) muro da 2,2 m e gradino da 25 cm: niente scavalco
            var high = Box("Muro di prova", arena + forward * 1.2f, new Vector3(3f, 2.2f, 0.3f), forward);
            player.Teleport(arena + forward * 0.35f + Vector3.up * 0.05f);
            player.yaw = yawF;
            yield return null; yield return null;
            Check("il muro da 2,2 m non si scavalca", !player.TryMantle(forward));
            DestroyImmediate(high);
            var step = Box("Gradino di prova", arena + forward * 1.2f, new Vector3(1.6f, 0.25f, 1.0f), forward);
            player.Teleport(arena + forward * 0.35f + Vector3.up * 0.05f);
            yield return null; yield return null;
            Check("il gradino da 25 cm si sale col passo, senza scavalco", !player.TryMantle(forward));
            DestroyImmediate(step);

            var lowTop = Box("Low ceiling above the ledge", arena + forward * 1.2f + Vector3.up * 1.85f,
                new Vector3(2.2f, 0.28f, 1.4f), forward);
            var ledge = Box("Ledge with a ceiling", arena + forward * 1.2f,
                new Vector3(2.2f, 1f, 0.25f), forward);
            player.Teleport(arena + forward * 0.35f + Vector3.up * 0.05f);
            yield return null;
            Check("the crouched body must fit through the entire vault", !player.TryMantle(forward));
            DestroyImmediate(lowTop);
            Physics.SyncTransforms();
            ok = player.TryMantle(forward);
            var shutter = Box("Obstruction entering the vault path", arena + forward * 1.03f + Vector3.up * 1.11f,
                new Vector3(2.2f, 1.4f, 0.18f), forward);
            yield return Over(player, _ => { });
            Check("a new obstruction interrupts the vault and restores the controller", ok && !player.Mantling &&
                player.GetComponent<CharacterController>().enabled && Vector3.Dot(player.transform.position - arena, forward) < 0.82f);
            DestroyImmediate(shutter);
            DestroyImmediate(ledge);
            Physics.SyncTransforms();
        }

        IEnumerator Slides(PlayerController player, Vector3 arena, Vector3 forward)
        {
            var stop = Box("End of the slide lane", arena + forward * 0.75f, new Vector3(2f, 2.2f, 0.22f), forward);
            yield return SprintIn(player, arena, forward);
            float standing = avatar.Body != null ? avatar.Body.Hips.position.y - avatar.transform.position.y : 0f;
            PlayerController.botCrouch = true;
            yield return null;
            yield return null;
            Check("sprint to crouch enters a low slide at approach speed",
                player.IsSliding && player.SpeedH > 4.4f && player.BodyHeight <= player.heightCrouch + 0.03f);
            yield return new WaitForSeconds(0.18f);
            var body = avatar.Body;
            Check("the sliding avatar lowers its hips while keeping the weapon", body != null &&
                body.input.sliding && body.HasWeapon && standing - (body.Hips.position.y - avatar.transform.position.y) > 0.23f);
            Photo("slide");
            BodyPhoto("slide_body", player, forward);
            float end = Time.time + 0.95f;
            while (player.IsSliding && Time.time < end) yield return null;
            Check("a head-on wall ends the slide and removes horizontal momentum",
                !player.IsSliding && player.SpeedH < 2.5f &&
                Vector3.Dot(player.transform.position - arena, forward) < 0.75f);
            DestroyImmediate(stop);
            Physics.SyncTransforms();

            yield return SprintIn(player, arena, forward);
            PlayerController.botCrouch = true;
            yield return new WaitForSeconds(0.12f);
            float slideSpeed = player.SpeedH;
            bool wasSliding = player.IsSliding;
            PlayerController.botCrouch = false;
            PlayerController.botSprint = false;
            player.parkourTestJump = true;
            yield return null;
            yield return null;
            Check("jump cancels the slide and carries its momentum", wasSliding && !player.IsSliding &&
                !player.GetComponent<CharacterController>().isGrounded && player.SpeedH > slideSpeed * 0.9f);

            yield return SprintIn(player, arena, forward);
            player.parkourTestJump = true;
            yield return new WaitForSeconds(0.41f);
            var controller = player.GetComponent<CharacterController>();
            bool crouchedInAir = !controller.isGrounded;
            PlayerController.botCrouch = true;
            end = Time.time + 0.25f;
            while (!player.IsSliding && Time.time < end) yield return null;
            Check("crouch just before landing buffers a slide", crouchedInAir && player.IsSliding && controller.isGrounded);
            PlayerController.botSprint = false;
            PlayerController.botCrouch = false;
            player.parkourTestDirection = null;
        }

        IEnumerator SprintIn(PlayerController player, Vector3 arena, Vector3 forward)
        {
            PlayerController.botCrouch = false;
            PlayerController.botSprint = false;
            player.parkourTestDirection = null;
            player.Teleport(arena - forward * 2.7f + Vector3.up * 0.04f);
            yield return new WaitForSeconds(0.10f);
            player.parkourTestDirection = forward;
            PlayerController.botSprint = true;
            float deadline = Time.time + 0.45f;
            while (player.SpeedH < 5f && Time.time < deadline) yield return null;
        }
    }
}
#endif
