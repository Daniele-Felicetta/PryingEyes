using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Deserto;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    public partial class HUD
    {
        /// <summary>L'officina: i lavori dei maestri (rifornimenti e risorse rare fatti con le tue) e le tre tempre a gradi (per sempre). Si lavora col colpo del maestro (Rules/Cathedral/Bottega.cs:
        /// tre colpi sull'incudine, il segno da fermare sull'oro) o si lascia fare al maestro; niente si paga finche' il lavoro non e' finito e sbagliare non toglie niente.</summary>
        public sealed class FabOfficinaPage : FabPage
        {
            const float ListW = 400f, CardX = 416f, CardW = HubContentW - CardX, ListH = 396f, StockY = 402f;
            const float FrameW = 760f, FrameH = 380f, FrameX = (HubContentW - FrameW) * 0.5f, FrameY = 40f, TrackW = 640f, TrackX = FrameX + (FrameW - TrackW) * 0.5f, TrackY = FrameY + 150f;
            const float AnvilX = FrameX + FrameW * 0.5f, GripY = FrameY + 236f, AnvilY = GripY + 17f;

            sealed class Lavoro
            {
                public bool tempra;
                public string id;
                public Rect rect;
                public Image back, dot;
                public Text name, state;
                public Image[] pips;
            }

            sealed class Scintilla
            {
                public Image img;
                public Vector2 vel;
                public float life;
            }

            readonly List<Lavoro> jobs = new List<Lavoro>();
            readonly List<CostRow> costs = new List<CostRow>();
            Text title, who, flavour, gives, need, reward;
            FabButton work, master;
            StockStrip stock;
            int sel, choice;
            float stale;

            // il colpo del maestro
            RectTransform forge, hammer;
            Image zone, zoneLine, marker;
            readonly Image[] marks = new Image[Colpo.Colpi];
            readonly List<Scintilla> sparks = new List<Scintilla>();
            Text forgeJob, forgeStep, forgeResult;
            bool forging, finished;
            int strike, hits, seed;
            float t, pause, endT, swing = 1f, glow, guard;

            /// <summary>Per le prove: il lavoro scelto, il colpo in corso e il centro della sua zona d'oro.</summary>
            public string Selected => sel >= 0 && sel < jobs.Count ? jobs[sel].id : null;
            public bool Forging => forging;
            public bool Finished => finished;
            public int Strikes => strike;
            public int Hits => hits;
            public float ZoneCentre => Colpo.Centro(seed, strike);
            public override bool CapturesBack => forging;
            public override string Hint => !forging ? "Su / giù: scegli · Sinistra / destra: chi lavora · Invio / A: al lavoro · Q E / LB RB: pagina · Esc / B: chiudi"
                : finished ? "Invio / A / clic: avanti" : "Spazio / Invio / A / clic: colpisci · Esc / B: " + (strike == 0 ? "annulla" : "lascia finire il maestro");

            public override void Build(HUD h, RectTransform parent)
            {
                var circle = CircleSprite();
                HubText(parent, "Lavori", 2f, 0f, ListW, 18f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Bold).text = "I LAVORI DEI MAESTRI";
                for (int i = 0; i < Ricette.Tutte.Length; i++) jobs.Add(Row(parent, false, Ricette.Tutte[i].id, 20f + i * 30f, 28f));
                HubText(parent, "Tempre", 2f, 265f, ListW, 18f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Bold).text = "LE TEMPRE  (a gradi, per sempre)";
                for (int i = 0; i < Tempre.Tutte.Length; i++) jobs.Add(Row(parent, true, Tempre.Tutte[i].id, 285f + i * 37f, 35f));

                Img(parent, "Scheda", new Vector2(CardX, 0f), new Vector2(CardW, ListH), HubCard, null);
                title = HubText(parent, "Titolo", CardX + 16f, 6f, CardW - 32f, 28f, 21, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold, true);
                who = HubText(parent, "Maestro", CardX + 16f, 34f, CardW - 32f, 18f, 12, TextAnchor.MiddleLeft, HubBrassC, FontStyle.Bold);
                flavour = HubText(parent, "Racconto", CardX + 16f, 55f, CardW - 32f, 38f, 13, TextAnchor.UpperLeft, HubDimC, FontStyle.Italic);
                for (int i = 0; i < 4; i++) costs.Add(CostRow.Make(parent, CardX + 16f, 98f + i * 23f, CardW - 32f));
                HubRect(parent, "Filetto", CardX + 16f, 194f, CardW - 32f, 1f, new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.4f));
                gives = HubText(parent, "Da", CardX + 16f, 201f, CardW - 32f, 58f, 14, TextAnchor.UpperLeft, HubInkC, FontStyle.Normal);
                need = HubText(parent, "Richiede", CardX + 16f, 261f, CardW - 32f, 20f, 13, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
                reward = HubText(parent, "Premio", CardX + 16f, 285f, CardW - 32f, 40f, 12, TextAnchor.UpperLeft, HubDimC, FontStyle.Normal);
                work = FabButton.Make(parent, "AlLavoro", new Rect(CardX + 16f, 334f, 270f, 48f), 18);
                master = FabButton.Make(parent, "FaIlMaestro", new Rect(CardX + 298f, 334f, CardW - 314f, 48f), 14);
                stock = StockStrip.Make(parent, 0f, StockY, HubContentW, HubContentH - StockY, 7);

                // il banco del colpo del maestro
                forge = Box(parent, "Incudine", Vector2.zero, new Vector2(HubContentW, HubContentH));
                Img(forge, "Velo", Vector2.zero, new Vector2(HubContentW, HubContentH), new Color(0f, 0f, 0f, 0.78f), null);
                HubRect(forge, "Cornice", FrameX - 2f, FrameY - 2f, FrameW + 4f, FrameH + 4f, HubBrassC);
                HubRect(forge, "Fondo", FrameX, FrameY, FrameW, FrameH, new Color(0.07f, 0.045f, 0.035f, 1f));
                HubText(forge, "Titolo", FrameX, FrameY + 12f, FrameW, 34f, 25, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold, true).text = "Il colpo del maestro";
                forgeJob = HubText(forge, "Lavoro", FrameX, FrameY + 48f, FrameW, 22f, 14, TextAnchor.MiddleCenter, HubBrassC, FontStyle.Normal);
                for (int i = 0; i < marks.Length; i++) marks[i] = Img(forge, "Colpo" + i, new Vector2(FrameX + FrameW * 0.5f - 11f + (i - 1) * 44f, -(FrameY + 80f)), new Vector2(22f, 22f), HubCardHi, circle);
                forgeStep = HubText(forge, "Quale", FrameX, FrameY + 108f, FrameW, 18f, 12, TextAnchor.MiddleCenter, HubDimC, FontStyle.Bold);
                HubRect(forge, "BarraBordo", TrackX - 3f, TrackY - 3f, TrackW + 6f, 36f, new Color(0.30f, 0.24f, 0.18f, 1f));
                HubRect(forge, "Barra", TrackX, TrackY, TrackW, 30f, new Color(0.12f, 0.10f, 0.09f, 1f));
                for (int i = 1; i < 20; i++) HubRect(forge, "Tacca", TrackX + i * TrackW / 20f, TrackY + (i % 5 == 0 ? 20f : 24f), 1f, i % 5 == 0 ? 10f : 6f, new Color(1f, 1f, 1f, 0.16f));
                zone = HubRect(forge, "Oro", TrackX, TrackY, 60f, 30f, HubBrassC);
                zoneLine = HubRect(forge, "OroCentro", TrackX, TrackY, 2f, 30f, new Color(1f, 0.95f, 0.75f, 0.9f));
                marker = HubRect(forge, "Segno", TrackX, TrackY - 12f, 6f, 54f, new Color(0.98f, 0.96f, 0.90f, 1f));
                var iron = new Color(0.36f, 0.36f, 0.39f, 1f);
                var shade = new Color(0.22f, 0.22f, 0.25f, 1f);
                HubRect(forge, "Piano", AnvilX - 62f, AnvilY, 124f, 18f, iron);
                HubRect(forge, "Corno", AnvilX - 94f, AnvilY + 3f, 32f, 10f, iron);
                HubRect(forge, "Collo", AnvilX - 28f, AnvilY + 18f, 56f, 22f, shade);
                HubRect(forge, "Piede", AnvilX - 50f, AnvilY + 40f, 100f, 14f, iron);
                HubRect(forge, "Luce", AnvilX - 62f, AnvilY, 124f, 2f, new Color(1f, 1f, 1f, 0.22f));
                hammer = Box(forge, "Martello", new Vector2(AnvilX + 120f, -GripY), new Vector2(1f, 1f));
                HubRect(hammer, "Manico", -112f, -4f, 112f, 8f, new Color(0.45f, 0.28f, 0.14f, 1f));
                HubRect(hammer, "Testa", -134f, -17f, 28f, 34f, new Color(0.50f, 0.50f, 0.54f, 1f));
                HubRect(hammer, "TestaFilo", -134f, -17f, 28f, 3f, new Color(1f, 1f, 1f, 0.3f));
                for (int i = 0; i < 14; i++)
                {
                    var s = new Scintilla { img = HubRect(forge, "Scintilla" + i, AnvilX, AnvilY, 4f, 4f, new Color(1f, 0.75f, 0.30f, 0f)) };
                    sparks.Add(s);
                }
                forgeResult = HubText(forge, "Esito", FrameX + 20f, FrameY + 312f, FrameW - 40f, 58f, 15, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold);
                forge.gameObject.SetActive(false);
            }

            Lavoro Row(RectTransform parent, bool tempra, string id, float y, float height)
            {
                var circle = CircleSprite();
                var j = new Lavoro { tempra = tempra, id = id, rect = new Rect(0f, y, ListW, height) };
                j.back = HubRect(parent, "Riga " + id, 0f, y, ListW, height, HubCard);
                j.dot = Img(parent, "Pallino " + id, new Vector2(10f, -(y + height * 0.5f - 5f)), new Vector2(10f, 10f), Color.white, circle);
                j.name = HubText(parent, "Nome " + id, 28f, y, 250f, height, 14, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold);
                j.state = HubText(parent, "Stato " + id, ListW - 128f, y, 118f, height, 12, TextAnchor.MiddleRight, HubDimC, FontStyle.Normal);
                if (tempra)
                {
                    j.pips = new Image[Tempre.Gradi];
                    for (int k = 0; k < Tempre.Gradi; k++) j.pips[k] = Img(parent, "Grado " + id + k, new Vector2(ListW - 66f + k * 18f, -(y + height * 0.5f - 6f)), new Vector2(12f, 12f), HubCardHi, circle);
                    j.state.rectTransform.anchoredPosition = new Vector2(ListW - 200f, -y);
                }
                return j;
            }

            public override void OnShow(HUD h) { forging = false; forge.gameObject.SetActive(false); choice = 0; Refresh(h); }
            public override void OnHide(HUD h) { forging = false; forge.gameObject.SetActive(false); }

            public void Select(HUD h, string id)
            {
                for (int i = 0; i < jobs.Count; i++) if (jobs[i].id == id) sel = i;
                choice = 0;
                Refresh(h);
            }

            static bool Possible(Lavoro j, out string why)
            {
                why = "";
                if (j.tempra)
                {
                    var def = Tempre.Of(j.id);
                    int g = Fabbrica.GradoTempra(j.id);
                    switch (Fabbrica.PuoTemprare(j.id))
                    {
                        case Fabbrica.EsitoTempra.Ok: return true;
                        case Fabbrica.EsitoTempra.Massima: why = "Al grado massimo: di più non si tempra."; return false;
                        case Fabbrica.EsitoTempra.Chiusa: why = "Serve l'opera: " + Opere.Of(def.richiede[g]).nome + "."; return false;
                        default: why = "Mancano " + Mucchio(Fabbrica.Banca.Missing(def.costi[Mathf.Min(g, Tempre.Gradi - 1)])) + "."; return false;
                    }
                }
                var r = Ricette.Of(j.id);
                if (DesertMode.Active && r.prodotto == Rifornimenti.Mappa) { why = "Nel deserto la mappa è sempre con te."; return false; }
                if (!Fabbrica.Mercato.Exists(r.id) || Fabbrica.Mercato.Left(r.id) == 0) { why = "Il maestro ha finito per questo giro: torna al prossimo."; return false; }
                if (!Fabbrica.Banca.Has(r.ingredienti)) { why = "Mancano " + Mucchio(Fabbrica.Banca.Missing(r.ingredienti)) + "."; return false; }
                return true;
            }

            internal static string Maestro(string banco) => banco == "speziale" ? "della speziale" : banco == "armaiolo" ? "dell'armaiolo" : banco == "ossaio" ? "dell'ossaio" : "del cerusico";

            static string Adesso(string tempra, int g) => tempra == Tempre.Lame ? "+" + 5 * g + "% di danno" : tempra == Tempre.Cuoio ? "+" + 10 * g + " di vita" : "+" + 10 * g + "% di risorse";

            void Refresh(HUD h)
            {
                for (int i = 0; i < jobs.Count; i++)
                {
                    var j = jobs[i];
                    bool can = Possible(j, out _);
                    j.back.color = i == sel ? HubCardHi : HubCard;
                    j.name.color = can ? HubInkC : HubDimC;
                    if (j.tempra)
                    {
                        var def = Tempre.Of(j.id);
                        int g = Fabbrica.GradoTempra(j.id);
                        j.name.text = def.nome;
                        j.state.text = g >= Tempre.Gradi ? Oro("al massimo") : can ? Verde("pronta") : "";
                        j.dot.color = can ? HubGreenC : HubBrassC;
                        for (int k = 0; k < j.pips.Length; k++) j.pips[k].color = k < g ? new Color(1f, 0.82f, 0.40f, 1f) : new Color(1f, 1f, 1f, 0.12f);
                        continue;
                    }
                    var r = Ricette.Of(j.id);
                    bool useless = DesertMode.Active && r.prodotto == Rifornimenti.Mappa;
                    int left = Fabbrica.Mercato.Exists(r.id) ? Fabbrica.Mercato.Left(r.id) : 0;
                    j.name.text = r.nome;
                    j.state.text = useless ? "non serve" : left == 0 ? "finito per ora" : (can ? Verde("pronto") + "   " : "") + left + " / " + r.scorta;
                    var col = RisorsaColore(r.prodotto);
                    j.dot.color = can ? col : new Color(col.r, col.g, col.b, 0.4f);
                }
                RefreshCard();
                stock.Refresh();
                stale = 0f;
            }

            void RefreshCard()
            {
                var j = jobs[sel];
                bool can = Possible(j, out string why);
                int row = 0;
                if (j.tempra)
                {
                    var def = Tempre.Of(j.id);
                    int g = Fabbrica.GradoTempra(j.id);
                    title.text = def.nome;
                    who.text = "UNA TEMPRA " + Maestro(def.banco).ToUpperInvariant();
                    flavour.text = "Vale per sempre e subito, e si somma alle opere e alle benedizioni.";
                    if (g < Tempre.Gradi)
                        foreach (var res in Risorse.Tutte) { int n = def.costi[g][res.id]; if (n > 0 && row < costs.Count) costs[row++].Set(res.id, n, Fabbrica.Banca.Get(res.id)); }
                    gives.text = g >= Tempre.Gradi ? Oro("Grado " + g + " di " + Tempre.Gradi) + ": " + Adesso(j.id, g) + "."
                        : Oro("Grado " + g + " → " + (g + 1) + " di " + Tempre.Gradi) + "  ·  " + def.effetto + ".\nAdesso hai " + Adesso(j.id, g) + ", poi " + Adesso(j.id, g + 1) + ".";
                    string req = g < Tempre.Gradi ? def.richiede[g] : null;
                    need.text = req == null ? "" : "Serve l'opera: " + (Fabbrica.InPiedi(req) ? Verde(Opere.Of(req).nome) : Rosso(Opere.Of(req).nome));
                    reward.text = "Tre centri sull'incudine rendono un quinto dei materiali, due un decimo. Il grado arriva comunque.";
                }
                else
                {
                    var r = Ricette.Of(j.id);
                    title.text = r.nome;
                    who.text = "UN LAVORO " + Maestro(r.banco).ToUpperInvariant();
                    flavour.text = r.testo;
                    foreach (var res in Risorse.Tutte) { int n = r.ingredienti[res.id]; if (n > 0 && row < costs.Count) costs[row++].Set(res.id, n, Fabbrica.Banca.Get(res.id)); }
                    var product = Risorse.Of(r.prodotto);
                    bool supply = Rifornimenti.Is(r.prodotto);
                    gives.text = "Dà: " + Oro(Mucchio(Bundle.One(r.prodotto, r.quanti))) + (supply ? "  ·  " + product.descrizione + (DesertMode.Active ? " (subito addosso)" : " (alla prossima discesa)") : "")
                        + ".\nNel magazzino: " + HubNum(Fabbrica.Banca.Get(r.prodotto)) + ".";
                    int left = Fabbrica.Mercato.Exists(r.id) ? Fabbrica.Mercato.Left(r.id) : 0;
                    need.text = "In questo giro il maestro può farlo ancora " + (left == 1 ? "una volta" : left + " volte") + ".";
                    reward.text = "Tre centri sull'incudine danno un pezzo in più; due rendono un quinto dei materiali. Sbagliare non costa niente.";
                }
                for (int i = row; i < costs.Count; i++) costs[i].Hide();
                if (!can && why != "") need.text = Rosso(why);
                work.Set(can ? "AL LAVORO" : "NON ORA", can, choice == 0);
                master.Set("LASCIA FARE AL MAESTRO", can, choice == 1);
            }

            public override void Tick(HUD h, in HubInput inp, float dt)
            {
                if (forging) { TickForge(h, inp, dt); return; }
                stale += dt;
                if (inp.ny != 0) Choose(h, Mathf.Clamp(sel - inp.ny, 0, jobs.Count - 1));
                if (inp.nx != 0) { int c = Mathf.Clamp(choice + inp.nx, 0, 1); if (c != choice) { choice = c; Blip(); RefreshCard(); } }
                if (inp.pointerIn)
                {
                    var m = inp.Local;
                    for (int i = 0; i < jobs.Count; i++) if (jobs[i].rect.Contains(m) && (inp.moved || inp.click)) Choose(h, i);
                    if (work.Over(m)) { if (inp.moved && choice != 0) { choice = 0; RefreshCard(); } if (inp.click) { Start(h); return; } }
                    if (master.Over(m)) { if (inp.moved && choice != 1) { choice = 1; RefreshCard(); } if (inp.click) { LetMaster(h); return; } }
                }
                if (inp.confirm) Primary(h);
                else if (stale > 0.5f) Refresh(h);
            }

            void Choose(HUD h, int to)
            {
                if (to == sel) return;
                sel = to; choice = 0;
                Blip();
                Refresh(h);
            }

            static void Blip() => Sfx.UI(SoundBank.MagiaScelta, 0.18f, 1.45f);

            public override bool Primary(HUD h)
            {
                if (!forging) return choice == 1 ? LetMaster(h) : Start(h);
                if (finished) { CloseForge(h); return true; }
                if (pause > 0f) return false;
                Strike(h, Colpo.Segno(t, strike));
                return true;
            }

            /// <summary>Al lavoro: si apre l'incudine, tre colpi.</summary>
            public bool Start(HUD h)
            {
                if (forging) return false;
                var j = jobs[sel];
                if (!Possible(j, out string why)) { Sfx.UI(SoundBank.BookNo, 0.55f); h.FabSay(why, true); return false; }
                forging = true; finished = false; strike = 0; hits = 0; t = 0f; pause = 0f; guard = 0.35f; swing = 1f; glow = 0f;
                seed = Fabbrica.NumeroGiro * 97 + sel * 13 + (j.tempra ? Fabbrica.GradoTempra(j.id) * 31 : Fabbrica.Mercato.Left(j.id) * 7);
                forgeJob.text = j.tempra ? Tempre.Of(j.id).nome + "  ·  grado " + (Fabbrica.GradoTempra(j.id) + 1) : Ricette.Of(j.id).nome;
                forgeResult.text = "Ferma il segno sull'oro.";
                forgeResult.color = HubDimC;
                foreach (var m in marks) m.color = new Color(1f, 1f, 1f, 0.12f);
                foreach (var s in sparks) { s.life = 0f; s.img.color = Color.clear; }
                forge.gameObject.SetActive(true);
                forge.SetAsLastSibling();
                PlaceZone();
                Animate(0f);
                Sfx.UI(SoundBank.Ignite, 0.45f, 0.8f);
                return true;
            }

            /// <summary>Il maestro fa da se': stesso lavoro, nessun premio.</summary>
            public bool LetMaster(HUD h)
            {
                if (forging) return false;
                var j = jobs[sel];
                if (!Possible(j, out string why)) { Sfx.UI(SoundBank.BookNo, 0.55f); h.FabSay(why, true); return false; }
                return Conclude(h, j, 0);
            }

            /// <summary>Un colpo con il segno in 'pos' (0..1): al terzo il lavoro si paga e si prende. Pubblico per le prove.</summary>
            public void Strike(HUD h, float pos)
            {
                if (!forging || finished || strike >= Colpo.Colpi) return;
                bool hit = Colpo.Centrato(pos, seed, strike);
                if (hit) hits++;
                marks[strike].color = hit ? new Color(1f, 0.82f, 0.40f, 1f) : new Color(0.75f, 0.22f, 0.16f, 1f);
                SetMarker(pos);
                Sfx.UI(SoundBank.Clang, hit ? 0.65f : 0.4f, hit ? 1.3f + 0.12f * strike : 0.72f);
                swing = 0f; glow = hit ? 1f : 0f;
                if (hit) Burst();
                strike++;
                pause = 0.45f; guard = 0.45f;
                forgeResult.text = hit ? "Centro!" : "Fuori dall'oro.";
                forgeResult.color = hit ? HubBrassC : HubRedC;
                if (strike >= Colpo.Colpi) Conclude(h, jobs[sel], hits);
            }

            /// <summary>Il lavoro si paga e si prende, con il premio dei 'centri'. Se l'incudine e' aperta, mostra l'esito un attimo.</summary>
            bool Conclude(HUD h, Lavoro j, int centri)
            {
                string said;
                if (j.tempra)
                {
                    var res = Fabbrica.Tempra(j.id, centri, out var back);
                    if (res != Fabbrica.EsitoTempra.Ok) { Sfx.UI(SoundBank.BookNo, 0.55f); h.FabSay("Il lavoro non si può fare.", true); CloseForge(h); return false; }
                    said = Tempre.Of(j.id).nome + ": grado " + Fabbrica.GradoTempra(j.id) + " (" + Adesso(j.id, Fabbrica.GradoTempra(j.id)) + ")." + (back.IsEmpty ? "" : " Tornano " + Mucchio(back) + ".");
                    FloorDirector.I?.CathedralImproved(null);
                }
                else
                {
                    var r = Ricette.Of(j.id);
                    var check = Fabbrica.Lavora(j.id, centri, out var bonus);
                    if (check != Market.Check.Ok) { Sfx.UI(SoundBank.BookNo, 0.55f); h.FabSay("Il lavoro non si può fare.", true); CloseForge(h); return false; }
                    said = "Fatto: " + Mucchio(Bundle.One(r.prodotto, r.quanti)) + "." + (bonus.IsEmpty ? "" : (centri >= Colpo.Colpi ? " In più: " : " Tornano: ") + Mucchio(bonus) + ".");
                }
                if (DesertMode.Active)
                {
                    string worn = FloorDirector.I != null ? FloorDirector.I.TakeSupplies() : "";
                    if (worn != "") said += " " + worn;
                }
                Sfx.UI(centri >= 2 ? SoundBank.Toll : SoundBank.PickCoins, 0.45f, centri >= 2 ? 1.35f : 1f);
                if (forging)
                {
                    finished = true; endT = 2.6f; guard = 0.6f;
                    forgeResult.text = (centri >= Colpo.Colpi ? Oro("Tre centri! Il maestro non dice niente, ma sorride.") : centri == Colpo.Colpi - 1 ? Oro("Due centri: buon lavoro.") : "Il lavoro è fatto.") + "\n" + said;
                    forgeResult.color = HubInkC;
                }
                h.FabSay(said, false);
                Refresh(h);
                return true;
            }

            void CloseForge(HUD h)
            {
                if (!forging) return;
                forging = false; finished = false;
                forge.gameObject.SetActive(false);
                Refresh(h);
            }

            void TickForge(HUD h, in HubInput inp, float dt)
            {
                dt = Mathf.Min(dt, 0.05f);
                if (guard > 0f) guard -= dt;
                if (finished)
                {
                    endT -= dt;
                    if (endT <= 0f || (guard <= 0f && (inp.confirm || inp.click || inp.back))) { CloseForge(h); return; }
                }
                else if (pause > 0f)
                {
                    pause -= dt;
                    if (pause <= 0f) { t = 0f; PlaceZone(); SetMarker(0f); }
                }
                else
                {
                    t += dt;
                    SetMarker(Colpo.Segno(t, strike));
                    if (guard <= 0f && inp.back)
                    {
                        if (strike == 0) { CloseForge(h); Sfx.UI(SoundBank.BookSeal, 0.3f, 1.3f); return; }
                        Conclude(h, jobs[sel], hits);
                    }
                    else if (guard <= 0f && (inp.confirm || inp.click)) Strike(h, Colpo.Segno(t, strike));
                }
                Animate(dt);
            }

            void PlaceZone()
            {
                int n = Mathf.Min(strike, Colpo.Colpi - 1);
                float c = Colpo.Centro(seed, n), w = Colpo.Larghezza(n);
                zone.rectTransform.anchoredPosition = new Vector2(TrackX + (c - w * 0.5f) * TrackW, -TrackY);
                zone.rectTransform.sizeDelta = new Vector2(w * TrackW, 30f);
                zoneLine.rectTransform.anchoredPosition = new Vector2(TrackX + c * TrackW - 1f, -TrackY);
                forgeStep.text = "COLPO " + (n + 1) + " DI " + Colpo.Colpi;
            }

            void SetMarker(float pos) => marker.rectTransform.anchoredPosition = new Vector2(TrackX + Mathf.Clamp01(pos) * TrackW - 3f, -(TrackY - 12f));

            void Burst()
            {
                for (int i = 0; i < sparks.Count; i++)
                {
                    var s = sparks[i];
                    float a = Random.Range(0.12f, 0.88f) * Mathf.PI, v = Random.Range(160f, 420f);
                    s.vel = new Vector2(Mathf.Cos(a) * v, Mathf.Sin(a) * v);
                    s.life = Random.Range(0.3f, 0.55f);
                    s.img.rectTransform.anchoredPosition = new Vector2(AnvilX + Random.Range(-12f, 12f), -(AnvilY - 2f));
                }
            }

            void Animate(float dt)
            {
                swing = Mathf.Min(1f, swing + dt / 0.34f);
                float lift = swing * swing * (3f - 2f * swing);
                hammer.localRotation = Quaternion.Euler(0f, 0f, -40f * lift);
                glow = Mathf.Max(0f, glow - dt / 0.35f);
                zone.color = Color.Lerp(HubBrassC, new Color(1f, 0.97f, 0.82f), glow);
                foreach (var s in sparks)
                {
                    if (s.life <= 0f) continue;
                    s.life -= dt;
                    s.vel.y -= 900f * dt;
                    s.img.rectTransform.anchoredPosition += s.vel * dt;
                    s.img.color = new Color(1f, 0.55f + 0.4f * Mathf.Clamp01(s.life * 2f), 0.25f, Mathf.Clamp01(s.life * 3.5f));
                }
            }
        }
    }
}
