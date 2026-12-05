using System.Collections;
using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Deserto;
using UnityEngine;
using UnityEngine.AI;

namespace PryingEyes.Proc
{
    /// <summary>Le due zone del gioco: la cattedrale (zona sicura, da ricostruire, con il mercato sul sagrato) e le catacombe sotto (i piani,
    /// divisi in rami). Da soli si parte dalla cattedrale; dalla cripta si sceglie il ramo, si scende di livello in livello e si risale con lo
    /// zaino: dalla scala d'ingresso tra un'ondata e l'altra, dopo il boss del terzo livello, o con la campanella del Campanile. Morire costa
    /// parte dello zaino (le spoglie restano nel primo livello del ramo). Le regole e i numeri stanno in Cattedrale/ (Fabbrica, Catalogo).</summary>
    public partial class FloorDirector
    {
        /// <summary>Si e' nella cattedrale (nessuna ondata, nessun nemico).</summary>
        public bool InHub { get; private set; }
        Fabbrica.Esito deathOutcome;            // calcolato alla morte (DeathPenalty), mostrato al ritorno nella cattedrale
        bool revealMaps;                        // la Mappa del cartografo: ogni livello della spedizione si vede tutto
        /// <summary>Una cattedrale che si rifa' (un'opera costruita): dove sta ogni giocatore (nell'ordine di Seats.Players) e se la cattedrale lo copre. Lo scrive RebuildHub, lo legge e lo azzera GoToHub:
        /// nello schermo condiviso la cattedrale si rifa' per tutti i posti e nessuno viene portato via da dove sta.</summary>
        List<(Vector3 at, float yaw, bool cover)> hubStay;
        bool hubRebuilding;                     // RebuildHub e' in corso (dalla dissolvenza alla fine di GoToHub)
        OperaDef hubAgain;                      // un'opera costruita mentre si rifaceva (HubBuilt): la cattedrale si rifa' ancora dopo
        PlayerController hubAgainBy;            // e chi l'ha costruita

        static readonly string[] CatacombLines =
        {
            "La scala scende più di quanto dovrebbe.",
            "Le ossa nelle nicchie sono state contate. Ne manca una.",
            "Qui sotto qualcuno ha costruito un albergo. E una chiesa. E poi li ha seppelliti.",
            "Le torce si accendono prima che tu arrivi.",
            "Sopra di te, lontano, suona la campana della tua cattedrale.",
            "Le catacombe ricordano chi è già sceso.",
            "L'aria sa di cera e di terra bagnata.",
            "Ogni cancello si apre solo verso il basso.",
        };

        /// <summary>Il tema di un piano nelle catacombe: quello del suo ramo (null nell'Abisso: a caso, come la Torre).</summary>
        public static Theme? ThemeOfFloor(int floor)
        {
            int t = Rami.Tutti[Rami.RamoDi(floor)].tema;
            if (t < 0) return null;
            // Safety net, not the normal path. The Guardaroba props (gu_*) reach the game through the kit saved in Torre.unity
            // (TorreBuilder.FillKit, run by BuildPlayer.Torre without -scriptsOnly), and the committed scene lists them. A scene saved
            // before they existed would make RoomKits.Prop draw grey boxes, so the branch then uses one of the three complete themes in
            // turn (same floor, same theme on every machine of a co-op game). If a test shows this fallback, the scene is stale:
            // regenerate it; PerfProbe -perfprops on a Guardaroba floor reports any prop that is still a grey box (SEGNAPOSTO).
            if ((Theme)t == Theme.Guardaroba && ProcKit.Prefab("gu_armadio") == null) return (Theme)(floor % 3);
            return (Theme)t;
        }

        /// <summary>Questo livello finisce risalendo alla cattedrale (il boss di un ramo, da soli). Nell'Abisso si scende sempre.</summary>
        bool ReturnsUp => Catacombe.Hub && floor >= 1 && Rami.LivelloDelBoss(floor) && Rami.RamoDi(floor) < Rami.Abisso;

