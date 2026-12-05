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
        /// <summary>Le opere sulla pianta della cattedrale (la facciata e il sagrato a sinistra, l'altare a destra): ogni opera un sigillo nel suo posto, che dice se e' in piedi, se si puo'
        /// costruire, quanto materiale c'e' o se prima ne servono altre (i fili vanno da quelle). La scheda a destra ha costo, effetto e i due bottoni: costruire (con la domanda) e seguire come
        /// progetto, che l'HUD tiene d'occhio mentre si raccoglie.</summary>
        public sealed class FabOperePage : FabPage
        {
            const float PlanW = 648f, PlanH = 372f, CardX = 660f, CardW = 368f, SealD = 26f, ZMax = 66f, XMax = 36f;

            /// <summary>Dove sta ogni opera sulla pianta (metri del piano della cattedrale, x verso est, z verso nord).</summary>
            static readonly (string id, float x, float z)[] Posti =
            {
                ("fonte", 9f, 21f), ("campanile", 27f, 19.8f), ("rosone", 18f, 18.5f), ("organo", 14.2f, 25.2f), ("confessionale", 7.2f, 31f),
                ("cappella_pietra", 29.1f, 32f), ("cappella_mani", 29.1f, 44f), ("volte", 18f, 37f), ("biblioteca_voti", 22.6f, 41f),
                ("vetrata_cardinale", 13.1f, 29f), ("vetrata_direttore", 13.1f, 36.5f), ("vetrata_primario", 13.1f, 44f), ("vetrata_conte", 13.1f, 50.5f),
                ("consacrazione", 14.2f, 58.5f), ("altare", 18f, 63.4f), ("ossario", 10.6f, 55.2f), ("cancello_teatro", 7.6f, 63f), ("cancello_sanatorio", 10.3f, 63f),
                ("cancello_conte", 3f, 60.1f), ("tesoro", 25.4f, 55.4f), ("sacrestia", 27.5f, 61f), ("forgia", 31.4f, 55.8f),
            };

            sealed class Sigillo
            {
                public string id;
                public Vector2 at;
                public RectTransform root;
                public Image ring, progress, disc, crossV, crossH, lockBody, lockTop, lockL, lockR, flag;
                public Text mark;
                public bool shown;
            }

            readonly List<Sigillo> seals = new List<Sigillo>();
            readonly List<Image> lines = new List<Image>();
            readonly List<(string banco, Rect rect, Image back)> stalls = new List<(string, Rect, Image)>();
            readonly List<CostRow> costs = new List<CostRow>();
            RectTransform plan, tipRoot, dialog;
            Image select, tipBack, meter;
            Text tip, title, state, effect, requires, opens, meterText, footer, askTitle, askBody;
            FabButton build, follow;
            readonly FabButton[] answers = new FabButton[3];
            StockStrip stock;
            string selected;
            bool asking;
            int answer;
            float askT, time, scale, offX, offY;

            /// <summary>L'opera scelta (per le prove).</summary>
            public string Selected => selected;
            public bool Asking => asking;
            public override bool CapturesBack => asking;
            public override string Hint => asking ? "Frecce: scegli · Invio / A: conferma · Esc / B: annulla"
                : "Frecce / stick: scegli · Invio / A: costruisci o segui · Q E / LB RB: pagina · Esc / B: chiudi";

            Vector2 On(float x, float z) => new Vector2(offX + z * scale, offY + x * scale);

            public override void Build(HUD h, RectTransform parent)
            {
                scale = Mathf.Min((PlanW - 16f) / ZMax, (PlanH - 12f) / XMax);
                offX = (PlanW - ZMax * scale) * 0.5f;
                offY = (PlanH - XMax * scale) * 0.5f;
                plan = Box(parent, "Pianta", Vector2.zero, new Vector2(PlanW, PlanH));
                Img(plan, "Pergamena", Vector2.zero, new Vector2(PlanW, PlanH), new Color(0.10f, 0.078f, 0.056f, 1f), null);
                // le stanze della cattedrale, prese dalla pianta vera (l'armeria del deserto resta fuori: non ha opere)
                var rooms = HubPlan.Build(_ => true, false).rooms;
                string[] names = { "IL SAGRATO", "BATTISTERO", "NARTECE", "CAMPANILE", "NAVATELLA", "NAVATA", "NAVATELLA", "CRIPTA", "PRESBITERIO", "SACRESTIA" };
                Vector2[] labelAt = { new Vector2(25.5f, 9f), new Vector2(7.2f, 21f), new Vector2(22.9f, 21f), new Vector2(29f, 21f), new Vector2(9f, 48f), new Vector2(20.5f, 49f), new Vector2(27f, 51f), new Vector2(6f, 58f), new Vector2(22.9f, 60f), new Vector2(29f, 59f) };
                foreach (var r in rooms)
                {
                    var a = On(r.x0 * 0.1f, r.z0 * 0.1f);
                    var b = On(r.x1 * 0.1f, r.z1 * 0.1f);
                    float w = b.x - a.x, hh = b.y - a.y;
                    HubRect(plan, "Stanza", a.x, a.y, w, hh, r.id == HubPlan.Sagrato ? new Color(0.125f, 0.105f, 0.08f, 1f) : new Color(0.19f, 0.145f, 0.10f, 1f));
                    var wall = new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, r.id == HubPlan.Sagrato ? 0.18f : 0.42f);
                    HubRect(plan, "Muro", a.x, a.y, w, 1.5f, wall); HubRect(plan, "Muro", a.x, b.y - 1.5f, w, 1.5f, wall);
                    HubRect(plan, "Muro", a.x, a.y, 1.5f, hh, wall); HubRect(plan, "Muro", b.x - 1.5f, a.y, 1.5f, hh, wall);
                    if (r.id < names.Length)
                    {
                        var l = On(labelAt[r.id].x, labelAt[r.id].y);
                        HubText(plan, "Nome", l.x - 50f, l.y - 7f, 100f, 14f, 10, TextAnchor.MiddleCenter, new Color(HubInkC.r, HubInkC.g, HubInkC.b, 0.34f), FontStyle.Bold).text = names[r.id];
                    }
                }
                // la facciata: il portale che guarda il sagrato
                var door = On(18f, 18f);
                HubRect(plan, "Portale", door.x - 2f, door.y - 16f, 4f, 32f, new Color(0.35f, 0.25f, 0.14f, 1f));
                // i quattro banchi sul sagrato (un clic porta alle botteghe)
                foreach (var (banco, x, z, nome) in new[] { ("speziale", 3.2f, 3.6f, "Speziale"), ("armaiolo", 3.2f, 11.4f, "Armaiolo"), ("ossaio", 32.8f, 3.6f, "Ossaio"), ("cerusico", 32.8f, 11.4f, "Cerusico") })
                {
                    var p = On(x, z);
                    var rect = new Rect(p.x - 33f, p.y - 10f, 66f, 20f);
                    var back = HubRect(plan, "Banco", rect.x, rect.y, rect.width, rect.height, new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.16f));
                    HubText(plan, "BancoNome", rect.x, rect.y, rect.width, rect.height, 11, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold).text = nome;
                    stalls.Add((banco, rect, back));
                }
                // la legenda: i sigilli in piccolo, con gli stessi segni di quelli sulla pianta
                var legend = On(12.6f, 1.2f);
                var circle = CircleSprite();
                Legend(plan, legend.x, legend.y, circle);
                for (int i = 0; i < 6; i++) lines.Add(HubRect(plan, "Filo", 0f, 0f, 1f, 2f, HubBrassC));
                select = Img(plan, "Scelta", Vector2.zero, new Vector2(SealD + 12f, SealD + 12f), new Color(1f, 0.93f, 0.68f, 0.9f), circle);
                foreach (var (id, x, z) in Posti)
                {
                    var s = new Sigillo { id = id, at = On(x, z) };
                    s.root = Box(plan, "Sigillo " + id, new Vector2(s.at.x - SealD * 0.5f, -(s.at.y - SealD * 0.5f)), new Vector2(SealD, SealD));
                    Img(s.root, "Ombra", new Vector2(1f, -2f), new Vector2(SealD, SealD), new Color(0f, 0f, 0f, 0.55f), circle);
                    s.ring = Img(s.root, "Anello", Vector2.zero, new Vector2(SealD, SealD), HubBrassC, circle);
                    s.progress = Img(s.root, "Materiale", Vector2.zero, new Vector2(SealD, SealD), HubInkC, circle);
                    s.progress.type = Image.Type.Filled; s.progress.fillMethod = Image.FillMethod.Radial360; s.progress.fillOrigin = (int)Image.Origin360.Top; s.progress.fillClockwise = true;
                    s.disc = Img(s.root, "Disco", new Vector2(3.5f, -3.5f), new Vector2(SealD - 7f, SealD - 7f), HubBoard, circle);
                    s.crossV = HubRect(s.root, "CroceAsta", SealD * 0.5f - 1.5f, 6f, 3f, 14f, HubBoard);
                    s.crossH = HubRect(s.root, "CroceBraccio", SealD * 0.5f - 5f, 9.5f, 10f, 3f, HubBoard);
                    var grey = new Color(0.62f, 0.58f, 0.52f, 0.9f);
                    s.lockBody = HubRect(s.root, "Lucchetto", 8.5f, 12f, 9f, 7f, grey);
                    s.lockTop = HubRect(s.root, "Arco", 10f, 7f, 6f, 1.6f, grey);
                    s.lockL = HubRect(s.root, "ArcoSinistro", 10f, 7f, 1.6f, 6f, grey);
                    s.lockR = HubRect(s.root, "ArcoDestro", 14.4f, 7f, 1.6f, 6f, grey);
                    s.mark = HubText(s.root, "Segno", 0f, 0f, SealD, SealD, 17, TextAnchor.MiddleCenter, HubBoard, FontStyle.Bold);
                    s.flag = Img(s.root, "Progetto", new Vector2(SealD - 7f, 5f), new Vector2(10f, 10f), HubTealC, null);
                    s.flag.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    s.flag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    seals.Add(s);
                }
                tipRoot = Box(plan, "Cartiglio", Vector2.zero, new Vector2(200f, 20f));
                tipBack = Img(tipRoot, "Fondo", Vector2.zero, new Vector2(200f, 20f), new Color(0.05f, 0.036f, 0.025f, 0.94f), null);
                tip = HubText(tipRoot, "Testo", 0f, 0f, 200f, 20f, 12, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold);

                stock = StockStrip.Make(parent, 0f, PlanH + 8f, PlanW, HubContentH - PlanH - 8f, 4);

                // la scheda
                Img(parent, "Scheda", new Vector2(CardX, 0f), new Vector2(CardW, HubContentH), HubCard, null);
                title = HubText(parent, "Titolo", CardX + 14f, 6f, CardW - 28f, 30f, 21, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold, true);
                state = HubText(parent, "Stato", CardX + 14f, 36f, CardW - 28f, 18f, 12, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
                effect = HubText(parent, "Effetto", CardX + 14f, 58f, CardW - 28f, 52f, 13, TextAnchor.UpperLeft, HubInkC, FontStyle.Normal);
                HubRect(parent, "Filetto", CardX + 14f, 112f, CardW - 28f, 1f, new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.4f));
                for (int i = 0; i < 7; i++) costs.Add(CostRow.Make(parent, CardX + 14f, 117f + i * 23f, CardW - 28f));
                requires = HubText(parent, "Richiede", CardX + 14f, 282f, CardW - 28f, 34f, 12, TextAnchor.UpperLeft, HubDimC, FontStyle.Normal);
                opens = HubText(parent, "Apre", CardX + 14f, 318f, CardW - 28f, 34f, 12, TextAnchor.UpperLeft, HubDimC, FontStyle.Normal);
                meter = HubMeter(parent, "Pronto", CardX + 14f, 358f, CardW - 28f, 6f, 0f, HubBrassC, new Color(1f, 1f, 1f, 0.08f));
                meterText = HubText(parent, "ProntoTesto", CardX + 14f, 365f, CardW - 28f, 16f, 11, TextAnchor.MiddleRight, HubDimC, FontStyle.Bold);
                build = FabButton.Make(parent, "Costruisci", new Rect(CardX + 14f, 386f, CardW - 28f, 44f), 18);
                follow = FabButton.Make(parent, "Segui", new Rect(CardX + 14f, 438f, CardW - 28f, 32f), 13);
                footer = HubText(parent, "Conto", CardX + 14f, 476f, CardW - 28f, 20f, 12, TextAnchor.MiddleCenter, HubDimC, FontStyle.Normal);

                // la domanda
                dialog = Box(parent, "Domanda", Vector2.zero, new Vector2(HubContentW, HubContentH));
                Img(dialog, "Velo", Vector2.zero, new Vector2(HubContentW, HubContentH), new Color(0f, 0f, 0f, 0.7f), null);
                float dx = (HubContentW - 560f) * 0.5f, dy = 118f;
                HubRect(dialog, "Cornice", dx - 2f, dy - 2f, 564f, 244f, HubBrassC);
                HubRect(dialog, "Fondo", dx, dy, 560f, 240f, HubBoard);
                askTitle = HubText(dialog, "Titolo", dx + 20f, dy + 14f, 520f, 34f, 22, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold, true);
                askBody = HubText(dialog, "Costo", dx + 24f, dy + 56f, 512f, 112f, 14, TextAnchor.UpperCenter, HubInkC, FontStyle.Normal);
                answers[0] = FabButton.Make(dialog, "Si", new Rect(dx + 20f, dy + 182f, 200f, 42f), 17);
                answers[1] = FabButton.Make(dialog, "Segui", new Rect(dx + 232f, dy + 182f, 150f, 42f), 14);
                answers[2] = FabButton.Make(dialog, "No", new Rect(dx + 394f, dy + 182f, 146f, 42f), 14);
                dialog.gameObject.SetActive(false);
            }

            /// <summary>I quattro stati di un sigillo, ciascuno disegnato come sulla pianta: la croce, il "!", l'anello che si riempie, il lucchetto.</summary>
            static void Legend(Transform parent, float x, float y, Sprite circle)
            {
                string[] names = { "in piedi", "si può costruire", "servono materiali", "prima altre opere" };
                Color[] ring = { new Color(0.86f, 0.69f, 0.34f), new Color(1f, 0.86f, 0.42f), new Color(0.34f, 0.26f, 0.16f), new Color(0.36f, 0.33f, 0.30f) };
                var grey = new Color(0.72f, 0.68f, 0.62f, 0.95f);
                for (int i = 0; i < names.Length; i++)
                {
                    var k = Box(parent, "Chiave", new Vector2(x, -(y + i * 19f)), new Vector2(15f, 15f));
                    Img(k, "Anello", Vector2.zero, new Vector2(15f, 15f), ring[i], circle);
                    if (i == 0) { HubRect(k, "Asta", 6.5f, 3f, 2f, 9f, HubBoard); HubRect(k, "Braccio", 4f, 5f, 7f, 2f, HubBoard); }
                    else if (i == 1) { HubRect(k, "Asta", 6.3f, 3f, 2.4f, 6f, HubBoard); HubRect(k, "Punto", 6.3f, 10.2f, 2.4f, 2.2f, HubBoard); }      // il "!" disegnato: scritto, cosi' piccolo era un "|"
                    else if (i == 2)
                    {
                        var fill = Img(k, "Materiale", Vector2.zero, new Vector2(15f, 15f), new Color(0.80f, 0.60f, 0.28f), circle);
                        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360; fill.fillOrigin = (int)Image.Origin360.Top; fill.fillClockwise = true; fill.fillAmount = 0.65f;
                        Img(k, "Disco", new Vector2(3f, -3f), new Vector2(9f, 9f), HubBoard, circle);
                    }
                    else
                    {
                        HubRect(k, "Lucchetto", 4.5f, 7f, 6f, 4.5f, grey); HubRect(k, "Arco", 5.5f, 3.5f, 4f, 1.2f, grey);
                        HubRect(k, "ArcoSinistro", 5.5f, 3.5f, 1.2f, 4f, grey); HubRect(k, "ArcoDestro", 8.3f, 3.5f, 1.2f, 4f, grey);
                    }
                    HubText(parent, "ChiaveNome", x + 21f, y + i * 19f - 1.5f, 130f, 18f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal).text = names[i];
                }
            }

            public override void OnShow(HUD h)
            {
                asking = false;
                dialog.gameObject.SetActive(false);
                if (selected == null || !Fabbrica.Albero.Exists(selected) || Fabbrica.InPiedi(selected)) selected = Preferred() ?? selected ?? "volte";
                Refresh();
            }

            public override void OnHide(HUD h) { asking = false; dialog.gameObject.SetActive(false); }

            /// <summary>L'opera da mostrare per prima: quella seguita, la prima che si puo' costruire, la prima sbloccata.</summary>
            static string Preferred()
            {
                if (Fabbrica.Seguita != "") return Fabbrica.Seguita;
                foreach (var d in Opere.Elenco) if (!Fabbrica.InPiedi(d.id) && Fabbrica.Albero.CanBuild(d.id, Fabbrica.Banca) == WorkTree.Check.Ok) return d.id;
                foreach (var d in Opere.Elenco) if (!Fabbrica.InPiedi(d.id) && Fabbrica.Albero.Unlocked(d.id)) return d.id;
                return null;
            }

            public void Select(HUD h, string id)
            {
                if (id == null || !Fabbrica.Albero.Exists(id)) return;
                selected = id;
                Refresh();
            }

            public void Ask(HUD h)
            {
                var d = Opere.Of(selected);
                if (d == null || Fabbrica.InPiedi(selected)) return;
                asking = true; askT = 0f; answer = 0;
                askTitle.text = "Costruire " + Article(d.nome) + "?";
                var parts = new List<string>();
                foreach (var r in Risorse.Tutte) if (d.costo[r.id] > 0) parts.Add(d.costo[r.id] + " " + r.nome.ToLowerInvariant());
                askBody.text = "Dal magazzino: " + string.Join(", ", parts) + ".\n\n" + Oro(d.Effetto(DesertMode.Active));
                dialog.gameObject.SetActive(true);
                dialog.SetAsLastSibling();
                RefreshAnswers();
                Sfx.UI(SoundBank.BookOpen, 0.35f, 1.2f);
            }

            static string Article(string nome) => string.IsNullOrEmpty(nome) ? "" : char.ToLowerInvariant(nome[0]) + nome.Substring(1);

            public override bool Primary(HUD h)
            {
                if (asking) return Answer(h, answer);
                var d = Opere.Of(selected);
                if (d == null) return false;
                if (Fabbrica.InPiedi(selected)) { h.FabSay(d.nome + " è già in piedi.", false); return false; }
                if (Fabbrica.Albero.CanBuild(selected, Fabbrica.Banca) == WorkTree.Check.Ok) { Ask(h); return true; }
                ToggleFollow(h);
                return true;
            }

            bool Answer(HUD h, int i)
            {
                if (!asking) return false;
                asking = false;
                dialog.gameObject.SetActive(false);
                if (i == 1) { ToggleFollow(h); return true; }
                if (i != 0) { Refresh(); return false; }
                return Raise(h);
            }

            /// <summary>Si costruisce: la finestra si chiude e la cattedrale si rifa' (la festa dell'opera la mostra: Cattedrale/OperaCompiuta.cs).</summary>
            bool Raise(HUD h)
            {
                var d = Opere.Of(selected);
                if (d == null) return false;
                var check = Fabbrica.Costruisci(selected);
                if (check != WorkTree.Check.Ok)
                {
                    Sfx.UI(SoundBank.BookNo, 0.6f);
                    h.FabSay(check == WorkTree.Check.Unaffordable ? "Mancano " + Risorse.Testo(Fabbrica.Banca.Missing(d.costo)) + "." : "Prima servono le opere che la reggono.", true);
                    Refresh();
                    return false;
                }
                h.CloseFabbrica(false);
                Sfx.UI(selected.StartsWith("cancello") ? SoundBank.Clang : SoundBank.Toll, 0.75f, 0.85f);
                FloorDirector.I?.HubBuilt(d);
                return true;
            }

            void ToggleFollow(HUD h)
            {
                bool on = Fabbrica.Seguita != selected;
                Fabbrica.Segui(on ? selected : "");
                var d = Opere.Of(selected);
                h.FabSay(on ? "Progetto: " + d.nome + ". Il materiale si conta in alto a destra." : "Nessun progetto seguito.", false);
                Sfx.UI(SoundBank.MagiaScelta, 0.45f, on ? 1.25f : 0.9f);
                Refresh();
            }

            public override void Tick(HUD h, in HubInput inp, float dt)
            {
                time += dt;
                var m = inp.Local;
                if (asking)
                {
                    askT += dt;
                    if (inp.back) { asking = false; dialog.gameObject.SetActive(false); Sfx.UI(SoundBank.BookSeal, 0.3f, 1.3f); return; }
                    if (inp.nx != 0) { answer = Mathf.Clamp(answer + inp.nx, 0, 2); RefreshAnswers(); }
                    for (int i = 0; i < answers.Length; i++)
                    {
                        if (!inp.pointerIn || !answers[i].Over(m)) continue;
                        if (inp.moved && answer != i) { answer = i; RefreshAnswers(); }
                        if (inp.click && askT > 0.35f) { Answer(h, i); return; }
                    }
                    if (inp.confirm && askT > 0.35f) { Answer(h, answer); return; }
                }
                else
                {
                    if (inp.nx != 0 || inp.ny != 0) Move(inp.nx, inp.ny);
                    if (inp.pointerIn)
                    {
                        Sigillo over = null;
                        foreach (var s in seals) if (s.shown && (m - s.at).sqrMagnitude <= (SealD * 0.6f) * (SealD * 0.6f)) over = s;
                        if (over != null && (inp.moved || inp.click))
                        {
                            bool again = over.id == selected;
                            if (!again) { selected = over.id; Refresh(); }
                            if (inp.click && again) { Primary(h); return; }
                        }
                        foreach (var (banco, rect, back) in stalls)
                        {
                            bool on = rect.Contains(m);
                            back.color = new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, on ? 0.4f : 0.16f);
                            if (on && inp.click) { h.SelectFabPage(1); h.fabMarket.Select(h, banco, null); return; }
                        }
                        if (inp.click && build.Over(m)) { if (!Fabbrica.InPiedi(selected) && Fabbrica.Albero.CanBuild(selected, Fabbrica.Banca) == WorkTree.Check.Ok) Ask(h); else Primary(h); return; }
                        if (inp.click && follow.Over(m)) { ToggleFollow(h); return; }
                    }
                    if (inp.confirm) { Primary(h); return; }
                }
                Animate();
            }

            /// <summary>Il sigillo piu' vicino nella direzione premuta (sulla pianta: destra verso l'altare, su verso ovest).</summary>
            void Move(int nx, int ny)
            {
                var from = seals.Find(s => s.id == selected);
                if (from == null) return;
                var dir = new Vector2(nx, -ny).normalized;
                Sigillo best = null; float score = float.MaxValue;
                foreach (var s in seals)
                {
                    if (!s.shown || s == from) continue;
                    var d = s.at - from.at;
                    float len = d.magnitude, cos = Vector2.Dot(d / Mathf.Max(0.01f, len), dir);
                    if (cos < 0.35f) continue;
                    float v = len / (cos * cos);
                    if (v < score) { score = v; best = s; }
                }
                if (best == null) return;
                selected = best.id;
                Sfx.UI(SoundBank.MagiaScelta, 0.18f, 1.45f);
                Refresh();
            }

            void RefreshAnswers()
            {
                bool can = Fabbrica.Albero.CanBuild(selected, Fabbrica.Banca) == WorkTree.Check.Ok;
                answers[0].Set("COSTRUISCI", can, answer == 0);
                answers[1].Set(Fabbrica.Seguita == selected ? "NON SEGUIRE" : "SEGUI", true, answer == 1);
                answers[2].Set("NON ORA", true, answer == 2);
            }

            void Animate()
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(time * 4.2f);
                foreach (var s in seals)
                {
                    if (!s.shown || Fabbrica.InPiedi(s.id) || Fabbrica.Albero.CanBuild(s.id, Fabbrica.Banca) != WorkTree.Check.Ok) { if (s.root != null) s.root.localScale = Vector3.one; continue; }
                    s.ring.color = Color.Lerp(new Color(0.86f, 0.66f, 0.28f), new Color(1f, 0.95f, 0.68f), pulse);
                }
                var c = select.color; c.a = 0.55f + 0.35f * pulse; select.color = c;
            }

            void Refresh()
            {
                var banca = Fabbrica.Banca;
                foreach (var s in seals)
                {
                    s.shown = Fabbrica.Albero.Exists(s.id);
                    s.root.gameObject.SetActive(s.shown);
                    if (!s.shown) continue;
                    var d = Opere.Of(s.id);
                    bool standing = Fabbrica.InPiedi(s.id);
                    bool can = !standing && Fabbrica.Albero.CanBuild(s.id, banca) == WorkTree.Check.Ok;
                    bool open = !standing && !can && Fabbrica.Albero.Unlocked(s.id);
                    bool locked = !standing && !can && !open;
                    s.ring.color = standing ? new Color(0.86f, 0.69f, 0.34f) : can ? new Color(1f, 0.86f, 0.42f) : open ? new Color(0.34f, 0.26f, 0.16f) : new Color(0.24f, 0.22f, 0.20f);
                    s.progress.gameObject.SetActive(open);
                    if (open) { s.progress.fillAmount = Progetto.Avanzamento(d.costo, banca.Get); s.progress.color = new Color(0.80f, 0.60f, 0.28f); }
                    s.disc.color = standing ? new Color(0.80f, 0.62f, 0.28f) : can ? new Color(0.99f, 0.82f, 0.38f) : open ? new Color(0.15f, 0.11f, 0.075f) : new Color(0.12f, 0.11f, 0.10f);
                    s.disc.gameObject.SetActive(true);
                    s.crossV.gameObject.SetActive(standing); s.crossH.gameObject.SetActive(standing);
                    s.lockBody.gameObject.SetActive(locked); s.lockTop.gameObject.SetActive(locked); s.lockL.gameObject.SetActive(locked); s.lockR.gameObject.SetActive(locked);
                    s.mark.text = can ? "!" : "";
                    s.flag.gameObject.SetActive(!standing && Fabbrica.Seguita == s.id);
                }
                RefreshCard();
            }

            void RefreshCard()
            {
                var d = Opere.Of(selected);
                stock.Refresh();
                var sel = seals.Find(s => s.id == selected);
                bool onPlan = sel != null && sel.shown;
                select.gameObject.SetActive(onPlan);
                tipRoot.gameObject.SetActive(onPlan);
                int used = 0;
                if (onPlan)
                {
                    select.rectTransform.anchoredPosition = new Vector2(sel.at.x - (SealD + 12f) * 0.5f, -(sel.at.y - (SealD + 12f) * 0.5f));
                    float w = Mathf.Clamp(d.nome.Length * 7.4f + 16f, 80f, 220f);
                    float x = Mathf.Clamp(sel.at.x - w * 0.5f, 2f, PlanW - w - 2f), y = sel.at.y > PlanH - 52f ? sel.at.y - 40f : sel.at.y + 19f;
                    tipRoot.anchoredPosition = new Vector2(x, -y);
                    tipRoot.sizeDelta = new Vector2(w, 20f);
                    tipBack.rectTransform.sizeDelta = new Vector2(w, 20f);
                    tip.rectTransform.sizeDelta = new Vector2(w, 20f);
                    tip.text = d.nome;
                    // i fili dalle opere che la reggono
                    foreach (var r in d.richiede)
                    {
                        var from = seals.Find(s => s.id == r);
                        if (from == null || !from.shown || used >= lines.Count) continue;
                        var line = lines[used++];
                        line.gameObject.SetActive(true);
                        line.color = Fabbrica.InPiedi(r) ? new Color(0.86f, 0.69f, 0.34f, 0.75f) : new Color(0.90f, 0.30f, 0.22f, 0.85f);
                        FabLine(line, from.at, sel.at, 2.5f);
                    }
                }
                for (int i = used; i < lines.Count; i++) lines[i].gameObject.SetActive(false);
                if (d == null) return;
                var banca = Fabbrica.Banca;
                bool standing = Fabbrica.InPiedi(selected);
                var check = standing ? WorkTree.Check.AlreadyBuilt : Fabbrica.Albero.CanBuild(selected, banca);
                bool followed = Fabbrica.Seguita == selected;
                title.text = d.nome;
                state.text = d.luogo.ToUpperInvariant() + "  ·  " + (standing ? Verde("in piedi") : check == WorkTree.Check.Ok ? Oro("si può costruire adesso") : check == WorkTree.Check.Locked ? Rosso("prima servono altre opere") : "servono materiali") + (followed ? "  ·  <color=#4dccd1>il tuo progetto</color>" : "");
                effect.text = d.Effetto(DesertMode.Active);
                int row = 0;
                foreach (var r in Risorse.Tutte)
                {
                    if (d.costo[r.id] <= 0 || row >= costs.Count) continue;
                    if (standing) costs[row++].Set(r.id, d.costo[r.id], d.costo[r.id]); else costs[row++].Set(r.id, d.costo[r.id], banca.Get(r.id));
                }
                for (int i = row; i < costs.Count; i++) costs[i].Hide();
                var need = new List<string>();
                foreach (var r in d.richiede) need.Add(Fabbrica.InPiedi(r) ? Verde(Opere.Of(r).nome) : Rosso(Opere.Of(r).nome));
                requires.text = need.Count == 0 ? "Non richiede altre opere." : "Richiede: " + string.Join(", ", need);
                var next = new List<string>();
                foreach (var o in Opere.Elenco) if (System.Array.IndexOf(o.richiede, selected) >= 0) next.Add(o.nome);
                opens.text = next.Count == 0 ? "" : "Apre la strada a: " + string.Join(", ", next) + ".";
                float ready = standing ? 1f : Progetto.Avanzamento(d.costo, banca.Get);
                HubSetMeter(meter, CardW - 28f, ready);
                meter.color = standing || ready >= 1f ? HubGreenC : HubBrassC;
                meterText.text = standing ? "" : ready >= 1f ? "i materiali ci sono tutti" : $"materiali al {Mathf.FloorToInt(ready * 100f)}%";
                bool can = check == WorkTree.Check.Ok;
                build.Set(standing ? "GIÀ IN PIEDI" : can ? "COSTRUISCI" : check == WorkTree.Check.Locked ? "ANCORA BLOCCATA" : "MANCANO I MATERIALI", can, can);
                if (standing) follow.Show(false);
                else follow.Set(followed ? "NON SEGUIRE PIÙ" : "SEGUI COME PROGETTO", true, false);
                int up = 0;
                foreach (var o in Opere.Elenco) if (Fabbrica.InPiedi(o.id)) up++;
                footer.text = $"{up} di {Fabbrica.Albero.All.Count} opere in piedi";
            }
        }
    }
}
