#if !PE_DISTRIBUTION_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Production.Economy;
using PryingEyes.Characters;
using PryingEyes.Proc;
using PryingEyes.Testing;
using UnityEngine;

namespace PryingEyes.Cattedrale
{
    /// <summary>-autotest -cattedraletest [-seed N] [-cattedraleshots]: le due zone da soli, con il controller e le interazioni vere. Parte dalla
    /// cattedrale (profilo di prova azzerato), compra al mercato, costruisce due opere (la pianta si rifa': fonte al suo posto, la navata con il
    /// tetto), scende nell'Ossario, raccoglie il bottino di un nemico, trova la cassetta delle elemosine chiusa prima della prima ondata e poi ci
    /// versa, risale dalla scala (zaino nel magazzino, punti in oboli), muore in una seconda discesa (meta' delle comuni salve, il resto nelle
    /// spoglie), riprende le spoglie nella terza, poi gioca il terzo livello: tre ondate, il Cardinale come boss del ramo, il trofeo e la risalita;
    /// infine scende e risale subito (niente oboli ne' mercato nuovo). Non tocca il salvataggio di chi gioca.</summary>
    public sealed class CattedraleTest : PlayerTest
    {
        protected override string Suite { get { return "cattedraletest"; } }
        protected override string PhotoFlag { get { return "-cattedraleshots"; } }
        protected override string ExceptionCheck { get { return null; } }          // this suite has never had a closing check on the exceptions
        protected override bool HoldFire { get { return true; } }                  // the bot of the automatic run does not shoot by itself (-cattedraletest was in the no-fire flags of GameManager)
        protected override void Finish() { Time.timeScale = 1f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!TestRun.Has("-cattedraletest")) return;
            Fabbrica.Azzera();               // profilo di prova: si parte da una cattedrale in rovina e da un magazzino vuoto
            InstallWhen<CattedraleTest>("-cattedraletest");
        }

        static FloorDirector Fd => FloorDirector.I;
        static GameManager Gm => GameManager.I;

