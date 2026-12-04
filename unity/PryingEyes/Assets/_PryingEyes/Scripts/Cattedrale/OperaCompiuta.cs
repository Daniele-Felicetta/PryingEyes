using System.Collections.Generic;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PryingEyes.Cattedrale
{
    /// <summary>La festa dell'opera compiuta. La cattedrale si e' appena rifatta nel velo d'oro di RebuildHub e, prima di ridarla al giocatore, la si guarda per qualche secondo dal posto migliore per
    /// quell'opera: una colonna di luce dove e' sorta, la polvere d'oro che sale, la campana, il nome, quello che da' e quello che si puo' costruire adesso. Un tasto la salta. La camera si sposta solo
    /// mentre disegna (come nella terza persona, che in quei fotogrammi si fa da parte); il giocatore resta dov'era, fermo e al sicuro. Nello schermo condiviso e nelle prove (salvo
    /// <see cref="NelleProve"/>) non c'e'.</summary>
    public sealed class OperaCompiuta : MonoBehaviour
    {
        public static readonly Color Oro = new Color(0.95f, 0.82f, 0.55f);
        /// <summary>Il velo d'oro con cui la cattedrale si rifa' e da cui la festa si apre: piu' pieno delle scritte, per non abbagliare.</summary>
        public static readonly Color Velo = new Color(0.74f, 0.57f, 0.30f);
        public const float Durata = 5.6f, Saltabile = 0.8f;
        const float Entrata = 0.9f, Uscita = 0.3f, Ritorno = 0.35f, Fov = 56f;

        /// <summary>Le prove automatiche non la vedono, a meno che non la chiedano.</summary>
        public static bool NelleProve;
        public static bool Consentita => !Seats.Split && (!GameManager.autoTest || NelleProve);
        public static OperaCompiuta Corrente { get; private set; }
        /// <summary>La camera che la festa sta usando (la terza persona non la tocca).</summary>
        public static bool Tiene(Camera c) => Corrente != null && Corrente.cam == c;

        /// <summary>Per ogni opera: da dove si guarda (l'occhio va dal primo punto al secondo), che cosa si guarda e dove sta la colonna di luce, quanto e' alta e quanto larga (stretta e bassa dove
        /// coprirebbe quello che si guarda: sotto il davanzale delle vetrate, nella bocca dei cancelli) e quanta luce (meno dove il soggetto e' vicino e chiaro, che bruciava: le statue delle
        /// cappelle, la fonte, la brace). Coordinate della pianta.</summary>
        static readonly (string id, Vector3 da, Vector3 a, Vector3 guarda, Vector2 colonna, float alta, float larga, float luce)[] Posti =
        {
            ("volte", V(18f, 2.2f, 28.5f), V(18f, 3f, 31f), V(18f, 9.5f, 42f), new Vector2(18f, 41f), 10f, 2.4f, 1f),
            ("fonte", V(11.2f, 2.6f, 23.2f), V(10.6f, 2f, 22.4f), V(9f, 0.9f, 21f), new Vector2(8.4f, 20.45f), 4.5f, 1.6f, 0.55f),
            ("sacrestia", V(32.2f, 2.8f, 55.2f), V(30.8f, 2.4f, 56.4f), V(27.4f, 1.2f, 61.5f), new Vector2(27.5f, 61f), 4f, 2.4f, 1f),
            ("ossario", V(6f, 2.4f, 59f), V(7.2f, 2f, 58f), V(10.6f, 0.6f, 56f), new Vector2(10.6f, 55.6f), 4f, 2.4f, 1f),
            ("altare", V(18f, 2f, 55f), V(18f, 2.6f, 58.5f), V(18f, 1.8f, 63.4f), new Vector2(18f, 63.2f), 7f, 2.4f, 1f),
            ("organo", V(19.5f, 2.6f, 31f), V(17.5f, 2.2f, 29f), V(14.2f, 2f, 25.2f), new Vector2(14.2f, 25.2f), 7f, 2.4f, 1f),
            ("confessionale", V(10.8f, 2.2f, 35f), V(10.2f, 1.9f, 33.4f), V(6.8f, 1.2f, 31f), new Vector2(6.9f, 31f), 4f, 2.4f, 1f),
            ("forgia", V(27f, 2.6f, 60f), V(28.4f, 2f, 59f), V(31.4f, 0.9f, 56.4f), new Vector2(31.2f, 56.2f), 4f, 1.6f, 0.6f),
            ("tesoro", V(29.5f, 2.6f, 59.5f), V(28.2f, 2f, 58.8f), V(25.4f, 0.6f, 56.4f), new Vector2(25.5f, 56.2f), 4f, 2.4f, 1f),
            ("cancello_teatro", V(7.2f, 2.2f, 56.5f), V(7.5f, 1.9f, 58.5f), V(7.75f, 1.4f, 63f), new Vector2(7.75f, 62.4f), 2.4f, 0.8f, 1f),
            ("cancello_sanatorio", V(10f, 2.2f, 56.5f), V(10.2f, 1.9f, 58.5f), V(10.45f, 1.4f, 63f), new Vector2(10.45f, 62.4f), 2.4f, 0.8f, 1f),
            ("cancello_conte", V(9.5f, 2.2f, 59.7f), V(7.5f, 1.9f, 60f), V(3f, 1.4f, 60.25f), new Vector2(3.6f, 60.25f), 2.4f, 0.8f, 1f),
            ("campanile", V(24.7f, 10.4f, 18.7f), V(25f, 11.8f, 19f), V(27.2f, 14.6f, 21.2f), new Vector2(27f, 21f), 13.4f, 1.6f, 1f),
            ("cappella_pietra", V(25f, 2.4f, 29f), V(25.8f, 2.2f, 30.4f), V(29.1f, 1.4f, 32f), new Vector2(29.55f, 32f), 5f, 1.4f, 0.45f),     // dietro la statua: un alone, non un velo davanti
            ("cappella_mani", V(25f, 2.4f, 47f), V(25.8f, 2.2f, 45.6f), V(29.1f, 1.4f, 44f), new Vector2(29.55f, 44f), 5f, 1.4f, 0.45f),
            ("vetrata_cardinale", V(21f, 3f, 33f), V(19f, 4.6f, 31f), V(12f, 9.4f, 29f), new Vector2(12.8f, 29f), 8f, 1.4f, 1f),
            ("vetrata_direttore", V(21f, 3f, 40.5f), V(19f, 4.6f, 38.5f), V(12f, 9.4f, 36.5f), new Vector2(12.8f, 36.5f), 8f, 1.4f, 1f),
            ("vetrata_primario", V(21f, 3f, 48f), V(19f, 4.6f, 46f), V(12f, 9.4f, 44f), new Vector2(12.8f, 44f), 8f, 1.4f, 1f),
            ("vetrata_conte", V(21f, 3f, 53.6f), V(19f, 4.6f, 52.2f), V(12f, 9.4f, 50.5f), new Vector2(12.8f, 50.5f), 8f, 1.4f, 1f),
            ("rosone", V(16.4f, 3.2f, 35f), V(17.2f, 4.6f, 31.5f), V(18f, 9.4f, 24f), new Vector2(18f, 24.8f), 7.2f, 1.8f, 1f),
            ("biblioteca_voti", V(15f, 3f, 36f), V(16.5f, 2.4f, 38f), V(22.5f, 1.2f, 42f), new Vector2(22.5f, 41f), 4.5f, 1.4f, 0.8f),           // solo se i leggii non si trovano (Messi)
            ("consacrazione", V(19f, 2.6f, 55.5f), V(17.8f, 2.2f, 56.4f), V(14.2f, 1.2f, 58.8f), new Vector2(14.2f, 58.6f), 4.5f, 1.4f, 0.8f),   // come sopra, per l'altare
        };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static (Vector3 da, Vector3 a, Vector3 guarda, Vector2 colonna, float alta, float larga, float luce) Posto(FloorInstance floor, string id)
        {
            // nel deserto i cancelli dei rami non ci sono (RoomKits.HubCrypt): la festa guarda la facciata dal sagrato
            if (Deserto.DesertMode.Active && id.StartsWith("cancello_")) return (V(13.5f, 2.4f, 4.5f), V(15.2f, 3f, 8f), V(18.2f, 6.5f, 18f), new Vector2(18f, 16.9f), 5.5f, 1.8f, 1f);
            if (Messi(floor, id, out var qui, out var verso, out var room))
            {
                // di tre quarti, dalla parte in cui guarda, restando nella sua stanza
                var lato = new Vector3(verso.z, 0f, -verso.x);
                Vector3 Occhio(float avanti, float fianco, float alto)
                {
                    var e = qui + verso * avanti + lato * fianco;
                    return V(Mathf.Clamp(e.x, room.x0 * 0.1f + 0.45f, room.x1 * 0.1f - 0.45f), alto, Mathf.Clamp(e.z, room.z0 * 0.1f + 0.45f, room.z1 * 0.1f - 0.45f));
                }
                return (Occhio(4.4f, 1.6f, 2.5f), Occhio(3.3f, 1f, 2.1f), qui + Vector3.up * 1.05f, new Vector2(qui.x - verso.x * 0.95f, qui.z - verso.z * 0.95f), 4.5f, 1.4f, 0.8f);
            }
            var p = System.Array.Find(Posti, q => q.id == id);
            if (p.id != null) return (p.da, p.a, p.guarda, p.colonna, p.alta, p.larga, p.luce);
            var at = new Vector3(18f, 0f, 40f);
            return (at + new Vector3(0f, 2.6f, -9f), at + new Vector3(0f, 2.2f, -6f), at + Vector3.up * 2f, new Vector2(at.x, at.z), 7f, 2.4f, 1f);
        }

        /// <summary>I leggii della Biblioteca e l'altare della consacrazione li mette la partita dove trova posto (DesertCathedral.PlaceStations): dove sono, verso dove guardano e in che stanza.
        /// Punti della pianta.</summary>
        static bool Messi(FloorInstance floor, string id, out Vector3 dove, out Vector3 verso, out Room room)
        {
            dove = verso = default; room = null;
            if (floor == null || floor.root == null || floor.plan == null) return false;
            Transform t = id == "consacrazione" ? (Altare.Current != null ? Altare.Current.transform : null)
                : id == "biblioteca_voti" ? (Biblioteca.Current != null && Biblioteca.Current.root != null ? Biblioteca.Current.root.transform : null) : null;
            if (t == null || t.parent != floor.root.transform || t.childCount == 0) return false;
            dove = t.localPosition;
            bool altar = id == "consacrazione";
            room = floor.plan.rooms[altar ? HubPlan.Presbiterio : HubPlan.Navata];
            if (altar) { verso = t.localRotation * Vector3.forward; return true; }              // la fronte dell'altare guarda il centro della stanza
            // la fila dei leggii corre lungo x o lungo z: si guarda di traverso, dalla parte del centro della navata
            var fila = t.GetChild(t.childCount - 1).localPosition - t.GetChild(0).localPosition;
            verso = Mathf.Abs(fila.x) >= Mathf.Abs(fila.z) ? Vector3.forward : Vector3.right;
            if (Vector3.Dot(V(room.CenterX, 0f, room.CenterZ) - dove, verso) < 0f) verso = -verso;
            return true;
        }

        static Vector3 World(FloorInstance floor, Vector3 plan) => floor != null && floor.frame != null ? plan + floor.frame.position : plan;

        /// <summary>Da dove la festa di un'opera guarda, e che cosa, nel mondo, a 'k' (0..1) del suo percorso.</summary>
        public static void Veduta(FloorInstance floor, string id, float k, out Vector3 occhio, out Vector3 guarda)
        {
            var p = Posto(floor, id);
            occhio = World(floor, Vector3.Lerp(p.da, p.a, Ease(k)));
            guarda = World(floor, p.guarda);
        }

        sealed class Granello
        {
            public Transform t;
            public float r, a, y, v, spin;
        }

        OperaDef opera;
        FloorInstance floor;
        Camera cam;
        PlayerController player;
        Canvas hudCanvas;
        Seat seat;
        Vector3 da, a, guarda;
        Vector2 colonna;
        float alta, larga, luce, t, outT = -1f;
        bool swapped, heldLights, released;
        Vector3 savedPos;
        Quaternion savedRot;
        float savedFov;
        int savedMask;
        Image cover, top, bottom;
        CanvasGroup words;
        Text skip;
        GameObject stage;
        readonly List<Granello> grains = new List<Granello>();
        bool secondToll;

        /// <summary>Per le prove: l'opera festeggiata e quanto e' durata finora.</summary>
        public string Opera => opera != null ? opera.id : "";
        public float Elapsed => t;
        public Vector3 Eye => floor != null ? World(floor, Vector3.Lerp(da, a, Ease(t / Durata))) : Vector3.zero;

        public static OperaCompiuta Avvia(FloorInstance floor, OperaDef opera)
        {
            var gm = GameManager.I;
            if (floor == null || opera == null || gm == null || gm.player == null || gm.player.cam == null) return null;
            var camera = gm.player.cam.GetComponent<Camera>();
            if (camera == null) return null;
            if (Corrente != null) Corrente.Release(true);
            var go = new GameObject("FestaOpera");
            var f = go.AddComponent<OperaCompiuta>();
            f.Begin(floor, opera, gm, camera);
            return f;
        }

        void Begin(FloorInstance where, OperaDef what, GameManager gm, Camera camera)
        {
            floor = where; opera = what; cam = camera; player = gm.player; seat = Seats.Current;
            (da, a, guarda, colonna, alta, larga, luce) = Posto(floor, opera.id);
            Corrente = this;
            Seats.SetOverlay(seat, true);
            hudCanvas = gm.hud != null ? gm.hud.GetComponent<Canvas>() : null;
            if (hudCanvas != null) hudCanvas.enabled = false;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
            BuildStage();
            BuildWords();
            HoldLights();
            Sfx.UI(SoundBank.Toll, 0.75f, 0.8f);
            Sfx.UI(SoundBank.Ignite, 0.5f, 0.7f);
        }

        static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        /// <summary>La colonna di luce dove l'opera e' sorta, le sue luci e la polvere d'oro che sale. Figli del piano: se la cattedrale vola, vanno con lei.</summary>
        void BuildStage()
        {
            stage = new GameObject("Festa_" + opera.id);
            stage.transform.SetParent(floor.root.transform, false);
            stage.transform.localPosition = new Vector3(colonna.x, 0.05f, colonna.y);
            var col = ShrineKit.Column(stage.transform, 3, larga, alta, new Color(1f, 0.80f, 0.40f, 0.55f * (0.5f + 0.5f * luce)), "ColonnaFesta");
            col.localPosition = Vector3.zero;
            ShrineKit.PointLight(stage.transform, "LuceFesta", new Vector3(0f, Mathf.Min(alta * 0.45f, 3.2f), 0f), new Color(1f, 0.82f, 0.50f), 4.5f * luce, 9f, 0.15f, 3.2f);
            // la luce su quello che si guarda: nella cattedrale di notte, appena costruita, senza di lei si vedeva solo la colonna (nel deserto c'e' gia' il giorno: ne basta meno)
            bool giorno = Deserto.DesertMode.Active;
            float far = Vector3.Distance(a, guarda), k = (giorno ? 0.4f : 1f) * luce;
            // di giorno la campana e le vetrate hanno il sole: una luce in piu' le faceva bianche
            if (!(giorno && (opera.id == "campanile" || opera.id.StartsWith("vetrata_"))))
            {
                if (opera.id == "campanile") Chiave(V(25.6f, 12.9f, 20.2f), 10f, 10f);                 // la campana, di lato e da sotto
                else Chiave(Vector3.Lerp(a, guarda, 0.55f) + Vector3.up * 0.8f, k * Mathf.Clamp(0.55f * far, 3f, 9f), Mathf.Clamp(1.5f * far, 7f, 20f));
            }
            if (opera.id == "volte") Chiave(V(18f, 13.6f, 45f), k * 8f, 16f);         // la volta, in alto, che e' l'opera
            var gold = ShrineKit.Emit(new Color(1f, 0.78f, 0.35f), 3f);
            var rng = new System.Random(opera.id.Length * 977 + 13);
            for (int i = 0; i < 46; i++)
            {
                var g = new Granello { r = 0.15f + (float)rng.NextDouble() * 1.5f, a = (float)rng.NextDouble() * Mathf.PI * 2f, y = (float)rng.NextDouble() * Mathf.Min(alta, 6f), v = 0.35f + (float)rng.NextDouble() * 0.9f, spin = (float)rng.NextDouble() * 1.6f - 0.8f };
                float size = 0.015f + (float)rng.NextDouble() * 0.03f;
                g.t = ShrineKit.Prim(stage.transform, PrimitiveType.Cube, "Granello", gold, Vector3.zero, Vector3.one * size, new Vector3(45f, 45f, 0f)).transform;
                grains.Add(g);
            }
            Grains(0f);
        }

        /// <summary>Una luce ferma e calda della festa in un punto della pianta (figlia della colonna: se ne va con lei).</summary>
        void Chiave(Vector3 at, float forza, float raggio) =>
            ShrineKit.PointLight(stage.transform, "LuceSoggetto", at - new Vector3(colonna.x, 0.05f, colonna.y), new Color(1f, 0.86f, 0.62f), forza, raggio, 0f);

        void Grains(float dt)
        {
            float roof = Mathf.Min(alta, 6f) + 0.5f;
            foreach (var g in grains)
            {
                g.y += g.v * dt;
                if (g.y > roof) g.y -= roof;
                g.a += g.spin * dt;
                float r = g.r * (1f - 0.35f * g.y / roof);
                g.t.localPosition = new Vector3(Mathf.Cos(g.a) * r, g.y, Mathf.Sin(g.a) * r);
            }
        }

        void BuildWords()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            top = Band("FasciaAlta", 1f, 64f);
            bottom = Band("FasciaBassa", 0f, 196f);
            var holder = new GameObject("Parole", typeof(RectTransform), typeof(CanvasGroup));
            holder.transform.SetParent(transform, false);
            var h = (RectTransform)holder.transform;
            h.anchorMin = Vector2.zero; h.anchorMax = Vector2.one; h.offsetMin = h.offsetMax = Vector2.zero;
            words = holder.GetComponent<CanvasGroup>();
            words.alpha = 0f;
            Line(h, 1f, -32f, 28f, 17, FontStyle.Bold, Oro).text = "O P E R A   C O M P I U T A";
            Line(h, 0f, 158f, 46f, 36, FontStyle.Bold, new Color(0.96f, 0.91f, 0.78f)).text = opera.nome;
            Line(h, 0f, 110f, 46f, 17, FontStyle.Normal, new Color(0.93f, 0.88f, 0.76f, 0.96f)).text = opera.Effetto(Deserto.DesertMode.Active);
            Line(h, 0f, 71f, 24f, 15, FontStyle.Italic, Oro).text = Next();
            int up = 0, tot = 0;
            foreach (var o in Opere.Elenco) { tot++; if (Fabbrica.InPiedi(o.id)) up++; }
            Line(h, 0f, 45f, 22f, 13, FontStyle.Normal, new Color(0.93f, 0.86f, 0.70f, 0.6f)).text = up + " opere in piedi su " + tot;
            skip = Line(h, 0f, 18f, 18f, 11, FontStyle.Normal, new Color(0.93f, 0.86f, 0.70f, 0.45f));
            skip.text = "un tasto per continuare";
            skip.alignment = TextAnchor.MiddleRight;
            var cv = new GameObject("Velo", typeof(RectTransform), typeof(Image));
            cv.transform.SetParent(transform, false);
            var crt = (RectTransform)cv.transform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
            cover = cv.GetComponent<Image>();
            cover.color = Velo; cover.raycastTarget = false;
        }

        /// <summary>Le opere che questa ha appena aperto, o quello che il magazzino permette gia' di costruire.</summary>
        string Next()
        {
            var opened = new List<string>();
            foreach (var o in Opere.Elenco)
                if (!Fabbrica.InPiedi(o.id) && System.Array.IndexOf(o.richiede, opera.id) >= 0 && Fabbrica.Albero.Unlocked(o.id)) opened.Add(o.nome);
            if (opened.Count > 0)
            {
                // quante stanno sulla riga (le volte ne aprono nove), le altre contate
                string line = opened[0];
                int shown = 1;
                while (shown < opened.Count && line.Length + opened[shown].Length < 84) line += ", " + opened[shown++];
                return "Si aprono i cantieri: " + line + (shown < opened.Count ? " e altri " + (opened.Count - shown) : "");
            }
            var ready = new List<string>();
            foreach (var o in Opere.Elenco)
                if (ready.Count < 3 && !Fabbrica.InPiedi(o.id) && Fabbrica.Albero.CanBuild(o.id, Fabbrica.Banca) == Production.Economy.WorkTree.Check.Ok) ready.Add(o.nome);
            return ready.Count > 0 ? "Con quello che hai puoi già costruire: " + string.Join(", ", ready) : "";
        }

        Image Band(string name, float edge, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, edge); rt.anchorMax = new Vector2(1f, edge); rt.pivot = new Vector2(0.5f, edge);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0f, height);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.025f, 0.015f, 0.008f, 0.86f); img.raycastTarget = false;
            var line = new GameObject("Filo", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(rt, false);
            var lr = (RectTransform)line.transform;
            lr.anchorMin = new Vector2(0f, 1f - edge); lr.anchorMax = new Vector2(1f, 1f - edge); lr.pivot = new Vector2(0.5f, 1f - edge);
            lr.anchoredPosition = Vector2.zero; lr.sizeDelta = new Vector2(0f, 2f);
            var li = line.GetComponent<Image>(); li.color = new Color(0.76f, 0.60f, 0.30f, 0.9f); li.raycastTarget = false;
            return img;
        }

        /// <summary>Una riga centrata, con il suo centro a 'y' pixel dal bordo alto (edge 1: y negativo) o basso (edge 0) dello schermo.</summary>
        static Text Line(RectTransform parent, float edge, float y, float height, int size, FontStyle style, Color color)
        {
            var go = new GameObject("Riga", typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, edge); rt.anchorMax = new Vector2(1f, edge); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(-320f, height);
            var t = go.GetComponent<Text>();
            t.font = HUD.Serif(); t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            var s = go.GetComponent<Shadow>(); s.effectColor = new Color(0f, 0f, 0f, 0.85f); s.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        void HoldLights()
        {
            if (RoomProbes.Busy) return;          // le sonde dei riflessi si stanno fotografando: le luci sono loro per un momento
            var eye = Eye;
            LightPool.HoldPoint = eye;
            LightPool.Tick(false, eye);
            heldLights = true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            t += dt;
            if (released)
            {
                outT += dt;
                float k = Mathf.Clamp01((outT - Uscita) / Ritorno);
                cover.color = new Color(Velo.r, Velo.g, Velo.b, 1f - k);
                if (k >= 1f) Destroy(gameObject);
                return;
            }
            var gm = GameManager.I;
            var fd = FloorDirector.I;
            if (gm == null || player == null || !player.alive || GameMenu.InMenu || GameMenu.Paused || fd == null || !fd.InHub || fd.cur != floor || floor.root == null) { Release(true); return; }
            Grains(dt);
            if (!secondToll && t > 0.75f) { secondToll = true; Sfx.UI(SoundBank.Toll, 0.45f, 1.02f); }
            if (heldLights || t > 0.2f) HoldLights();
            var pad = PadControls.Mine.mapper;
            if (outT < 0f && t > Saltabile && (Input.anyKeyDown || pad.Confirm || pad.Cancel || pad.Back || PadControls.PausePressed)) { HUD.EscSpeso(); outT = 0f; }
            if (outT < 0f && t >= Durata) outT = 0f;
            if (outT >= 0f)
            {
                outT += dt;
                cover.color = new Color(Velo.r, Velo.g, Velo.b, Mathf.Clamp01(outT / Uscita));
                if (outT >= Uscita) { Release(false); return; }
            }
            else cover.color = new Color(Velo.r, Velo.g, Velo.b, 1f - Ease(t / Entrata));
            float bands = Ease(t / 0.7f);
            top.rectTransform.sizeDelta = new Vector2(0f, 64f * bands);
            bottom.rectTransform.sizeDelta = new Vector2(0f, 196f * bands);
            words.alpha = Ease((t - 0.45f) / 0.8f);
            skip.enabled = t > Saltabile + 0.4f;
        }

        void LateUpdate()
        {
            if (!released && !GameManager.autoTest && (seat == null || seat.keyboard)) Cursor.visible = false;
        }

        /// <summary>La festa finisce: la camera, le luci e l'HUD tornano al giocatore. 'subito': senza il velo d'oro d'uscita (menu, pausa, un passaggio).</summary>
        void Release(bool now)
        {
            if (released) return;
            released = true;
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            if (swapped && cam != null) Restore(cam);
            if (Corrente == this) Corrente = null;
            if (heldLights) { LightPool.HoldPoint = null; LightPool.Tick(true); heldLights = false; }
            if (hudCanvas != null) hudCanvas.enabled = true;
            Seats.SetOverlay(seat, false);
            if (!GameManager.autoTest && !GameMenu.InMenu && !GameMenu.Paused && (seat == null || seat.keyboard)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (stage != null) Destroy(stage);
            FloorDirector.I?.CeremonyOver();
            if (now) { Destroy(gameObject); return; }
            top.gameObject.SetActive(false); bottom.gameObject.SetActive(false); words.gameObject.SetActive(false);
            outT = Uscita;
        }

        void OnDestroy()
        {
            if (!released)
            {
                released = true;
                RenderPipelineManager.beginCameraRendering -= BeginCamera;
                RenderPipelineManager.endCameraRendering -= EndCamera;
                if (swapped && cam != null) Restore(cam);
                if (heldLights) LightPool.HoldPoint = null;
                if (hudCanvas != null) hudCanvas.enabled = true;
                Seats.SetOverlay(seat, false);
                if (stage != null) Destroy(stage);
                if (FloorDirector.I != null) FloorDirector.I.CeremonyOver();
            }
            if (Corrente == this) Corrente = null;
        }

        void BeginCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (c == null || c != cam || swapped || released || floor == null) return;
            var tr = c.transform;
            savedPos = tr.position; savedRot = tr.rotation; savedFov = c.fieldOfView; savedMask = c.cullingMask;
            swapped = true;
            Posa(c);
        }

        /// <summary>La camera dove la festa la tiene adesso: il punto sul percorso, il campo che si stringe un poco, niente arma e mani in primo piano.</summary>
        void Posa(Camera c)
        {
            Vector3 eye = Eye, look = World(floor, guarda);
            c.transform.SetPositionAndRotation(eye, Quaternion.LookRotation((look - eye).normalized, Vector3.up));
            c.fieldOfView = Mathf.Lerp(Fov + 3f, Fov - 3f, Ease(t / Durata));
            c.cullingMask &= ~(1 << 2);
        }

#if !PE_DISTRIBUTION_BUILD
        /// <summary>Per le foto delle prove: la camera nel posto della festa e le sue scritte davanti a lei per il tempo di un disegno (in Overlay non entrerebbero in una RenderTexture).</summary>
        public void Foto(System.Action<Camera> scatta)
        {
            if (cam == null || released) return;
            var tr = cam.transform;
            Vector3 at = tr.position; Quaternion rot = tr.rotation; float fov = cam.fieldOfView; int mask = cam.cullingMask;
            var canvas = GetComponent<Canvas>();
            Posa(cam);
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.25f;
            try { scatta(cam); }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
                tr.SetPositionAndRotation(at, rot); cam.fieldOfView = fov; cam.cullingMask = mask;
            }
        }
#endif

        void EndCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (swapped && c == cam) Restore(c);
        }

        void Restore(Camera c)
        {
            c.transform.SetPositionAndRotation(savedPos, savedRot);
            c.fieldOfView = savedFov;
            c.cullingMask = savedMask;
            swapped = false;
        }
    }
}
