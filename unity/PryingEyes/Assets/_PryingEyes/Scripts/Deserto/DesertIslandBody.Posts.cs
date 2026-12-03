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
        /// <summary>Where the board of the bell stands, west of the gallows (x in the frame of the gallows, m): its frame is a metre clear of the west post, so that one can walk between them.</summary>
        public const float BoardX = -3.9f;

        IslandPost hirePost, haltPost, ropePost;
        Transform bellPivot, leverPivot;
        float bellSwing, leverAngle = 38f;
        UnityEngine.UI.Text hireBoard;
        string hireBoardShown;
        /// <summary>For the tests: what the board on the gallows shows now (it is kept up to date four times a second).</summary>
        public string HireBoardShown => hireBoardShown;
        float boardT;

        static string Num(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        /// <summary>The lines on the board at the bell: what the bell is for, and how things stand now (the same for everyone, so it names no key: the line that appears at the bell
        /// says which, for the keyboard or the controller of whoever stands there, and what that player has).</summary>
        public string HireBoardText()
        {
            string uomini = men == 1 ? "1 UOMO" : men + " UOMINI";
            string now = men == 0 ? "ORA: NESSUN UOMO, L'ISOLA È FERMA"
                : "ORA: " + uomini + " · " + (halted ? "FRENATA" : speed < 0.05f ? "SI METTE IN MOTO" : Num(speed) + " m/s") + " · " + Mathf.RoundToInt(path) + " m";
            string next;
            if (men >= Max) next = "TUTTI GLI UOMINI SONO ALLE CORDE";
            else { var c = NextCost; next = "IL PROSSIMO: " + c.points + " punti, " + Risorse.Testo(Materials(c)); }
            return "<b>ASSOLDA GLI UOMINI CHE TIRANO L'ISOLA</b>\nDa sola non si muove: più uomini tirano le corde, più va veloce.\n<b>SUONA LA CAMPANA</b> per assoldarne uno\n" + now + "\n" + next;
        }

        /// <summary>The line of the objective on the island (the second line of the text on the screen): what to do, and how things stand.</summary>
        public string ObjectiveText()
        {
            var me = GameManager.I != null ? GameManager.I.player : null;
            Vector3 from = me != null ? me.transform.position : position;
            string special = LiftOneLiner(from, true) ?? SlideOneLiner(from, true);
            if (special != null) return special;
            var c = NextCost;
            if (men == 0) return "Isola ferma · campana al molo (a sud): assolda un uomo, " + c.points + " punti + " + Risorse.Testo(Materials(c));
            string bell = men >= Max ? "" : "  ·  campana: un altro uomo";          // with every man hired the line already says how many pull
            return StatusText() + bell + (halted ? "  ·  leva: riparte" : "  ·  leva: ferma");
        }

        /// <summary>The line of the objective for someone who is on the sand (the second line of the text on the screen): the way up, or what the lift or the slide are doing.</summary>
        public string GroundObjective(Vector3 from)
        {
            string special = LiftOneLiner(from, false) ?? SlideOneLiner(from, false);
            return special ?? "La corda dell'isola pende dal molo: agganciati e ti tira su  ·  moto: maniglia dell'ascensore";
        }

        /// <summary>The posts of the island that a rider uses from the saddle (the levers, the bells): all but the climbing rope, which one climbs on foot.</summary>
        public static bool UsableFromSaddle(IInteract it) => it is IslandPost post && post.kind != IslandPost.Kind.Rope;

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
            // the board: it is what tells a newcomer that the island does not move by itself and what the bell is for. It stands on its own, a few steps west of the gallows, facing north (the side one comes from):
            // hung on the gallows it came out behind the bell, which is three quarters of a metre across and hangs in front of it (the first photograph, 1 December). A lantern hangs over it and is lit at night,
            // and its lower lines are live (how many men pull, how fast, what the next one costs): HireBoardText
            m.surf = IslandMesh.Organic;
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(BoardX + 1.32f * s, 1.65f, -0.1f), new Vector3(0.2f, 3.3f, 0.2f), Timber);
            m.Beam(new Vector3(BoardX - 1.5f, 3.2f, -0.1f), new Vector3(BoardX + 1.5f, 3.2f, -0.1f), 0.22f, 0.22f, Timber);
            m.Box(new Vector3(BoardX, 1.9f, 0f), new Vector3(2.8f, 1.5f, 0.07f), new Color(0.17f, 0.11f, 0.07f));
            m.Box(new Vector3(BoardX, 1.9f, -0.03f), new Vector3(2.9f, 1.6f, 0.03f), Timber);
            m.surf = IslandMesh.Smooth;
            m.Beam(new Vector3(BoardX, 3.16f, 0f), new Vector3(BoardX, 3.16f, 0.16f), 0.045f, 0.045f, Iron);          // the arm the lantern hangs from
            m.Box(new Vector3(BoardX, 3.1f, 0.14f), new Vector3(0.02f, 0.1f, 0.02f), Iron);
            m.Lantern(new Vector3(BoardX, 2.76f, 0.14f), 0.26f, 0.3f, Iron, Lamp);
            AttachMesh(hire.transform, m.ToMesh("Isola: campana"), ShadowCastingMode.On);
            hireBoard = DesertGarageSite.WorldText(hire.transform, "Cartello degli uomini", new Vector3(BoardX, 1.9f, 0.045f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.7f, 1.4f), HireBoardText(), 30, new Color(0.95f, 0.86f, 0.62f));
            hireBoard.alignment = TextAnchor.MiddleLeft;
            hireBoard.fontStyle = FontStyle.Normal;
            hireBoard.supportRichText = true;
            hireBoardShown = hireBoard.text;
            var hireSolid = hire.AddComponent<BoxCollider>();
            hireSolid.center = new Vector3(0f, 0.55f, 0.9f); hireSolid.size = new Vector3(1.0f, 1.1f, 0.6f);
            for (int s = -1; s <= 1; s += 2)
            {
                var post = new GameObject("Montante").transform;
                post.SetParent(hire.transform, false);
                var bc = post.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(1.25f * s, 1.55f, 0f); bc.size = new Vector3(0.24f, 3.1f, 0.24f);
                var boardPost = new GameObject("Montante del cartello").transform;
                boardPost.SetParent(hire.transform, false);
                var bbc = boardPost.gameObject.AddComponent<BoxCollider>();
                bbc.center = new Vector3(BoardX + 1.32f * s, 1.65f, -0.1f); bbc.size = new Vector3(0.2f, 3.3f, 0.2f);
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
            hirePost.island = this; hirePost.kind = IslandPost.Kind.Hire; hirePost.local = HirePosition + new Vector3(0f, 1.4f, 0.9f); hirePost.radius = 3.6f;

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
            arm.Knob(new Vector3(0f, 1.36f, 0f), 0.11f, Iron);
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
            if (hireBoard != null)
            {
                boardT -= dt;
                if (boardT <= 0f)
                {
                    boardT = 0.3f;
                    string s = HireBoardText();
                    if (s != hireBoardShown) { hireBoardShown = s; hireBoard.text = s; }
                }
            }
        }
    }

    /// <summary>One thing of the island that is used with F: <see cref="Kind.Hire"/> the bell, <see cref="Kind.Halt"/> the lever, <see cref="Kind.Rope"/> the climbing rope (wherever one looks at it: it is
    /// the point of the rope that is nearest to the eye), the consoles, call and handle of the lift, the lever of the slide, and <see cref="Kind.Recall"/> the bell by the hangar that calls the vehicles home.</summary>
    public sealed class IslandPost : MonoBehaviour, IInteract
    {
        public enum Kind { Hire, Halt, Rope, LiftConsole, LiftCall, LiftBell, SlideLever, Recall }

        public DesertIslandBody island;
        public Kind kind;
        /// <summary>Where it is used, island frame (the rope has no fixed place); when 'follow' is set, in the frame of that thing (the platform of the lift moves).</summary>
        public Vector3 local;
        public Transform follow;
        public float radius = 2.6f;

        void OnEnable() { Interact.Add(this); }
        void OnDisable() { Interact.Remove(this); }

        static PlayerController Me => GameManager.I != null ? GameManager.I.player : null;

        public Vector3 Point
        {
            get
            {
                if (island == null) return transform.position;
                if (follow != null) return follow.TransformPoint(local);
                if (kind != Kind.Rope) return island.WorldOf(local);
                return RopeLooked(out _);
            }
        }

        /// <summary>The point of the rope that the player looks at, and how far down it is.</summary>
        Vector3 RopeLooked(out float depth)
        {
            var p = Me;
            if (p == null || p.cam == null) return island.NearestRope(island.RopeTop, out depth);
            return island.RopeInSight(p.cam.position, p.cam.forward, radius, island.OnTopOf(p.transform.position), out depth);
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
                        var bundle = DesertIslandBody.Materials(cost);
                        int score = gm != null ? gm.score : 0;
                        string head = n == 0 ? "SUONA LA CAMPANA: ASSOLDA UN UOMO CHE TIRI L'ISOLA" : $"ASSOLDA UN ALTRO UOMO ({n} → {n + 1})";
                        // what it costs against what one has ("Legno 0/6  ·  Acciaio 0/4"), then what is lacking and where it comes from, or what one gets
                        string second = $"{cost.points} punti (ne hai {score})  ·  {HubCosa.Costo(bundle)}";
                        string third;
                        if (score < cost.points) third = $"Ti mancano {cost.points - score} punti: si guadagnano uccidendo i nemici";
                        else if (!Fabbrica.Banca.Has(bundle)) third = "Ti mancano " + Risorse.Testo(Fabbrica.Banca.Missing(bundle)) + ": i nemici li lasciano cadere, il mercato del sagrato li vende";
                        else third = $"Con {(n + 1 == 1 ? "un uomo" : (n + 1) + " uomini")} l'isola andrà a {Num(DesertIsland.TargetSpeed(n + 1))} m/s";
                        return head + "\n" + second + "\n" + third;
                    }
                    case Kind.Halt:
                        // (with nobody at the ropes the lever still says what it is: a thing that one looks at and that says nothing reads as broken)
                        if (island.Men <= 0) return "IL FRENO DEGLI UOMINI\nNessuno tira ancora l'isola: gli uomini si assoldano alla campana sul molo";
                        return island.Halted ? "LASCIA ANDARE GLI UOMINI: L'ISOLA RIPARTE" : "FERMA GLI UOMINI: L'ISOLA SI FERMA";
                    case Kind.LiftConsole: return island.LiftConsolePrompt();
                    case Kind.LiftCall: return island.LiftCallPrompt();
                    case Kind.LiftBell: return island.LiftBellPrompt(Me != null ? Me.transform.position : transform.position);
                    case Kind.SlideLever: return island.SlideLeverPrompt();
                    case Kind.Recall: return island.RecallPrompt(Me);
                    default:
                    {
                        var p = Me;
                        if (p == null || p.OnRope || !p.alive || p.Downed) return null;
                        bool onIsland = island.OnTopOf(p.transform.position);
                        string len = $"{Mathf.RoundToInt(island.RopeLength)} m";
                        return onIsland ? $"AGGANCIATI ALLA CORDA E SCENDI — {len} FINO A TERRA" : $"AGGANCIATI ALLA CORDA E SALI ALL'ISOLA — {len}";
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
                            DesertIslandBody.Refuse("Alle corde non c'è più posto.");
                            break;
                        default:
                            DesertIslandBody.Refuse(what ?? "Non puoi permetterti un altro uomo.");
                            break;
                    }
                    break;
                }
                case Kind.Halt:
                    if (island.Men <= 0) { DesertIslandBody.Refuse(DesertIslandBody.NoMenToStop); break; }
                    island.SetHalted(!island.Halted);
                    Sfx.UI(SoundBank.Doors, 0.6f, island.Halted ? 0.8f : 1.1f);
                    gm?.hud?.Toast(island.Halted ? "Gli uomini si fermano: l'isola rallenta e resta dov'è." : "Gli uomini riprendono a tirare.");
                    break;
                case Kind.LiftConsole: island.LiftConsoleUse(); break;
                case Kind.LiftCall: island.LiftCallUse(); break;
                case Kind.LiftBell: island.LiftBellUse(); break;
                case Kind.SlideLever: island.SlideLeverUse(); break;
                case Kind.Recall: island.RecallUse(Me); break;
                default:
                {
                    var p = Me;
                    if (p == null) return;
                    RopeLooked(out float depth);
                    p.BeginRope(island, depth);
                    break;
                }
            }
        }
    }
}
