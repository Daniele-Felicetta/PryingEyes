using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;

namespace PryingEyes.Deserto
{
    /// <summary>What the player uses on the island: the bell that hires a man (F), the lever that stops the men or lets them go on (F), and the climbing rope (F where it hangs, up on the jetty
    /// and down on the sand). The bell and the lever stand on the forecourt, a few steps from the jetty.</summary>
    public sealed partial class DesertIslandBody
    {
        /// <summary>Where the bell and the lever stand (island frame, on the deck).</summary>
        public static readonly Vector3 HirePosition = new Vector3(11.5f, 0f, -27f), HaltPosition = new Vector3(24.5f, 0f, -27f);

        IslandPost hirePost, haltPost, ropePost;
        Transform bellPivot, leverPivot;
        float bellSwing, leverAngle = 38f;

        void BuildPosts()
        {
            // ---- the bell: a timber gallows with the bronze bell, and a stone lectern with the ledger where the men are signed on
            var hire = new GameObject("Campana degli uomini");
            hire.transform.SetParent(transform, false);
            hire.transform.localPosition = HirePosition;
            var m = new IslandMesh();
            m.surf = IslandMesh.Organic;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(1.25f * s, 1.55f, 0f), new Vector3(0.24f, 3.1f, 0.24f), Timber);
                m.Beam(new Vector3(1.25f * s, 2.25f, 0f), new Vector3(0.55f * s, 2.98f, 0f), 0.12f, 0.12f, Timber);
            }
            m.Beam(new Vector3(-1.4f, 3.06f, 0f), new Vector3(1.4f, 3.06f, 0f), 0.26f, 0.28f, Timber);
            m.surf = IslandMesh.Stone;
            m.Box(new Vector3(0f, 0.5f, 0.9f), new Vector3(1.0f, 1.0f, 0.6f), PierStone);
            m.Box(new Vector3(0f, 1.05f, 0.9f), new Vector3(1.16f, 0.1f, 0.74f), PierDark);
            m.surf = IslandMesh.Organic;
            m.Box(new Vector3(0f, 1.14f, 0.9f), new Vector3(0.52f, 0.08f, 0.4f), new Color(0.78f, 0.72f, 0.56f));
            AttachMesh(hire.transform, m.ToMesh("Isola: campana"), ShadowCastingMode.On);
            var hireSolid = hire.AddComponent<BoxCollider>();
            hireSolid.center = new Vector3(0f, 0.55f, 0.9f); hireSolid.size = new Vector3(1.0f, 1.1f, 0.6f);
            for (int s = -1; s <= 1; s += 2)
            {
                var post = new GameObject("Montante").transform;
                post.SetParent(hire.transform, false);
                var bc = post.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(1.25f * s, 1.55f, 0f); bc.size = new Vector3(0.24f, 3.1f, 0.24f);
            }
            bellPivot = new GameObject("Campana").transform;
            bellPivot.SetParent(hire.transform, false);
            bellPivot.localPosition = new Vector3(0f, 3.0f, 0f);
            var bell = new IslandMesh { surf = IslandMesh.Smooth };
            var bronze = new Color(0.66f, 0.44f, 0.17f);
            bell.Frustum(new Vector3(0f, 0f, 0f), new Vector3(0f, -0.14f, 0f), 0.05f, 0.05f, 8, Iron);
            bell.Frustum(new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.62f, 0f), 0.13f, 0.34f, 16, bronze, true, false);
            bell.Frustum(new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.62f, 0f), 0.10f, 0.31f, 16, new Color(0.34f, 0.22f, 0.09f), false, false, true);          // the inside, seen from under it
            bell.Frustum(new Vector3(0f, -0.62f, 0f), new Vector3(0f, -0.71f, 0f), 0.34f, 0.37f, 16, new Color(0.52f, 0.34f, 0.13f), false, false);
            bell.Frustum(new Vector3(0f, -0.66f, 0f), new Vector3(0f, -0.84f, 0f), 0.04f, 0.07f, 8, Iron);
            AttachMesh(bellPivot, bell.ToMesh("Isola: campana (bronzo)"), ShadowCastingMode.On);
            hirePost = hire.AddComponent<IslandPost>();
            hirePost.island = this; hirePost.kind = IslandPost.Kind.Hire; hirePost.local = HirePosition + new Vector3(0f, 1.4f, 0.9f); hirePost.radius = 2.8f;

            // ---- the lever: a stone stand with a long timber handle, forward when the men go, back when they are stopped
            var halt = new GameObject("Leva del freno");
            halt.transform.SetParent(transform, false);
            halt.transform.localPosition = HaltPosition;
            var l = new IslandMesh { surf = IslandMesh.Stone };
            l.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.72f, 0.9f, 0.72f), PierStone);
            l.Box(new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 0.1f, 0.9f), PierDark);
            l.surf = IslandMesh.Smooth;
            l.Box(new Vector3(0f, 1.02f, 0f), new Vector3(0.16f, 0.05f, 0.62f), Iron);
            AttachMesh(halt.transform, l.ToMesh("Isola: leva (base)"), ShadowCastingMode.On);
            var haltSolid = halt.AddComponent<BoxCollider>();
            haltSolid.center = new Vector3(0f, 0.5f, 0f); haltSolid.size = new Vector3(0.72f, 1.0f, 0.72f);
            leverPivot = new GameObject("Impugnatura").transform;
            leverPivot.SetParent(halt.transform, false);
            leverPivot.localPosition = new Vector3(0f, 1.02f, 0f);
            var arm = new IslandMesh { surf = IslandMesh.Organic };
            arm.Beam(new Vector3(0f, 0f, 0f), new Vector3(0f, 1.3f, 0f), 0.1f, 0.1f, Timber);
            arm.surf = IslandMesh.Smooth;
            arm.Box(new Vector3(0f, 1.36f, 0f), new Vector3(0.2f, 0.2f, 0.2f), Iron);
            AttachMesh(leverPivot, arm.ToMesh("Isola: leva"), ShadowCastingMode.On);
            leverPivot.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
            haltPost = halt.AddComponent<IslandPost>();
            haltPost.island = this; haltPost.kind = IslandPost.Kind.Halt; haltPost.local = HaltPosition + new Vector3(0f, 1.6f, 0f); haltPost.radius = 2.6f;

            // ---- the rope: one place that is always where the rope is (the nearest point of it to whoever looks)
            var grab = new GameObject("Presa della corda");
            grab.transform.SetParent(transform, false);
            ropePost = grab.AddComponent<IslandPost>();
            ropePost.island = this; ropePost.kind = IslandPost.Kind.Rope; ropePost.radius = DesertIsland.GrabReach;
        }

        void AttachMesh(Transform parent, Mesh mesh, ShadowCastingMode shadows)
        {
            var go = new GameObject("Forma");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -IslandMesh.Lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = propMaterial;
            r.shadowCastingMode = shadows;
            r.receiveShadows = true;
        }

        /// <summary>The bell swings and rings (a man has been hired).</summary>
        public void RingBell() { bellSwing = 1f; }

        void TickPosts(float dt)
        {
            if (bellPivot != null)
            {
                bellSwing = Mathf.MoveTowards(bellSwing, 0f, dt * 0.35f);
                bellPivot.localRotation = Quaternion.Euler(Mathf.Sin(clock * 7.5f) * bellSwing * 24f, 0f, 0f);
            }
            if (leverPivot != null)
            {
                leverAngle = Mathf.MoveTowards(leverAngle, halted ? -38f : 38f, 160f * dt);
                leverPivot.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
            }
        }
    }

    /// <summary>One thing of the island that is used with F: <see cref="Kind.Hire"/> the bell, <see cref="Kind.Halt"/> the lever, <see cref="Kind.Rope"/> the climbing rope (wherever one looks at it: it is
    /// the point of the rope that is nearest to the eye).</summary>
    public sealed class IslandPost : MonoBehaviour, IInteract
    {
        public enum Kind { Hire, Halt, Rope }

        public DesertIslandBody island;
        public Kind kind;
        /// <summary>Where it is used, island frame (the rope has no fixed place).</summary>
        public Vector3 local;
        public float radius = 2.6f;

        void OnEnable() { Interact.Add(this); }
        void OnDisable() { Interact.Remove(this); }

        static PlayerController Me => GameManager.I != null ? GameManager.I.player : null;

        public Vector3 Point
        {
            get
            {
                if (island == null) return transform.position;
                if (kind != Kind.Rope) return island.WorldOf(local);
                var p = Me;
                Vector3 from = p != null && p.cam != null ? p.cam.position : island.RopeTop;
                return island.NearestRope(from, out _);
            }
        }

        public float Radius => radius;

        static string Num(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        public string Prompt
        {
            get
            {
                if (island == null) return null;
                var gm = GameManager.I;
                switch (kind)
                {
                    case Kind.Hire:
                    {
                        int n = island.Men;
                        if (n >= DesertIslandBody.Max) return $"L'ISOLA HA GIÀ TUTTI GLI UOMINI CHE PUÒ TENERE ({n})";
                        var cost = island.NextCost;
                        string head = n == 0 ? "ASSOLDA UN UOMO ALLA CORDA: L'ISOLA SI METTERÀ IN MOTO" : $"ASSOLDA UN ALTRO UOMO ({n} → {n + 1})";
                        string speed = $"L'isola andrà a {Num(DesertIsland.TargetSpeed(n + 1))} m/s";
                        return $"{head}\n{cost.points} punti (ne hai {(gm != null ? gm.score : 0)})  ·  {HubCosa.Costo(DesertIslandBody.Materials(cost))}\n{speed}";
                    }
                    case Kind.Halt:
                        if (island.Men <= 0) return null;
                        return island.Halted ? "LASCIA ANDARE GLI UOMINI: L'ISOLA RIPARTE" : "FERMA GLI UOMINI: L'ISOLA SI FERMA";
                    default:
                    {
                        var p = Me;
                        if (p == null || p.OnRope || !p.alive || p.Downed) return null;
                        bool onIsland = island.Carries(p.transform.position);
                        string len = $"{Mathf.RoundToInt(island.RopeLength)} m";
                        return onIsland ? $"SCENDI PER LA CORDA — {len} FINO A TERRA" : $"AFFERRA LA CORDA E SALI ALL'ISOLA — {len}";
                    }
                }
            }
        }

        public void Use()
        {
            if (island == null) return;
            var gm = GameManager.I;
            switch (kind)
            {
                case Kind.Hire:
                {
                    switch (island.TryHire(out string what))
                    {
                        case DesertIslandBody.HireResult.Hired:
                            island.RingBell();
                            Sfx.UI(SoundBank.Toll, 0.8f, 1.05f);
                            gm?.hud?.Toast(island.Men == 1
                                ? "Il primo uomo prende la corda e si avvia: l'isola si muove."
                                : $"Ora sono {island.Men} uomini alle corde: l'isola va a {Num(DesertIsland.TargetSpeed(island.Men))} m/s.");
                            break;
                        case DesertIslandBody.HireResult.Full:
                            Sfx.UI(SoundBank.BookNo, 0.6f);
                            gm?.hud?.Toast("Alle corde non c'è più posto.");
                            break;
                        default:
                            Sfx.UI(SoundBank.BookNo, 0.6f);
                            gm?.hud?.Toast(what ?? "Non puoi permetterti un altro uomo.");
                            break;
                    }
                    break;
                }
                case Kind.Halt:
                    island.SetHalted(!island.Halted);
                    Sfx.UI(SoundBank.Doors, 0.6f, island.Halted ? 0.8f : 1.1f);
                    gm?.hud?.Toast(island.Halted ? "Gli uomini si fermano: l'isola rallenta e resta dov'è." : "Gli uomini riprendono a tirare.");
                    break;
                default:
                {
                    var p = Me;
                    if (p == null) return;
                    Vector3 from = p.cam != null ? p.cam.position : p.transform.position;
                    island.NearestRope(from, out float depth);
                    p.BeginRope(island, depth);
                    break;
                }
            }
        }
    }
}
