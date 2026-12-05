#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using PryingEyes.Testing;
using UnityEngine;

namespace PryingEyes.Deserto
{
    public sealed partial class DesertTest
    {
        /// <summary>-desertonly cantiere: il cantiere, le botteghe e l'officina della cattedrale in mezzo al deserto. Comincia dallo schermo nero della 0.10.2 (un'opera costruita con l'isola lontana
        /// dalla scalinata del primo giorno: la cattedrale rifatta aspettava la sabbia laggiu', dove non c'era piu' nessuno, fino al tetto di 25 secondi), poi la festa di un'opera, il mercato, il
        /// colpo del maestro, i ceri e l'alba, il progetto seguito; alla fine tutte le opere in piedi e il posto da cui ogni festa guarda (con -desertshots, una foto per opera).</summary>
        IEnumerator FarBuild()
        {
            var fd = Fd; var pl = Pl; var isl = Isl;
            Check("cantiere: la partita ha l'isola volante", isl != null && isl.Hub != null);
            if (isl == null || isl.Hub == null) yield break;
            Time.timeScale = 1f;
            isl.JumpTo(900f);
            yield return null;
            pl.Teleport(isl.SpawnWorld() + Vector3.up * 0.05f);
            yield return new WaitForSeconds(6f);
            Check("cantiere: l'isola e' lontana dalla scalinata del primo giorno", Flat(isl.Position, Vector3.zero) > 300f, $"a {Flat(isl.Position, Vector3.zero):F0} m");
            Equipment.Ensure(pl).grenades = 0;          // la Fonte le deve rimettere
            Fabbrica.Banca.Deposit(Opere.Of("fonte").costo);
            var site = FindOne<CantiereOpera>(s => s.opera == "fonte");
            Check("cantiere: il cantiere della fonte c'e'", site != null, site == null ? "nessuno" : site.Prompt ?? "senza scritta");
            if (site == null) yield break;
            yield return BuildWithF(site, "cantiere: la fonte, con l'isola lontana", isl.Position.y + 0.06f, "cantiere_01_domanda");
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 40f && (fd.transitioning || Gm.hud.ScreenCover > 0.5f)) yield return null;
            float blind = Time.realtimeSinceStartup - t0;
            Check("cantiere: costruita l'opera lo schermo torna a vedere in meno di 5 secondi", Fabbrica.Costruita("fonte") && blind < 5f, $"costruita {Fabbrica.Costruita("fonte")}, cieco per {blind:F1} s");
            yield return new WaitForSeconds(1.5f);
            Check("cantiere: dopo la ricostruzione si sta ancora sull'isola", isl.Carries(pl.transform.position), isl.LocalOf(pl.transform.position).ToString("F1"));
            Check("cantiere: nel deserto la Fonte riempie subito le ampolle", Fabbrica.AcquasantaMinima >= 3 && Equipment.Ensure(pl).grenades >= Fabbrica.AcquasantaMinima, $"ampolle {Equipment.Ensure(pl).grenades}");
            yield return CeremonyInFlight();
            yield return MarketInTheSand();
            yield return WorkshopInTheSand();
            yield return CandlesAndDawn();
            yield return FollowedProject();
            yield return CeremonyViews();
        }

        /// <summary>F su un cantiere apre la Fabbrica sulla pianta con la domanda gia' aperta; la conferma costruisce, come col tasto.</summary>
        IEnumerator BuildWithF(CantiereOpera site, string what, float floorY = 0.06f, string shot = null)
        {
            string id = site.opera;
            yield return UseWithF(site, what, floorY);
            var h = Gm.hud;
            Check(what + ": si apre la pianta con la domanda su quest'opera", h.FabbricaIsOpen && h.FabbricaPageIndex == 0 && h.FabbricaOpere.Asking && h.FabbricaOpere.Selected == id,
                h.FabbricaIsOpen ? $"pagina {h.FabbricaPageIndex}, opera {h.FabbricaOpere.Selected}, domanda {h.FabbricaOpere.Asking}" : "finestra chiusa");
            if (shot != null) { yield return new WaitForSeconds(0.4f); Shot(shot); }
            h.FabbricaConferma();
        }