        IEnumerator WaitHub(float timeout = 30f)
        {
            float t0 = Time.time;
            while ((Fd == null || !Fd.InHub || Fd.transitioning || Fd.cur == null) && Time.time - t0 < timeout) yield return null;
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator WaitLevel(int floor, float timeout = 40f)
        {
            float t0 = Time.time;
            while ((Fd == null || Fd.InHub || Fd.transitioning || Fd.floor != floor || Fd.cur == null) && Time.time - t0 < timeout) yield return null;
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Porta il giocatore davanti a una cosa e la guarda, poi lascia lavorare l'interazione vera (Interact.Tick nel fotogramma).</summary>
        IEnumerator LookAt(IInteract it, float distance = 1.3f)
        {
            var pl = Gm.player;
            Vector3 target = it.Point;
            Vector3 from = target - new Vector3(target.x - pl.transform.position.x, 0f, target.z - pl.transform.position.z).normalized * distance;
            if (it is Component comp)
            {
                // davanti alla cosa: dal lato da cui la si usa (il davanti del suo oggetto, se ce l'ha)
                var f = comp.transform.forward; f.y = 0f;
                if (f.sqrMagnitude > 0.1f) from = target + f.normalized * distance;
            }
            from.y = 0.06f;
            pl.Teleport(from);
            yield return null;
            Vector3 eye = pl.cam.position;
            Vector3 d = target - eye;
            pl.yaw = Mathf.Atan2(d.x, d.z);
            pl.pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude);
            yield return new WaitForSeconds(0.15f);
        }

        static T Find<T>(Func<T, bool> pick) where T : UnityEngine.Object
        {
            foreach (var x in FindObjectsByType<T>(FindObjectsSortMode.None)) if (pick(x)) return x;
            return null;
        }

        IEnumerator Use(IInteract it, string what)
        {
            yield return LookAt(it);
            bool selected = Interact.Tick(Gm.player.cam) && Interact.Current == it;     // nelle prove il giocatore non lo chiama da solo
            Check(what + ": si guarda e si usa con F", selected, selected ? "" : $"F userebbe {Interact.Current?.GetType().Name ?? "niente"}");
            if (selected) Interact.TryUse(); else it.Use();
            yield return new WaitForSeconds(0.2f);
        }

        void Shot(string name)
        {
            if (!Photos) return;
            System.IO.Directory.CreateDirectory(TestPaths.Out("cattedrale"));
            GameManager.CamShot(TestPaths.Out("cattedrale/" + name + ".png"), null, true, 1600, 900);
        }

        void ShotCeremony(string name)
        {
            var party = OperaCompiuta.Corrente;
            if (!Photos || party == null) return;
            System.IO.Directory.CreateDirectory(TestPaths.Out("cattedrale"));
            party.Foto(cam => GameManager.CamShot(TestPaths.Out("cattedrale/" + name + ".png"), cam, true, 1600, 900));
        }

        /// <summary>F sul cantiere apre la pianta della Fabbrica con la domanda su quell'opera; la conferma la costruisce e la cattedrale si rifa'.</summary>
        IEnumerator Build(CantiereOpera site, string what, string shot = null)
        {
            string id = site.opera;
            yield return Use(site, what);
            var h = Gm.hud;
            Check(what + ": si apre la pianta con la domanda su quest'opera", h.FabbricaIsOpen && h.FabbricaPageIndex == 0 && h.FabbricaOpere.Asking && h.FabbricaOpere.Selected == id,
                h.FabbricaIsOpen ? $"pagina {h.FabbricaPageIndex}, opera {h.FabbricaOpere.Selected}, domanda {h.FabbricaOpere.Asking}" : "finestra chiusa");
            if (shot != null) { yield return new WaitForSeconds(0.4f); Shot(shot); }
            h.FabbricaConferma();
            yield return new WaitForSeconds(0.2f);
            yield return WaitHub();
        }

        protected override IEnumerator Run()
        {
            yield return WaitHub(40f);
            var fd = Fd; var gm = Gm;
            Check("si parte dalla cattedrale", fd != null && fd.InHub && fd.cur != null && fd.cur.plan.hub, fd != null ? $"InHub {fd.InHub}" : "nessun regista");
            if (fd == null || fd.cur == null) yield break;
            Check("la pianta della cattedrale e' coerente", HubPlan.Validate(fd.cur.plan).Count == 0 && fd.cur.plan.rooms.Count == 10, string.Join("; ", HubPlan.Validate(fd.cur.plan)));
            Check("si nasce sul sagrato", fd.cur.RoomAt(gm.player.transform.position)?.kind == RoomKind.Sagrato, fd.cur.RoomAt(gm.player.transform.position)?.label ?? "fuori");
            Check("la navata senza le volte non ha tetto", fd.cur.plan.rooms[HubPlan.Navata].ruined);
            int stalls = FindObjectsByType<BancoOfferta>(FindObjectsSortMode.None).Length, gates = FindObjectsByType<CancelloRamo>(FindObjectsSortMode.None).Length;
            int sites = FindObjectsByType<CantiereOpera>(FindObjectsSortMode.None).Length;
            Check("il mercato ha tutte le offerte sui banchi", stalls == Listino.Offerte.Length, $"{stalls} di {Listino.Offerte.Length}");
            Check("la discesa ha i cinque cancelli", gates == 5, gates.ToString());
            Check("i cantieri delle prime opere ci sono", sites >= 4 && Find<CantiereOpera>(s => s.opera == "fonte") != null && Find<CantiereOpera>(s => s.opera == "volte") != null, sites + " cantieri");
            Check("c'e' il registro della Fabbrica", Find<RegistroFabbrica>(_ => true) != null);
            Shot("01_sagrato");
            yield return new WaitForSeconds(9f);
            Check("nella cattedrale non ci sono ondate ne' nemici", Enemy.All.Count == 0 && (RoundDirector.I == null || !RoundDirector.I.Fighting), $"{Enemy.All.Count} nemici");

            // ---- il mercato: F su un oggetto del banco apre le botteghe con quell'offerta scelta, la conferma compra
            Fabbrica.Banca.Deposit(Risorse.Oboli, 200);
            var ampolla = Find<BancoOfferta>(b => b.offerta == "rif_acquasanta");
            int price = Fabbrica.Mercato.Get("rif_acquasanta").Price[Risorse.Oboli];          // 30 oboli, meno se e' l'affare del giro
            Check("la speziale vende l'acqua santa", ampolla != null && ampolla.Prompt != null && ampolla.Prompt.Contains(price + " OBOLI"), ampolla?.Prompt ?? "");
            if (ampolla != null) yield return Use(ampolla, "banco della speziale");
            var h = gm.hud;
            Check("il banco apre le botteghe della speziale con l'ampolla scelta, e ancora non si e' pagato",
                h.FabbricaIsOpen && h.FabbricaPageIndex == 1 && h.FabbricaBotteghe.Bench == "speziale" && h.FabbricaBotteghe.Selected == "rif_acquasanta" && Fabbrica.Banca.Get(Risorse.Oboli) == 200,
                h.FabbricaIsOpen ? $"pagina {h.FabbricaPageIndex}, {h.FabbricaBotteghe.Bench}, {h.FabbricaBotteghe.Selected}" : "finestra chiusa");
            yield return new WaitForSeconds(0.4f);
            Shot("01b_botteghe");
            h.FabbricaConferma();
            Check("l'acquisto toglie gli oboli e mette il rifornimento", Fabbrica.Banca.Get(Risorse.Oboli) == 200 - price && Fabbrica.Banca.Get(Rifornimenti.Acquasanta) == 1,
                $"oboli {Fabbrica.Banca.Get(Risorse.Oboli)} (prezzo {price}), ampolle {Fabbrica.Banca.Get(Rifornimenti.Acquasanta)}");
            h.CloseFabbrica(false);

            // ---- la prima opera: la fonte battesimale
            Fabbrica.Banca.Deposit(Bundle.Of((Risorse.Ossa, 15), (Risorse.Acciaio, 15), (Risorse.Sangue, 2)));
            var fonte = Find<CantiereOpera>(s => s.opera == "fonte");
            Check("il cantiere della fonte dice che si puo' costruire", fonte != null && fonte.Prompt != null && fonte.Prompt.StartsWith("COSTRUISCI"), fonte?.Prompt ?? "");
            if (fonte != null) yield return Build(fonte, "cantiere della fonte", "01c_domanda");
            Check("la fonte e' costruita e pagata esattamente", Fabbrica.Costruita("fonte") && Fabbrica.Banca.Get(Risorse.Ossa) == 0 && Fabbrica.Banca.Get(Risorse.Sangue) == 0,
                Fabbrica.Banca.Snapshot().ToString());
            Check("la cattedrale si e' rifatta con la fonte al suo posto", Find<CantiereOpera>(s => s.opera == "fonte") == null && GameObject.Find("chi_fonte") != null);

            // ---- le volte: la navata riprende il tetto (con la loro festa, che le prove chiedono apposta)
            Fabbrica.Banca.Deposit(Bundle.Of((Risorse.Legno, 40), (Risorse.Acciaio, 20)));
            var volte = Find<CantiereOpera>(s => s.opera == "volte");
            OperaCompiuta.NelleProve = true;
            if (volte != null) yield return Build(volte, "cantiere delle volte");
            OperaCompiuta.NelleProve = false;
            yield return VaultsParty(gm);
            Check("le volte sono fatte e la navata ha il tetto", Fabbrica.Costruita("volte") && !fd.cur.plan.rooms[HubPlan.Navata].ruined && fd.cur.plan.rooms[HubPlan.Navata].ceil == CeilKind.BarrelPointed);
            Check("le volte aprono i cantieri che reggono (altare, organo)", Find<CantiereOpera>(s => s.opera == "altare") != null && Find<CantiereOpera>(s => s.opera == "organo") != null);
            Shot("02_navata");

            // ---- la Fabbrica dal leggio: l'officina, una commissione, il progetto da seguire
            yield return WorkshopChecks(gm);
            int round = Fabbrica.NumeroGiro;

            // ---- prima discesa: l'Ossario
            var gate = Find<CancelloRamo>(g => g.ramo == 0);
            var locked = Find<CancelloRamo>(g => g.ramo == 1);
            Check("il cancello del Teatro e' murato finche' non c'e' la sua opera", locked != null && !Fabbrica.RamoAperto(1) && locked.Prompt.Contains("TEATRO"), locked?.Prompt ?? "");
            Check("il cancello dell'Ossario e' aperto", gate != null && gate.Prompt != null && gate.Prompt.StartsWith("SCENDI"), gate?.Prompt ?? "");
            if (gate != null) yield return Use(gate, "cancello dell'Ossario");
            yield return WaitLevel(1);
            Check("si scende al primo livello dell'Ossario", !fd.InHub && fd.floor == 1 && fd.cur.plan.catacombe && fd.cur.plan.theme == Theme.Albergo, $"piano {fd.floor}, tema {fd.cur.plan.theme}");
            Check("niente ascensori: cancello e scala di pietra", fd.cur.arrival != null && fd.cur.arrival.grate != null && fd.cur.exit != null && fd.cur.exit.grate != null);
            Check("i punti di partenza contano le volte", gm.score == 750, gm.score.ToString());
            Check("l'acqua santa: base, ampolla comprata, fonte", Equipment.I != null && Equipment.I.grenades >= 3, Equipment.I != null ? Equipment.I.grenades.ToString() : "nessuna");
            Check("l'ampolla e' stata consumata", Fabbrica.Banca.Get(Rifornimenti.Acquasanta) == 0);
            yield return new WaitForSeconds(0.6f);
            Check("il progetto seguito resta nell'HUD anche nelle catacombe", gm.hud.ProjectShown == Opere.Of("vetrata_cardinale").nome, $"'{gm.hud.ProjectShown}'");
            var stair = Find<ScalaRisalita>(_ => true);
            var alms = Find<CassettaElemosine>(_ => true);
            Check("ci sono la scala per risalire e la cassetta delle elemosine", stair != null && alms != null);
            Shot("03_livello1");
            if (Photos && fd.cur.arrival != null && fd.cur.exit != null)
            {
                // i cancelli visti dalla stanza: quello da cui si arriva (aperto) e quello d'uscita (ancora chiuso)
                yield return ShotFrom(fd.cur.arrival.frontPoint + fd.cur.arrival.lookOut * 2.6f, fd.cur.arrival.doorPoint + Vector3.up * 1.3f, "03b_cancello_arrivo");
                yield return ShotFrom(fd.cur.exit.frontPoint + fd.cur.exit.lookOut * 2.2f, fd.cur.exit.doorPoint + Vector3.up * 1.2f, "03c_cancello_uscita");
                gm.player.Teleport(fd.cur.arrival.spawnPoint);
                yield return new WaitForSeconds(0.2f);
            }

            // ---- un nemico ucciso lascia risorse, che si raccolgono passandoci vicino
            int spawned0 = RisorsaPickup.statSpawned, taken0 = RisorsaPickup.statTaken;
            yield return KillOneFor();
            Check("il nemico ucciso lascia risorse a terra", RisorsaPickup.statSpawned > spawned0, $"{RisorsaPickup.statSpawned - spawned0} mucchi");
            yield return Collect();
            var carried = Fabbrica.Spedizione.Carried.Snapshot();
            Check("le risorse finiscono nello zaino, non nel magazzino", RisorsaPickup.statTaken > taken0 && !carried.IsEmpty, carried.ToString());

            // ---- prima della prima ondata superata i punti non diventano oboli: la cassetta e' chiusa e la scala lo dice
            gm.AddPoints(600);
            int closedScore = gm.score, closedOboli = Fabbrica.Banca.Get(Risorse.Oboli);
            if (alms != null) yield return Use(alms, "cassetta delle elemosine, chiusa");
            Check("prima di un'ondata superata la cassetta e' chiusa e la scala dice che i punti non valgono", gm.score == closedScore && Fabbrica.Banca.Get(Risorse.Oboli) == closedOboli &&
                alms != null && alms.Prompt.Contains("prima ondata") && stair != null && stair.Prompt.Contains("dopo un'ondata"),
                $"punti {closedScore}->{gm.score}, oboli {closedOboli}->{Fabbrica.Banca.Get(Risorse.Oboli)}; {alms?.Prompt} | {stair?.Prompt}");
            Fabbrica.OndataSuperata();          // come una prima ondata superata (quelle vere si fanno al terzo livello, sotto)

            // ---- la spedizione sospesa: si salva, si riprende nello stesso posto e si ritrova tutto (zaino, punti, armi, perk, magie, lanci)
            yield return RunSaveChecks(fd, gm);
            stair = Find<ScalaRisalita>(_ => true);          // il livello e' stato ricostruito: le cose di prima non ci sono piu'
            alms = Find<CassettaElemosine>(_ => true);

            // ---- la cassetta delle elemosine
            gm.AddPoints(600);
            int scoreBefore = gm.score, oboliBefore = Fabbrica.Banca.Get(Risorse.Oboli);
            if (alms != null) yield return Use(alms, "cassetta delle elemosine");
            Check("la cassetta toglie 500 punti e mette 33 oboli al sicuro", gm.score == scoreBefore - 500 && Fabbrica.Banca.Get(Risorse.Oboli) == oboliBefore + 33,
                $"punti {scoreBefore}->{gm.score}, oboli {oboliBefore}->{Fabbrica.Banca.Get(Risorse.Oboli)}");

            // ---- la risalita: lo zaino nel magazzino, i punti in oboli
            var expectCarried = Fabbrica.Spedizione.Carried.Snapshot();
            int expectOboli = Fabbrica.Banca.Get(Risorse.Oboli) + Listino.OboliDaPunti(gm.score, Fabbrica.OboliOgni);
            int bankOssa = Fabbrica.Banca.Get(Risorse.Ossa);
            if (stair != null) yield return Use(stair, "scala della risalita");
            yield return WaitHub();
            Check("si risale alla cattedrale", fd.InHub && Fabbrica.D.estrazioni == 1);
            Check("lo zaino e' nel magazzino e i punti sono oboli", Fabbrica.Banca.Get(Risorse.Oboli) == expectOboli && Fabbrica.Banca.Get(Risorse.Ossa) == bankOssa + expectCarried[Risorse.Ossa],
                $"oboli {Fabbrica.Banca.Get(Risorse.Oboli)} (attesi {expectOboli}), zaino [{expectCarried}]");
            Check("tornati su si riparte dalla pistola e senza perk", Perks.Count == 0 && gm.player.weapon.Def.grade == 1, gm.player.weapon.Def.name);
            Check("tornati su il mercato e' di un giro nuovo, con la commissione dell'ossaio di nuovo da fare", Fabbrica.NumeroGiro == round + 1 && Fabbrica.Mercato.Left("com_ossaio") == 1,
                $"giro {round} -> {Fabbrica.NumeroGiro}, commissione {Fabbrica.Mercato.Left("com_ossaio")}");

            // ---- seconda discesa: la morte
            int deathRound = Fabbrica.NumeroGiro;
            yield return Descend(0);
            Catacombe.forceNext = true;
            yield return KillOneFor(Enemy.EnemyType.Statua);
            yield return Collect();
            var before = Fabbrica.Spedizione.Carried.Snapshot();
            var bankBefore = Fabbrica.Banca.Snapshot();
            gm.player.Hurt(99999f);
            yield return new WaitForSeconds(0.3f);
            gm.player.BleedOutNow();
            yield return new WaitForSeconds(0.5f);
            yield return WaitHub(20f);
            Check("morire riporta alla cattedrale", fd.InHub && Fabbrica.D.morti == 1);
            Check("morire prima della prima ondata non rinnova il mercato", Fabbrica.NumeroGiro == deathRound, $"giro {deathRound} -> {Fabbrica.NumeroGiro}");
            int keptOssa = Fabbrica.Banca.Get(Risorse.Ossa) - bankBefore[Risorse.Ossa];
            var spoglie = Fabbrica.Spoglie(0);
            Check("si salva la meta' delle comuni, il resto va nelle spoglie", keptOssa == before[Risorse.Ossa] / 2 && spoglie[Risorse.Ossa] == before[Risorse.Ossa] - before[Risorse.Ossa] / 2 &&
                Fabbrica.D.spoglieRamo == 0, $"zaino [{before}], salvate {keptOssa} ossa, spoglie [{spoglie}]");

            // ---- terza discesa: le spoglie sono nel primo livello
            yield return Descend(0);
            var remains = Find<RisorsaPickup>(p => p.spoglie);
            Check("le spoglie sono nel primo livello del ramo", remains != null);
            if (remains != null)
            {
                gm.player.Teleport(remains.transform.position + Vector3.up * 0.1f);
                yield return new WaitForSeconds(1.2f);
            }
            Check("riprese, le spoglie tornano nello zaino", Fabbrica.D.spoglieRamo == -1 && Fabbrica.Spedizione.Carried.Get(Risorse.Ossa) >= spoglie[Risorse.Ossa], Fabbrica.Spedizione.Carried.Snapshot().ToString());

            // ---- il terzo livello: tre ondate, il boss del ramo, il trofeo, la risalita
            fd.DebugGoTo(3);
            yield return WaitLevel(3);
            Check("il terzo livello e' quello del boss", Rami.LivelloDelBoss(fd.floor) && fd.cur.exit.lockedText().Contains("CARDINALE"), fd.cur.exit.lockedText());
            SurvivalMode.Hold(false);
            RoundDirector.I.SurvivalNextWaveIn(0.5f);
            bool bossSeen = false; float t0 = Time.time;
            while (!fd.ExitOpen && Time.time - t0 < 360f)
            {
                if (RoundDirector.I.BranchBossFighting && Enemy.Boss != null && !Enemy.Boss.IsDead)
                {
                    if (!bossSeen) Check("il Cardinale scende come boss del ramo", Enemy.BossTitle == "Il Cardinale" && Enemy.Boss.type == Enemy.EnemyType.Cardinale && Enemy.Boss.maxHp >= 3200f,
                        $"{Enemy.BossTitle}, {Enemy.Boss.type}, {Enemy.Boss.maxHp:F0} pv");
                    bossSeen = true;
                }
                foreach (var e in new List<Enemy>(Enemy.All)) if (e != null && !e.IsDead) e.Damage(999999f, e.transform.position + Vector3.up, false, false);
                if (!RoundDirector.I.Fighting) RoundDirector.I.SurvivalNextWaveIn(0.3f);
                yield return new WaitForSeconds(0.4f);
            }
            Check("dopo tre ondate arriva il boss", bossSeen);
            Check("caduto il boss, l'uscita si apre", fd.ExitOpen, $"ondate del livello {RoundDirector.I.FloorWaves}");
            Check("il trofeo del Cardinale e' gia' nel magazzino", Fabbrica.Banca.Get(Risorse.Reliquie) == 3 && Fabbrica.BossVinto(0), $"reliquie {Fabbrica.Banca.Get(Risorse.Reliquie)}");
            float tg = Time.time;                          // il cancello finisce di alzarsi: un colpo e 1,3 s di catena, un tempo fisso arrivava a volte prima
            while (!fd.cur.exit.IsOpen && Time.time - tg < 6f) yield return null;
            Check("l'uscita del boss risale alla cattedrale", fd.cur.exit.Prompt != null && fd.cur.exit.Prompt.StartsWith("RISALI"), fd.cur.exit.Prompt ?? "");
            Check("le ondate vere superate fanno contare la spedizione", Fabbrica.OndataFatta, $"ondate del livello {RoundDirector.I.FloorWaves}");
            Shot("04_boss_caduto");
            fd.cur.exit.Use();
            yield return WaitHub();
            Check("risalita dal boss: spedizione compiuta", fd.InHub && Fabbrica.D.estrazioni == 2 && !Fabbrica.Spedizione.Active);

            // ---- una spedizione sospesa che non si riprende vale una morte
            yield return DiscardChecks();

            // ---- scendere e risalire subito porta su lo zaino e basta: i punti di partenza non diventano oboli e il mercato resta com'era
            SurvivalMode.Hold(true);
            int early = Fabbrica.NumeroGiro, trips = Fabbrica.D.estrazioni, coins = Fabbrica.Banca.Get(Risorse.Oboli);
            yield return Descend(0);
            var back = Find<ScalaRisalita>(_ => true);
            bool found = back != null;                        // dopo la risalita la scala non c'e' piu' (un oggetto distrutto vale null)
            if (found) back.Use();                            // che con F si risalga e' gia' provato sopra: qui si guarda cosa porta su
            yield return WaitHub();
            Check("risalire prima della prima ondata non da' oboli ne' un mercato nuovo", found && fd.InHub && !Fabbrica.Spedizione.Active && Fabbrica.Banca.Get(Risorse.Oboli) == coins && Fabbrica.NumeroGiro == early && Fabbrica.D.estrazioni == trips,
                $"scala {found}, in cattedrale {fd.InHub}, oboli {coins} -> {Fabbrica.Banca.Get(Risorse.Oboli)}, giro {early} -> {Fabbrica.NumeroGiro}, risalite {trips} -> {Fabbrica.D.estrazioni}");

            // ---- il salvataggio: ricaricato da capo, dice le stesse cose
            var bank = Fabbrica.Banca.Snapshot(); var built = string.Join(",", Fabbrica.Albero.BuiltIds());
            Fabbrica.Carica(true);
            Check("il salvataggio ricaricato e' identico", Fabbrica.Banca.Snapshot().Equals(bank) && string.Join(",", Fabbrica.Albero.BuiltIds()) == built, $"[{Fabbrica.Banca.Snapshot()}] {built}");
            Check("anche la tempra e il progetto seguito sono nel salvataggio", Fabbrica.GradoTempra(Tempre.Lame) == 1 && Fabbrica.Seguita == "vetrata_cardinale", $"lame {Fabbrica.GradoTempra(Tempre.Lame)}, progetto '{Fabbrica.Seguita}'");
            Check("il cancello del Teatro si puo' costruire con le reliquie", Fabbrica.Albero.Unlocked("cancello_teatro"));
            Shot("05_ritorno");

            yield return AllWorks();
        }

        /// <summary>Tutte le opere in piedi: le vetrate dei boss, il rosone e il cleristorio est si vedono dalla navata (prima li copriva la parete interna), ogni festa guarda da un posto libero e, con
        /// -cattedraleshots, si fotografa a meta'.</summary>
        IEnumerator AllWorks()
        {
            var fd = Fd;
            var plenty = new List<(string, int)>();
            foreach (var r in Risorse.Tutte) plenty.Add((r.id, 999));
            Fabbrica.Banca.Deposit(Bundle.Of(plenty.ToArray()));
            for (bool more = true; more;)
            {
                more = false;
                foreach (var o in Opere.Elenco) if (!Fabbrica.InPiedi(o.id) && Fabbrica.Costruisci(o.id) == WorkTree.Check.Ok) more = true;
            }
            fd.HubBuilt(Opere.Of("rosone"));
            yield return WaitHub(60f);
            yield return new WaitForSeconds(0.5f);
            Physics.SyncTransforms();
            string covered = VetriCoperti(fd.cur);
            Check("con tutte le opere le vetrate dei boss, il rosone e il cleristorio si vedono dalla navata", Find<CantiereOpera>(_ => true) == null && covered.Length == 0, covered);
            string blocked = VeduteOccupate(fd.cur);
            Check("ogni festa guarda da un posto libero, senza niente davanti agli occhi", blocked.Length == 0, blocked);
            if (!Photos) yield break;
            foreach (var o in Opere.Elenco)
            {
                var party = OperaCompiuta.Avvia(fd.cur, o);
                if (party == null) continue;
                yield return new WaitForSeconds(2.8f);
                System.IO.Directory.CreateDirectory(TestPaths.Out("cattedrale/feste"));
                ShotCeremony("feste/" + o.id);
                if (party != null) Destroy(party.gameObject);
                yield return null;
                yield return null;
            }
        }

        /// <summary>Le finestre alte della cattedrale (le vetrate dei boss, il cleristorio est, il rosone): guardandole dalla navata si arriva al vetro, a meta' dello spessore del muro, e non alla parete.
        /// Vuoto se si vedono tutte.</summary>
        public static string VetriCoperti(FloorInstance floor)
        {
            var bad = new System.Text.StringBuilder();
            var frame = floor != null && floor.frame != null ? floor.frame.position : Vector3.zero;
            void Look(string what, Vector3 from, Vector3 glass, int axis)
            {
                Vector3 a = from + frame, d = glass + frame - a;
                if (!Physics.Raycast(a, d.normalized, out var hit, d.magnitude + 0.5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) bad.Append($" [{what}: niente]");
                else if (Mathf.Abs((hit.point - frame)[axis] - glass[axis]) > 0.08f) bad.Append($" [{what}: {hit.collider.name} a {(hit.point - frame)[axis]:F2} invece di {glass[axis]:F2}]");
            }
            foreach (int dm in HubPlan.VetrateZ)
            {
                float z = dm * 0.1f;
                Look($"vetrata ovest a {z:F1}", new Vector3(18f, 5f, z), new Vector3(12f, 9.6f, z), 0);
                Look($"finestra est a {z:F1}", new Vector3(18f, 5f, z), new Vector3(24f, 9.6f, z), 0);
            }
            Look("rosone", new Vector3(18f, 5f, 30f), new Vector3(18f, 9.8f, 24f), 2);
            return bad.ToString();
        }

        /// <summary>Le vedute delle feste con l'occhio dentro qualcosa o con qualcosa a un palmo, all'inizio, a meta' e alla fine del percorso. Vuoto se sono tutte libere.</summary>
        public static string VeduteOccupate(FloorInstance floor)
        {
            var bad = new System.Text.StringBuilder();
            foreach (var o in Opere.Elenco)
                foreach (float k in new[] { 0f, 0.5f, 1f })
                {
                    OperaCompiuta.Veduta(floor, o.id, k, out var eye, out var look);
                    if (Physics.CheckSphere(eye, 0.15f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) bad.Append($" [{o.id} a {k}: l'occhio e' dentro qualcosa]");
                    else if (Physics.Linecast(eye, Vector3.Lerp(eye, look, 0.3f), out var hit, HotelNav.EnvMask, QueryTriggerInteraction.Ignore)) bad.Append($" [{o.id} a {k}: {hit.collider.name} a {hit.distance:F1} m dagli occhi]");
                }
            return bad.ToString();
        }

        /// <summary>La festa delle volte nella cattedrale ferma (le sonde dei riflessi si fotografano intanto): c'e', nasconde l'HUD, finisce da sola e ridà il gioco.</summary>
        IEnumerator VaultsParty(GameManager gm)
        {
            var party = OperaCompiuta.Corrente;
            var screen = gm.hud.GetComponent<Canvas>();
            Check("costruite le volte comincia la loro festa, senza l'HUD", party != null && party.Opera == "volte" && !screen.enabled && gm.player.invulnerable,
                $"festa {(party == null ? "nessuna" : party.Opera)}, hud {screen.enabled}, al sicuro {gm.player.invulnerable}");
            if (party != null) { yield return new WaitForSeconds(2.4f); ShotCeremony("02_festa_volte"); }
            float from = Time.realtimeSinceStartup;
            while (OperaCompiuta.Corrente != null && Time.realtimeSinceStartup - from < 20f) yield return null;
            yield return new WaitForSeconds(0.5f);
            Check("finita la festa si torna a giocare", OperaCompiuta.Corrente == null && screen.enabled && !gm.player.invulnerable && !GameMenu.Overlay && gm.player.alive,
                $"festa {OperaCompiuta.Corrente != null}, hud {screen.enabled}, al sicuro {gm.player.invulnerable}, interfaccia sopra {GameMenu.Overlay}");
        }

        /// <summary>La Fabbrica dal leggio del registro: il colpo del maestro (tre centri e tre a vuoto), una tempra lasciata al maestro, la commissione di un banco, il progetto seguito.</summary>
        IEnumerator WorkshopChecks(GameManager gm)
        {
            var h = gm.hud;
            var book = Find<RegistroFabbrica>(_ => true);
            if (book != null) yield return Use(book, "registro della Fabbrica");
            Check("il registro apre la Fabbrica sulla pianta delle opere", h.FabbricaIsOpen && h.FabbricaPageIndex == 0 && !h.FabbricaOpere.Asking, h.FabbricaIsOpen ? $"pagina {h.FabbricaPageIndex}" : "chiusa");
            yield return new WaitForSeconds(0.4f);
            Shot("02b_pianta");

            h.SelectFabPage(2);
            var forge = h.FabbricaOfficina;
            var box = Ricette.Of("ric_carillon");
            Fabbrica.Banca.Deposit(box.ingredienti);
            forge.Select(h, box.id);
            yield return new WaitForSeconds(0.4f);
            Shot("02c_officina");
            int wood = Fabbrica.Banca.Get(Risorse.Legno), boxes = Fabbrica.Banca.Get(Rifornimenti.Carillon);
            bool started = forge.Start(h);
            Check("al lavoro si apre l'incudine, e non si paga ancora", started && forge.Forging && Fabbrica.Banca.Get(Risorse.Legno) == wood, h.FabbricaToast);
            yield return new WaitForSeconds(0.35f);
            forge.Strike(h, forge.ZoneCentre);
            yield return new WaitForSeconds(0.12f);
            Shot("02d_incudine");
            for (int i = 1; i < Colpo.Colpi; i++) { yield return new WaitForSeconds(0.55f); forge.Strike(h, forge.ZoneCentre); }
            Check("tre centri: il carillon e uno in piu', pagati una volta", forge.Finished && forge.Hits == Colpo.Colpi && Fabbrica.Banca.Get(Rifornimenti.Carillon) == boxes + 2 && Fabbrica.Banca.Get(Risorse.Legno) == wood - box.ingredienti[Risorse.Legno],
                $"centri {forge.Hits}, carillon {boxes} -> {Fabbrica.Banca.Get(Rifornimenti.Carillon)}; {h.FabbricaToast}");
            h.FabbricaConferma();

            var water = Ricette.Of("ric_acquasanta");
            Fabbrica.Banca.Deposit(water.ingredienti);
            forge.Select(h, water.id);
            int flasks = Fabbrica.Banca.Get(Rifornimenti.Acquasanta), bones = Fabbrica.Banca.Get(Risorse.Ossa);
            forge.Start(h);
            for (int i = 0; i < Colpo.Colpi; i++) { yield return new WaitForSeconds(0.55f); forge.Strike(h, 0f); }
            Check("tre colpi a vuoto: il lavoro si fa lo stesso, si paga e non c'e' premio", forge.Finished && forge.Hits == 0 && Fabbrica.Banca.Get(Rifornimenti.Acquasanta) == flasks + 1 && Fabbrica.Banca.Get(Risorse.Ossa) == bones - water.ingredienti[Risorse.Ossa],
                $"centri {forge.Hits}, ampolle {flasks} -> {Fabbrica.Banca.Get(Rifornimenti.Acquasanta)}; {h.FabbricaToast}");
            h.FabbricaConferma();

            var blades = Tempre.Of(Tempre.Lame);
            Fabbrica.Banca.Deposit(blades.costi[0]);
            forge.Select(h, blades.id);
            float damage = Fabbrica.DannoMul;
            bool done = forge.LetMaster(h);
            Check("la tempra delle lame, lasciata al maestro: il cinque per cento di danno in piu'", done && Fabbrica.GradoTempra(blades.id) == 1 && Mathf.Abs(Fabbrica.DannoMul - damage - 0.05f) < 1e-3f,
                $"grado {Fabbrica.GradoTempra(blades.id)}, danno {damage:F2} -> {Fabbrica.DannoMul:F2}; {h.FabbricaToast}");
            Fabbrica.Banca.Deposit(blades.costi[1]);
            Check("il secondo grado delle lame aspetta la Forgia", Fabbrica.PuoTemprare(blades.id) == Fabbrica.EsitoTempra.Chiusa, Fabbrica.PuoTemprare(blades.id).ToString());

            var cart = System.Array.Find(Listino.Banchi, b => b.id == "ossaio");
            var order = Fabbrica.Richiesta(cart);
            Fabbrica.Banca.Deposit(order.risorsa, order.quanti);
            int coins = Fabbrica.Banca.Get(Risorse.Oboli);
            bool delivered = h.OpenMarket(cart.id, order.id) && h.FabbricaConferma();
            Check("la commissione dell'ossaio si consegna dal suo banco e paga", delivered && Fabbrica.Banca.Get(Risorse.Oboli) == coins + order.oboli && Fabbrica.Mercato.Left(order.id) == 0,
                $"{order.quanti} {order.risorsa} per {order.oboli} oboli: {coins} -> {Fabbrica.Banca.Get(Risorse.Oboli)}; {h.FabbricaToast}");

            // l'avanzo: quello che nessun'opera ancora da fare chiede, al carro dell'ossaio, con due pressioni
            Fabbrica.Banca.Deposit(Risorse.Ossa, 600);
            var surplus = Fabbrica.AvanzoDi(cart, out int gain);
            int stored = Fabbrica.Banca.Get(Risorse.Ossa), paid = Fabbrica.Banca.Get(Risorse.Oboli), needed = 0;
            foreach (var o in Opere.Elenco) if (!Fabbrica.InPiedi(o.id)) needed += o.costo[Risorse.Ossa];
            bool asked = h.OpenMarket(cart.id, "avanzo") && h.FabbricaConferma() && Fabbrica.Banca.Get(Risorse.Ossa) == stored;
            bool sold = h.FabbricaConferma();
            Check("l'avanzo si vende alla seconda pressione e lascia tutto quello che le opere chiedono",
                asked && sold && gain > 0 && Fabbrica.Banca.Get(Risorse.Oboli) == paid + gain && Fabbrica.Banca.Get(Risorse.Ossa) == stored - surplus[Risorse.Ossa] && Fabbrica.Banca.Get(Risorse.Ossa) >= needed,
                $"ossa {stored} -> {Fabbrica.Banca.Get(Risorse.Ossa)} (le opere ne chiedono {needed}), oboli {paid} -> {Fabbrica.Banca.Get(Risorse.Oboli)} (attesi +{gain}); {h.FabbricaToast}");

            bool open = h.OpenWorks("vetrata_cardinale", true) && !h.FabbricaOpere.Asking;
            h.FabbricaConferma();
            Check("un'opera che non si puo' ancora costruire si segue come progetto", open && Fabbrica.Seguita == "vetrata_cardinale", $"aperta {open}, seguita '{Fabbrica.Seguita}'");
            h.CloseFabbrica(false);
            Check("chiusa la finestra si torna a giocare", !h.FabbricaIsOpen && !GameMenu.Overlay);
            yield return new WaitForSeconds(0.8f);
            Check("l'HUD mostra il progetto e quello che gli manca", h.ProjectShown == Opere.Of("vetrata_cardinale").nome && h.ProjectLines.Contains("reliquie"), $"'{h.ProjectShown}': {h.ProjectLines.Replace('\n', ' ')}");
            Shot("02e_progetto");
        }

        /// <summary>Salva a meta' del primo livello con un equipaggiamento riconoscibile, azzera tutto come in una sessione nuova e riprende: ogni cosa
        /// deve tornare com'era, il file si consuma e la ripresa non conta un livello sceso ne' una spedizione in piu'.</summary>
        IEnumerator RunSaveChecks(FloorDirector fd, GameManager gm)
        {
            var owner = Fabbrica.Proprietario;
            Check("la spedizione ha un personaggio a cui salvarsi", owner != null);
            if (owner == null) yield break;
            var pl = gm.player;
            int ar = WeaponDefs.IndexOf("ar9_malleus"), pistol = WeaponDefs.IndexOf("p9_pieta");
            pl.PerkState.Add(PerkId.DoppioColpo);
            pl.weapon.Equip(ar);
            pl.weapon.mag = 5; pl.weapon.reserve = 42;
            Equipment.Ensure(pl);
            Equipment.I.grenades = 3; Equipment.I.lures = 2; Equipment.I.mines = 0;
            pl.Arcana.Witch = 1u << 12; pl.Arcana.SelectedSpell = 12; pl.Arcana.Essence = 77f;
            int score = gm.score, seed = fd.runSeed, floor = fd.floor, branch = Fabbrica.Ramo;
            int descended = Fabbrica.D.livelliScesi, trips = Fabbrica.D.spedizioni, deaths = Fabbrica.D.morti;
            var pack = Fabbrica.Spedizione.Carried.Snapshot();

            // un'area comprata in questo livello: le porte pagate non devono richiudersi con la ripresa (i punti spesi non tornano)
            var doors = RoomAccessDoors.I;
            int bought = -1, openBefore = 0;
            if (doors != null)
            {
                foreach (var room in fd.cur.plan.rooms) if (bought < 0 && doors.Access.CanBuy(doors.Access.StartRoom, room.id)) bought = room.id;
                if (bought >= 0) doors.ApplySnapshot(new List<int>(doors.Access.OpenRooms) { bought }, true);
                openBefore = doors.Access.OpenRooms.Count;
            }
            Check("un'area di questo livello e' comprata (le sue porte sono su)", doors != null && bought >= 0 && doors.Access.IsOpen(bought) && openBefore >= 2, $"area {bought}, {openBefore} aperte");

            Check("tra un'ondata e l'altra si puo' salvare", fd.CanSuspend, fd.SuspendProblem ?? "");
            bool saved = fd.SuspendExpedition(out string problem);
            Check("la spedizione si salva nel file del personaggio", saved && Roster.HasRun(owner), problem ?? "");
            Check("salvare non e' morire: nessuna spedizione aperta, nessuna morte, nessuna risalita", !Fabbrica.Spedizione.Active && Fabbrica.D.morti == deaths && Fabbrica.D.estrazioni == 0);
            var run = Roster.SuspendedRun(owner);
            Check("il file dice dove, con cosa e con quanti punti", run != null && run.floor == floor && run.seed == seed && run.branch == branch && run.score == score &&
                RunSave.ToBundle(run.carried).Equals(pack), run != null ? $"livello {run.floor}, seme {run.seed}, {run.score} punti, zaino [{RunSave.ToBundle(run.carried)}]" : "nessun file");
            Check("armi, perk, magie e lanci sono nel file", run != null && run.state.Has("weapons") && run.state.Has("perks") && run.state.Has("magic") && run.state.Has("equipment"));
            var savedAreas = run != null ? run.state.Get("areas") : null;
            Check("le aree comprese sono nel file", savedAreas != null && savedAreas.Get("open") != null && savedAreas.Get("open").Count == openBefore && savedAreas.Int("rooms") == fd.cur.plan.rooms.Count,
                savedAreas != null && savedAreas.Get("open") != null ? $"{savedAreas.Get("open").Count} aperte su {savedAreas.Int("rooms")} stanze" : "nessuna chiave");
            if (run == null) yield break;

            // come in una sessione nuova: pistola di partenza, niente perk ne' magie, niente punti, niente lanci
            pl.weapon.ResetLoadout(); pl.PerkState.ResetRun(); pl.Arcana.ResetRun(); Equipment.I.ResetRun(0, 0, 0); gm.score = 0;
            Check("prima di riprendere e' tutto da capo", pl.weapon.CurrentIndex == pistol && !pl.weapon.Owns(ar) && Perks.Count == 0 && !pl.Arcana.HasW(12) && gm.score == 0);
            Check("la ripresa parte", fd.ResumeExpedition(run));
            yield return new WaitForSeconds(0.2f);
            yield return WaitLevel(floor);

            Check("si e' allo stesso livello, con lo stesso seme", fd.floor == floor && fd.runSeed == seed && !fd.InHub && fd.cur != null, $"livello {fd.floor}, seme {fd.runSeed}");
            Check("lo zaino e' quello di prima e la spedizione e' aperta", Fabbrica.Spedizione.Active && Fabbrica.Spedizione.Carried.Snapshot().Equals(pack) && Fabbrica.Ramo == branch,
                Fabbrica.Spedizione.Carried.Snapshot().ToString());
            Check("i punti sono quelli di prima", gm.score == score, $"{gm.score} invece di {score}");
            Check("il perk e' tornato", Perks.Has(PerkId.DoppioColpo));
            Check("le due armi sono tornate, con le munizioni dell'arma in mano", pl.weapon.Owns(ar) && pl.weapon.Owns(pistol) && pl.weapon.CurrentIndex == ar && pl.weapon.mag == 5 && pl.weapon.reserve == 42,
                $"in mano {pl.weapon.Def.id}, {pl.weapon.mag}/{pl.weapon.reserve}");
            Check("i lanci sono contati come prima", Equipment.I.grenades == 3 && Equipment.I.lures == 2 && Equipment.I.mines == 0, $"{Equipment.I.grenades}/{Equipment.I.lures}/{Equipment.I.mines}");
            Check("la magia scelta e l'essenza sono tornate", pl.Arcana.HasW(12) && pl.Arcana.SelectedSpell == 12 && pl.Arcana.Essence > 70f, $"essenza {pl.Arcana.Essence:F1}");
            var after = RoomAccessDoors.I;
            bool doorsUp = after != null;
            if (after != null) foreach (var d in after.Doors) if (after.Access.IsOpen(d.Opening.a) && after.Access.IsOpen(d.Opening.b) && !d.Shutter.IsUp) doorsUp = false;
            Check("l'area comprata e' ancora aperta, con le sue porte su", after != null && bought >= 0 && after.Access.IsOpen(bought) && after.Access.OpenRooms.Count == openBefore && doorsUp,
                $"{(after != null ? after.Access.OpenRooms.Count : -1)} aperte (erano {openBefore}), area {bought}, porte su {doorsUp}");
            Check("il file e' stato consumato: si riprende una volta sola", !Roster.HasRun(owner));
            Check("riprendere non conta una discesa ne' una spedizione in piu'", Fabbrica.D.livelliScesi == descended && Fabbrica.D.spedizioni == trips, $"scese {Fabbrica.D.livelliScesi} (erano {descended}), spedizioni {Fabbrica.D.spedizioni} (erano {trips})");
            Check("la spedizione ripresa ricorda l'ondata superata", run.state.Has("noWaveYet") && Fabbrica.OndataFatta, $"nel file {(run.state.Has("noWaveYet") ? run.state.Bool("noWaveYet").ToString() : "niente")}, ripresa {Fabbrica.OndataFatta}");
        }

        /// <summary>"Ricomincia dalla cattedrale" (RunSave.Discard): lo zaino sospeso conta come una morte, il file non si distrugge.</summary>
        IEnumerator DiscardChecks()
        {
            var owner = Fabbrica.Proprietario;
            if (owner == null) { Check("c'e' un personaggio a cui abbandonare la spedizione", false); yield break; }
            var made = new RunRecord { branch = 0, floor = 2, score = 900, carried = RunSave.FromBundle(Bundle.Of((Risorse.Ossa, 10), (Risorse.Legno, 4))) };
            Check("una spedizione sospesa a mano si scrive", Roster.SaveRun(owner, made) && Roster.HasRun(owner));
            int deaths = Fabbrica.D.morti, ossa = Fabbrica.Banca.Get(Risorse.Ossa);
            RunSave.Discard(owner, Roster.SuspendedRun(owner));
            var lost = Fabbrica.Spoglie(0);
            Check("abbandonarla vale una morte: meta' delle comuni salve, il resto nelle spoglie", Fabbrica.D.morti == deaths + 1 && Fabbrica.Banca.Get(Risorse.Ossa) == ossa + 5 && lost[Risorse.Ossa] == 5 && !Fabbrica.Spedizione.Active,
                $"morti {deaths}->{Fabbrica.D.morti}, ossa in magazzino {ossa}->{Fabbrica.Banca.Get(Risorse.Ossa)}, spoglie [{lost}]");
            Check("il file non c'e' piu' e ne resta una copia in consumed", !Roster.HasRun(owner) && File.Exists(Path.Combine(Roster.Folder, "runs", "consumed", owner.id + ".json")));
        }

        IEnumerator ShotFrom(Vector3 from, Vector3 target, string name)
        {
            var pl = Gm.player;
            from.y = 0.06f;
            pl.Teleport(from);
            yield return null;
            Vector3 d = target - pl.cam.position;
            pl.yaw = Mathf.Atan2(d.x, d.z);
            pl.pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude);
            yield return new WaitForSeconds(0.4f);
            Shot(name);
        }

        IEnumerator Descend(int ramo)
        {
            yield return WaitHub();
            var gate = Find<CancelloRamo>(g => g.ramo == ramo);
            if (gate == null) { Check("cancello del ramo " + ramo, false); yield break; }
            gate.Use();
            yield return WaitLevel(Rami.Piano(ramo, 1));
        }

        /// <summary>Un nemico vicino al giocatore, ucciso dalla prova (il bottino lo tira a sorte il gioco; forceNext lo garantisce).</summary>
        IEnumerator KillOneFor(Enemy.EnemyType type = Enemy.EnemyType.Monaco)
        {
            var pl = Gm.player;
            Vector3 at = pl.transform.position + pl.transform.forward * 2.5f;
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) at = hit.position;
            Catacombe.forceNext = true;
            var e = Enemy.Spawn(type, at);
            yield return new WaitForSeconds(0.3f);
            if (e != null) e.Damage(999999f, e.transform.position + Vector3.up, false, true);
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator Collect()
        {
            foreach (var p in new List<RisorsaPickup>(RisorsaPickup.Live))
            {
                if (p == null || p.spoglie) continue;
                Gm.player.Teleport(p.transform.position + Vector3.up * 0.1f);
                yield return new WaitForSeconds(0.9f);
            }
        }
    }
}
#endif