        // ------------------------------------------------------------------ la cattedrale
        /// <summary>La cattedrale (o, nel deserto, il sagrato e la sabbia attorno). 'waitFor' e' il luogo del deserto in cui si esce da un dungeon (FloorDirector.Dungeon.cs): si resta al nero
        /// finche' il suo guscio non c'e', e la sabbia e la navmesh si aspettano nel punto 'keepAt' invece che in cima alla scalinata. 'compiuta' e' l'opera appena costruita: al posto della
        /// dissolvenza e del cartello c'e' la sua festa (Cattedrale/OperaCompiuta.cs).</summary>
        IEnumerator GoToHub(Fabbrica.Esito outcome, bool first, Vector3? keepAt = null, float keepYaw = 0f, string bannerHead = null, string bannerSub = null, Site waitFor = null, OperaDef compiuta = null)
        {
            bool party = compiuta != null && OperaCompiuta.Consentita;
            transitioning = true;
            gm = GameManager.I;
            SetInvulnerable(true);
            if (!first) { FadeAll(1f); }
            if (cur != null)
            {
                RoundDirector.I?.Disarm();
                Destroy(cur.root);
                var gone = cur.bounds;
                cur = null;
                if (DesertMode.Active)
                {
                    // la cattedrale si rifa' (un'opera costruita) ma il deserto resta com'e': via solo i pannelli senza padre (quelli dell'armeria;
                    // quelli dei luoghi sono figli del luogo). Le luci morte le toglie da sola la LightPool.
                    WallBuy.ClearUnparented();
                    DesertNav.Dirty(gone);
                }
                else
                {
                    Enemy.ClearAll();
                    Drops.NewFloor();
                    WallBuy.ClearAll();
                    Interact.Clear();
                    LightPool.Clear();
                    RisorsaPickup.ClearAll();
                }
                yield return null;
            }
            InHub = true;
            floor = 0;
            Fabbrica.Carica();
            Biblioteca.Clear();
            FloorMap.Clear(); map = null; System.Array.Clear(mapOpenA, 0, mapOpenA.Length);      // la cattedrale non ha la mappa (Proc/Map/FloorMap.cs)
            LightPool.Dim = 1f;
            exitOpen = false; lit = total = 0;
            bool desert = DesertMode.Active;
            // the flying island carries the cathedral (Scripts/Deserto/DesertIslandBody.cs): the cathedral is made where its plan is the world's, as all the code that makes it expects, and carried up once done
            var isl = desert && DesertIslandBody.Active ? DesertIslandBody.I : null;
            var plan = HubPlan.Build(Fabbrica.InPiedi, desert);
            var faults = HubPlan.Validate(plan);
            if (faults.Count > 0) Debug.LogWarning("[PryingEyes] cattedrale: " + string.Join("; ", faults));
            float t0 = Time.realtimeSinceStartup;
            if (isl != null) WallBuy.Capture = new List<WallBuy>();           // the panels of the armoury are made without a parent: they go up with it
            cur = FloorBuilder.Build(plan, null);
            if (desert)
            {
                if (isl != null) DesertCathedral.BuildIsland(cur); else DesertCathedral.Build(cur);      // basamento e scalinata sulla sabbia, o le torri sull'isola; poi leggii e altare (Scripts/Deserto)
                DesertCathedral.PlaceStations(cur);
            }
            // closed before the first pause: the places of the sand make panels of their own as they are built around the players, and one made in a frame between was carried up with the
            // cathedral (a weapon panel hanging in the sky 40 m off the island)
            var panels = WallBuy.Capture;
            WallBuy.Capture = null;
            Physics.SyncTransforms();
            yield return null;
            if (desert) { DesertNav.Dirty(cur.bounds); Desert?.SetCathedral(cur); }      // la navmesh del deserto segue il giocatore e comprende la cattedrale (DesertNav.cs)
            else HotelNav.Rebuild(cur.bounds, cur.propRoots);
            ApplyLook(plan, 1);
            if (desert) DesertSky.I?.Resync();          // ApplyLook ha scritto l'esposizione di una stanza: il cielo la riscrive
            Power.Reset(null);
            LightShafts.Build(cur);
            if (isl != null)
            {
                yield return RoomProbes.Bake(cur);            // le sonde si cuociono dove il piano e' il mondo; poi la cattedrale sale sull'isola
                isl.Dock(cur, panels);
                DesertNav.Dirty(cur.bounds);                  // e la sabbia all'origine dimentica che c'e' stata
            }
            else StartCoroutine(RoomProbes.Bake(cur));
            Seats.Players(everyone);
            // in cooperativa nel deserto ognuno nasce al suo posto sulla scalinata, a fianco degli altri (non sulla stessa mattonella)
            float slotShift = desert && Coop.Active ? (Coop.Slot - 1.5f) * 0.9f : 0f;
            // una ricostruzione nel deserto (RebuildHub) sa dove sta ognuno: nello schermo condiviso resta dov'era, invece di portare tutti i posti accanto a chi ha costruito
            var stay = desert && keepAt.HasValue && hubStay != null && hubStay.Count == everyone.Count ? hubStay : null;
            if (GameManager.autoTest && desert && keepAt.HasValue)
                Debug.Log($"[PryingEyes] cattedrale: si rifa' per {everyone.Count} giocatori, " + (stay == null ? "tutti accanto a chi ha costruito" : "ognuno resta dov'era (" + string.Join(", ", stay.ConvertAll(e => e.cover ? "dentro" : "lontano")) + ")"));
            hubStay = null;
            for (int i = 0; i < everyone.Count; i++)
            {
                var one = everyone[i];
                // chi sta fuori dalla cattedrale che si rifa' (un altro posto, lontano sulla sabbia) non si tocca, nemmeno con SetSpawn che oltre a segnare dove si rinasce porta il giocatore li';
                // il suo punto di rinascita e' gia' quello di sempre (sulla scalinata, o sul sagrato dell'isola, che si ricorda dove sta: PlayerController.SetSpawn)
                if (stay != null && !stay[i].cover) continue;
                // nel deserto si nasce in cima alla scalinata, a guardare la sabbia (yaw e' in radianti: pi greco = verso -z); sull'isola, sul sagrato, nel punto di casa dell'isola
                Vector3 home = isl != null ? isl.SpawnWorld(slotShift) : new Vector3(18f + slotShift, 0.06f, 2.2f);
                Vector3 spot = keepAt ?? (desert ? home : new Vector3(HubPlan.SpawnX, 0.06f, HubPlan.SpawnZ));
                if (desert && keepAt.HasValue)
                {
                    // una ricostruzione lascia dove si era, ma la rinascita resta in cima alla scalinata: dopo una morte non ci si ritrova in fondo alla navata
                    one.SetSpawn(SideBySide(home, Vector3.forward, i, everyone.Count));
                    one.Teleport(stay != null ? stay[i].at : SideBySide(spot, Vector3.forward, i, everyone.Count));          // con 'stay' chi stava dentro torna sul pavimento nuovo, esattamente dov'era
                }
                else one.SetSpawn(SideBySide(spot, Vector3.forward, i, everyone.Count));
                one.yaw = stay != null ? stay[i].yaw : keepAt.HasValue ? keepYaw : desert ? Mathf.PI : 0f;
                one.pitch = 0f;
            }
            playerRoom = cur.RoomAt(gm.player.transform.position);
            ShowHubHud();
            if (party) { }                                                              // il nome e l'effetto li dice la festa
            else if (outcome != null) Seats.ForHuds(h => h.Banner(outcome.Titolo, outcome.Riga()));
            else if (bannerHead != null) Seats.ForHuds(h => h.Banner(bannerHead, bannerSub ?? ""));
            else Seats.ForHuds(h => h.Banner("La Cattedrale", Fabbrica.Albero.BuiltCount == 0 ? "Un rudere sopra le catacombe. Ricostruiscila con quello che trovi laggiù." : "La tua cattedrale"));
            RefreshObjective();
            Debug.Log($"[PryingEyes] cattedrale costruita in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms: {Fabbrica.Albero.BuiltCount}/{Fabbrica.Albero.All.Count} opere, {LightPool.Count} luci");
            // si resta al nero finche' la sabbia attorno a dove si e' non c'e': davanti al cancello del dungeon, dove si stava (una cattedrale che si rifa') o dove si e' appena nati. Il punto e' sempre
            // quello del giocatore: con l'isola volante puo' essere lontanissimo dalla scalinata del primo giorno, e aspettare li' teneva lo schermo nero fino al limite dei 25 secondi
            if (desert) yield return DesertWaitReady(keepAt, waitFor);
            if (desert && Coop.Active) Coop.OnFloorBuilt();     // cooperativa: il deserto attorno all'arrivo c'e' (l'ospitato lo dice all'ospite, l'ospite saluta chi aspettava)
            // la festa toglie lei il velo, e si resta al sicuro finche' si guarda (CeremonyOver)
            if (party && OperaCompiuta.Avvia(cur, compiuta) != null) { FadeAll(0f); transitioning = false; yield break; }
            for (float k = 1f; k > 0f; k -= Time.deltaTime / 0.9f) { FadeAll(k); yield return null; }
            FadeAll(0f);
            SetInvulnerable(false);
            transitioning = false;
        }