        /// <summary>La festa dell'opera (le prove la chiedono apposta): le volte, dal cantiere con F. La cattedrale si rifa' nel velo d'oro, la camera va a guardarle, poi tutto torna a chi gioca.</summary>
        IEnumerator CeremonyInFlight()
        {
            var fd = Fd; var pl = Pl; var isl = Isl;
            Fabbrica.Banca.Deposit(Opere.Of("volte").costo);
            var site = FindOne<CantiereOpera>(s => s.opera == "volte");
            Check("cantiere: il cantiere delle volte c'e'", site != null);
            if (site == null) yield break;
            int score = Gm.score;
            godMode = false;                    // si vede se la festa ripara davvero chi guarda
            OperaCompiuta.NelleProve = true;
            yield return BuildWithF(site, "cantiere: le volte", isl.Position.y + 0.06f);
            Check("cantiere: nel deserto le volte danno subito i loro 250 punti", Gm.score == score + 250, $"{score} -> {Gm.score}");
            float t0 = Time.realtimeSinceStartup;
            while (OperaCompiuta.Corrente == null && Time.realtimeSinceStartup - t0 < 40f) yield return null;
            var party = OperaCompiuta.Corrente;
            Check("cantiere: costruita un'opera comincia la sua festa", party != null && party.Opera == "volte", party == null ? $"nessuna festa dopo {Time.realtimeSinceStartup - t0:F0} s" : party.Opera);
            OperaCompiuta.NelleProve = false;
            if (party != null)
            {
                yield return new WaitForSeconds(2.4f);
                var screen = Gm.hud.GetComponent<Canvas>();
                Check("cantiere: durante la festa l'HUD sparisce e chi guarda e' al sicuro", party != null && !screen.enabled && pl.invulnerable, $"festa {party != null}, hud {screen.enabled}, al sicuro {pl.invulnerable}");
                if (party != null)
                {
                    var room = fd.cur.RoomAt(party.Eye);
                    Check("cantiere: la festa delle volte guarda dalla navata, sull'isola", room != null && room.id == HubPlan.Navata, $"occhio {isl.LocalOf(party.Eye):F1}, stanza {(room == null ? "nessuna" : room.label)}");
                    ShotCeremony("cantiere_05_festa");
                }
                t0 = Time.realtimeSinceStartup;
                while (OperaCompiuta.Corrente != null && Time.realtimeSinceStartup - t0 < 20f) yield return null;
                yield return new WaitForSeconds(0.6f);
                Check("cantiere: finita la festa tornano l'HUD e i comandi, si e' di nuovo vulnerabili e sull'isola", OperaCompiuta.Corrente == null && screen.enabled && !pl.invulnerable && !GameMenu.Overlay && pl.alive && isl.Carries(pl.transform.position),
                    $"festa {OperaCompiuta.Corrente != null}, hud {screen.enabled}, al sicuro {pl.invulnerable}, interfaccia sopra {GameMenu.Overlay}, vivo {pl.alive}");
            }
            godMode = true;
        }

        void ShotCeremony(string name)
        {
            var party = OperaCompiuta.Corrente;
            if (!shots || party == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(TestPaths.Out("deserto/" + name + ".png")));
            renderFrame = Time.frameCount;
            party.Foto(cam => GameManager.CamShot(TestPaths.Out("deserto/" + name + ".png"), cam, true, 1600, 900));
        }

        static int Coins => Fabbrica.Banca.Get(Risorse.Oboli);

