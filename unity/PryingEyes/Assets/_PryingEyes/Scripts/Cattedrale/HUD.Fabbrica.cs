using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>La finestra della Fabbrica: la cattedrale vista dal leggio. Tre pagine: le opere sulla pianta (si sceglie, si costruisce, si segue come progetto), le botteghe del sagrato
    /// (comprare, vendere, la commissione del giro) e l'officina (i lavori dei maestri con le tue risorse e le tempre, col colpo del maestro). La aprono il leggio del registro, i cantieri, i
    /// cancelli murati e i banchi; si usa con mouse, tastiera e controller come il menu di Select del deserto (HUD.DesertHub.cs, di cui usa le pagine e i comandi). Finche' e' aperta il
    /// giocatore sta fermo. Le pagine stanno in HUD.Fabbrica.Opere.cs, HUD.Fabbrica.Botteghe.cs e HUD.Fabbrica.Officina.cs.</summary>
    public partial class HUD
    {
        RectTransform fabRoot, fabPanel, fabFrame;
        CanvasGroup fabGroup;
        Text fabHint, fabToast, fabCoins;
        Image fabSelLine;
        readonly List<Text> fabTabText = new List<Text>();
        readonly List<Image> fabTabBack = new List<Image>();
        readonly List<Rect> fabTabRect = new List<Rect>();
        List<FabPage> fabPages;
        FabOperePage fabWorks;
        FabBotteghePage fabMarket;
        FabOfficinaPage fabCraft;
        int fabPage, fabFaults;
        bool fabOpen, fabDead;
        float fabOpenT, fabToastT, fabLastHp, fabFit = 1f;
        Vector2 fabLaidFor;
        Seat fabSeat;
        MenuRepeat fabRepeat;
        static HUD fabKeyboard;                 // la finestra aperta da chi ha la tastiera: finche' c'e', l'Esc e' suo

        /// <summary>L'Esc di questo fotogramma e' di una finestra della cattedrale (o della festa di un'opera): il menu di pausa non lo prende, in qualunque ordine girino.</summary>
        public static bool FabbricaTieneEsc => (fabKeyboard != null && fabKeyboard.fabOpen) || OperaCompiuta.Corrente != null;
        /// <summary>L'Esc che ha appena chiuso qualcosa della cattedrale non apre anche la pausa.</summary>
        internal static void EscSpeso() => hubClosedFrame = Time.frameCount;

        public bool FabbricaIsOpen => fabOpen;
        public int FabbricaPageIndex => fabPage;
        public FabOperePage FabbricaOpere { get { EnsureFabbrica(); return fabWorks; } }
        public FabBotteghePage FabbricaBotteghe { get { EnsureFabbrica(); return fabMarket; } }
        public FabOfficinaPage FabbricaOfficina { get { EnsureFabbrica(); return fabCraft; } }
        public RectTransform FabbricaPanel => fabPanel;
        public string FabbricaToast => fabToast != null ? fabToast.text : "";

        /// <summary>Apre la finestra alla pagina data (0 opere, 1 botteghe, 2 officina). Solo nella cattedrale, in piedi e fuori dai passaggi.</summary>
        public bool OpenFabbrica(int page = 0)
        {
            var gm = GameManager.I;
            var fd = FloorDirector.I;
            if (fabDead || gm == null || gm.player == null || fd == null || !fd.InHub || fd.transitioning || !gm.player.alive || gm.player.Downed || OperaCompiuta.Corrente != null) return false;
            if (hubOpen) CloseHub(false);
            EnsureFabbrica();
            if (!fabOpen)
            {
                fabOpen = true; fabOpenT = 0f; fabSeat = Seats.Current;
                fabRepeat = default; fabRepeat.lastMouse = Input.mousePosition;
                fabToastT = 0f; fabToast.text = ""; fabLaidFor = Vector2.zero;
                if (fabSeat == null || fabSeat.keyboard) fabKeyboard = this;
                Seats.SetOverlay(fabSeat, true);
                if (promptText != null) promptText.enabled = false;          // il cartello del mondo (il leggio, il banco) attraverserebbe la finestra
                fabRoot.gameObject.SetActive(true);
                fabRoot.SetAsLastSibling();
                fabGroup.alpha = 0f;
                fabLastHp = gm.player.hp;
                SelectFabPage(page, true);
                Sfx.UI(SoundBank.BookOpen, 0.6f);
            }
            else SelectFabPage(page);
            return true;
        }

        /// <summary>La pagina delle opere su un'opera; con 'ask', se si puo' costruire, con la domanda gia' aperta.</summary>
        public bool OpenWorks(string opera, bool ask)
        {
            if (!OpenFabbrica(0)) return false;
            fabWorks.Select(this, opera);
            if (ask && Fabbrica.Albero.Exists(opera) && !Fabbrica.InPiedi(opera) && Fabbrica.Albero.CanBuild(opera, Fabbrica.Banca) == WorkTree.Check.Ok) fabWorks.Ask(this);
            return true;
        }

        /// <summary>La pagina delle botteghe su un mercante, con un'offerta gia' scelta.</summary>
        public bool OpenMarket(string banco, string offerta = null)
        {
            if (!OpenFabbrica(1)) return false;
            fabMarket.Select(this, banco, offerta);
            return true;
        }

        public void CloseFabbrica(bool sound = true)
        {
            if (!fabOpen) return;
            fabOpen = false;
            if (fabPages != null && fabPage < fabPages.Count) fabPages[fabPage].OnHide(this);
            fabRoot.gameObject.SetActive(false);
            if (promptText != null) promptText.enabled = true;
            if (fabKeyboard == this) fabKeyboard = null;
            EscSpeso();
            Seats.SetOverlay(fabSeat, false);
            if ((fabSeat == null || fabSeat.keyboard) && !GameManager.autoTest) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (sound) Sfx.UI(SoundBank.BookSeal, 0.45f);
        }

        /// <summary>Per le prove e per i bot: l'azione principale della pagina aperta, come il tasto di conferma.</summary>
        public bool FabbricaConferma() => fabOpen && fabPages[fabPage].Primary(this);

        public void SelectFabPage(int i, bool force = false)
        {
            if (fabPages == null) return;
            i = ((i % fabPages.Count) + fabPages.Count) % fabPages.Count;
            if (i == fabPage && !force) return;
            if (fabOpen && fabPage < fabPages.Count && i != fabPage) fabPages[fabPage].OnHide(this);
            fabPage = i;
            for (int k = 0; k < fabPages.Count; k++) fabPages[k].root.gameObject.SetActive(k == i);
            if (fabOpen) fabPages[i].OnShow(this);
            for (int k = 0; k < fabTabText.Count; k++)
            {
                fabTabText[k].color = k == i ? HubInkC : HubDimC;
                fabTabBack[k].color = k == i ? new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.18f) : Color.clear;
            }
            var r = fabTabRect[i];
            fabSelLine.rectTransform.anchoredPosition = new Vector2(r.x + 6f, -(r.y + r.height - 2f));
            fabSelLine.rectTransform.sizeDelta = new Vector2(r.width - 12f, 3f);
            if (fabOpen && !force) Sfx.UI(SoundBank.MagiaScelta, 0.3f, 1.15f);
        }

        public void FabSay(string s, bool bad)
        {
            if (fabToast == null) return;
            fabToast.text = s; fabToast.color = bad ? HubRedC : HubBrassC; fabToastT = 3.8f;
        }

        void UpdateFabbricaUI()
        {
            if (fabDead || !fabOpen) return;
            try { TickFabbrica(); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (++fabFaults >= 3) { fabDead = true; CloseFabbrica(false); }
            }
        }

        void TickFabbrica()
        {
            var gm = GameManager.I;
            var pl = gm != null ? gm.player : null;
            var fd = FloorDirector.I;
            // ferito, morto, in pausa, tornato al menu o in un passaggio: si chiude (il tempo non si ferma)
            if (pl == null || fd == null || !pl.alive || pl.Downed || !fd.InHub || fd.transitioning || GameMenu.InMenu || GameMenu.Paused || pl.hp < fabLastHp - 0.5f) { CloseFabbrica(false); return; }
            fabLastHp = pl.hp;
            float dt = Time.unscaledDeltaTime;
            fabOpenT += dt;
            float k = Mathf.Clamp01(fabOpenT / 0.22f);
            fabGroup.alpha = k;
            var sz = ((RectTransform)transform).rect.size;
            if (sz != fabLaidFor) { fabLaidFor = sz; fabFit = Mathf.Min(1f, Mathf.Min(sz.x / (HubW + 24f), sz.y / (HubH + 24f))); }
            fabPanel.localScale = Vector3.one * (fabFit * Mathf.Lerp(0.96f, 1f, 1f - (1f - k) * (1f - k)));
            var inp = ReadMenuInput(dt, fabPanel, fabPages.Count, ref fabRepeat);
            if (fabOpenT < 0.3f) { inp.confirm = false; inp.click = false; inp.back = false; }       // il tasto che l'ha aperta, ancora in mano
            var page = fabPages[fabPage];
            if (inp.back && !page.CapturesBack) { CloseFabbrica(); return; }
            if (!page.CapturesBack)
            {
                int go = inp.prev ? fabPage - 1 : inp.next ? fabPage + 1 : inp.digit > 0 ? inp.digit - 1 : int.MinValue;
                if (inp.click && inp.pointerIn && inp.pointer.y < HubNavH) for (int i = 0; i < fabTabRect.Count; i++) if (fabTabRect[i].Contains(inp.pointer)) go = i;
                if (go != int.MinValue) { SelectFabPage(go); inp.confirm = false; inp.click = false; page = fabPages[fabPage]; }
            }
            page.Tick(this, inp, dt);
            if (!fabOpen) return;
            string coins = HubNum(Fabbrica.Banca.Get(Risorse.Oboli));
            if (fabCoins.text != coins) fabCoins.text = coins;
            string hint = fabPages[fabPage].Hint;
            if (fabHint.text != hint) fabHint.text = hint;
            if (fabToastT > 0f)
            {
                fabToastT -= dt;
                var c = fabToast.color; c.a = Mathf.Clamp01(fabToastT / 0.6f); fabToast.color = c;
                if (fabToastT <= 0f) fabToast.text = "";
            }
        }

        void EnsureFabbrica()
        {
            if (fabRoot != null) return;
            var go = new GameObject("Fabbrica", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            fabRoot = (RectTransform)go.transform;
            fabRoot.anchorMin = Vector2.zero; fabRoot.anchorMax = Vector2.one; fabRoot.offsetMin = fabRoot.offsetMax = Vector2.zero;
            fabGroup = go.GetComponent<CanvasGroup>();
            var dim = new GameObject("Velo", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(fabRoot, false);
            var drt = (RectTransform)dim.transform;
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;
            var di = dim.GetComponent<Image>(); di.color = new Color(0.02f, 0.012f, 0.006f, 0.66f); di.raycastTarget = false;
            var pg = new GameObject("Pannello", typeof(RectTransform));
            pg.transform.SetParent(fabRoot, false);
            fabPanel = (RectTransform)pg.transform;
            fabPanel.anchorMin = fabPanel.anchorMax = fabPanel.pivot = new Vector2(0.5f, 0.5f);
            fabPanel.anchoredPosition = Vector2.zero; fabPanel.sizeDelta = new Vector2(HubW, HubH);
            fabFrame = Box(fabPanel, "Cornice", Vector2.zero, new Vector2(HubW, HubH));
            Img(fabFrame, "Fondo", Vector2.zero, new Vector2(HubW, HubH), HubBoard, null);
            Img(fabFrame, "FiloAlto", new Vector2(5f, -5f), new Vector2(HubW - 10f, 2f), HubBrassC, null);
            Img(fabFrame, "FiloBasso", new Vector2(5f, -(HubH - 7f)), new Vector2(HubW - 10f, 2f), HubBrassC, null);
            Img(fabFrame, "FiloSinistro", new Vector2(5f, -5f), new Vector2(2f, HubH - 10f), HubBrassC, null);
            Img(fabFrame, "FiloDestro", new Vector2(HubW - 7f, -5f), new Vector2(2f, HubH - 10f), HubBrassC, null);
            var stud = CircleSprite();
            foreach (var p in new[] { new Vector2(2f, -2f), new Vector2(HubW - 9f, -2f), new Vector2(2f, -(HubH - 9f)), new Vector2(HubW - 9f, -(HubH - 9f)) }) Img(fabFrame, "Chiodo", p, new Vector2(7f, 7f), HubBrassC, stud);
            Img(fabFrame, "Barra", new Vector2(8f, -8f), new Vector2(HubW - 16f, HubNavH - 8f), HubBar, null);
            Img(fabFrame, "BarraFilo", new Vector2(8f, -(HubNavH - 1f)), new Vector2(HubW - 16f, 1.5f), new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.55f), null);
            fabWorks = new FabOperePage { label = "Le opere" };
            fabMarket = new FabBotteghePage { label = "Le botteghe" };
            fabCraft = new FabOfficinaPage { label = "L'officina" };
            fabPages = new List<FabPage> { fabWorks, fabMarket, fabCraft };
            const float tabY = 14f, tabH = 38f;
            HubText(fabFrame, "LB", 14f, tabY + 6f, 44f, 26f, 12, TextAnchor.MiddleCenter, HubDimC, FontStyle.Bold).text = "Q  LB";
            float x = 66f;
            for (int i = 0; i < fabPages.Count; i++)
            {
                float w = 44f + fabPages[i].label.Length * 9.5f;
                fabTabBack.Add(Img(fabFrame, "Scheda" + i, new Vector2(x, -tabY), new Vector2(w, tabH), Color.clear, null));
                var t = HubText(fabFrame, "Etichetta" + i, x, tabY, w, tabH, 18, TextAnchor.MiddleCenter, HubDimC, FontStyle.Bold, true);
                t.text = fabPages[i].label;
                fabTabText.Add(t); fabTabRect.Add(new Rect(x, tabY, w, tabH));
                x += w + 8f;
            }
            fabSelLine = Img(fabFrame, "Sottolinea", Vector2.zero, new Vector2(80f, 3f), HubBrassC, null);
            HubText(fabFrame, "RB", x - 4f, tabY + 6f, 52f, 26f, 12, TextAnchor.MiddleCenter, HubDimC, FontStyle.Bold).text = "E  RB";
            Img(fabFrame, "Moneta", new Vector2(HubW - 200f, -(tabY + 9f)), new Vector2(20f, 20f), new Color(0.86f, 0.72f, 0.40f), stud);
            Img(fabFrame, "MonetaFoto", new Vector2(HubW - 195f, -(tabY + 14f)), new Vector2(10f, 10f), HubBar, stud);
            HubText(fabFrame, "OboliEtichetta", HubW - 172f, tabY + 1f, 60f, 16f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Bold).text = "OBOLI";
            fabCoins = HubText(fabFrame, "Oboli", HubW - 174f, tabY + 14f, 150f, 24f, 22, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold, true);
            var content = Box(fabFrame, "Contenuto", new Vector2(HubPad, -HubContentY), new Vector2(HubContentW, HubContentH));
            foreach (var p in fabPages)
            {
                p.root = Box(content, "Pagina " + p.label, Vector2.zero, new Vector2(HubContentW, HubContentH));
                p.Build(this, p.root);
                p.root.gameObject.SetActive(false);
            }
            Img(fabFrame, "PiedeFilo", new Vector2(HubPad, -(HubH - HubFootH - 6f)), new Vector2(HubW - 2f * HubPad, 1f), new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.35f), null);
            fabHint = HubText(fabFrame, "Comandi", HubPad + 2f, HubH - HubFootH - 2f, HubW * 0.56f, 24f, 12, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
            fabToast = HubText(fabFrame, "Avviso", HubW * 0.40f, HubH - HubFootH - 2f, HubW * 0.60f - HubPad, 24f, 14, TextAnchor.MiddleRight, HubBrassC, FontStyle.Bold);
            fabRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ attrezzi comuni alle pagine
        /// <summary>Una pagina della finestra della Fabbrica: una pagina del menu di Select con in piu' la sua azione principale.</summary>
        public abstract class FabPage : HubPage
        {
            /// <summary>L'azione principale della pagina (conferma): vero se ha fatto qualcosa.</summary>
            public virtual bool Primary(HUD h) => false;
        }

        static Color RisorsaColore(string id)
        {
            var r = Risorse.Of(id);
            return r != null ? new Color(r.r, r.g, r.b) : Color.white;
        }

        static string Verde(string s) => "<color=#84d16b>" + s + "</color>";
        static string Rosso(string s) => "<color=#e66152>" + s + "</color>";
        static string Oro(string s) => "<color=#dcb866>" + s + "</color>";

        /// <summary>"12 ossa", "1 cuore", "48 oboli", "Mina del reliquiario": una quantita' di una cosa del magazzino.</summary>
        static string Quanto(string id, int n)
        {
            var r = Risorse.Of(id);
            if (r == null) return n + " " + id;
            if (r.grado == Grado.Rifornimento) return n == 1 ? r.nome : n + " × " + r.nome;
            return HubNum(n) + " " + (n == 1 ? r.uno : r.nome.ToLowerInvariant());
        }

        /// <summary>Un mucchio in parole, risorsa per risorsa nell'ordine del magazzino.</summary>
        static string Mucchio(Bundle b)
        {
            var parts = new List<string>();
            if (b != null)
            {
                foreach (var r in Risorse.Tutte) if (b[r.id] > 0) parts.Add(Quanto(r.id, b[r.id]));
                foreach (var s in Rifornimenti.Tutti) if (b[s.id] > 0) parts.Add(Quanto(s.id, b[s.id]));
            }
            return parts.Count == 0 ? "niente" : string.Join(", ", parts);
        }

        static string Primo(Bundle b)
        {
            foreach (var e in b) return e.Key;
            return null;
        }

        /// <summary>Un filo dritto da un punto a un altro (coordinate con y verso il basso).</summary>
        static void FabLine(Image line, Vector2 a, Vector2 b, float spessore)
        {
            var rt = line.rectTransform;
            var d = new Vector2(b.x - a.x, -(b.y - a.y));
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(a.x, -a.y);
            rt.sizeDelta = new Vector2(d.magnitude, spessore);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        /// <summary>Una riga "pallino, nome, quanto ne hai contro quanto serve" con la barra sotto.</summary>
        sealed class CostRow
        {
            public RectTransform root;
            Image dot, fill;
            Text name, count;
            float width;

            public static CostRow Make(Transform parent, float x, float y, float w)
            {
                var r = new CostRow { width = w - 22f };
                r.root = Box(parent, "Costo", new Vector2(x, -y), new Vector2(w, 23f));
                r.dot = Img(r.root, "Pallino", new Vector2(2f, -3f), new Vector2(11f, 11f), Color.white, CircleSprite());
                r.name = HubText(r.root, "Nome", 22f, 0f, w - 140f, 17f, 13, TextAnchor.MiddleLeft, HubInkC, FontStyle.Normal);
                r.count = HubText(r.root, "Conto", w - 140f, 0f, 140f, 17f, 13, TextAnchor.MiddleRight, HubInkC, FontStyle.Bold);
                HubRect(r.root, "BarraFondo", 22f, 18f, w - 22f, 3f, new Color(1f, 1f, 1f, 0.09f));
                r.fill = HubRect(r.root, "Barra", 22f, 18f, w - 22f, 3f, HubBrassC);
                return r;
            }

            public void Set(string id, int need, int have)
            {
                root.gameObject.SetActive(true);
                var col = RisorsaColore(id);
                dot.color = col;
                name.text = Risorse.Nome(id);
                bool ok = have >= need;
                count.text = ok ? HubNum(need) + "  " + Verde("ci sono") : HubNum(have) + " / " + HubNum(need);
                count.color = ok ? HubInkC : HubRedC;
                fill.color = ok ? HubGreenC : Color.Lerp(col, HubBrassC, 0.35f);
                HubSetMeter(fill, width, need <= 0 ? 1f : have / (float)need);
            }

            public void Hide() => root.gameObject.SetActive(false);
        }

        /// <summary>Un bottone disegnato: il fondo e la scritta, acceso quando e' scelto, spento quando non si puo'.</summary>
        sealed class FabButton
        {
            public Rect rect;
            Image back;
            Text text;

            public static FabButton Make(Transform parent, string name, Rect r, int fs = 15)
            {
                var b = new FabButton { rect = r };
                b.back = HubRect(parent, name, r.x, r.y, r.width, r.height, HubCardHi);
                b.text = HubText(parent, name + "Testo", r.x + 4f, r.y, r.width - 8f, r.height, fs, TextAnchor.MiddleCenter, HubInkC, FontStyle.Bold);
                return b;
            }

            public void Set(string s, bool can, bool chosen)
            {
                Show(true);
                text.text = s;
                back.color = !can ? new Color(1f, 1f, 1f, chosen ? 0.13f : 0.05f) : chosen ? new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.95f) : new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.28f);
                text.color = !can ? HubDimC : chosen ? new Color(0.09f, 0.06f, 0.03f) : HubInkC;
            }

            public void Show(bool on) { back.gameObject.SetActive(on); text.gameObject.SetActive(on); }
            public bool Over(Vector2 p) => back.gameObject.activeSelf && rect.Contains(p);
        }

        /// <summary>La striscia del magazzino: ogni risorsa con il suo colore e quanta ce n'e' (e i rifornimenti che ci sono).</summary>
        sealed class StockStrip
        {
            readonly List<Image> dots = new List<Image>();
            readonly List<Text> texts = new List<Text>();
            RectTransform root;
            float colW;
            int cols;

            public static StockStrip Make(Transform parent, float x, float y, float w, float h, int cols)
            {
                var s = new StockStrip { cols = cols, colW = (w - 16f) / cols };
                s.root = Box(parent, "Magazzino", new Vector2(x, -y), new Vector2(w, h));
                Img(s.root, "Fondo", Vector2.zero, new Vector2(w, h), HubCard, null);
                HubText(s.root, "Titolo", 10f, 4f, w - 20f, 16f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Bold).text = "IL MAGAZZINO DELLA CATTEDRALE";
                return s;
            }

            public void Refresh()
            {
                int n = 0;
                foreach (var r in Risorse.Tutte)
                {
                    if (r.grado == Grado.Moneta) continue;
                    Row(n++, new Color(r.r, r.g, r.b), r.nome, Fabbrica.Banca.Get(r.id));
                }
                foreach (var s in Rifornimenti.Tutti)
                {
                    int have = Fabbrica.Banca.Get(s.id);
                    if (have > 0) Row(n++, new Color(0.80f, 0.86f, 0.95f), s.nome, have);
                }
                for (int i = n; i < texts.Count; i++) { texts[i].gameObject.SetActive(false); dots[i].gameObject.SetActive(false); }
            }

            void Row(int i, Color c, string name, int have)
            {
                while (texts.Count <= i)
                {
                    int k = texts.Count;
                    float x = 10f + (k % cols) * colW, y = 24f + (k / cols) * 18f;
                    dots.Add(Img(root, "Pallino" + k, new Vector2(x, -(y + 5f)), new Vector2(9f, 9f), Color.white, CircleSprite()));
                    texts.Add(HubText(root, "Voce" + k, x + 14f, y, colW - 16f, 18f, 12, TextAnchor.MiddleLeft, HubInkC, FontStyle.Normal));
                }
                texts[i].gameObject.SetActive(true); dots[i].gameObject.SetActive(true);
                dots[i].color = have > 0 ? c : new Color(c.r, c.g, c.b, 0.35f);
                texts[i].text = name + "  <b>" + HubNum(have) + "</b>";
                texts[i].color = have > 0 ? HubInkC : HubDimC;
            }
        }
    }
}