        void ShowHubHud()
        {
            if (DesertMode.Active) { ShowDesertHud(); return; }
            int oboli = Fabbrica.Banca.Get(Risorse.Oboli);
            Seats.ForHuds(h =>
            {
                h.SetWaveLabel("cattedrale");
                h.SetWave(Mathf.Max(1, Fabbrica.Albero.BuiltCount));
                h.SetRound(0, false);
                h.SetScoreLabel("OBOLI");
                h.SetScore(oboli);
            });
        }

        /// <summary>Un'opera e' stata costruita: la cattedrale si rifa' con l'opera al suo posto (una dissolvenza breve, si resta dove si e').</summary>
        public void HubBuilt(OperaDef opera)
        {
            if (!InHub) return;
            CathedralImproved(opera);          // nel deserto vale subito, a nome di chi ha costruito
            // un'altra opera costruita mentre la cattedrale si sta gia' rifacendo (un altro giocatore, o un secondo F): e' gia' pagata e scritta nelle opere, e la pietra che si sta facendo potrebbe
            // non averla (il piano e' gia' fatto). Si ricorda e la cattedrale si rifa' ancora appena ha finito, invece di lasciarla pagata e mai costruita.
            if (hubRebuilding) { hubAgain = opera; hubAgainBy = gm.player; return; }
            if (transitioning) return;
            StartCoroutine(RebuildHub(opera));
        }