        /// <summary>Le botteghe nel deserto: quello che si compra finisce subito addosso, i punti si offrono all'offertorio per gli oboli, la commissione vale una volta, l'avanzo si vende con due pressioni.</summary>
        IEnumerator MarketInTheSand()
        {
            var h = Gm.hud; var eq = Equipment.Ensure(Pl); var isl = Isl;
            eq.mines = 0;
            Fabbrica.Banca.Deposit(Risorse.Oboli, 300);
            var stall = FindOne<BancoOfferta>(b => b.offerta == "rif_mina");
            Check("cantiere: l'armaiolo ha la mina sul banco", stall != null);
            if (stall == null) yield break;
            yield return UseWithF(stall, "cantiere: la mina sul banco dell'armaiolo", isl.Position.y + 0.06f);
            Check("cantiere: il banco apre le botteghe dell'armaiolo con la mina scelta", h.FabbricaIsOpen && h.FabbricaPageIndex == 1 && h.FabbricaBotteghe.Bench == "armaiolo" && h.FabbricaBotteghe.Selected == "rif_mina",
                h.FabbricaIsOpen ? $"pagina {h.FabbricaPageIndex}, {h.FabbricaBotteghe.Bench}, {h.FabbricaBotteghe.Selected}" : "finestra chiusa");
            yield return new WaitForSeconds(0.4f);
            Shot("cantiere_02_botteghe");
            int price = Fabbrica.Mercato.Get("rif_mina").Price[Risorse.Oboli], before = Coins;
            h.FabbricaConferma();
            Check("cantiere: comprata, la mina e' subito addosso e non resta in magazzino", Coins == before - price && eq.mines == 1 && Fabbrica.Banca.Get(Rifornimenti.Mina) == 0,
                $"oboli {before} -> {Coins} (prezzo {price}), mine {eq.mines}, in magazzino {Fabbrica.Banca.Get(Rifornimenti.Mina)}; {h.FabbricaToast}");

            // i punti di partenza restano a chi gioca: con un punto meno del versamento oltre quelli l'offertorio non prende niente
            Gm.score = Fabbrica.PuntiIniziali + Listino.Elemosina - 1;
            int kept = Gm.score; before = Coins;
            bool shut = h.OpenMarket("armaiolo", "offertorio") && !h.FabbricaConferma() && Gm.score == kept && Coins == before;
            Check("cantiere: l'offertorio non prende i punti di partenza", shut, $"di partenza {Fabbrica.PuntiIniziali}, punti {kept} -> {Gm.score}, oboli {before} -> {Coins}; {h.FabbricaToast}");
            yield return new WaitForSeconds(0.4f);
            Shot("cantiere_02b_offertorio");

            Gm.score = Fabbrica.PuntiIniziali;
            Gm.AddPoints(1000);
            int score = Gm.score; before = Coins;
            bool open = h.OpenMarket("armaiolo", "offertorio") && h.FabbricaBotteghe.Selected == "offertorio";
            h.FabbricaConferma();
            Check("cantiere: l'offertorio fa di 500 punti 33 oboli", open && Gm.score == score - Listino.Elemosina && Coins == before + Listino.OboliDaPunti(Listino.Elemosina, Listino.ElemosinaOgni),
                $"aperto {open}, punti {score} -> {Gm.score}, oboli {before} -> {Coins}; {h.FabbricaToast}");

            var armoury = System.Array.Find(Listino.Banchi, b => b.id == "armaiolo");
            var order = Fabbrica.Richiesta(armoury);
            Fabbrica.Banca.Deposit(order.risorsa, order.quanti);
            before = Coins; int had = Fabbrica.Banca.Get(order.risorsa);
            h.OpenMarket("armaiolo", order.id);
            h.FabbricaConferma();
            bool paid = Coins == before + order.oboli && Fabbrica.Banca.Get(order.risorsa) == had - order.quanti;
            Check("cantiere: la commissione dell'armaiolo si consegna e paga", paid, $"{order.quanti} {order.risorsa} per {order.oboli} oboli: oboli {before} -> {Coins}, {order.risorsa} {had} -> {Fabbrica.Banca.Get(order.risorsa)}; {h.FabbricaToast}");
            Fabbrica.Banca.Deposit(order.risorsa, order.quanti);
            before = Coins;
            h.FabbricaConferma();
            Check("cantiere: la stessa commissione non si consegna due volte nello stesso giro", Coins == before && Fabbrica.Mercato.Left(order.id) == 0, h.FabbricaToast);

            Fabbrica.Banca.Deposit(Risorse.Ossa, 600);
            var bones = System.Array.Find(Listino.Banchi, b => b.id == "ossaio");
            var spare = Fabbrica.AvanzoDi(bones, out int gain);
            before = Coins; had = Fabbrica.Banca.Get(Risorse.Ossa);
            h.OpenMarket("ossaio", "avanzo");
            h.FabbricaConferma();
            bool asked = Coins == before;
            h.FabbricaConferma();
            var left = Progetto.Avanzo(Opere.Elenco, Fabbrica.InPiedi, Fabbrica.Banca.Get);
            Check("cantiere: 'vendi l'avanzo' chiede conferma, poi vende solo quello che nessuna opera ancora da fare richiede", asked && gain > 0 && spare[Risorse.Ossa] > 0 && Coins == before + gain && Fabbrica.Banca.Get(Risorse.Ossa) == had - spare[Risorse.Ossa] && left[Risorse.Ossa] < 10,
                $"chiede {asked}, venduto [{spare}] per {gain}: oboli {before} -> {Coins}, ossa {had} -> {Fabbrica.Banca.Get(Risorse.Ossa)}, avanzo rimasto [{left}]");
            h.CloseFabbrica(false);
            Check("cantiere: chiusa la finestra si torna a giocare", !h.FabbricaIsOpen && !GameMenu.Overlay);
        }

