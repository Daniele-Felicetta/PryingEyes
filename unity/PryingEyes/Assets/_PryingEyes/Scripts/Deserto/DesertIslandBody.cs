using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>The flying island of the desert: the cathedral stands on a giant rock that hangs 170 m over the sand, far over the towers. It moves only when hired men pull it with ropes from
    /// the ground (none at the start: it hangs where it is); the way down, and the only way up, is a rope that hangs from the end of a stone jetty and always reaches the ground.
    ///
    /// The rules (speed for so many men, what a man costs, where the ropes are tied, the climbing rope, the shape of the rock) are pure code, <c>Rules/Desert/DesertIsland.cs</c> and
    /// <c>DesertIslandGen.cs</c>, checked by <c>tools/desertlab</c>. This is the part that lives in the scene:
    ///  - <c>DesertIslandBody.cs</c>: the root that moves (a kinematic body, so that its compound of colliders is moved cheaply), the carrying of the players, the cathedral docked on it, hiring;
    ///  - <c>DesertIslandBody.Rock.cs</c>: the rock, the jetty with its davit and the cleats for the ropes of the men;
    ///  - <c>DesertIslandBody.Scenery.cs</c>: what lies on the deck (tufts, boulders, dead trees, the old graveyard), the rocks that float beside the island and the sand that pours off it;
    ///  - <c>DesertIslandBody.Under.cs</c>: the roots and the lanterns that hang under the rock;
    ///  - <c>DesertIslandBody.Rope.cs</c>: the climbing rope (its length, its sway, the points where it is taken and left);
    ///  - <c>DesertIslandBody.Men.cs</c>: the men on the sand with their ropes;
    ///  - <c>DesertIslandBody.Sound.cs</c>: what is heard of the island on the move (the rock, the ropes, the men) and the keeping of its loops;
    ///  - <c>DesertIslandBody.People.cs</c>: the players about the island, how near they are, and how it speaks to them;
    ///  - <c>DesertIslandBody.Posts.cs</c>: what the player uses (<c>IslandPost</c>: the hiring bell, the brake lever, the two ends of the rope).
    ///
    /// <b>How the cathedral is carried.</b> The cathedral's code builds in plan coordinates (the plan's x and z are the world's), so it is built at the origin, as always, and then
    /// docked: its root becomes a child of this one. Anything that must place something in plan coordinates later brings it back for a moment (<see cref="WithHubAtOrigin"/>).
    /// The island's frame is the plan's: world = <see cref="Position"/> + plan.
    ///
    /// <b>How the players are carried.</b> A character controller is not moved by what it stands on: the island moves first (execution order -200) and gives every player on it the same
    /// step (<see cref="PlayerController.CarryBy"/>), which is added to the player's own move so that the body keeps its contact with the deck.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed partial class DesertIslandBody : MonoBehaviour
    {
        public static DesertIslandBody I { get; private set; }

        /// <summary>The island exists and is in the world (a dungeon puts it aside: the desert waits outside).</summary>
        public static bool Active => I != null && I.isActiveAndEnabled;

        /// <summary>This game wants the flying island: in the desert, alone or on one screen, unless <c>-noisola</c> (the old cathedral on the sand, with its stairs). In co-op over the network
        /// the island is not synchronised yet, so everyone has the old cathedral.</summary>
        public static bool Wanted => DesertMode.Active && !Coop.Active && !HasArg("-noisola");

        /// <summary>Where the cathedral's plan is in the world: zero while it is built at the origin, the island's position once it is docked.</summary>
        public static Vector3 HubOffset => I != null && I.docked ? I.position : Vector3.zero;

        static bool HasArg(string a)
        {
            foreach (var s in System.Environment.GetCommandLineArgs()) if (s == a) return true;
            return false;
        }

        int seed;
        bool docked;
        float clock, path, speed;
        int men;
        bool halted;
        Vector3 position;
        Vector3 delta;
        FloorInstance hub;

        /// <summary>Metres the island has gone from where it started, how fast it goes now (m/s), how many men pull it, and whether the brake is on.</summary>
        public float Path => path;
        public float Speed => speed;
        public int Men => men;
        public bool Halted => halted;
        /// <summary>The origin of the island's frame in the world (the church floor).</summary>
        public Vector3 Position => position;
        /// <summary>How far the island moved in the last frame.</summary>
        public Vector3 Delta => delta;
        public float Clock => clock;
        public FloorInstance Hub => hub;

        static Vector3 PositionAt(float s) => new Vector3(DesertIsland.OffsetX, DesertIsland.FloorY, DesertIsland.OffsetZ(s));

        public Vector3 WorldOf(Vector3 local) => position + local;
        public Vector3 LocalOf(Vector3 world) => world - position;

        /// <summary>Is this world point over the plateau or the jetty, or on the deck of the lift's platform wherever it is (where the island carries what stands on it)?</summary>
        public bool Carries(Vector3 world)
        {
            Vector3 l = world - position;
            return DesertIsland.Carries(l.x, l.y, l.z) || OnLiftDeck(world, 0.35f);
        }

        /// <summary>Is this world point in the island's sanctuary (the cathedral and the air round it: nothing hunts there)?</summary>
        public bool InSanctuary(Vector3 world)
        {
            Vector3 l = world - position;
            return DesertIsland.Sanctuary(l.x, l.y, l.z);
        }

        /// <summary>Where one is born and reborn: on the churchyard, by the gate to the forecourt (side by side for the seats of a split screen, <c>shift</c> metres along x).</summary>
        public Vector3 SpawnWorld(float shift = 0f) => position + new Vector3(DesertIsland.SpawnX + shift, 0.06f, DesertIsland.SpawnZ);
        public static Vector3 SpawnLocal => new Vector3(DesertIsland.SpawnX, 0.06f, DesertIsland.SpawnZ);

        /// <summary>The player's position in the island's frame if it is on the island (to keep a place that moves with the island), else null.</summary>
        public static Vector3? LocalIfOn(Vector3 world)
        {
            var i = I;
            return i != null && i.isActiveAndEnabled && i.Carries(world) ? i.LocalOf(world) : (Vector3?)null;
        }

        // ------------------------------------------------------------------ life
        public static DesertIslandBody Create(int worldSeed)
        {
            if (I != null) Destroy(I.gameObject);
            SoundBank.WarmIsland();
            var go = new GameObject("Isola volante");
            go.transform.position = PositionAt(0f);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var island = go.AddComponent<DesertIslandBody>();
            island.seed = worldSeed;
            island.position = go.transform.position;
            island.BuildRock();
            island.BuildScenery();
            island.BuildJetty();
            island.BuildUnder();
            island.BuildPosts();
            island.BuildRope();
            island.BuildLift();
            island.BuildSlidePost();
            island.BuildCrew();
            Physics.SyncTransforms();
            Debug.Log($"[PryingEyes] isola: a {island.position.y:F0} m, il fondo a {island.position.y - DesertIsland.Thickness:F0} m, ferma sopra il punto di partenza");
            return island;
        }

        void Awake() { I = this; }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (crew != null) Destroy(crew.gameObject);
            if (ropeMaterial != null) Destroy(ropeMaterial);
            ClearCrew();
            ClearHangar();
            ClearLift();
            ClearSlide();
            ClearUnder();
            ClearScenery();
            if (propMaterial != null) Destroy(propMaterial);
            if (rockMaterial != null) Destroy(rockMaterial);
            if (groundMaterial != null) Destroy(groundMaterial);
            if (groundMap != null) Destroy(groundMap);
            if (rockMesh != null) Destroy(rockMesh);
            if (slabMesh != null) Destroy(slabMesh);
            if (chipMesh != null) Destroy(chipMesh);
            if (ledgeMesh != null) Destroy(ledgeMesh);
            if (bulgeMesh != null) Destroy(bulgeMesh);
            if (fixturesMesh != null) Destroy(fixturesMesh);
        }

        /// <summary>A dungeon puts the desert aside: the island, its men and their ropes with it. It comes back as it was.</summary>
        public void Suspend()
        {
            ForgetTheShadow();
            gameObject.SetActive(false);
            if (crew != null) crew.gameObject.SetActive(false);
            if (slideRoot != null) slideRoot.gameObject.SetActive(false);          // the chute (a body of the world, not of the island) goes with it
        }

        public void Resume()
        {
            gameObject.SetActive(true);
            if (crew != null) crew.gameObject.SetActive(true);
            if (slideRoot != null) slideRoot.gameObject.SetActive(true);
            // putting an object aside stops its sounds, and bringing it back does not start them again: every loop of the island (the rumble of the
            // rock, the motors of the lift and of the slide, silent while nothing moves) is started again here
            RestartLoops();
            docked = false;            // the cathedral was thrown away with the dungeon: GoToHub makes a new one
            hub = null;
        }

        // ------------------------------------------------------------------ the cathedral
        /// <summary>The cathedral, built at the origin, is carried to the island: its root, and the panels that were made without a parent, become children of this root.</summary>
        public void Dock(FloorInstance fi, List<WallBuy> panels)
        {
            if (panels != null)
                foreach (var p in panels) if (p != null) p.transform.SetParent(fi.root.transform, true);
            fi.root.transform.SetParent(transform, false);
            fi.frame = transform;
            hub = fi;
            docked = true;
            Physics.SyncTransforms();
        }

        /// <summary>The cathedral comes back to the origin while the scope lives, so that code that places things in plan coordinates (the library that renews itself) finds the plan and the
        /// world the same, and goes back to the island at the end. Nothing is rendered in between: both moves happen in one call.</summary>
        public static Scope WithHubAtOrigin(FloorInstance fi)
        {
            var i = I;
            if (i == null || !i.docked || fi == null || fi.root == null) return default;
            fi.root.transform.SetParent(null, false);
            fi.frame = null;
            i.docked = false;
            Physics.SyncTransforms();
            return new Scope(i, fi);
        }

        public readonly struct Scope : System.IDisposable
        {
            readonly DesertIslandBody island;
            readonly FloorInstance fi;
            internal Scope(DesertIslandBody island, FloorInstance fi) { this.island = island; this.fi = fi; }

            public void Dispose()
            {
                if (island == null || fi == null || fi.root == null) return;
                Physics.SyncTransforms();
                fi.root.transform.SetParent(island.transform, false);
                fi.frame = island.transform;
                island.docked = true;
                Physics.SyncTransforms();
            }
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            float dt = Time.deltaTime;
            clock += dt;
            var fd = FloorDirector.I;
            bool still = fd != null && fd.transitioning;           // while the cathedral is rebuilt the island waits (the player's place stays where it was)
            Vector3 before = position;
            if (!still) DesertIsland.Advance(ref path, ref speed, men, halted, dt, HoldIsland);          // the lift's platform or the slide is out: the brakes of the gantry are on
            position = PositionAt(path);
            delta = position - before;
            if (delta.sqrMagnitude > 0f)
            {
                transform.position = position;
                Physics.SyncTransforms();
                CarryEveryone();
            }
            TickRope(dt);
            TickMen(dt);
            TickPosts(dt);
            TickHangar(dt);
            TickLift(dt);
            TickSlide(dt);
            TickUnder(dt);
            TickScenery();
            TickSound(dt);
            KeepSandClear();
        }

        /// <summary>The sand under the lift and at the foot of the chute is kept clear of rocks, bushes and trees while they are down: they came up through the platform, and a boulder at the foot
        /// of the chute is a wall at 49 km/h. Said at every frame (it costs a look-up): the things of the sand are made anew with the desert.</summary>
        void KeepSandClear()
        {
            var sand = DesertScatter.I;
            if (sand == null) return;
            if (liftState != DesertLift.State.Docked) sand.Clear("ascensore", liftClearFrom, liftClearTo, DesertLift.Width * 0.5f + 1f);
            else sand.Unclear("ascensore");
            if (slideState != SlideState.Retracted) sand.Clear("scivolo", slideClearFrom, slideClearTo, DesertSlide.Width * 0.5f + 1.5f);
            else sand.Unclear("scivolo");
        }

        void CarryEveryone()
        {
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) Carry(ps[i]);
        }

        void Carry(PlayerController p)
        {
            if (!p.alive || p.OnRope || !Carries(p.transform.position + delta)) return;      // it was on the island before the step (the island has moved by 'delta' since)
            // a rider is carried with his wheels on the deck (and a plane that is rolling on it); a plane in the air has left the island, and nothing carries it
            if (p.Riding && !p.RideGrounded) return;
            p.CarryBy(delta);
        }

        /// <summary>What carries a thing that stands at this world point: the platform of the lift (on its deck, wherever it is), the island (its plateau and jetty), or nothing (null). The bikes that are
        /// parked ask it: whatever carries them is their parent.</summary>
        public Transform CarrierAt(Vector3 world)
        {
            if (OnLiftDeck(world, 0.35f)) return liftPlatformT;
            return Carries(world) ? transform : null;
        }

        /// <summary>Is this world point where a moving bike is not leapt from (<see cref="PlayerController.Dismount"/>, the Use key at 14 km/h or more): over the plateau and the jetty, on the platform of the lift, on the chute
        /// or within 4 m of it? There Use brakes the bike and steps off when it is slow: the leap would throw a rider off the rock or over the wall of the slide.</summary>
        public bool NoLeapAt(Vector3 world) => Carries(world) || OnSlide(world, 4f, 12f);

        /// <summary>A bike ridden on the plateau does not go off the edge: its velocity (world, horizontal) is kept to what it can still stop from before the margin of the rim (<see cref="DesertIslandYard"/>).
        /// A bike that is not on the island, or is in the air, is not touched.</summary>
        public Vector3 RideEdgeLimited(Vector3 world, Vector3 velocity, float dt)
        {
            Vector3 l = world - position;
            // on the deck of the lift's platform: its own rule (a shut gate and the rails stop a bike softly; an open end does not)
            if (OnLiftDeck(world, 0.15f, 2.4f))
            {
                float vu = velocity.x, vv = velocity.z;
                DesertLift.LimitOnDeck(l.x - DesertLift.PlatformX0, l.z - railZ, ref vu, ref vv, DesertBike.BoostSpeed, dt, LiftWestOpen, LiftEastOpen);
                return new Vector3(vu, velocity.y, vv);
            }
            // the slide (when it is out): the funnel before its mouth and the chute itself hold a bike to the limit; on the chute the island's own rules do not apply (it is not over the plateau)
            if (slideState == SlideState.Out) velocity = SlideLimited(world, velocity, dt);
            if (!DesertIsland.Carries(l.x, l.y, l.z)) return velocity;
            float vx = velocity.x, vz = velocity.z;
            DesertIslandYard.LimitAtEdge(l.x, l.z, ref vx, ref vz, DesertBike.BoostSpeed, dt, edgeOpen ??= (x, z) => (LiftWestOpen && DesertLift.DockOpen(x, z, railZ)) || SlideOpenAt(x, z));
            return new Vector3(vx, velocity.y, vz);
        }

        System.Func<float, float, bool> edgeOpen;

        /// <summary>How far a world point is, on the flat, from the middle of the plateau (m).</summary>
        float FromMiddle(Vector3 world)
        {
            Vector3 l = world - position;
            return new Vector2(l.x - DesertIsland.PlateauCentreX, l.z - DesertIsland.PlateauCentreZ).magnitude;
        }

        /// <summary>How high a plane that is at 'here' may climb (a world height): over the sand, or near the island to a little over its deck, so that it can come back (<see cref="DesertFlight.CeilingAt"/>).</summary>
        public float FlightCeiling(Vector3 here, float sandY, bool grounded) => DesertFlight.CeilingAt(sandY, position.y + DesertIsland.DeckY, FromMiddle(here), grounded);

        /// <summary>Is this point near enough the island for a plane in the air to climb over its deck?</summary>
        public bool InFlightReach(Vector3 world) => FromMiddle(world) <= DesertFlight.IslandReach;

        // ------------------------------------------------------------------ the men
        public const int Max = DesertIsland.MaxMen;
        public DesertIsland.HireCost NextCost => DesertIsland.Cost(men);

        static string RareId(int kind) => kind == 0 ? Risorse.Brace : kind == 1 ? Risorse.Cuori : Risorse.Sangue;

        /// <summary>The materials of a man (the points are paid apart, from the player's score).</summary>
        public static Bundle Materials(DesertIsland.HireCost c) =>
            Bundle.Of((Risorse.Legno, c.wood), (Risorse.Acciaio, c.iron), (RareId(c.rareKind), c.rare));

        public enum HireResult { Hired, Full, NoPoints, NoMaterials }

        public static string NoMaterialsLine(string missing) => "Mancano " + missing + ": i nemici li lasciano cadere e il mercato del sagrato li vende.";
        /// <summary>What the brake lever says when it is pulled with nobody at the ropes.</summary>
        public const string NoMenToStop = "Non c'è nessuno da fermare: assolda un uomo alla campana sul molo.";

        /// <summary>The man is hired if the player (the seat that is running) has the points and the materials; both are paid. 'what' says what is lacking.</summary>
        public HireResult TryHire(out string what)
        {
            what = null;
            if (men >= Max) return HireResult.Full;
            var gm = GameManager.I;
            var cost = DesertIsland.Cost(men);
            var bundle = Materials(cost);
            if (gm == null) return HireResult.NoPoints;
            if (gm.score < cost.points) { what = $"Servono {cost.points} punti (ne hai {gm.score}): si guadagnano uccidendo i nemici."; return HireResult.NoPoints; }
            if (!Fabbrica.Banca.Has(bundle)) { what = NoMaterialsLine(Risorse.Testo(Fabbrica.Banca.Missing(bundle))); return HireResult.NoMaterials; }
            Fabbrica.Banca.TryPay(bundle);
            gm.AddPoints(-cost.points);
            AddMan();
            StartArrival(men - 1);
            return HireResult.Hired;
        }

        /// <summary>For the tests and for a gift: a man arrives without paying (already at his post).</summary>
        public void AddMan()
        {
            if (men >= Max) return;
            men++;
            SpawnMan(men - 1);
        }

        /// <summary>The brake: the men stop (and the island with them, slowly) or start again.</summary>
        public void SetHalted(bool on) { halted = on; }

        /// <summary>For the tests: the island is put at a path length at once.</summary>
        public void JumpTo(float metres)
        {
            path = Mathf.Clamp(metres, 0f, DesertIsland.MaxPath);
            position = PositionAt(path);
            transform.position = position;
            delta = Vector3.zero;
            Physics.SyncTransforms();
        }

        /// <summary>The island's line for the objective text and the notice: "2 uomini · 1,0 m/s · 340 m" (or "ferma" when nobody pulls it).</summary>
        public string StatusText()
        {
            string crew = men == 0 ? "nessun uomo alle corde" : men == 1 ? "1 uomo alle corde" : men + " uomini alle corde";
            string go = men == 0 ? "ferma" : halted ? "frenata" : speed < 0.05f ? "parte" : Num(speed) + " m/s";          // with a comma, as on the board
            return $"{crew} · {go} · {path:F0} m percorsi";
        }
    }
}