        /// <summary>'by' e' chi ha comprato l'opera (chi gira nel suo posto, nello schermo condiviso): resta davanti al suo cantiere. Senza, e' il giocatore che gira adesso.</summary>
        IEnumerator RebuildHub(OperaDef opera, PlayerController by = null)
        {
            hubRebuilding = true;
            transitioning = true;
            var pl = by != null ? by : gm.player;
            Vector3 at = pl.transform.position + Vector3.up * 0.06f;
            float yaw = pl.yaw;
            // la cattedrale si rifa' per tutti i giocatori (nello schermo condiviso e' una sola): ognuno resta dov'era, e chi e' dentro (o sulla scalinata) viene rimesso sul suo pavimento nuovo;
            // chi e' lontano sulla sabbia (un altro posto) non si tocca. A chi ha comprato l'opera succede quello di sempre: resta davanti al suo cantiere, ora fatto.
            Seats.Players(everyone);
            // the bounds are in the plan's coordinates, which are the world's only when the cathedral stands on the sand: the flying island carries it (FloorInstance.frame)
            Vector3 frame = cur != null && cur.frame != null ? cur.frame.position : Vector3.zero;
            var covered = cur != null ? cur.bounds : new Bounds(at - frame, Vector3.one);
            covered.Expand(8f);
            var stay = new List<(Vector3 at, float yaw, bool cover)>();
            foreach (var one in everyone) stay.Add((one.transform.position + Vector3.up * 0.06f, one.yaw, one == pl || covered.Contains(one.transform.position - frame)));
            hubStay = stay;
            bool party = OperaCompiuta.Consentita;
            if (party) Seats.ForHuds(h => h.SetFadeTint(OperaCompiuta.Velo));          // un velo d'oro: sta per sorgere qualcosa, non e' il gioco che si spegne
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.5f) { FadeAll(k); yield return null; }
            yield return GoToHub(null, false, at, yaw, opera.nome, opera.Effetto(DesertMode.Active), null, opera);
            if (party) Seats.ForHuds(h => h.SetFadeTint(Color.black));
            hubRebuilding = false;
            var again = hubAgain;
            var againBy = hubAgainBy;
            hubAgain = null; hubAgainBy = null;
            if (again != null && InHub) yield return RebuildHub(again, againBy);
        }