        /// <summary>L'officina: il colpo del maestro (tre centri danno un pezzo in piu') e una tempra lasciata al maestro, che nel deserto vale subito.</summary>
        IEnumerator WorkshopInTheSand()
        {
            var h = Gm.hud; var pl = Pl; var eq = Equipment.Ensure(pl);
            eq.mines = 0;
            var recipe = Ricette.Of("ric_mina");
            Fabbrica.Banca.Deposit(recipe.ingredienti);
            Check("cantiere: la Fabbrica si apre sull'officina", h.OpenFabbrica(2) && h.FabbricaPageIndex == 2);
            var forge = h.FabbricaOfficina;
            forge.Select(h, recipe.id);
            yield return new WaitForSeconds(0.4f);
            Shot("cantiere_03_officina");
            int steel = Fabbrica.Banca.Get(Risorse.Acciaio), ember = Fabbrica.Banca.Get(Risorse.Brace);
            bool started = forge.Start(h);
            Check("cantiere: al lavoro si apre l'incudine e non si paga ancora niente", started && forge.Forging && Fabbrica.Banca.Get(Risorse.Acciaio) == steel, $"{forge.Selected}, aperta {forge.Forging}; {h.FabbricaToast}");
            yield return new WaitForSeconds(0.35f);
            forge.Strike(h, forge.ZoneCentre);
            yield return new WaitForSeconds(0.12f);
            Shot("cantiere_04_incudine");
            for (int i = 1; i < Colpo.Colpi; i++) { yield return new WaitForSeconds(0.55f); forge.Strike(h, forge.ZoneCentre); }
            Check("cantiere: tre centri: la mina e una in piu', pagate una volta e subito addosso", forge.Finished && forge.Hits == Colpo.Colpi && eq.mines == 2 && Fabbrica.Banca.Get(Rifornimenti.Mina) == 0 &&
                Fabbrica.Banca.Get(Risorse.Acciaio) == steel - recipe.ingredienti[Risorse.Acciaio] && Fabbrica.Banca.Get(Risorse.Brace) == ember - recipe.ingredienti[Risorse.Brace],
                $"finita {forge.Finished}, centri {forge.Hits}, mine {eq.mines}, acciaio {steel} -> {Fabbrica.Banca.Get(Risorse.Acciaio)}; {h.FabbricaToast}");
            h.FabbricaConferma();
            Check("cantiere: avanti, e si torna alla lista dei lavori", !forge.Forging && h.FabbricaIsOpen);

            var leather = Tempre.Of(Tempre.Cuoio);
            Fabbrica.Banca.Deposit(leather.costi[0]);
            forge.Select(h, Tempre.Cuoio);
            int grade = Fabbrica.GradoTempra(Tempre.Cuoio);
            pl.hp = pl.MaxHp;
            float max = pl.MaxHp;
            bool done = forge.LetMaster(h);
            Check("cantiere: la tempra del cuoio, lasciata al maestro, vale subito: dieci di vita in piu', e piena", done && Fabbrica.GradoTempra(Tempre.Cuoio) == grade + 1 && pl.MaxHp >= max + 9.9f && pl.hp >= pl.MaxHp - 0.5f,
                $"grado {grade} -> {Fabbrica.GradoTempra(Tempre.Cuoio)}, vita {max:F0} -> {pl.MaxHp:F0} (ne hai {pl.hp:F0}); {h.FabbricaToast}");
            Check("cantiere: il secondo grado del cuoio aspetta l'Ossario", Fabbrica.PuoTemprare(Tempre.Cuoio) == Fabbrica.EsitoTempra.Chiusa, Fabbrica.PuoTemprare(Tempre.Cuoio).ToString());
            h.CloseFabbrica(false);
        }

