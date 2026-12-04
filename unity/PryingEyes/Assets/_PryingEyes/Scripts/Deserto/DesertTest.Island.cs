#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly isola: the flying island (Scripts/Deserto/DesertIslandBody*.cs, PlayerController.Rope.cs, Rules/Desert/DesertIsland*.cs), played as a player would play it.
    /// The cathedral hangs 170 m over the sand, far over the towers; nobody pulls it at the start, so it stays where it is; the player is born on it. The way down is the rope that hangs
    /// from the end of the jetty and always reaches the ground, and the only way up (from the ground, over a rock that has not moved: the island is still while nobody pulls it). The bell
    /// hires a man for points and materials; with men the island goes, at the speed that their number gives it, and carries whoever stands on it; the lever stops the men. A work built
    /// in the cathedral makes it again while the island waits. The phases written before the island (everything else of this test) run with <c>-noisola</c>, the cathedral on the sand.</summary>
    public sealed partial class DesertTest
    {
        static DesertIslandBody Isl => DesertIslandBody.I;

        /// <summary>The phases that are written for the flying island (the older ones run with <c>-noisola</c>, the cathedral on the sand): the island, the rope, the lift, the slide, the hangar, and the dungeons, which know the island.</summary>
        static bool WantsIsland() => Explicit("isola") || Explicit("dungeon") || Explicit("corda") || Explicit("hangar") || Explicit("ascensore") || Explicit("scivolo") || Explicit("vedute") || Explicit("isolacosti");

        /// <summary>A place of the island frame, 6 cm over the deck or the church floor, in the world as the island is now.</summary>
        static Vector3 OnIsland(float x, float z) => Isl.WorldOf(new Vector3(x, 0.06f, z));

        static float IslandDrift(Vector3 localBefore, PlayerController pl) => Flat(localBefore, Isl.LocalOf(pl.transform.position));

        /// <summary>Where a hauler's feet are: the sand, or in a lake the water to his waist (the same rule as DesertIslandBody's).</summary>
        static float ManStandsAt(float x, float z)
        {
            float g = DesertWorld.Height(x, z);
            return DesertWorld.LakeAt(x, z, out var lake, out _) ? Mathf.Max(g, lake.Surface - 1.0f) : g;
        }

        /// <summary>The three stands of a library are in the nave (the plan's metres, from the island's own frame).</summary>
        static bool StandsInNave(Biblioteca lib, Room nave, DesertIslandBody isl)
        {
            if (lib == null || lib.stands.Count == 0) return false;
            foreach (var st in lib.stands)
            {
                var q = isl.LocalOf(st.transform.position);
                if (q.x < nave.x0 * 0.1f || q.x > nave.x1 * 0.1f || q.z < nave.z0 * 0.1f || q.z > nave.z1 * 0.1f || q.y < -0.5f || q.y > 4f) return false;
            }
            return true;
        }

        /// <summary>While the cathedral is made again, a weapon panel a frame is made on the sand and handed to a root of its own, as DesertSites does with the places it builds around the players.</summary>
        IEnumerator PanelsBornDuringTheRebuild(Transform root, List<(Transform t, Vector3 at)> born)
        {
            yield return WaitFor(() => Fd.transitioning, 10f);
            int weapon = WeaponDefs.IndexOf("smg_vesper9");
            var at = new Vector3(150f, DesertWorld.Height(150f, 40f) + 1.55f, 40f);
            while (Fd.transitioning && born.Count < 60)
            {
                var wb = WallBuy.Place(weapon, 0, at, Quaternion.identity, Color.white, true);
                wb.transform.SetParent(root, true);
                born.Add((wb.transform, at));
                yield return null;
            }
        }

        /// <summary>F on the rope as a player does it: looks at the nearest point of it, and uses what F chooses (it must be the rope).</summary>
        IEnumerator UseRope(string what)
        {
            var pl = Pl; var isl = Isl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            Face(isl.NearestRope(pl.cam.position, out _));
            yield return new WaitForSeconds(0.2f);
            Face(isl.NearestRope(pl.cam.position, out _));
            yield return null;
            bool chosen = Interact.Tick(pl.cam) && Interact.Current is IslandPost post && post.kind == IslandPost.Kind.Rope;
            Check(what + ": F sceglie la corda", chosen, chosen ? "" : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}, la corda e' a {Vector3.Distance(isl.NearestRope(pl.cam.position, out _), pl.cam.position):F1} m dall'occhio");
            if (chosen) Interact.TryUse();
            yield return null;
        }

        /// <summary>W (dir 1) or S (-1) on the rope until 'until' is true or 'timeout' seconds of game time pass. 'worstHands' is how far the body got from the line of the rope (m).</summary>
        IEnumerator RopeKeys(float dir, System.Func<bool> until, float timeout, float[] worstHands)
        {
            var pl = Pl; var isl = Isl; float t0 = Time.time;
            while (Time.time - t0 < timeout && !until())
            {
                pl.parkourTestDirection = new Vector3(Mathf.Sin(pl.yaw), 0f, Mathf.Cos(pl.yaw)) * dir;
                yield return null;
                // hanging only: not while the hands are taking the rope (the first third of a second), nor while the climber steps off onto the jetty
                if (pl.OnRope && worstHands != null && Time.time - t0 > 0.5f && pl.RopeDepth > DesertIslandBody.RopeDeckHands + 0.2f)
                    worstHands[0] = Mathf.Max(worstHands[0], Flat(pl.transform.position, isl.RopePointAt(pl.RopeDepth)));
            }
            pl.parkourTestDirection = null;
        }

        /// <summary>Pays for one man the way the bell does, with all that it takes in hand, and says what the points and the materials did.</summary>
        string HireAndCheck(DesertIslandBody isl, out bool ok)
        {
            var gm = Gm; int n = isl.Men;
            var cost = DesertIsland.Cost(n);
            Fabbrica.Banca.Deposit(DesertIslandBody.Materials(cost));
            gm.score = cost.points + 7;
            int bank = Bank();
            var result = isl.TryHire(out _);
            int paidMaterials = bank - Bank(), paidPoints = cost.points + 7 - gm.score;
            int wantMaterials = cost.wood + cost.iron + cost.rare;
            ok = result == DesertIslandBody.HireResult.Hired && isl.Men == n + 1 && paidPoints == cost.points && paidMaterials == wantMaterials;
            return $"uomo {n + 1}: {result}, uomini {isl.Men}, punti {paidPoints} su {cost.points}, materiali {paidMaterials} su {wantMaterials}";
        }

        IEnumerator Island()
        {
            var gm = Gm; var fd = Fd; var pl = Pl;
            var isl = Isl;
            Check("isola: la partita ha l'isola volante (senza -noisola)", DesertIslandBody.Active && isl != null && isl.Hub != null, isl == null ? "nessuna isola" : "senza cattedrale");
            if (isl == null || isl.Hub == null) yield break;
            // the shader of the things of the desert got properties for the island: for every other thing their defaults have to leave the numbers as they were.
            // Without a graphics device (-nographics: the Null device) a material keeps no default for what its asset does not store, and every one of them reads 0: the check is for a run with graphics.
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var stoneMat = DesertScatter.PropMaterial(false);
                var lifeMat = DesertScatter.PropMaterial(true);
                bool Plain(Material m) => Mathf.Approximately(m.GetFloat("_DetailScale"), 1f) && m.GetFloat("_Paving") == 0f && Mathf.Approximately(m.GetFloat("_FogFloor"), 0.45f)
                    && Mathf.Approximately(m.GetFloat("_FogMul"), 1f) && m.GetFloat("_Bounce") == 0f && m.GetFloat("_Cliff") == 0f && m.GetFloat("_RockPhoto") == 0f && Mathf.Approximately(m.GetFloat("_Contact"), 1f) && m.GetFloat("_Ground") == 0f;
                string Shown(Material m) => $"grana {m.GetFloat("_DetailScale"):F2}, lastricato {m.GetFloat("_Paving"):F0}, nebbia minima {m.GetFloat("_FogFloor"):F2}, moltiplicatore {m.GetFloat("_FogMul"):F2}, rimbalzo {m.GetFloat("_Bounce"):F2}, contatto {m.GetFloat("_Contact"):F2}";
                Check("isola: le altre cose del deserto non sentono le proprieta' dell'isola (grana 1, lastricato 0, nebbia minima 0,45, moltiplicatore 1, rimbalzo 0, ne' strati ne' foto di pietra, ombra di contatto intera)", Plain(stoneMat) && Plain(lifeMat),
                    $"sassi: {Shown(stoneMat)}; cose che si muovono: {Shown(lifeMat)}");
                Destroy(stoneMat); Destroy(lifeMat);
            }
            else Debug.Log("[PryingEyes] desertotest isola: senza scheda grafica (-nographics) i materiali non hanno i valori dello shader: niente controllo sulle proprieta' dell'isola nelle altre cose del deserto");
            var cc = pl.GetComponent<CharacterController>();
            float deckY = isl.Position.y + 0.06f;
            Time.timeScale = 1f;
            IslandSounds();

            // ---------------------------------------------------------------- the start
            var tower = DesertWorld.Landmark();
            float towerTop = tower != null ? tower.padY + tower.Height : 80f;
            float bottom = isl.Position.y - DesertIsland.Thickness;
            Check($"isola: sta a {DesertIsland.FloorY:F0} m e il suo fondo e' ben sopra la torre piu' alta", Mathf.Abs(isl.Position.y - DesertIsland.FloorY) < 0.01f && bottom > towerTop + DesertIsland.MinClearance, $"la cattedrale a {isl.Position.y:F1} m, il fondo a {bottom:F0} m, la torre di riferimento a {towerTop:F0} m");
            Check("isola: all'inizio non c'e' nessun uomo e l'isola e' ferma", isl.Men == 0 && isl.Haulers == 0 && isl.Path == 0f && isl.Speed == 0f && !isl.Halted, $"{isl.Men} uomini, strada {isl.Path:F1} m, velocita' {isl.Speed:F2}");
            Vector3 still = isl.Position;
            var bell = FindOne<IslandPost>(x => x.kind == IslandPost.Kind.Hire);
            var lever = FindOne<IslandPost>(x => x.kind == IslandPost.Kind.Halt);
            var rope = FindOne<IslandPost>(x => x.kind == IslandPost.Kind.Rope);
            Check("isola: ci sono la campana, la leva e la presa della corda", bell != null && lever != null && rope != null, $"campana {bell != null}, leva {lever != null}, corda {rope != null}");
            yield return new WaitForSeconds(2.5f);
            Check("isola: senza uomini l'isola resta ferma dov'e'", (isl.Position - still).sqrMagnitude < 1e-6f && isl.Path == 0f, $"si e' mossa di {(isl.Position - still).magnitude:F3} m");
            // the brake with nobody at the ropes: it says what it is and where the men are hired, and pulling it does nothing but say so
            string idle = lever?.Prompt ?? "";
            lever?.Use();
            Check("isola: senza uomini la leva dice dove si assoldano, e tirarla non ferma nessuno", idle.Contains("campana") && !isl.Halted && gm.hud.CurrentToast == DesertIslandBody.NoMenToStop, $"la leva dice '{idle}', fermata {isl.Halted}, avviso '{gm.hud.CurrentToast}'");

            var p = pl.transform.position;
            Check("isola: si nasce sull'isola, sul sagrato, a terra", isl.Carries(p) && Mathf.Abs(p.y - deckY) < 0.6f && cc.isGrounded && Flat(isl.LocalOf(p), DesertIslandBody.SpawnLocal) < 3f, $"{p:F1}, a terra {cc.isGrounded}, sull'isola {isl.LocalOf(p):F1}");
            var plan = fd.cur.plan; var arm = plan.rooms[HubPlan.Armeria];
            var armRoom = fd.cur.RoomAt(isl.WorldOf(Centre(arm, 0.06f)));
            Check("isola: la cattedrale sta sull'isola (figlia della sua radice) e le sue stanze si trovano lassu'", isl.Hub == fd.cur && isl.Hub.root.transform.parent == isl.transform && armRoom == arm, $"radice figlia {isl.Hub.root.transform.parent == isl.transform}, stanza trovata {(armRoom == null ? "nessuna" : armRoom.id.ToString())}");
            int panelsUp = 0;
            foreach (var w in FindObjectsByType<WallBuy>(FindObjectsSortMode.None)) if (w != null && w.transform.position.y > isl.Position.y - 1f && isl.Carries(w.transform.position)) panelsUp++;
            var library = FindOne<CantiereOpera>(s => s.opera == "biblioteca_voti");
            Check("isola: i pannelli dell'armeria e i cantieri salgono con la cattedrale", panelsUp >= 20 && library != null && isl.Carries(library.Point), $"{panelsUp} pannelli sull'isola, il cantiere della biblioteca a {(library == null ? "-" : library.Point.ToString("F1"))}");
            int hanging = 0; string hangsAt = "";
            foreach (var w in FindObjectsByType<WallBuy>(FindObjectsSortMode.None))
            {
                if (w == null || !w.transform.IsChildOf(isl.transform)) continue;
                var q = isl.LocalOf(w.transform.position);
                if (q.x < 0f || q.x > 48f || q.z < 0f || q.z > 67f) { hanging++; hangsAt = $"{w.name} a {q:F0}"; }
            }
            Check("isola: sull'isola stanno solo i pannelli della cattedrale", hanging == 0, hanging + " fuori dalla cattedrale " + hangsAt);
            int hunters = 0;
            foreach (var en in Enemy.All) if (en != null && isl.InSanctuary(en.transform.position)) hunters++;
            Check("isola: nessun nemico sull'isola", hunters == 0, hunters + " nemici");
            DesertHome.Bearing(p, Vector3.forward, out float homeAt, out _);
            Check("isola: chi e' sull'isola e' a casa (la freccia di casa non serve)", homeAt < 0.5f, $"{homeAt:F1} m");
            yield return IslandOnPaper("sull'isola, alla partenza", true);

            // ---------------------------------------------------------------- a work built on the island: the cathedral is made again, up there
            Fabbrica.Banca.Deposit(Bundle.Of((Risorse.Legno, 30), (Risorse.Ossa, 30), (Risorse.Sangue, 2)));
            var site = library;
            Vector3 localBefore = isl.LocalOf(p);
            var sandRoot = new GameObject("ProvaPannelliDiSabbia");
            var born = new List<(Transform t, Vector3 at)>();
            var births = StartCoroutine(PanelsBornDuringTheRebuild(sandRoot.transform, born));
            yield return BuildWithF(site, "isola: il cantiere della biblioteca", deckY);
            yield return WaitHub();
            StopCoroutine(births);
            int carried = 0;
            foreach (var b in born) if (b.t == null || b.t.parent != sandRoot.transform || (b.t.position - b.at).sqrMagnitude > 0.01f) carried++;
            Check("isola: i pannelli dei luoghi nati mentre la cattedrale si rifa' restano sulla sabbia", born.Count > 0 && carried == 0, $"{born.Count} nati, {carried} portati via");
            Destroy(sandRoot);
            p = pl.transform.position;
            Check("isola: costruita un'opera, la cattedrale si e' rifatta sull'isola e chi la costruiva e' ancora li'", Fabbrica.Costruita("biblioteca_voti") && isl.Hub == fd.cur && fd.cur != null && isl.Hub.root.transform.parent == isl.transform && isl.Carries(p) && p.y > isl.Position.y - 1f,
                $"costruita {Fabbrica.Costruita("biblioteca_voti")}, figlia {isl.Hub != null && isl.Hub.root.transform.parent == isl.transform}, giocatore {isl.LocalOf(p):F1}");
            yield return WaitFor(() => cc.isGrounded, 3f);
            Check("isola: dopo la ricostruzione i pannelli e le stanze sono di nuovo sull'isola", fd.cur.RoomAt(isl.WorldOf(Centre(fd.cur.plan.rooms[HubPlan.Armeria], 0.06f))) != null && FindOne<WallBuy>(w => w != null && isl.Carries(w.transform.position)) != null);
            // the library: three stands in the nave, up there; and when it renews itself (the hub comes to the origin for a moment, DesertCathedral.RefreshLibrary) the new ones are up there too
            var nave = fd.cur.plan.rooms[HubPlan.Navata];
            var lib = Biblioteca.Current;
            Check("isola: la Biblioteca ha tre leggii nella navata, sull'isola", lib != null && lib.stands.Count == 3 && StandsInNave(lib, nave, isl), lib == null ? "nessuna Biblioteca" : lib.stands.Count + " leggii");
            // a book is bought (with the points) and, a while after, the stands renew themselves with three new ones, the player being away
            gm.score = 5000;
            var pick = lib != null && lib.stands.Count > 0 ? lib.stands[lib.stands.Count / 2] : null;
            if (pick != null)
            {
                int price = Perks.NextPrice, score0 = gm.score; var perk = pick.perk;
                yield return UseWithF(pick, "isola: un leggio della Biblioteca", deckY);
                Check("isola: il libro costa quanto dice, da' il perk e toglie i punti", Perks.Has(perk) && gm.score == score0 - price, $"perk {Perks.Has(perk)}, punti {score0} -> {gm.score}, prezzo {price}");
            }
            DesertDirector.LibraryRenewDelay = 2f;
            pl.Teleport(OnIsland(DesertIsland.SpawnX, -20f));
            yield return WaitFor(() => Biblioteca.Current != null && Biblioteca.Current != lib, 20f);
            DesertDirector.LibraryRenewDelay = 45f;
            var lib2 = Biblioteca.Current;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Check("isola: la Biblioteca si rinnova e i leggii nuovi stanno ancora nella navata, sull'isola", lib2 != null && lib2 != lib && StandsInNave(lib2, nave, isl) && isl.Hub == fd.cur && isl.Hub.root.transform.parent == isl.transform && isl.Carries(pl.transform.position),
                lib2 == null ? "nessuna Biblioteca" : lib2 == lib ? "la stessa di prima" : $"{lib2.stands.Count} leggii, radice figlia {isl.Hub.root.transform.parent == isl.transform}");

            // ---------------------------------------------------------------- down the rope
            yield return PutAtRopeTop(isl);
            if (shots) yield return Snap("isola_01_dal_molo_la_corda", 9.5f, isl.RopeFoot, 1.6f);
            Time.timeScale = 2.5f;
            yield return UseRope("isola: sul molo");
            Check("isola: afferrata la corda dal molo", pl.OnRope, "il giocatore non e' sulla corda");
            var worst = new float[1];
            float t0 = Time.time;
            yield return RopeKeys(-1f, () => !pl.OnRope, 90f, worst);
            float down = Time.time - t0;
            Time.timeScale = 1f;
            yield return WaitFor(() => cc.isGrounded, 4f);
            Vector3 foot = isl.RopeFoot;
            p = pl.transform.position;
            float ground = DesertWorld.Height(p.x, p.z);
            Check("isola: scendendo la corda si arriva a terra e la si lascia", !pl.OnRope && cc.enabled && cc.isGrounded && Mathf.Abs(p.y - ground) < 0.7f && Flat(p, foot) < 3f, $"in {down:F0} s, a {p:F1}, il suolo a {ground:F1}, il capo della corda a {foot:F1}");
            Check("isola: lungo tutta la discesa il corpo e' rimasto sulla corda", worst[0] < 0.55f, $"al piu' {worst[0]:F2} m dalla corda");

            // ---------------------------------------------------------------- the rope reaches the ground wherever the island is
            string bad = "";
            int sampled = 0;
            foreach (float s in new[] { 250f, 1500f, 4200f, 9000f })
            {
                isl.JumpTo(s);
                float g = DesertIsland.RopeGround(isl.Position.x + DesertIsland.RopeX, isl.Position.z + DesertIsland.RopeZ);
                float want = DesertIsland.RopeLength(g);
                yield return WaitFor(() => Mathf.Abs(isl.RopeLength - want) < 0.02f, 8f);
                float endY = isl.RopeFoot.y, wantY = DesertIsland.RopeBottom(g);
                sampled++;
                if (Mathf.Abs(endY - wantY) > 0.05f) bad += $" [{s:F0} m: il capo a {endY:F2}, il suolo a {g:F2}]";
            }
            float lakeAt = -1f;
            for (float s = 0f; s < 12000f && lakeAt < 0f; s += 15f)
                if (DesertWorld.LakeAt(DesertIsland.RopeX, DesertIsland.RopeZ - s, out _, out _)) lakeAt = s;
            if (lakeAt >= 0f)
            {
                isl.JumpTo(lakeAt);
                float g = DesertIsland.RopeGround(isl.Position.x + DesertIsland.RopeX, isl.Position.z + DesertIsland.RopeZ), want = DesertIsland.RopeLength(g);
                yield return WaitFor(() => Mathf.Abs(isl.RopeLength - want) < 0.02f, 8f);
                sampled++;
                if (Mathf.Abs(isl.RopeFoot.y - DesertIsland.RopeBottom(g)) > 0.05f) bad += $" [lago a {lakeAt:F0} m: il capo a {isl.RopeFoot.y:F2}]";
                Debug.Log($"[PryingEyes] desertotest isola: sopra un lago a {lakeAt:F0} m di strada la corda finisce a {isl.RopeFoot.y:F2} (la superficie {g:F2})");
            }
            else Debug.Log("[PryingEyes] desertotest isola: nessun lago sulla linea della corda nei primi 12 km (la prova dell'acqua e' saltata)");
            Check("isola: in ogni punto della strada la corda arriva fino a terra (o al pelo dell'acqua)", bad.Length == 0 && sampled >= 4, bad.Length == 0 ? $"{sampled} punti provati" : bad);
            isl.JumpTo(0f);
            yield return WaitFor(() => Mathf.Abs(isl.RopeLength - DesertIsland.RopeLength(DesertIsland.RopeGround(DesertIsland.RopeX, DesertIsland.RopeZ))) < 0.02f, 8f);

            // ---------------------------------------------------------------- the island seen from the ground (photographs: nothing is checked)
            if (shots)
            {
                Vector3 axis = isl.RopeFoot;
                Vector3 middle = isl.WorldOf(new Vector3(DesertIsland.PlateauCentreX, -25f, DesertIsland.PlateauCentreZ));
                yield return GoTo(axis.x + 45f, axis.z - 330f, 4f);
                yield return Snap("isola_02_da_lontano_di_giorno", 9.0f, middle, 1.8f);
                yield return Snap("isola_03_da_lontano_al_tramonto", 17.6f, middle, 1.8f);
                yield return GoTo(axis.x + 10f, axis.z - 110f, 4f);
                yield return Snap("isola_04_da_sotto", 11.0f, isl.WorldOf(new Vector3(18f, -20f, -10f)), 1.8f);
                yield return GoTo(axis.x + 6f, axis.z - 14f, 4f);
                yield return Snap("isola_05_la_corda_verso_l_alto", 11.0f, isl.RopePointAt(70f), 1.5f);
                yield return Snap("isola_06_il_capo_della_corda_di_notte", 22.5f, isl.RopeFoot + Vector3.up * 0.3f, 1.5f);
                DesertSky.I?.SetHour(9.5f, false);          // back to the morning for the rest of the phase
            }

            // ---------------------------------------------------------------- up the rope, from the sand
            foot = isl.RopeFoot;
            yield return GoTo(foot.x + 0.7f, foot.z + 0.9f, 2f);
            Check("isola: il capo della corda e' a un palmo dalla sabbia", Mathf.Abs(isl.RopeFoot.y - (DesertWorld.Height(foot.x, foot.z) + 0.12f)) < 0.3f, $"{isl.RopeFoot.y:F2} sul suolo {DesertWorld.Height(foot.x, foot.z):F2}");
            Time.timeScale = 2.5f;
            yield return UseRope("isola: a terra");
            Check("isola: afferrata la corda da terra", pl.OnRope, "il giocatore non e' sulla corda");
            worst[0] = 0f;
            t0 = Time.time;
            float winch = 0f;
            yield return RopeKeys(1f, () => { if (pl.RopeWinchPlaying) winch = Mathf.Max(winch, pl.RopeWinchPitch); return !pl.OnRope; }, 120f, worst);
            float up = Time.time - t0;
            Time.timeScale = 1f;
            Check("isola: sulla corda si sente il verricello, che sale di tono con la velocita', e tace appena la si lascia", winch > 1.05f && !pl.RopeWinchPlaying, $"tono fino a {winch:F2}, dopo {(pl.RopeWinchPlaying ? "ancora acceso" : "spento")}");
            yield return WaitFor(() => cc.isGrounded, 4f);
            p = pl.transform.position;
            Vector3 landed = isl.LocalOf(p);
            Check("isola: in cima la corda posa sul molo, a terra, sull'isola", !pl.OnRope && cc.enabled && cc.isGrounded && isl.Carries(p) && Mathf.Abs(landed.y - DesertIsland.DeckY) < 0.4f && Flat(landed, new Vector3(DesertIsland.RopeX, 0f, DesertIsland.LandingZ)) < 1.6f, $"in {up:F0} s, sull'isola a {landed:F1}");
            Check("isola: lungo tutta la salita il corpo e' rimasto sulla corda", worst[0] < 0.55f, $"al piu' {worst[0]:F2} m dalla corda");
            Check("isola: in salita e in discesa la corda porta in meno di 20 s", up < 20f && down < 20f, $"salita {up:F0} s, discesa {down:F0} s");
            if (shots) yield return Snap("isola_07_il_molo_e_la_cattedrale", 9.5f, isl.WorldOf(new Vector3(18f, 11f, 22f)), 1.6f);

            // ---------------------------------------------------------------- the bell: the first man
            yield return PutAtBell(isl);
            if (shots)
            {
                // the gallows and the lever from a few steps south of them, then the bell from under it as the player sees it
                Pl.Teleport(OnIsland(16f, DesertIslandBody.HirePosition.z - 6.5f));
                yield return null;
                yield return WaitFor(() => Pl.GetComponent<CharacterController>().isGrounded, 3f);
                yield return Snap("isola_08_la_campana_e_la_leva", 10.0f, isl.WorldOf(new Vector3(18f, 1.8f, DesertIslandBody.HirePosition.z)), 1.5f);
                yield return PutAtBell(isl);
                yield return Snap("isola_08b_la_campana_da_vicino", 10.0f, isl.WorldOf(DesertIslandBody.HirePosition + new Vector3(0f, 2.7f, 0f)), 1.5f);
                // the board stands west of the gallows and faces north, the side one comes from: from a few steps north of it, as a player who walks down from the cathedral sees it
                Pl.Teleport(OnIsland(DesertIslandBody.HirePosition.x + DesertIslandBody.BoardX, DesertIslandBody.HirePosition.z + 4.2f));
                yield return null;
                yield return WaitFor(() => Pl.GetComponent<CharacterController>().isGrounded, 3f);
                yield return Snap("isola_08c_il_cartello_della_campana", 10.0f, isl.WorldOf(DesertIslandBody.HirePosition + new Vector3(DesertIslandBody.BoardX, 1.9f, 0.05f)), 1.5f);
                // and the way it is seen when one comes to the bell: the gallows and the board together
                Pl.Teleport(OnIsland(DesertIslandBody.HirePosition.x + DesertIslandBody.BoardX * 0.5f, DesertIslandBody.HirePosition.z + 7f));
                yield return null;
                yield return WaitFor(() => Pl.GetComponent<CharacterController>().isGrounded, 3f);
                yield return Snap("isola_08d_la_campana_e_il_cartello", 10.0f, isl.WorldOf(DesertIslandBody.HirePosition + new Vector3(DesertIslandBody.BoardX * 0.5f, 1.9f, 0f)), 1.5f);
                yield return PutAtBell(isl);
            }
            gm.score = 100;
            int bank0 = Bank();
            Check("isola: la campana dice cosa costa il primo uomo", bell.Prompt != null && bell.Prompt.Contains("ASSOLDA UN UOMO") && bell.Prompt.Contains(DesertIsland.Cost(0).points + " punti"), bell.Prompt ?? "senza scritta");
            // "non e' chiaro come acquistare gli uomini che portano l'isola" (30 November): the board on the gallows says what the bell is for, what to do and how things stand; the line F shows says what is missing and where it
            // comes from; the line at the top says the same in a sentence
            yield return new WaitForSeconds(0.4f);
            string board0 = isl.HireBoardShown, objective0 = isl.ObjectiveText();
            Check("isola: il cartello sulla forca dice a cosa serve la campana (gli uomini tirano l'isola, da sola non si muove), cosa fare (suonarla) e com'e' ora (nessun uomo, il prossimo costa)",
                board0 != null && board0.Contains("ASSOLDA GLI UOMINI") && board0.Contains("non si muove") && board0.Contains("SUONA LA CAMPANA") && board0.Contains("NESSUN UOMO") && board0.Contains("IL PROSSIMO: " + DesertIsland.Cost(0).points + " punti"), board0 ?? "senza cartello");
            Check("isola: senza punti la campana dice quanti ne mancano e dove si guadagnano", bell.Prompt != null && bell.Prompt.Contains("Ti mancano " + (DesertIsland.Cost(0).points - 100) + " punti") && bell.Prompt.Contains("uccidendo"), bell.Prompt ?? "senza scritta");
            Check("isola: la riga in alto dice cosa fare (la campana, quanto costa il primo uomo) in una riga sola", objective0 != null && objective0.Contains("campana") && objective0.Contains(DesertIsland.Cost(0).points + " punti") && objective0.Length <= 115, $"'{objective0}' ({objective0?.Length} caratteri)");
            yield return UseWithF(bell, "isola: la campana (senza punti)", deckY);
            Check("isola: senza punti non si assolda nessuno e non si paga niente", isl.Men == 0 && gm.score == 100 && Bank() == bank0, $"{isl.Men} uomini, punti {gm.score}, materiali {Bank() - bank0:+0;-0;0}");
            gm.score = 5000;
            Check("isola: senza materiali la campana dice quali mancano e dove si trovano", bell.Prompt != null && bell.Prompt.Contains("Ti mancano") && bell.Prompt.Contains("mercato") && !bell.Prompt.Contains("punti: si guadagnano"), bell.Prompt ?? "senza scritta");
            yield return UseWithF(bell, "isola: la campana (senza materiali)", deckY);
            Check("isola: senza materiali non si assolda nessuno e non si paga niente", isl.Men == 0 && gm.score == 5000 && Bank() == bank0, $"{isl.Men} uomini, punti {gm.score}, materiali {Bank() - bank0:+0;-0;0}");
            var first = DesertIsland.Cost(0);
            Fabbrica.Banca.Deposit(DesertIslandBody.Materials(first));
            int bank1 = Bank();
            yield return UseWithF(bell, "isola: la campana (con tutto)", deckY);
            Check("isola: il primo uomo costa punti E materiali, e viene assoldato", isl.Men == 1 && gm.score == 5000 - first.points && bank1 - Bank() == first.wood + first.iron + first.rare && first.points > 0 && first.wood + first.iron > 0,
                $"{isl.Men} uomini, punti {5000 - gm.score} su {first.points}, materiali {bank1 - Bank()} su {first.wood + first.iron + first.rare}");
            Check("isola: il nuovo assoldato arriva di corsa al suo posto, non compare dal nulla", isl.ManToRun(0) > 20f, $"ancora {isl.ManToRun(0):F1} m da correre");
            float gather = DesertIslandBody.HeaveAt(0.40f), blow = DesertIslandBody.HeaveAt(0.80f);
            Check("isola: sul richiamo la squadra si raccoglie sul primo suono e da' il colpo sul secondo", gather < -0.9f && blow > 0.99f && DesertIslandBody.HeaveAt(0f) == 0f && DesertIslandBody.HeaveAt(1.6f) == 0f, $"a 0,4 s {gather:F2}, a 0,8 s {blow:F2}");

            // ---------------------------------------------------------------- one man: the island goes, and carries what stands on it
            yield return PutAtBell(isl);
            yield return WaitFor(() => isl.Speed > 0.45f, 12f);
            Check("isola: con un uomo parte e va a mezzo metro al secondo", Mathf.Abs(isl.Speed - DesertIsland.TargetSpeed(1)) < 0.06f && isl.Path > 0f, $"velocita' {isl.Speed:F2}, strada {isl.Path:F2} m");
            yield return new WaitForSeconds(0.4f);
            string board1 = isl.HireBoardShown;
            Check("isola: il cartello dice che c'e' un uomo che tira, a che velocita' va l'isola e quanto costa il prossimo", board1 != null && board1.Contains("1 UOMO") && board1.Contains("m/s") && board1.Contains("IL PROSSIMO: " + DesertIsland.Cost(1).points + " punti"), board1 ?? "senza cartello");
            Vector3 mine = isl.LocalOf(pl.transform.position); float pathA = isl.Path, timeA = Time.time; int air = 0;
            while (Time.time - timeA < 4f) { if (!cc.isGrounded) air++; yield return null; }
            float rate = (isl.Path - pathA) / (Time.time - timeA);
            Check("isola: chi sta fermo sull'isola ci resta (la porta con se', senza staccarsi dal suolo)", IslandDrift(mine, pl) < 0.2f && air <= 2, $"scarto {IslandDrift(mine, pl):F2} m, {air} fotogrammi in aria");
            Check("isola: va davvero alla velocita' dichiarata (strada fatta / tempo)", Mathf.Abs(rate - DesertIsland.TargetSpeed(1)) < 0.06f, $"{rate:F2} m/s contro {DesertIsland.TargetSpeed(1):F2}");
            Check("isola: partendo si sente la roccia (un gemito, poi il rombo)", isl.Groans >= 1 && isl.RumblePlaying && isl.RumbleBlend > 0.15f, $"gemiti {isl.Groans}, rombo {(isl.RumblePlaying ? "acceso" : "spento")} a {isl.RumbleBlend:F2}");
            yield return WaitFor(() => isl.ManToRun(0) <= 0f, 10f);
            Check("isola: arrivato al suo posto, il nuovo uomo si mette alla corda", isl.ManToRun(0) <= 0f, $"ancora {isl.ManToRun(0):F1} m da correre");
            Vector3 firstMan = isl.ManPosition(0);
            Check("isola: l'uomo c'e', davanti all'isola e a terra, lontano (una figura, non un corpo)", isl.Haulers == 1 && Mathf.Abs(firstMan.y - ManStandsAt(firstMan.x, firstMan.z)) < 0.3f && firstMan.z < isl.Position.z - 100f && !isl.ManHasBody(0), $"{isl.Haulers} uomini, il primo a {firstMan:F1}");

            // ---------------------------------------------------------------- more men: each costs more, and the island is faster
            bad = "";
            Time.timeScale = 2.5f;
            for (int k = 1; k < 4; k++)
            {
                string what = HireAndCheck(isl, out bool paid);
                if (!paid) bad += " [" + what + "]";
            }
            Check("isola: ogni uomo in piu' costa i suoi punti e i suoi materiali (sempre di piu'), e viene assoldato", isl.Men == 4 && bad.Length == 0 && DesertIsland.Cost(3).points > DesertIsland.Cost(0).points && DesertIsland.Cost(3).wood > DesertIsland.Cost(0).wood, bad.Length == 0 ? $"{isl.Men} uomini" : bad);
            yield return WaitFor(() => isl.Speed > DesertIsland.TargetSpeed(4) - 0.05f, 30f);
            Time.timeScale = 1f;
            Check("isola: con quattro uomini va a due metri al secondo", Mathf.Abs(isl.Speed - 2f) < 0.06f, $"{isl.Speed:F2} m/s");
            mine = isl.LocalOf(pl.transform.position); air = 0; timeA = Time.time;
            while (Time.time - timeA < 3f) { if (!cc.isGrounded) air++; yield return null; }
            Check("isola: a due metri al secondo chi sta fermo sull'isola ci resta", IslandDrift(mine, pl) < 0.25f && air <= 2, $"scarto {IslandDrift(mine, pl):F2} m, {air} fotogrammi in aria");
            // the rope of a man seen from the sand beside him: thin there (it had one width, taken at its middle, and near the man it was a beam)
            Vector3 near0 = isl.ManPosition(0);
            yield return GoTo(near0.x + 2.5f, near0.z + 2f, 1f);
            yield return null;
            float widest = WidestRopeNear(isl.ManRope(0), pl.cam, 12f);
            Check("isola: vicino a un uomo la sua corda e' una corda (sottile), non una trave", widest > 0f && widest < 0.14f, $"larga fino a {widest * 100f:F0} cm entro 12 m dall'occhio");
            var hauler = isl.ManBody(0); var line0 = isl.ManRope(0);
            float rightOff = hauler == null ? 99f : Vector3.Distance(line0.GetPosition(line0.positionCount - 3), hauler.RightHand.position);
            float leftOff = hauler == null ? 99f : Vector3.Distance(line0.GetPosition(line0.positionCount - 2), hauler.LeftHand.position);
            Check("isola: da vicino l'uomo tira davvero: la corda gli passa sulla spalla e nelle due mani", hauler != null && hauler.Hauling && rightOff < 0.15f && leftOff < 0.15f,
                hauler == null ? "nessun corpo" : $"mano destra a {rightOff * 100f:F0} cm dalla corda, sinistra a {leftOff * 100f:F0} cm");
            Check("isola: da vicino e' uno dei tre uomini dell'isola, non uno dei sopravvissuti", hauler != null && hauler.name.EndsWith(SurvivorBody.HaulerIds[isl.ManLook(0)]), hauler == null ? "nessun corpo" : hauler.name);
            int steps0 = isl.ManSteps;
            yield return new WaitForSeconds(1.5f);
            Check("isola: accanto agli uomini si sentono i loro passi sulla sabbia (non tutti insieme)", isl.ManSteps > steps0 && isl.ManSteps - steps0 <= 16, $"{isl.ManSteps - steps0} passi in 1,5 s");
            var daylight = RenderSettings.sun; uint reached = daylight == null ? 0u : (uint)daylight.GetUniversalAdditionalLightData().renderingLayers;
            Check("isola: il sole del deserto illumina il mondo e anche i corpi e l'arma in mano (restavano neri in pieno giorno)", (reached & 1u) != 0u && (reached & Weapon.ViewLayer) != 0u && (reached & SurvivorLight.BodyMask(3)) != 0u, $"strati di luce del sole {reached}");
            yield return PutAtBell(isl);
            yield return WaitFor(() => isl.Speed > DesertIsland.TargetSpeed(4) - 0.05f, 5f);
            int creaks0 = isl.Creaks, calls0 = isl.Calls;
            yield return new WaitForSeconds(6f);
            Check("isola: in marcia le funi scricchiolano alle bitte e gli uomini lanciano il richiamo", isl.Creaks > creaks0 && isl.Calls > calls0 && isl.RumbleBlend > 0.5f, $"in 6 s: {isl.Creaks - creaks0} scricchiolii, {isl.Calls - calls0} richiami, rombo {isl.RumbleBlend:F2}");
            if (shots)
            {
                Vector3 man0 = isl.ManPosition(0);
                yield return GoTo(man0.x + 9f, man0.z + 16f, 3f);
                Gm.hud?.SetPrompt("");
                yield return Snap("isola_09_gli_uomini_alla_corda", 10.0f, isl.ManPosition(0) + Vector3.up * 2.5f, 1.5f);
                yield return Snap("isola_10_le_corde_dal_basso", 10.0f, isl.WorldOf(new Vector3(24f, 1f, DesertIsland.PlateauZ0 + 2f)), 1.5f);
                yield return PutAtBell(isl);
            }
            // a walk on the deck while it goes: the island's step is added to the player's own
            mine = isl.LocalOf(pl.transform.position);
            pl.parkourTestDirection = Vector3.back;          // the test's own keys: forward in the world, whatever the player looks at
            yield return new WaitForSeconds(2f);
            pl.parkourTestDirection = null;
            float walked = Flat(mine, isl.LocalOf(pl.transform.position));
            Check("isola: sull'isola in moto si cammina come sempre (il suo passo si somma al proprio)", walked > 3f && walked < 16f, $"{walked:F1} m in 2 s");

            // ---------------------------------------------------------------- the lever
            yield return PutAtBell(isl);
            Check("isola: la leva dice cosa fa", lever.Prompt != null && lever.Prompt.Contains("FERMA"), lever.Prompt ?? "senza scritta");
            yield return UseWithF(lever, "isola: la leva (ferma)", deckY);
            Check("isola: tirata la leva gli uomini si fermano", isl.Halted && isl.Men == 4, $"ferma {isl.Halted}");
            Time.timeScale = 2.5f;
            yield return WaitFor(() => isl.Speed < 0.001f, 30f);
            Time.timeScale = 1f;
            float stoppedAt = isl.Path;
            yield return new WaitForSeconds(1.5f);
            Check("isola: l'isola rallenta piano e si ferma, e resta ferma", isl.Speed == 0f && Mathf.Abs(isl.Path - stoppedAt) < 0.001f && lever.Prompt != null && lever.Prompt.Contains("LASCIA"), $"velocita' {isl.Speed:F2}, strada {isl.Path:F1} m");
            int quietCalls = isl.Calls;
            yield return new WaitForSeconds(4.5f);
            Check("isola: ferma l'isola, il rombo si spegne e gli uomini non chiamano piu'", isl.RumbleBlend < 0.01f && isl.Calls == quietCalls, $"rombo {isl.RumbleBlend:F2}, richiami in 4,5 s: {isl.Calls - quietCalls}");
            // braked: the men let the rope slack, some sit down, they wipe their brows and drink
            float least = 1f;
            for (int k = 0; k < isl.Haulers; k++) least = Mathf.Min(least, isl.ManEase(k));
            Check("isola: ferma l'isola, tutti gli uomini allentano la corda", least > 0.9f, $"il meno rilassato a {least:F2}");
            // a slack rope comes down to the sand in a curve (with its points too far apart it looked, from far off, like bent wire)
            float sharpest = 0f; int onSand = 0;
            for (int k = 0; k < isl.Haulers; k++)
            {
                var slack = isl.ManRope(k);
                int last = slack.positionCount - 5;          // the last point of the rope as it hangs, behind the man; after it his shoulder, his two hands, the loose end
                Vector3 end = slack.GetPosition(last);
                bool lies = false;
                for (int j = 2; j < last; j++)
                {
                    Vector3 a = slack.GetPosition(j - 1), b = slack.GetPosition(j), c = slack.GetPosition(j + 1);
                    float d = Flat(b, end);
                    if (d > 3f && d < 12f && Mathf.Abs(b.y - ManStandsAt(b.x, b.z)) < 0.3f) lies = true;
                    if (d > 34f && d < 100f) sharpest = Mathf.Max(sharpest, Vector3.Angle(b - a, c - b));
                }
                if (lies) onSand++;
            }
            Check("isola: la corda allentata posa sulla sabbia e risale in una curva, senza spigoli", onSand == isl.Haulers && sharpest < 20f, $"{onSand} corde su {isl.Haulers} sulla sabbia, la svolta piu' brusca {sharpest:F0} gradi");
            bool busy = false; float sat = 0f, since = Time.time;
            Time.timeScale = 2.5f;
            while (Time.time - since < 22f && !(busy && sat > 0.95f))
            {
                for (int k = 0; k < isl.Haulers; k++) { var doing = isl.ManGesture(k); busy |= doing == HaulGesture.Wipe || doing == HaulGesture.Drink; sat = Mathf.Max(sat, isl.ManSit(k)); }
                yield return null;
            }
            Time.timeScale = 1f;
            Check("isola: a isola ferma qualcuno si siede sulla sabbia, e qualcuno si asciuga la fronte o beve", busy && sat > 0.95f, $"gesti {busy}, seduto fino a {sat:F2}");
            int standing = 0, seated = 0;
            for (int k = 0; k < isl.Haulers; k++) if (isl.ManSit(k) < 0.05f) standing = k; else if (isl.ManSit(k) > 0.95f) seated = k;
            int waves = isl.ManWaves;
            Vector3 resting = isl.ManPosition(standing);
            yield return GoTo(resting.x + 3f, resting.z - 4f, 1f);
            yield return WaitFor(() => isl.ManWaves > waves, 8f);
            Check("isola: chi si avvicina a un uomo fermo e in piedi viene salutato", isl.ManWaves > waves, $"saluti {isl.ManWaves - waves}");
            if (shots)
            {
                Gm.hud?.SetPrompt("");          // the test's last F left its line up: nothing here ticks it away
                yield return Snap("isola_09b_uomo_a_riposo", 10.0f, isl.ManPosition(standing) + Vector3.up * 1.1f, 0.8f);
                Vector3 satAt = isl.ManPosition(seated);
                yield return GoTo(satAt.x - 3.2f, satAt.z - 3.2f, 1f);
                yield return Snap("isola_09c_uomo_seduto", 10.0f, isl.ManPosition(seated) + Vector3.up * 0.6f, 1.2f);
            }
            yield return PutAtBell(isl);
            yield return UseWithF(lever, "isola: la leva (lascia andare)", deckY);
            yield return new WaitForSeconds(3f);
            Check("isola: lasciata andare la leva l'isola riparte", !isl.Halted && isl.Speed > 0.3f, $"ferma {isl.Halted}, velocita' {isl.Speed:F2}");
            float most = 0f;
            for (int k = 0; k < isl.Haulers; k++) most = Mathf.Max(most, Mathf.Max(isl.ManEase(k), isl.ManSit(k)));
            Check("isola: lasciata andare la leva si rialzano e riprendono la corda", most < 0.1f, $"il piu' indietro a {most:F2}");

            // ---------------------------------------------------------------- a work built while it goes: it waits for the cathedral
            Fabbrica.Banca.Deposit(Bundle.Of((Risorse.Legno, 40), (Risorse.Acciaio, 20)));
            var vaults = FindOne<CantiereOpera>(s => s.opera == "volte");
            Check("isola: il cantiere delle volte c'e' anche con la cattedrale in volo", vaults != null && vaults.Prompt != null && vaults.Prompt.StartsWith("COSTRUISCI"), vaults == null ? "nessun cantiere" : vaults.Prompt ?? "senza scritta");
            if (vaults != null)
            {
                float frozen = -1f, drift = 0f; bool moved = false;
                yield return BuildWithF(vaults, "isola: il cantiere delle volte, con l'isola in moto", deckY);
                Vector3 before = isl.LocalOf(pl.transform.position);
                float tw = Time.time;
                while (Time.time - tw < 60f)
                {
                    if (fd.transitioning) { if (frozen < 0f) frozen = isl.Path; else if (Mathf.Abs(isl.Path - frozen) > 0.001f) moved = true; }
                    else if (frozen >= 0f) break;
                    yield return null;
                }
                yield return WaitHub();
                p = pl.transform.position;
                drift = Flat(before, isl.LocalOf(p));
                Check("isola: mentre la cattedrale si rifa' l'isola aspetta, e dopo e' di nuovo in moto", frozen >= 0f && !moved && isl.Hub == fd.cur, $"ferma durante il lavoro: {(frozen >= 0f ? (!moved).ToString() : "il lavoro non e' partito")}");
                Check("isola: dopo la ricostruzione chi sta sull'isola e' ancora li' (non e' caduto)", isl.Carries(p) && p.y > isl.Position.y - 1f && drift < 3f, $"{isl.LocalOf(p):F1}, scarto {drift:F1} m");
                yield return WaitFor(() => cc.isGrounded && isl.Speed > 0.3f, 12f);
            }

            // ---------------------------------------------------------------- all the men: the most that the island goes
            bad = "";
            Time.timeScale = 2.5f;
            while (isl.Men < DesertIslandBody.Max)
            {
                string what = HireAndCheck(isl, out bool paid);
                if (!paid) bad += " [" + what + "]";
            }
            int pointsBefore = 777; gm.score = pointsBefore; int bankFull = Bank();
            var refused = isl.TryHire(out _);
            Check("isola: i dodici uomini ci sono e il tredicesimo non si assolda (e non si paga)", isl.Men == DesertIslandBody.Max && bad.Length == 0 && refused == DesertIslandBody.HireResult.Full && gm.score == pointsBefore && Bank() == bankFull && isl.Haulers == DesertIslandBody.Max, bad.Length == 0 ? $"{isl.Men} uomini, {refused}" : bad);
            yield return WaitFor(() => isl.Speed > DesertIsland.TargetSpeed(DesertIslandBody.Max) - 0.05f, 60f);
            Time.timeScale = 1f;
            Check("isola: con dodici uomini va a 4,4 m/s: piu' piano di una corsa a piedi", Mathf.Abs(isl.Speed - 4.4f) < 0.06f, $"{isl.Speed:F2} m/s");
            bad = "";
            for (int k = 0; k < DesertIslandBody.Max; k++)
            {
                Vector3 man = isl.ManPosition(k);
                if (man.z > isl.Position.z + DesertIsland.PlateauZ0 - 100f || Mathf.Abs(man.y - ManStandsAt(man.x, man.z)) > 0.3f) bad += $" [uomo {k + 1} a {man:F0}]";
            }
            Check("isola: tutti gli uomini camminano a terra davanti all'isola, ognuno sulla sua linea", bad.Length == 0, bad);
            var looks = new HashSet<int>();
            for (int k = 0; k < DesertIslandBody.Max; k++) looks.Add(isl.ManLook(k));
            Check("isola: i dodici sono tre persone diverse, non uno solo copiato", looks.Count == SurvivorBody.HaulerIds.Length, $"{looks.Count} aspetti");
            var sun = DesertSky.I;
            if (sun != null)
            {
                float hourWas = DesertMode.Clock.hour; bool frozenWas = sun.Frozen;
                sun.SetHour(23f, true);
                yield return new WaitForSeconds(0.5f);
                Check("isola: di notte ogni uomo porta la sua lanterna accesa", isl.ManLanternsLit == isl.Haulers, $"{isl.ManLanternsLit} lanterne per {isl.Haulers} uomini");
                if (shots)
                {
                    Vector3 lead = isl.ManPosition(0);
                    yield return GoTo(lead.x + 11f, lead.z - 13f, 2f);
                    Gm.hud?.SetPrompt("");
                    yield return Snap("isola_11b_uomini_di_notte", 22.8f, isl.ManPosition(4) + Vector3.up * 1.2f, 1.5f);
                    yield return PutAtBell(isl);
                }
                sun.SetHour(11f, true);
                yield return new WaitForSeconds(0.5f);
                Check("isola: di giorno le lanterne sono riposte", isl.ManLanternsLit == 0, $"{isl.ManLanternsLit} lanterne accese");
                sun.SetHour(hourWas, frozenWas);
            }
            mine = isl.LocalOf(pl.transform.position); air = 0; timeA = Time.time;
            while (Time.time - timeA < 3f) { if (!cc.isGrounded) air++; yield return null; }
            Check("isola: a 4,4 m/s chi sta fermo sull'isola ci resta", IslandDrift(mine, pl) < 0.3f && air <= 2, $"scarto {IslandDrift(mine, pl):F2} m, {air} fotogrammi in aria");

            if (shots)
            {
                yield return GoTo(isl.Position.x + 18f, isl.Position.z - 260f, 4f);
                Gm.hud?.SetPrompt("");
                yield return Snap("isola_11_dodici_uomini", 10.0f, isl.WorldOf(new Vector3(18f, 0f, DesertIsland.PlateauZ0)), 1.5f);
            }
            // ---------------------------------------------------------------- the rope while the island goes: down a little, and let go with a hop
            yield return PutAtRopeTop(isl);
            yield return UseRope("isola: sul molo, in moto");
            worst[0] = 0f;
            Time.timeScale = 2f;
            float depth0 = pl.RopeDepth;
            yield return RopeKeys(-1f, () => !pl.OnRope || pl.RopeDepth > depth0 + 45f, 20f, worst);
            Time.timeScale = 1f;
            Check("isola: a 4,4 m/s la corda regge: il corpo segue l'isola e la corda si lascia seguire", pl.OnRope && pl.RopeDepth > depth0 + 40f && worst[0] < 0.55f, $"sulla corda {pl.OnRope}, scesi {pl.RopeDepth - depth0:F0} m, al piu' {worst[0]:F2} m dalla corda");
            pl.parkourTestJump = true;
            yield return new WaitForSeconds(0.25f);
            Check("isola: Spazio lascia la corda", !pl.OnRope && !cc.isGrounded, $"sulla corda {pl.OnRope}");
            pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.LandingZ));
            yield return null;
            yield return WaitFor(() => cc.isGrounded, 3f);
            Check("isola: dopo il salto si e' di nuovo sul molo", isl.Carries(pl.transform.position) && cc.isGrounded, pl.transform.position.ToString("F1"));
            // the home arrow: from the sand it points to the foot of the rope
            Vector3 low = isl.RopeFoot + new Vector3(60f, 0f, 20f);
            DesertHome.Bearing(new Vector3(low.x, DesertWorld.Height(low.x, low.z), low.z), Vector3.forward, out float toRope, out _);
            Check("isola: a terra la freccia di casa indica il piede della corda", Mathf.Abs(toRope - Mathf.Sqrt(60f * 60f + 20f * 20f)) < 6f && DesertHome.Name.Contains("corda"), $"{toRope:F0} m, '{DesertHome.Name}'");
            // from the sand, a way off: the card of the island is fainter, and it is where the island is now (it has gone a long way from where the cathedral stood)
            isl.SetHalted(true);
            yield return WaitFor(() => isl.Speed <= 0f, 30f);
            yield return GoTo(isl.RopeFoot.x + 70f, isl.RopeFoot.z - 40f);
            yield return IslandOnPaper("dalla sabbia, dopo il viaggio", false);
            isl.SetHalted(false);
            Debug.Log($"[PryingEyes] desertotest isola: strada fatta {isl.Path:F0} m, {isl.Men} uomini, {isl.StatusText()}");
        }

        /// <summary>The island's sounds are made by code: here they are made, measured (what an ear would notice at once and a number sees) and written as WAV files, to be heard outside the game.</summary>
        void IslandSounds()
        {
            var sounds = new (string name, float[] s, bool loop)[]
            {
                ("rombo", SoundGen.IslandRumble(), true), ("roccia", SoundGen.RockGroan(810), false), ("fune", SoundGen.RopeStrain(820), false),
                ("richiamo", SoundGen.HaulCall(830, 3), false), ("voce", SoundGen.HaulCall(840, 1), false), ("verricello", SoundGen.RopeWinch(), true),
            };
            string dir = PryingEyes.Testing.TestRun.OutDir("isola_suoni"), bad = "";
            foreach (var (name, s, loop) in sounds)
            {
                WriteWav(System.IO.Path.Combine(dir, name + ".wav"), s);
                float peak = 0f;
                double sum = 0;
                bool broken = false;
                foreach (var v in s) { broken |= float.IsNaN(v) || float.IsInfinity(v); peak = Mathf.Max(peak, Mathf.Abs(v)); sum += v; }
                float dc = (float)(sum / s.Length);
                if (broken || s.Length < SoundGen.Rate / 3 || peak > 0.95f || peak < 0.3f || Mathf.Abs(dc) > 0.01f) bad += $" [{name}: {s.Length} campioni, picco {peak:F2}, continua {dc:F3}{(broken ? ", numeri rotti" : "")}]";
                if (!loop) continue;
                var steps = new float[s.Length - 1];
                for (int i = 0; i < steps.Length; i++) steps[i] = Mathf.Abs(s[i + 1] - s[i]);
                System.Array.Sort(steps);
                float typical = steps[(int)(steps.Length * 0.995f)], seam = Mathf.Abs(s[0] - s[s.Length - 1]);
                if (seam > typical * 1.5f) bad += $" [{name}: giuntura {seam:F4}, passo tipico {typical:F4}]";
            }
            Check("isola: i suoni a codice hanno i campioni, non saturano e i due loop si chiudono senza scatti", bad.Length == 0, bad.Length == 0 ? dir : bad);
            float low = EnergyAbove(sounds[0].s, 80f);
            Check("isola: il rombo della roccia si sente anche da un altoparlante piccolo (oltre il 25 % dell'energia sopra gli 80 Hz)", low > 0.25f, $"sopra 80 Hz {low * 100f:F0} %");
        }

        /// <summary>The paper maps with the island, both the minimap and the Map page: the card of the island is where the island is (solid for one who is on it, fainter from the sand), the sand
        /// where the cathedral stood has nothing of it, and home is the island, or the foot of its rope.</summary>
        IEnumerator IslandOnPaper(string when, bool aboard)
        {
            var isl = Isl; var pl = Pl; var hud = Gm.hud;
            Fd.DebugShowMap(false, true);
            yield return WaitFor(() => hud.DesertMapShown && hud.DesertMapWanted > 0 && hud.DesertMapReady >= hud.DesertMapWanted, 40f);
            yield return null;
            Vector3 p = pl.transform.position;
            Vector3 mid = isl.WorldOf(new Vector3((DesertMapGen.CardX0 + DesertMapGen.CardX1) * 0.5f, 0f, (DesertMapGen.CardZ0 + DesertMapGen.CardZ1) * 0.5f));
            var want = new Vector2((mid.x - p.x) * HUD.DesertMapPixelsPerMetre, (mid.z - p.z) * HUD.DesertMapPixelsPerMetre);
            float alpha = hud.DesertMapIslandAlpha;
            Check($"isola ({when}): la minimappa mostra la sagoma dell'isola dov'e' l'isola, {(aboard ? "piena" : "velata")}", hud.DesertMapIslandShown && (hud.DesertMapIslandAt - want).magnitude < 2f && (aboard ? alpha > 0.99f : alpha > 0.5f && alpha < 0.85f),
                $"mostrata {hud.DesertMapIslandShown} a {hud.DesertMapIslandAt:F1} (attesa {want:F1}), opacita' {alpha:F2}");
            var foot = isl.RopeFoot;
            var wantRope = new Vector2((foot.x - p.x) * HUD.DesertMapPixelsPerMetre, (foot.z - p.z) * HUD.DesertMapPixelsPerMetre);
            Check($"isola ({when}): la minimappa {(aboard ? "non segna il piede della corda a chi e' gia' sull'isola" : "segna il piede della corda, la strada per risalire")}",
                aboard ? !hud.DesertMapRopeShown : hud.DesertMapRopeShown && (hud.DesertMapRopeAt - wantRope).magnitude < 2f, $"segnata {hud.DesertMapRopeShown} a {hud.DesertMapRopeAt:F1} (attesa {wantRope:F1})");
            if (aboard)
            {
                // where the cathedral stood (it is under the island at the start) the paper is plain sand
                bool read = hud.DesertMapPaper.TryGetPixel(18f, 30f, out var c);
                Check($"isola ({when}): sulla carta la cattedrale non e' disegnata sulla sabbia", read && !(Mathf.Abs(c.r - 214) <= 6 && Mathf.Abs(c.g - 207) <= 6 && Mathf.Abs(c.b - 189) <= 6), read ? c.ToString() : "quadrato non pronto");
            }
            Check($"isola ({when}): si apre la mappa del menu", hud.OpenHub(0));
            yield return new WaitForSeconds(1.2f);
            var page = (HUD.HubMapPage)hud.HubPages[0];
            string all = "";
            foreach (var t in page.root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) all += t.text + "\n";
            Check($"isola ({when}): la pagina Mappa ha la sagoma e dice {(aboard ? "che si e' sull'isola, senza il rombo di casa" : "dov'e' la corda")}",
                page.IslandShown && !all.Contains("Cattedrale:") && (aboard ? all.Contains("Isola: ci sei sopra") && !page.HomeDiamondShown : all.Contains("Corda dell'isola:") && page.HomeDiamondShown),
                $"sagoma {page.IslandShown}, rombo {page.HomeDiamondShown}: {all.Replace('\n', ' ').Substring(0, Mathf.Min(200, all.Length))}");
            hud.CloseHub();
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>The player on the jetty, facing the rope, a step from its line.</summary>
        IEnumerator PutAtRopeTop(DesertIslandBody isl)
        {
            Pl.Teleport(OnIsland(DesertIsland.RopeX, DesertIsland.JettyEndZ + 1.0f));
            yield return null;
            yield return WaitFor(() => Pl.GetComponent<CharacterController>().isGrounded, 3f);
        }

        /// <summary>The player on the forecourt, by the bell.</summary>
        /// <summary>How wide a line is drawn within 'reach' metres of the eye (m): its mesh is made for this camera, and twice the distance of every vertex from the line is a width. Zero if nothing of it is near.</summary>
        static float WidestRopeNear(LineRenderer line, Transform eye, float reach)
        {
            if (line == null || eye == null) return 0f;
            var mesh = new Mesh();
            line.BakeMesh(mesh, eye.GetComponent<Camera>(), false);
            var pts = new Vector3[line.positionCount];
            line.GetPositions(pts);
            float widest = 0f;
            foreach (var v in mesh.vertices)
            {
                if (Vector3.Distance(v, eye.position) > reach) continue;
                float d = float.MaxValue;
                for (int i = 1; i < pts.Length; i++)
                {
                    Vector3 a = pts[i - 1], ab = pts[i] - a;
                    float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(v - a, ab) / ab.sqrMagnitude) : 0f;
                    d = Mathf.Min(d, Vector3.Distance(v, a + ab * t));
                }
                widest = Mathf.Max(widest, d * 2f);
            }
            Object.Destroy(mesh);
            return widest;
        }

        IEnumerator PutAtBell(DesertIslandBody isl)
        {
            Pl.Teleport(OnIsland(DesertIslandBody.HirePosition.x, DesertIslandBody.HirePosition.z - 1.6f));
            yield return null;
            yield return WaitFor(() => Pl.GetComponent<CharacterController>().isGrounded, 3f);
        }
    }
}
#endif