        /// <summary>Solo per le prove: salta a un livello delle catacombe della spedizione in corso (con la dissolvenza di un cambio livello).</summary>
        public void DebugGoTo(int n)
        {
            if (transitioning) return;
            FadeAll(1f);
            StartCoroutine(GoTo(n, false));
        }

        /// <summary>Dal cancello di un ramo: si scende al suo primo livello.</summary>
        public void BeginExpedition(int ramo)
        {
            if (!InHub || transitioning || DesertMode.Active || !Fabbrica.RamoAperto(ramo)) return;
            StartCoroutine(ExpeditionCo(ramo));
        }

        IEnumerator ExpeditionCo(int ramo)
        {
            transitioning = true;
            SetInvulnerable(true);
            Seats.ForHuds(h => h.CloseFabbrica(false));
            Sfx.UI(SoundBank.StoneGrind, 0.6f, 0.9f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1.0f) { FadeAll(k); yield return null; }
            FadeAll(1f);
            var supplies = Fabbrica.Inizia(ramo, false);
            runSeed = ArgInt("-seed", 0) != 0 ? ArgInt("-seed", 0) + Fabbrica.D.spedizioni * 7 : Random.Range(1, 1 << 28);
            ResetForExpedition(supplies);
            InHub = false;
            yield return new WaitForSeconds(0.4f);
            yield return GoTo(Rami.Piano(ramo, 1), false);
            var r = Rami.Tutti[ramo];
            Seats.ForHuds(h => h.Banner(r.nome, r.sottotitolo));
        }

        /// <summary>L'inizio di una spedizione: punti di partenza (piu' le opere e la lettera di credito), perk delle cappelle, equipaggiamento piu'
        /// i rifornimenti del mercato, prezzi delle opere. Le armi restano quelle prese nella cattedrale (la rastrelliera della sacrestia).</summary>
        void ResetForExpedition(Bundle supplies)
        {
            ResetRunCommon();
            ResetSeatForExpedition(supplies);
        }

        /// <summary>Quello che vale per tutta la partita all'inizio di una spedizione: le ondate, i premi, i perk e le medaglie di ogni posto.</summary>
        void ResetRunCommon()
        {
            RoundDirector.ResetRun();
            Drops.ResetRun();
            deaths = 0;
            Seats.EachOrOnce(_ => { Perks.ResetRun(); Medals.Reset(); });
        }

        /// <summary>Quello che e' del giocatore che gira adesso (nello schermo condiviso si chiama a nome di ogni posto): punti di partenza, perk delle cappelle, equipaggiamento.</summary>
        void ResetSeatForExpedition(Bundle supplies)
        {
            gm.score = Fabbrica.PuntiIniziali + 500 * supplies[Rifornimenti.Lettera];
            var scoreHud = gm.hud;
            if (scoreHud != null) { scoreHud.SetScoreLabel("PUNTI"); scoreHud.SetScore(gm.score); scoreHud.SetWaveLabel("livello"); }
            if (Fabbrica.Costruita("cappella_pietra")) Perks.Add(PerkId.PelleDiPietra);
            if (Fabbrica.Costruita("cappella_mani")) Perks.Add(PerkId.ManiSvelte);
            if (supplies[Rifornimenti.Cero] > 0) Perks.Add(PerkId.Rinascita);
            var pl = gm.player;
            if (pl != null)
            {
                pl.OnPerksChanged(true);
                pl.shield = 50f;
                pl.weapon.RespawnAmmo();
                Equipment.Ensure(pl).ResetRun(2 + supplies[Rifornimenti.Acquasanta], 1 + supplies[Rifornimenti.Carillon], 1 + supplies[Rifornimenti.Mina]);
            }
            revealMaps = supplies[Rifornimenti.Mappa] > 0;
            ApplyCathedralPrices();
            if (DesertMode.Active) { FillFont(); TakeSupplies(); }          // nel deserto non c'e' una discesa che li consegni
            var bless = Benedizioni.Of(Fabbrica.Benedizione);
            if (bless != null) Debug.Log($"[PryingEyes] cattedrale: benedizione {bless.nome} ({bless.effetto})");
        }