        /// <summary>I ceri dell'altare valgono subito nel deserto e fino all'alba; a mezzanotte il regista del deserto rinnova il mercato (DesertDirector.NewDay).</summary>
        IEnumerator CandlesAndDawn()
        {
            var fd = Fd; var isl = Isl; var eq = Equipment.Ensure(Pl);
            Fabbrica.Banca.Deposit(Opere.Of("altare").costo);
            var made = Fabbrica.Costruisci("altare");
            fd.HubBuilt(Opere.Of("altare"));
            yield return WaitHub(60f);
            var candles = FindObjectsByType<CeroBenedizione>(FindObjectsSortMode.None);
            Check("cantiere: costruito l'altare, davanti ci sono i tre ceri", made == WorkTree.Check.Ok && candles.Length == 3, $"{made}, {candles.Length} ceri");
            if (candles.Length == 0) yield break;
            var candle = candles[0];
            yield return UseWithF(candle, "cantiere: un cero dell'altare", isl.Position.y + 0.06f);
            Check("cantiere: nel deserto il cero acceso vale subito", Fabbrica.Benedizione == candle.benedizione, $"acceso '{Fabbrica.D.benedizione}', vale '{Fabbrica.Benedizione}'");
            int round = Fabbrica.NumeroGiro;
            Fabbrica.Banca.Deposit(Rifornimenti.Mina, 1);
            eq.mines = 0; eq.grenades = 0;
            DesertMode.Clock.day++;
            yield return WaitFor(() => Fabbrica.NumeroGiro > round, 3f);
            yield return null;
            Check("cantiere: passata la mezzanotte il mercato e' di un giro nuovo e il cero di ieri e' spento", Fabbrica.NumeroGiro == round + 1 && Fabbrica.D.benedizione == "", $"giro {round} -> {Fabbrica.NumeroGiro}, cero '{Fabbrica.D.benedizione}'");
            Check("cantiere: all'alba la Fonte riempie le ampolle e quello che aspettava in magazzino torna addosso", eq.grenades >= 3 && eq.mines == 1 && Fabbrica.Banca.Get(Rifornimenti.Mina) == 0,
                $"ampolle {eq.grenades}, mine {eq.mines}, in magazzino {Fabbrica.Banca.Get(Rifornimenti.Mina)}");
            var tonight = Fabbrica.Ceri();
            bool fresh = true;
            foreach (var c in FindObjectsByType<CeroBenedizione>(FindObjectsSortMode.None)) if (System.Array.IndexOf(tonight, c.benedizione) < 0 || c.Prompt == null || !c.Prompt.StartsWith("ACCENDI")) fresh = false;
            Check("cantiere: sull'altare ci sono i tre ceri del giro nuovo, spenti", fresh, string.Join(", ", tonight));
        }

