using System.Collections.Generic;
using PryingEyes.Combat;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>The snipers of one tower: the posts found on its roof, who stands on it now and who was already sent up.</summary>
    internal sealed class SniperTower
    {
        public const int Most = 2;
        public readonly List<Pose> roof = new List<Pose>();
        public float roofY;
        public readonly Enemy[] men = new Enemy[Most];
        public readonly bool[] sent = new bool[Most];
    }

    /// <summary>The snipers on the towers of the desert. Which tower has them, how many and where is in Rules/Combat/Sniping.cs (decided by the tower's seed, so the same on every
    /// machine). Here the posts are found on the built walls (behind the battlements of the roof, on a stone step, or on one of the balconies), and the men are made when a player
    /// is near enough and taken away when everybody is far. One who is killed stays dead for the game (DesertMode.Taken). What a sniper does up there is in Enemy.Sniper.cs.</summary>
    internal static class DesertSnipers
    {
        /// <summary>For the checks that want a quiet desert.</summary>
        public static bool Off;
        const int MemoryLevel = 200;            // DesertMode.Pack(site, MemoryLevel, n): the n-th sniper of a tower
        /// <summary>The stone step a roof sniper stands on: high enough to look down over the battlements.</summary>
        public const float Step = 0.55f;
        /// <summary>The outward side of each roof spot of TowerSnipers.RoofSpots: the east face, the north, the south, and two on the west.</summary>
        static readonly Vector3[] Outward = { Vector3.right, Vector3.forward, Vector3.back, Vector3.left, Vector3.left };
        static readonly float[] Along = { 0f, 0.35f, -0.35f, 0.7f, -0.7f, 1.05f, -1.05f };

        static bool IsLandmark(Site s) => s.cx == DesertWorld.CellOf(DesertWorld.LandmarkX) && s.cz == DesertWorld.CellOf(DesertWorld.LandmarkZ);

        /// <summary>How many snipers this tower has.</summary>
        public static int CountFor(Site s) => s != null && s.IsTower ? Mathf.Min(SniperTower.Most, TowerSnipers.Count(s.seed, IsLandmark(s), DesertMode.Danger(s.x, s.z))) : 0;

        /// <summary>The snipers standing on a tower now (for the checks).</summary>
        public static void Standing(SiteRt rt, List<Enemy> into)
        {
            into.Clear();
            if (rt?.snipers == null) return;
            foreach (var e in rt.snipers.men) if (e != null && !e.IsDead) into.Add(e);
        }

        // ------------------------------------------------------------------ the posts
        /// <summary>When the top floor of a tower with a sniper on its roof is built (on every machine): finds the places behind the battlements from which the sand can be seen,
        /// and puts a stone step under each.</summary>
        public static void PrepareRoof(SiteRt rt, Transform floor)
        {
            var site = rt.site;
            int count = CountFor(site);
            bool wanted = false;
            for (int k = 0; k < count; k++) wanted |= TowerSnipers.PostOf(site.seed, k, site.LevelCount).Roof;
            if (!wanted) return;
            int top = site.LevelCount - 1;
            var rooms = site.levels[top].rooms;
            if (rooms.Count < PlanGen.StackRooms) return;
            var tower = rt.snipers ?? (rt.snipers = new SniperTower());
            tower.roof.Clear();
            tower.roofY = site.LevelY(top) + rooms[2].wallH + 0.14f;
            var spots = TowerSnipers.RoofSpots(Rect(rooms[2]), Rect(rooms[4]), Rect(rooms[6]));
            for (int i = 0; i < spots.Length && i < Outward.Length; i++)
            {
                Vector3 outward = Outward[i], along = Vector3.Cross(Vector3.up, outward);
                // RoofSpots stands 0.7 m inside the wall line: closer to the parapet, so that the steep look down clears it
                Vector3 at = new Vector3(spots[i].x * 0.1f, tower.roofY, spots[i].z * 0.1f) + outward * 0.28f;
                foreach (float t in Along)
                {
                    Vector3 feet = at + along * t + Vector3.up * Step;
                    if (!Stands(feet, tower.roofY) || !LooksOut(feet, outward)) continue;
                    BuildStep(floor, feet, outward);
                    tower.roof.Add(new Pose(feet, Quaternion.LookRotation(outward)));
                    break;
                }
            }
            Physics.SyncTransforms();
        }

        static int[] Rect(Room r) => new[] { r.x0, r.z0, r.x1, r.z1 };

        /// <summary>The roof is under the place and nothing (a corner turret) fills it.</summary>
        static bool Stands(Vector3 feet, float roofY) =>
            Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit under, Step + 0.3f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(under.point.y - roofY) < 0.06f
            && !Physics.CheckCapsule(feet + Vector3.up * 0.28f, feet + Vector3.up * 1.55f, 0.2f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);

        /// <summary>From the eyes, a look down at the sand 65 m out is not stopped by the parapet or a merlon.</summary>
        static bool LooksOut(Vector3 feet, Vector3 outward)
        {
            Vector3 eye = feet + Vector3.up * 1.52f, ground = feet + outward * 65f;
            ground.y = DesertWorld.Height(ground.x, ground.z) + 1.2f;
            return !Physics.Raycast(eye, (ground - eye).normalized, 3.5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
        }

        static void BuildStep(Transform floor, Vector3 feet, Vector3 outward)
        {
            ShrineKit.Mats();
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "Sniper step";
            part.transform.SetParent(floor, false);
            part.transform.SetPositionAndRotation(feet - Vector3.up * (Step * 0.5f), Quaternion.LookRotation(outward));
            part.transform.localScale = new Vector3(0.95f, Step, 0.5f);
            part.GetComponent<MeshRenderer>().sharedMaterial = ShrineKit.StoneDark;
        }

        /// <summary>A straight walk over the roof from one post to another: no turret in the way and roof all along (not across the open stairwell).</summary>
        static bool Walkable(Vector3 a, Vector3 b, float roofY)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.1f) return false;
            if (Physics.CapsuleCast(a + Vector3.up * 0.35f, a + Vector3.up * 1.5f, 0.2f, d / length, length, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) return false;
            for (float s = 0.5f; s < length; s += 0.5f)
                if (!Physics.Raycast(a + d * (s / length) + Vector3.up * 0.2f, Vector3.down, out RaycastHit under, Step + 0.45f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)
                    || under.point.y < roofY - 0.1f) return false;
            return true;
        }

        static bool Occupied(SniperTower t, Vector3 at)
        {
            foreach (var e in t.men) if (e != null && !e.IsDead && (e.Post - at).sqrMagnitude < 1f) return true;
            return false;
        }

        /// <summary>Where the n-th sniper of the tower stands and the other places they may step to; 'drop' is how far down the floor between those places is.</summary>
        static Pose PostFor(Site site, SniperTower t, int n, List<Pose> others, out float drop)
        {
            var p = TowerSnipers.PostOf(site.seed, n, site.LevelCount);
            if (p.Roof && t.roof.Count > 0)
            {
                int i = p.Corner % t.roof.Count;
                for (int tries = 1; tries < t.roof.Count && Occupied(t, t.roof[i].position); tries++) i = (i + 1) % t.roof.Count;
                var at = t.roof[i];
                for (int j = 0; j < t.roof.Count; j++) if (j != i && Walkable(at.position, t.roof[j].position, t.roofY)) others.Add(t.roof[j]);
                drop = Step;
                return at;
            }
            int level = Mathf.Clamp(p.Roof ? 1 + (site.seed & 3) : p.Level, 1, site.LevelCount - 1);
            var room = site.levels[level].rooms[PlanGen.StackRooms - 1];
            // the balcony of DesertTowerTraversal: its landing starts at the wall, the parapet stands 1.65 m out
            float x = room.x1 * 0.1f + FloorBuilder.TH - 0.04f + 1.2f, z = PlanGen.TowerBalconyCenter(room) * 0.1f, y = site.LevelY(level) + 0.01f;
            var east = Quaternion.LookRotation(Vector3.right);
            float side = p.Side;
            if (Occupied(t, new Vector3(x, y, z + side * 0.62f))) side = -side;
            others.Add(new Pose(new Vector3(x, y, z - side * 0.62f), east));
            others.Add(new Pose(new Vector3(x, y, z), east));
            drop = 0f;
            return new Pose(new Vector3(x, y, z + side * 0.62f), east);
        }

        // ------------------------------------------------------------------ coming and going (alone, or on the host)
        /// <summary>Called a couple of times a second for every loaded place.</summary>
        public static void Tick(SiteRt rt)
        {
            var site = rt.site;
            int count = CountFor(site);
            if (count == 0 || Off) return;
            if (rt.hdist > TowerSnipers.Vanish) { Leave(rt); return; }
            var t = rt.snipers;
            if (t == null) { if (rt.hdist > TowerSnipers.Appear) return; t = rt.snipers = new SniperTower(); }
            for (int k = 0; k < count; k++)
            {
                long memory = DesertMode.Pack(site, MemoryLevel, k);
                if (t.sent[k])
                {
                    var man = t.men[k];
                    if (man != null)
                    {
                        if (man.IsDead) { DesertMode.Taken.Add(memory); t.men[k] = null; }
                        continue;
                    }
                    if (DesertMode.Taken.Contains(memory)) continue;
                    t.sent[k] = false;                      // taken away from outside without dying: comes back
                }
                if (rt.hdist > TowerSnipers.Appear || DesertMode.Taken.Contains(memory) || !rt.ShellComplete) continue;
                var others = new List<Pose>();
                var at = PostFor(site, t, k, others, out float drop);
                var kind = (GunmanKind)(((site.seed >> 7) + k) & 1);
                var e = Enemy.Spawn(Enemy.GunmanType(kind, true), at.position);
                if (e == null) continue;
                float danger = DesertMode.Danger(site.x, site.z);
                e.maxHp *= 0.85f + 0.30f * danger;
                e.hp = e.maxHp;
                e.TakePost(at, others, drop);
                t.men[k] = e;
                t.sent[k] = true;
                if (GameManager.autoTest) Debug.Log($"[PryingEyes] deserto: un cecchino ({e.type}) su {site} a {at.position}, {others.Count} altri posti");
            }
        }

        /// <summary>The tower is far from everybody, or unloaded: its men go (the dead stay dead).</summary>
        public static void Leave(SiteRt rt)
        {
            var t = rt.snipers;
            if (t == null) return;
            for (int k = 0; k < SniperTower.Most; k++)
            {
                var e = t.men[k];
                if (e != null)
                {
                    if (e.IsDead) DesertMode.Taken.Add(DesertMode.Pack(rt.site, MemoryLevel, k));
                    else Enemy.Remove(e);
                }
                t.men[k] = null;
                t.sent[k] = false;
            }
        }
    }
}