        /// <summary>I prezzi che le opere e la benedizione cambiano (porte, libri). In cooperativa le porte restano al prezzo di tutti.</summary>
        static void ApplyCathedralPrices()
        {
            RoomAccessState.PriceMul = Coop.Active ? 1f : Fabbrica.PorteMul;
            Perks.PriceMul = Fabbrica.PerkMul;
            PlayerPerks.BonusHp = Fabbrica.VitaBonus;
        }

        /// <summary>Tornati su (vivi o morti): niente perk, la pistola di partenza, l'equipaggiamento base. La prossima discesa riparte da li'.</summary>
        void ResetAfterExpedition()
        {
            Seats.EachOrOnce(_ => { Perks.ResetRun(); Medals.Reset(); });
            RoundDirector.ResetRun();
            Drops.ResetRun();
            RoomAccessState.PriceMul = 1f; Perks.PriceMul = 1f; PlayerPerks.BonusHp = 0f;
            var pl = gm.player;
            if (pl == null) return;
            pl.weapon.ResetLoadout();
            pl.OnPerksChanged(true);
            pl.shield = 50f;
            Equipment.Ensure(pl).ResetRun(2, 1, 1);
        }

        /// <summary>Si puo' risalire adesso? Non a meta' di un'ondata (le scale sono infestate) e non mentre si cambia livello.</summary>
        public bool CanReturnNow => Catacombe.Hub && !InHub && !transitioning && floor >= 1 && dungeon == null && (RoundDirector.I == null || !RoundDirector.I.Fighting);      // da un dungeon non si risale

        /// <summary>Risalita: lo zaino va nel magazzino e i punti rimasti diventano oboli.</summary>
        public void ReturnToCathedral()
        {
            if (!Catacombe.Hub || InHub || transitioning || floor < 1 || dungeon != null) return;
            StartCoroutine(ReturnCo());
        }

        IEnumerator ReturnCo()
        {
            transitioning = true;
            SetInvulnerable(true);
            Sfx.UI(SoundBank.Toll, 0.7f, 0.9f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1.1f) { FadeAll(k); yield return null; }
            FadeAll(1f);
            var outcome = Fabbrica.Rientra(gm.score);
            ResetAfterExpedition();
            yield return new WaitForSeconds(0.5f);
            yield return GoToHub(outcome, false);
        }

        /// <summary>La campanella del ritorno (il Campanile): una volta per spedizione, dal menu di pausa, anche a meta' di un'ondata.</summary>
        public bool UseReturnBell()
        {
            if (!Fabbrica.CampanellaPronta || InHub || transitioning || floor < 1 || dungeon != null) return false;
            Fabbrica.UsaCampanella();
            Sfx.UI(SoundBank.Bell, 0.8f);
            StartCoroutine(ReturnCo());
            return true;
        }