        /// <summary>Il progetto: seguito dalla pianta, l'HUD dice che cosa manca sotto il magazzino, e dice quando c'e' tutto.</summary>
        IEnumerator FollowedProject()
        {
            var h = Gm.hud;
            // un magazzino con tutto: lo zaino dell'HUD ha tutte le sue righe e il progetto sta sotto (il caso piu' alto, da guardare nella foto)
            foreach (var r in new[] { Risorse.Reliquie, Risorse.Oscurita, Risorse.Fede, Risorse.Gemme }) if (Fabbrica.Banca.Get(r) == 0) Fabbrica.Banca.Deposit(r, 1);
            bool open = h.OpenWorks("rosone", true) && !h.FabbricaOpere.Asking && h.FabbricaOpere.Selected == "rosone";
            h.FabbricaConferma();
            Check("cantiere: la conferma su un'opera che non si puo' costruire la segue come progetto", open && Fabbrica.Seguita == "rosone", $"aperta {open}, seguita '{Fabbrica.Seguita}'");
            yield return new WaitForSeconds(0.4f);
            Shot("cantiere_06_pianta");
            h.CloseFabbrica(false);
            yield return new WaitForSeconds(1f);
            Check("cantiere: l'HUD tiene d'occhio il progetto", h.ProjectShown == Opere.Of("rosone").nome && h.ProjectLines.Contains("mancano"), $"'{h.ProjectShown}': {h.ProjectLines.Replace('\n', ' ')}");
            Shot("cantiere_07_progetto_lungo");
            Fabbrica.Segui("vetrata_cardinale");
            yield return new WaitForSeconds(0.8f);
            Check("cantiere: cambiato progetto, l'HUD dice quanto manca alla vetrata", h.ProjectShown == Opere.Of("vetrata_cardinale").nome && h.ProjectLines.Contains("reliquie"), $"'{h.ProjectShown}': {h.ProjectLines.Replace('\n', ' ')}");
            Fabbrica.Banca.Deposit(Progetto.Mancano(Opere.Of("vetrata_cardinale").costo, Fabbrica.Totale));
            yield return new WaitForSeconds(1.2f);
            Check("cantiere: arrivato tutto, il progetto dice che si puo' costruire", h.ProjectLines.Contains("c'è tutto"), h.ProjectLines.Replace('\n', ' '));
            Shot("cantiere_08_progetto_pronto");
        }

        /// <summary>Tutte le opere in piedi: ogni festa guarda da un posto libero (non da dentro un muro, niente a un palmo dagli occhi) e, con -desertshots, si fotografa a meta'.</summary>
        IEnumerator CeremonyViews()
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
            int up = 0, all = 0;
            foreach (var o in Opere.Elenco) { all++; if (Fabbrica.InPiedi(o.id)) up++; }
            fd.HubBuilt(Opere.Of("rosone"));
            yield return WaitHub(90f);
            yield return new WaitForSeconds(0.5f);
            Check("cantiere: con tutte le opere la cattedrale si rifa' senza piu' cantieri", up == all && FindOne<CantiereOpera>(_ => true) == null, $"{up} di {all} opere");
            Physics.SyncTransforms();
            string covered = CattedraleTest.VetriCoperti(fd.cur), blocked = CattedraleTest.VeduteOccupate(fd.cur);
            Check("cantiere: le vetrate dei boss, il rosone e il cleristorio si vedono dalla navata", covered.Length == 0, covered);
            Check("cantiere: ogni festa guarda da un posto libero, senza niente davanti agli occhi", blocked.Length == 0, blocked);
            if (!shots) yield break;
            foreach (var o in Opere.Elenco)
            {
                var party = OperaCompiuta.Avvia(fd.cur, o);
                if (party == null) continue;
                yield return new WaitForSeconds(2.8f);
                ShotCeremony("feste/" + o.id);
                if (party != null) Destroy(party.gameObject);
                yield return null;
                yield return null;
            }
        }
    }
}
#endif
