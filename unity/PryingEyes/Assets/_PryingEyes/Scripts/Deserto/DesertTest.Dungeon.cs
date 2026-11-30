#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>-desertonly dungeon: il dungeon vicino alla scalinata, dal cancello alla morte e all'uscita. Il cancello c'e' (nella sala piu' grande del suo edificio) e avverte prima di far
    /// entrare; si entra e il deserto e' messo da parte (niente sabbia, cielo, regista) mentre si gioca il gioco standard: i tre livelli del ramo, senza la scala per risalire; si
    /// supera ogni livello con l'uscita aperta come fanno le altre prove (le ondate e il boss sono del gioco standard, provati altrove); il boss del terzo livello lascia il suo trofeo; il
    /// portone porta fuori, davanti al cancello, che ora e' aperto e vuoto, e il mondo e' quello di prima. Poi si rientra (la prova toglie il dungeon da quelli vinti) e si muore dentro:
    /// si torna sulla scalinata della cattedrale, col deserto rifatto, e il dungeon resta da fare.</summary>
    public sealed partial class DesertTest
    {
        static DungeonGate GateOf(Site s)
        {
            foreach (var g in FindObjectsByType<DungeonGate>(FindObjectsSortMode.None)) if (g != null && g.site == s) return g;
            return null;
        }

        /// <summary>Con -desertshots: il cancello da tre metri e da sei, dalla sala (chiuso; e, a dungeon vinto, aperto e vuoto).</summary>
        IEnumerator GatePhotos(DungeonGate g, string state)
        {
            if (!shots || g == null) yield break;
            var pl = Pl;
            Vector3 look = g.Point;
            var fwd = g.transform.forward; fwd.y = 0f;
            fwd.Normalize();
            foreach (float dist in new[] { 3.2f, 6.5f })
            {
                pl.Teleport(new Vector3(look.x, g.outPos.y, look.z) + fwd * dist);
                yield return null;
                PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
                Face(look);
                yield return new WaitForSeconds(1.2f);
                Face(look);
                yield return null;
                Shot($"dungeon_cancello_{state}_{(int)dist}m");
                yield return null; yield return null;
            }
        }

        IEnumerator DungeonPhase()
        {
            var fd = Fd; var gm = Gm; var pl = Pl;
            var s = DesertWorld.FirstDungeon();
            Check("c'e' un dungeon in vista della scalinata", s != null && s.IsDungeon && s.plan != null, s == null ? "manca" : s.ToString());
            if (s == null || s.plan == null) yield break;
            int branch = DesertMode.DungeonBranch(s);
            Check("il dungeon vicino alla scalinata e' del primo ramo (l'Ossario)", branch == 0, "ramo " + branch);
            long key = DesertMode.DungeonKey(s);
            DesertMode.DungeonsWon.Remove(key);
            int seed0 = DesertMode.Seed, taken0 = DesertMode.Taken.Count;
            float clock0 = DesertMode.Clock.day * 24f + DesertMode.Clock.hour;

            // ---- il cancello
            yield return GoTo(s.CentreX, s.fz0 - 10f);
            yield return WaitFor(() => GateOf(s) != null, 150f);
            var gate = GateOf(s);
            Check("nell'edificio del dungeon c'e' il cancello", gate != null, gate == null ? "non c'e' dopo 150 s" : "");
            if (gate == null) yield break;
            Vector3 outPos = gate.outPos;
            Room inRoom = null;
            foreach (var r in s.plan.rooms)
            {
                Vector3 g = gate.transform.position;
                if (g.x >= r.x0 * 0.1f - 0.6f && g.x <= r.x1 * 0.1f + 0.6f && g.z >= r.z0 * 0.1f - 0.6f && g.z <= r.z1 * 0.1f + 0.6f) { inRoom = r; break; }
            }
            Check("il cancello sta in una sala dell'edificio, larga abbastanza", inRoom != null && inRoom.wallH >= 2.8f, inRoom == null ? gate.transform.position.ToString("F1") : $"sala {inRoom.id} {inRoom.kind}, muri {inRoom.wallH:F1} m");
            Check("il cancello avverte di cosa e' (il ramo e il boss)", gate.Prompt != null && gate.Prompt.StartsWith("IL CANCELLO DEL DUNGEON") && gate.Prompt.Contains(Rami.Tutti[branch].bossTitolo), gate.Prompt ?? "senza scritta");
            int bank0 = Bank(), score0 = gm.score;
            yield return GatePhotos(gate, "chiuso");
            yield return UseWithF(gate, "il cancello (la prima volta)", gate.outPos.y);
            Check("la prima volta il cancello avverte e non fa entrare", !fd.InDungeon && gate.Prompt != null && gate.Prompt.StartsWith("PREMI ANCORA"), gate.Prompt ?? "senza scritta");
            yield return UseWithF(gate, "il cancello (la seconda volta)", gate.outPos.y);
            yield return WaitFor(() => fd.InDungeon && !fd.transitioning && fd.cur != null && !fd.InHub && fd.cur.exit != null, 120f);

            // ---- dentro: il gioco standard, senza il deserto
            int first = Rami.Piano(branch, 1);
            Check("si e' nel dungeon, al primo livello del ramo", fd.InDungeon && fd.DungeonSite == s && fd.floor == first && !fd.InHub, $"piano {fd.floor}, atteso {first}");
            Check("il deserto e' messo da parte: ne' sabbia, ne' cielo, ne' regista, ne' navmesh a tasselli", DesertMode.Suspended && !DesertMode.Active && DesertMode.Alive && fd.Desert == null && DesertTerrain.I == null && DesertSky.I == null && DesertDirector.I == null && DesertNav.BuiltTiles == 0,
                $"sospeso {DesertMode.Suspended}, attivo {DesertMode.Active}, regista {fd.Desert != null}, sabbia {DesertTerrain.I != null}, cielo {DesertSky.I != null}, tasselli {DesertNav.BuiltTiles}");
            Check("il livello e' quello dei piani: pianta a stanze, ascensore d'arrivo e portone d'uscita, ondate", fd.cur != null && fd.cur.plan != null && !fd.cur.plan.hub && fd.cur.arrival != null && fd.cur.exit != null && RoundDirector.I != null, fd.cur == null ? "nessun piano" : fd.cur.plan.name);
            Check("la pianta e' quella di un piano del gioco standard (otto stanze o piu')", fd.cur != null && fd.cur.plan.rooms.Count >= 8, fd.cur == null ? "" : fd.cur.plan.rooms.Count + " stanze");
            Check("si porta dentro quello che si aveva: i punti", gm.score == score0, $"{score0} -> {gm.score}");
            Check("non c'e' la scala per risalire e non si risale", FindObjectsByType<ScalaRisalita>(FindObjectsSortMode.None).Length == 0 && !fd.CanReturnNow);
            fd.ReturnToCathedral();
            fd.UseReturnBell();
            yield return new WaitForSeconds(0.4f);
            Check("risalire non serve: si e' ancora li'", fd.InDungeon && !fd.InHub && !fd.transitioning && fd.floor == first, $"piano {fd.floor}");
            Check("il portone d'uscita e' chiuso finche' le ondate non sono superate", fd.cur.exit != null && !fd.cur.exit.unlocked && !fd.ExitOpen);

            // ---- i tre livelli
            for (int lv = 1; lv <= 3; lv++)
            {
                int fl = Rami.Piano(branch, lv);
                yield return WaitFor(() => fd.InDungeon && fd.floor == fl && !fd.transitioning && fd.cur != null && fd.cur.exit != null, 90f);
                Check($"livello {lv}: e' il piano {fl} e il dungeon e' ancora chiuso alle spalle", fd.InDungeon && fd.floor == fl && !fd.CanReturnNow, $"piano {fd.floor}");
                if (!(fd.InDungeon && fd.floor == fl)) yield break;
                int bank1 = Bank();
                fd.DebugOpenExit();
                yield return null;
                Check($"livello {lv}: aperta l'uscita", fd.ExitOpen);
                if (lv < 3) { fd.cur.exit.onEnter?.Invoke(); continue; }
                Check("il boss e' caduto: il trofeo del ramo e' nel magazzino", Bank() > bank1, $"{bank1} -> {Bank()}");
                fd.cur.exit.onEnter?.Invoke();
            }

            // ---- fuori: il deserto di prima
            yield return WaitFor(() => !fd.InDungeon && DesertMode.Active && fd.InHub && !fd.transitioning && fd.Desert != null && fd.cur != null, 150f);
            Check("si e' usciti: il deserto e' tornato, con la sabbia, il cielo e il regista", DesertMode.Active && !DesertMode.Suspended && fd.InHub && fd.Desert != null && DesertTerrain.I != null && DesertSky.I != null && !fd.InDungeon,
                $"attivo {DesertMode.Active}, sospeso {DesertMode.Suspended}, regista {fd.Desert != null}, sabbia {DesertTerrain.I != null}, cielo {DesertSky.I != null}");
            Check("il dungeon e' vinto", DesertMode.IsWon(s));
            var p = pl.transform.position;
            Check("si riappare davanti al cancello", Flat(p, outPos) < 4f, $"{p:F1} invece di {outPos:F1}");
            Check("il magazzino ha il trofeo e i punti sono cresciuti", Bank() > bank0 && gm.score > score0, $"magazzino {bank0} -> {Bank()}, punti {score0} -> {gm.score}");
            Check("il mondo e' lo stesso: il seme, quello che si era preso, l'orologio che non torna indietro", DesertMode.Seed == seed0 && DesertMode.Taken.Count >= taken0 && DesertMode.Clock.day * 24f + DesertMode.Clock.hour >= clock0, $"seme {seed0} -> {DesertMode.Seed}, presi {taken0} -> {DesertMode.Taken.Count}");
            Check("la sabbia e la navmesh sotto i piedi ci sono", DesertTerrain.I != null && DesertTerrain.I.Ready(p, 20f) && DesertNav.ReadyAround(p, 30f));
            yield return WaitFor(() => GateOf(s) != null, 90f);
            var open = GateOf(s);
            Check("il cancello ora e' aperto e vuoto: dice che il dungeon e' conquistato", open != null && open.Prompt != null && open.Prompt.Contains("CONQUISTATO"), open == null ? "nessun cancello" : open.Prompt ?? "senza scritta");
            yield return GatePhotos(open, "aperto");
            if (open != null) open.Use();
            yield return new WaitForSeconds(0.5f);
            Check("un dungeon vinto non si rifa: il cancello non fa entrare", !fd.InDungeon && DesertMode.Active && !fd.transitioning);
            Check("il nome del luogo lo dice", DesertDirector.KindName(s).Contains("conquistato"), DesertDirector.KindName(s));

            // ---- la morte dentro: si torna sulla scalinata e il dungeon resta da fare
            DesertMode.DungeonsWon.Remove(key);
            if (open == null) yield break;
            yield return UseWithF(open, "il cancello (di nuovo, la prima volta)", open.outPos.y);
            yield return UseWithF(open, "il cancello (di nuovo, la seconda volta)", open.outPos.y);
            yield return WaitFor(() => fd.InDungeon && !fd.transitioning && fd.cur != null && !fd.InHub, 120f);
            Check("si e' di nuovo dentro", fd.InDungeon && fd.floor == first, $"piano {fd.floor}");
            if (!fd.InDungeon) yield break;
            yield return new WaitForSeconds(2.5f);
            int score1 = gm.score;
            godMode = false;
            pl.invulnerable = false;
            pl.Hurt(99999f);
            yield return null; yield return null;
            Check("a zero punti vita si va a terra", pl.alive && pl.Downed, $"vivo {pl.alive}, a terra {pl.Downed}");
            pl.BleedOutNow();
            yield return null; yield return null;
            Check("dissanguati si muore", !pl.alive);
            yield return WaitFor(() => pl.alive && !fd.InDungeon && DesertMode.Active && fd.InHub && !fd.transitioning && fd.Desert != null && fd.cur != null, 150f);
            pl.invulnerable = true;
            godMode = true;
            p = pl.transform.position;
            Check("si rinasce nel deserto", pl.alive && DesertMode.Active && !DesertMode.Suspended && fd.InHub && !fd.InDungeon && fd.Desert != null && DesertTerrain.I != null && DesertSky.I != null);
            // con l'isola volante si rinasce sul sagrato dell'isola (dov'e' adesso), senza -noisola in cima alla scalinata sulla sabbia
            var homeIsland = DesertIslandBody.Active ? DesertIslandBody.I : null;
            Vector3 home = homeIsland != null ? homeIsland.SpawnWorld() : new Vector3(18f, 0f, 2.2f);
            Check("si rinasce in cima alla scalinata della cattedrale (o sul sagrato dell'isola)", Mathf.Abs(p.y - home.y) < 0.6f && Flat(p, home) < 3f, p.ToString("F1") + " invece di " + home.ToString("F1"));
            Check("la morte costa meta' dei punti", gm.score == score1 - score1 / 20 * 10, $"{score1} -> {gm.score}");
            Check("il dungeon non e' vinto: resta da fare", !DesertMode.IsWon(s));
            Check("il seme e le cose prese sono quelli di prima", DesertMode.Seed == seed0 && DesertMode.Taken.Count >= taken0);
            yield return new WaitForSeconds(2.8f);
            pl.invulnerable = true;
        }
    }
}
#endif