        IEnumerator DeathReturnCo()
        {
            transitioning = true;
            SetInvulnerable(true);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.8f) { FadeAll(k); yield return null; }
            FadeAll(1f);
            var outcome = deathOutcome ?? new Fabbrica.Esito();
            deathOutcome = null;
            ResetAfterExpedition();
            yield return new WaitForSeconds(0.6f);
            yield return GoToHub(outcome, false);
        }

        // ------------------------------------------------------------------ un livello delle catacombe
        /// <summary>Dopo la costruzione di un livello: la scala per risalire e la cassetta delle elemosine accanto all'arrivo, le spoglie nel
        /// primo livello del ramo, l'acqua santa della Fonte, la mappa del cartografo, i prezzi. Solo nelle catacombe.</summary>
        void SetupCatacombLevel(Plan plan)
        {
            if (resumedLevel) resumedLevel = false;       // una spedizione ripresa non conta il livello due volte (FloorDirector.Run.cs)
            else Fabbrica.LivelloSceso();
            ApplyCathedralPrices();
            var eq = gm.player != null ? Equipment.Ensure(gm.player) : null;
            if (eq != null && Fabbrica.AcquasantaMinima > eq.grenades) { eq.grenades = Fabbrica.AcquasantaMinima; gm.hud?.SetEquipment(eq.grenades, eq.lures, eq.mines); }
            // la Mappa del cartografo (revealMaps) la applica GoTo appena nasce la mappa del piano (FloorMap.Create)
            var lift = cur.arrival;
            if (lift == null || !Catacombe.Hub) return;
            // la scala d'ingresso: si risale da qui, tra un'ondata e l'altra (in un dungeon no: non si esce finche' il boss non e' caduto)
            if (dungeon == null)
            {
                var up = new GameObject("ScalaRisalita");
                up.transform.SetParent(cur.root.transform, false);
                up.transform.position = lift.spawnPoint;
                var stair = up.AddComponent<ScalaRisalita>();
                stair.point = lift.spawnPoint + Vector3.up * 1.0f - lift.lookOut * 0.6f;
            }
            // la cassetta delle elemosine: un ceppo di legno con la fessura, accanto all'arco d'arrivo
            Vector3 side = Vector3.Cross(Vector3.up, lift.lookOut).normalized;
            Vector3 boxAt = lift.frontPoint + side * 1.5f + lift.lookOut * 0.2f;
            if (NavMesh.SamplePosition(boxAt, out var hit, 1.2f, NavMesh.AllAreas)) boxAt = hit.position;
            var box = new GameObject("CassettaElemosine");
            box.transform.SetParent(cur.root.transform, false);
            box.transform.position = boxAt;
            box.transform.rotation = Quaternion.LookRotation(lift.lookOut);
            ShrineKit.Mats();
            ShrineKit.Prim(box.transform, PrimitiveType.Cube, "Ceppo", ShrineKit.Wood, new Vector3(0f, 0.45f, 0f), new Vector3(0.36f, 0.9f, 0.36f));
            ShrineKit.Prim(box.transform, PrimitiveType.Cube, "Cassetta", ShrineKit.Iron, new Vector3(0f, 0.98f, 0f), new Vector3(0.42f, 0.18f, 0.32f));
            ShrineKit.Prim(box.transform, PrimitiveType.Cube, "Fessura", ShrineKit.Dark, new Vector3(0f, 1.075f, 0f), new Vector3(0.2f, 0.01f, 0.03f));
            var alms = box.AddComponent<CassettaElemosine>();
            alms.point = boxAt + Vector3.up * 1.05f;
            // le spoglie: nel primo livello del ramo dove sei morto, in una delle aree vicine all'arrivo (da comprare)
            if (Rami.LivelloDi(floor) == 1)
            {
                var lost = Fabbrica.Spoglie(Rami.RamoDi(floor));
                if (!lost.IsEmpty)
                {
                    var hops = plan.Hops(plan.start);
                    var rooms = new List<Room>();
                    foreach (var r in plan.rooms) if (!r.IsLift && hops[r.id] >= 1 && hops[r.id] <= 3) rooms.Add(r);
                    var rng = new Rng(plan.seed + 4242);
                    for (int attempt = 0; attempt < 40 && rooms.Count > 0; attempt++)
                    {
                        var r = rooms[rng.Range(0, rooms.Count)];
                        var q = new Vector3(rng.Range(r.x0 * 0.1f + 1.2f, r.x1 * 0.1f - 1.2f), 0f, rng.Range(r.z0 * 0.1f + 1.2f, r.z1 * 0.1f - 1.2f));
                        if (!NavMesh.SamplePosition(q, out var nh, 1.5f, NavMesh.AllAreas)) continue;
                        RisorsaPickup.Spawn(lost, nh.position, true);
                        Seats.ForHuds(h => h.Toast("Le tue spoglie sono in questo livello: riprendile prima di morire di nuovo."));
                        break;
                    }
                }
            }
        }

        string CatacombObjective(string status)
        {
            bool boss = Rami.LivelloDelBoss(floor);
            int waves = RoundDirector.I != null ? RoundDirector.I.FloorWaves : 0;
            string goal;
            if (exitOpen) goal = ReturnsUp ? (dungeon != null ? "Il portone è aperto: esci dal dungeon" : "La scala risale alla cattedrale") : "Il cancello è aperto: resta o scendi";
            else if (boss) goal = waves >= RoundDirector.WavesForExit ? $"{Rami.BossDi(floor).bossTitolo} è sceso" : $"{RoundDirector.WavesForExit} ondate, poi {Rami.BossDi(floor).bossTitolo}";
            else goal = $"{RoundDirector.WavesForExit} ondate per il cancello";
            string back = Catacombe.Hub ? (CanReturnNow ? "  ·  Puoi risalire dalla scala d'ingresso" : "") : "";
            string power = Power.Panel != null && !Power.On ? "  ·  Trova il quadro elettrico" : "";
            string where = dungeon != null ? $"DUNGEON {Rami.LivelloDi(floor)}/{Rami.LivelliPerRamo}  ·  " : "";           // da qui non si esce finche' il boss non e' caduto: a che punto si e'
            return where + status + "  ·  " + goal + back + power;
        }
    }

    /// <summary>La scala da cui si e' scesi: tra un'ondata e l'altra si risale alla cattedrale con lo zaino.</summary>
    public sealed class ScalaRisalita : MonoBehaviour, IInteract
    {
        public Vector3 point;
        public Vector3 Point => point;
        public float Radius => 3.2f;
        void OnEnable() { Interact.Add(this); }
        void OnDisable() { Interact.Remove(this); }

        public string Prompt
        {
            get
            {
                var fd = FloorDirector.I;
                if (fd == null || fd.InHub || !Catacombe.Hub) return null;
                if (!fd.CanReturnNow) return "LA SCALA DELLA RISALITA — non durante un'ondata";
                if (!Fabbrica.Conta) return "RISALI ALLA CATTEDRALE — porti su lo zaino; i punti valgono solo dopo un'ondata superata";
                int oboli = Listino.OboliDaPunti(GameManager.I != null ? GameManager.I.score : 0, Fabbrica.OboliOgni);
                return $"RISALI ALLA CATTEDRALE — porti su lo zaino; i tuoi punti valgono {oboli} oboli";
            }
        }

        public void Use()
        {
            var fd = FloorDirector.I;
            if (fd == null) return;
            if (!fd.CanReturnNow) { GameManager.I?.hud?.Toast("Durante l'ondata la scala è infestata. Finisci l'ondata."); Sfx.UI(SoundBank.BookNo, 0.6f); return; }
            fd.ReturnToCathedral();
        }
    }

    /// <summary>La cassetta delle elemosine accanto all'arrivo: versare punti li rende subito oboli, al sicuro anche se muori (uno ogni 15). Si apre dopo
    /// la prima ondata superata (Fabbrica.Conta); in un dungeon del deserto prende solo i punti oltre quelli di partenza.</summary>
    public sealed class CassettaElemosine : MonoBehaviour, IInteract
    {
        public Vector3 point;
        public Vector3 Point => point;
        public float Radius => 2.0f;
        void OnEnable() { Interact.Add(this); }
        void OnDisable() { Interact.Remove(this); }

        public string Prompt
        {
            get
            {
                if (!Catacombe.Hub) return null;
                if (!Fabbrica.Conta) return "CASSETTA DELLE ELEMOSINE — si apre dopo la prima ondata superata";
                int p = Listino.Elemosina, o = Listino.OboliDaPunti(p, Listino.ElemosinaOgni);
                int manca = Fabbrica.ElemosinaMancano(GameManager.I != null ? GameManager.I.score : 0);
                return $"CASSETTA DELLE ELEMOSINE — versa {p} punti: {o} oboli subito al sicuro" + (manca > 0 ? $" ({Fabbrica.TiMancano(manca)})" : "");
            }
        }

        public void Use()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            int p = Listino.Elemosina;
            if (!Fabbrica.Conta) { gm.hud?.Toast("La cassetta si apre dopo la prima ondata superata."); Sfx.UI(SoundBank.BookNo, 0.6f); return; }
            int manca = Fabbrica.ElemosinaMancano(gm.score);
            if (manca > 0) { gm.hud?.Toast(Fabbrica.Diretta ? $"I punti di partenza restano a te: {Fabbrica.TiMancano(manca)}." : $"Servono {p} punti."); Sfx.UI(SoundBank.BookNo, 0.6f); return; }
            gm.AddPoints(-p);
            int o = Fabbrica.Elemosina(p);
            Sfx.UI(SoundBank.PickCoins, 0.6f, 0.9f);
            gm.hud?.Toast($"{o} oboli nella cassetta: sono già nella cattedrale.");
        }
    }
}
