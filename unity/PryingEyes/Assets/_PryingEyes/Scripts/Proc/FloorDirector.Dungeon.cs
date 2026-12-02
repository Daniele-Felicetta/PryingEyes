using System.Collections;
using PryingEyes.Cattedrale;
using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>I dungeon del deserto. Nel deserto stanno sulla sabbia come edifici interi (il luogo SiteKind.Dungeon): in una sala c'e' un cancello (DungeonGate) e,
    /// passato quello, si gioca il gioco standard: i piani di un ramo delle catacombe, le stesse ondate, le aree da comprare, la Biblioteca, gli scrigni, il boss del
    /// terzo livello. Non si esce finche' il boss non e' caduto: la scala di risalita non c'e', la campanella del ritorno non suona e il portone in fondo all'ultimo
    /// livello si apre solo dopo il boss. L'unica altra uscita e' la morte, che costa come nel deserto (meta' dei punti e l'ultimo perk) e riporta sul sagrato della cattedrale.
    ///
    /// Come funziona: il deserto e i piani non possono stare insieme (i piani si costruiscono dove sta la cattedrale, e tutto cio' che dice "nel deserto" vale come nel
    /// gioco standard quando il deserto e' messo da parte, DesertMode.Suspended). All'ingresso si butta giu' la sabbia, il cielo e il regista (il mondo non perde niente: seme,
    /// orologio, cio' che si e' preso, i dungeon vinti), si chiama GoTo come fa una spedizione e si gioca. All'uscita si butta giu' il piano e il deserto si rifa' attorno al
    /// giocatore come a inizio partita (GoToHub con il punto dove si e' usciti). I punti, i perk, le armi e l'equipaggiamento del deserto restano quelli che erano: si entra
    /// con quello che si ha. Solo da soli: in cooperativa e a schermo condiviso il cancello dice di no.</summary>
    public partial class FloorDirector
    {
        sealed class DungeonRun
        {
            public Site site;
            public Vector3 outPos;       // dove si riappare a dungeon vinto: davanti al cancello
            public float outYaw;
            public int branch;           // il ramo delle catacombe che il dungeon gioca (0..3)
            public System.Collections.Generic.List<DesertBikes.Left> vehicles;      // the bikes and the plane left out of their bays: the desert is made anew on the way out
        }

        DungeonRun dungeon;

        /// <summary>Si sta giocando un dungeon (il deserto e' messo da parte).</summary>
        public bool InDungeon => dungeon != null;
        /// <summary>Il luogo del dungeon in corso (null fuori).</summary>
        public Site DungeonSite => dungeon?.site;
        /// <summary>Il ramo delle catacombe del dungeon in corso (-1 fuori).</summary>
        public int DungeonBranchNow => dungeon != null ? dungeon.branch : -1;

        /// <summary>Si puo' entrare in un dungeon adesso? 'why' dice perche' no, a parole per chi sta davanti al cancello.</summary>
        public bool CanEnterDungeon(out string why)
        {
            why = null;
            if (dungeon != null || !DesertMode.Active) { why = "Sei gia' in un dungeon."; return false; }
            if (Coop.Active || Seats.Split) { why = "I dungeon si affrontano da soli: non in cooperativa e non a schermo condiviso."; return false; }
            var pl = gm != null ? gm.player : null;
            if (transitioning || !InHub || pl == null) { why = "Aspetta un momento."; return false; }
            if (!pl.alive || pl.Downed) { why = "Non da terra."; return false; }
            if (pl.Riding) { why = "Scendi dalla moto: dentro non entra."; return false; }
            return true;
        }

        /// <summary>Il cancello e' stato usato: si entra nel dungeon di 'site'. 'outPos' e' il punto davanti al cancello (dove si riappare a dungeon vinto), 'outYaw' dove si guarda
        /// uscendo (in radianti).</summary>
        public bool EnterDungeon(Site site, Vector3 outPos, float outYaw)
        {
            if (site == null || !CanEnterDungeon(out _) || DesertMode.IsWon(site)) return false;
            StartCoroutine(EnterDungeonCo(site, outPos, outYaw));
            return true;
        }

        IEnumerator EnterDungeonCo(Site site, Vector3 outPos, float outYaw)
        {
            transitioning = true;
            SetInvulnerable(true);
            Sfx.UI(SoundBank.StoneGrind, 0.7f, 0.8f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1.0f) { FadeAll(k); yield return null; }
            FadeAll(1f);
            var run = new DungeonRun { site = site, outPos = outPos, outYaw = outYaw, branch = DesertMode.DungeonBranch(site) };
            Debug.Log($"[PryingEyes] dungeon: si entra in {site} (ramo {run.branch} {Rami.Tutti[run.branch].nome}), {gm.score} punti, il deserto va da parte");
            dungeon = run;
            run.vehicles = DesertBikes.Remember();
            yield return SuspendDesertCo();
            // una partita a piani nuova (le ondate e i premi ripartono), con quello che si ha: punti, perk, armi, equipaggiamento
            RoundDirector.ResetRun();
            Drops.ResetRun();
            deaths = 0;
            runSeed = site.seed;             // lo stesso dungeon ogni volta che lo si affronta
            yield return GoTo(Rami.Piano(run.branch, 1), false);
            var def = Rami.Tutti[run.branch];
            Sfx.UI(SoundBank.Clang, 0.9f, 0.8f);          // la saracinesca cala alle spalle: il colpo di ferro del cancello
            Seats.ForHuds(h => h.Banner(def.nome, "Il cancello si e' richiuso. Non si esce finche' " + def.bossTitolo + " non e' caduto."));
        }

        /// <summary>Il deserto si mette da parte: via il regista (e con lui i luoghi, i nemici e il bottino all'aperto), la sabbia, il cielo e la navmesh a tasselli. Il mondo (seme,
        /// orologio, cio' che si e' preso e vinto) resta in DesertMode.</summary>
        IEnumerator SuspendDesertCo()
        {
            for (float t = 0f; t < 2f && DesertNav.Busy; t += Time.unscaledDeltaTime) yield return null;      // un tassello in costruzione si butta via con i suoi dati: si lascia finire
            if (Desert != null) Destroy(Desert.gameObject);
            Desert = null;
            DesertNav.Clear();
            if (DesertTerrain.I != null) Destroy(DesertTerrain.I.gameObject);
            if (DesertSky.I != null) Destroy(DesertSky.I.gameObject);
            DesertIslandBody.I?.Suspend();          // the flying island waits where it is, with its men (the cathedral on it goes with the floor that replaces it)
            DesertMode.Suspend();
            yield return null;
            yield return null;          // il cielo rimette a posto la camera e la nebbia (OnDestroy) prima che il piano scelga le sue
        }

        /// <summary>Il portone in fondo all'ultimo livello: il boss e' caduto e si esce dal dungeon, vinto.</summary>
        void LeaveDungeon()
        {
            if (dungeon == null || transitioning) return;
            StartCoroutine(LeaveDungeonCo(true));
        }

        IEnumerator LeaveDungeonCo(bool won)
        {
            transitioning = true;
            SetInvulnerable(true);
            var run = dungeon;
            if (won) Sfx.UI(SoundBank.Toll, 0.7f, 0.9f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / (won ? 1.1f : 0.8f)) { FadeAll(k); yield return null; }
            FadeAll(1f);
            int bonus = 0;
            if (won)
            {
                DesertMode.DungeonsWon.Add(DesertMode.DungeonKey(run.site));
                bonus = 100 + 50 * floor;            // quanto darebbe scendere dall'ultimo livello (Descend)
                Seats.EachOrOnce(_ => gm.AddPoints(bonus));
            }
            Debug.Log($"[PryingEyes] dungeon: si esce da {run.site} {(won ? "vinto" : "morendo")}, {gm.score} punti");
            dungeon = null;
            // il piano si butta giu' come fa GoTo per quello che lascia (ma qui nessun altro piano lo sostituisce: il deserto)
            RoundDirector.I?.Disarm();
            if (cur != null) Destroy(cur.root);
            cur = null;
            FloorMap.Clear(); map = null;
            Enemy.ClearAll();
            Drops.NewFloor();
            FloorAllowances.Renew();          // fuori dal dungeon la sabbia ricomincia come un piano nuovo
            WallBuy.ClearAll();
            Interact.Clear();
            LightPool.Clear();
            RisorsaPickup.ClearAll();
            HotelNav.Clear();
            Biblioteca.Clear();
            System.Array.Clear(mapOpenA, 0, mapOpenA.Length);
            yield return null;
            // il deserto torna: si rifa' attorno a chi esce (davanti al cancello) o, dopo una morte, in cima alla scalinata della cattedrale
            var pl = gm.player;
            var isl = DesertIslandBody.I;
            Vector3 at = won ? run.outPos : isl != null ? isl.SpawnWorld() : new Vector3(18f, 0.06f, 2.2f);
            pl.Teleport(at);
            DesertMode.Resume();
            isl?.Resume();
            var terrain = DesertTerrain.Create(pl.transform);
            DesertSky.Create(Camera.main);
            Desert = DesertDirector.Create(pl.transform, terrain);
            if (won) DesertBikes.Restore(run.vehicles);          // dead: they are all in their bays, as at every rebirth
            yield return null;
            var def = Rami.Tutti[run.branch];
            if (won)
            {
                string head = "DUNGEON CONQUISTATO";
                string sub = $"{def.bossTitolo} e' caduto: il trofeo e' al sicuro nella cattedrale. +{bonus} punti.";      // una riga sola: piu' lunga esce dallo schermo
                yield return GoToHub(null, false, at, run.outYaw, head, sub, run.site);
            }
            else yield return GoToHub(null, false, null, 0f, "Il dungeon ti ha respinto", "Sei tornato sul sagrato. Il cancello e' di nuovo chiuso: riprova quando vuoi.");
        }

        /// <summary>Il giocatore e' rinato dentro un dungeon: si torna alla cattedrale (il dungeon resta com'era, da rifare).</summary>
        bool DungeonRespawn()
        {
            if (dungeon == null) return false;
            if (!transitioning) { SetInvulnerable(true); StartCoroutine(LeaveDungeonCo(false)); }
            return true;
        }
    }
}
