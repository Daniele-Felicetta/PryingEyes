using Production.Economy;
using PryingEyes.Cattedrale;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>Lo zaino nell'HUD, a destra sotto la minimappa: le risorse che porti (nelle catacombe) o quelle del magazzino (nella
    /// cattedrale), una riga per risorsa con il suo colore; sopra, l'ultima raccolta ("+ 2 Ossa") che sfuma. Sotto, il progetto seguito
    /// nella Fabbrica: quanto gli manca ancora, e un rintocco quando c'e' tutto. Nella cattedrale il numero in basso a sinistra sono gli
    /// oboli invece dei punti.</summary>
    public partial class HUD
    {
        const int SackRows = 11;
        const float SackTop = -236f, SackRowH = 17f;
        Text sackTitle, sackFeed;
        Text[] sackRows;
        Image[] sackDots;
        float sackFeedT, sackRefreshT, sackPopT;
        Text scoreLabelText;
        Image sackPlate;
        bool sackBuilt;
        const int ProjectRows = 4;
        Text projKind, projName;
        Text[] projRows;
        Image[] projDots;
        Image projPlate;
        string projId;
        bool projReady;

        /// <summary>Per le prove: il progetto mostrato ("" se non ce n'e') e le sue righe.</summary>
        public string ProjectShown => projName != null && projName.gameObject.activeSelf ? projName.text : "";
        public string ProjectLines
        {
            get
            {
                if (projRows == null) return "";
                var sb = new System.Text.StringBuilder();
                foreach (var t in projRows) if (t.gameObject.activeSelf) sb.Append(t.text).Append('\n');
                return sb.ToString();
            }
        }

        void BuildRisorseUI()
        {
            // una piastrina scura dietro il titolo e le righe (cresce con le righe): si legge anche sulla sabbia chiara
            sackPlate = MakeImage("ZainoPiastra", new Color(0.03f, 0.025f, 0.02f, 0.5f));
            sackPlate.sprite = HudArt.PlateFill(); sackPlate.type = Image.Type.Sliced;
            Pin(sackPlate.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, SackTop + 6f), new Vector2(220f, 30f));
            sackPlate.enabled = false;
            sackTitle = MakeText("ZainoTitolo", new Vector2(1, 1), new Vector2(-28, SackTop), new Vector2(240, 18), 12, TextAnchor.UpperRight, "", Dim, FontStyle.Bold);
            sackFeed = MakeText("ZainoRaccolta", new Vector2(1, 1), new Vector2(-28, SackTop + 20f), new Vector2(420, 20), 15, TextAnchor.UpperRight, "", Ink, FontStyle.Bold);
            sackRows = new Text[SackRows];
            sackDots = new Image[SackRows];
            for (int i = 0; i < SackRows; i++)
            {
                sackRows[i] = MakeText("ZainoRiga" + i, new Vector2(1, 1), new Vector2(-44, SackTop - 20f - i * SackRowH), new Vector2(260, 18), 14, TextAnchor.UpperRight, "", Ink, FontStyle.Normal);
                var dot = MakeImage("ZainoColore" + i, Color.white);
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
                rt.anchoredPosition = new Vector2(-28, SackTop - 23f - i * SackRowH); rt.sizeDelta = new Vector2(10, 10);
                sackDots[i] = dot;
                sackRows[i].gameObject.SetActive(false); dot.gameObject.SetActive(false);
            }
            projPlate = MakeImage("ProgettoPiastra", new Color(0.03f, 0.025f, 0.02f, 0.5f));
            projPlate.sprite = HudArt.PlateFill(); projPlate.type = Image.Type.Sliced;
            Pin(projPlate.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, SackTop), new Vector2(220f, 30f));
            projKind = MakeText("ProgettoTipo", new Vector2(1, 1), new Vector2(-28, SackTop), new Vector2(240, 16), 11, TextAnchor.UpperRight, "PROGETTO", new Color(0.86f, 0.72f, 0.40f), FontStyle.Bold);
            projName = MakeText("ProgettoNome", new Vector2(1, 1), new Vector2(-28, SackTop), new Vector2(360, 20), 14, TextAnchor.UpperRight, "", Ink, FontStyle.Bold);
            projRows = new Text[ProjectRows];
            projDots = new Image[ProjectRows];
            for (int i = 0; i < ProjectRows; i++)
            {
                projRows[i] = MakeText("ProgettoRiga" + i, new Vector2(1, 1), new Vector2(-44, SackTop), new Vector2(300, 18), 13, TextAnchor.UpperRight, "", Ink, FontStyle.Normal);
                var dot = MakeImage("ProgettoColore" + i, Color.white);
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
                rt.anchoredPosition = new Vector2(-28, SackTop); rt.sizeDelta = new Vector2(9, 9);
                projDots[i] = dot;
            }
            HideProject();
            Fabbrica.Cambiata += OnSackChanged;
            sackBuilt = true;
        }

        void OnDestroy() { Fabbrica.Cambiata -= OnSackChanged; }
        void OnSackChanged() { sackRefreshT = 0f; }

        /// <summary>L'ultima raccolta, sopra lo zaino ("+ 2 Ossa", "Le tue spoglie: ...").</summary>
        public void RisorsaFeed(string text, Color c)
        {
            if (sackFeed == null) return;
            sackFeed.text = text;
            sackFeed.color = Color.Lerp(c, Ink, 0.25f);
            sackFeedT = 2.6f;
            sackPopT = 0.35f;
        }

        /// <summary>Nella cattedrale il numero in basso a sinistra sono gli oboli.</summary>
        public void SetScoreLabel(string s)
        {
            if (scoreLabelText == null) { var label = Part("ScoreLabel"); if (label != null) scoreLabelText = label.GetComponent<Text>(); }
            if (scoreLabelText != null) scoreLabelText.text = s;
        }

        void UpdateRisorseUI(float dt)
        {
            if (!sackBuilt) return;
            if (sackFeedT > 0f)
            {
                sackFeedT -= dt;
                var c = sackFeed.color; c.a = Mathf.Clamp01(sackFeedT / 0.6f); sackFeed.color = c;
                if (sackFeedT <= 0f) sackFeed.text = "";
            }
            if (sackPopT > 0f) { sackPopT -= dt; float k = 1f + 0.18f * Mathf.Clamp01(sackPopT / 0.35f); sackTitle.rectTransform.localScale = new Vector3(k, k, 1f); }
            sackRefreshT -= dt;
            if (sackRefreshT > 0f) return;
            sackRefreshT = 0.5f;
            var fd = Proc.FloorDirector.I;
            bool on = Catacombe.Attive && GameManager.proc && fd != null && (fd.InHub || fd.floor >= 1);
            if (!on) { sackPlate.enabled = false; sackTitle.text = ""; for (int i = 0; i < SackRows; i++) { sackRows[i].gameObject.SetActive(false); sackDots[i].gameObject.SetActive(false); } HideProject(); return; }
            bool hub = fd.InHub;
            var carried = Fabbrica.Spedizione.Active && !Fabbrica.Diretta ? Fabbrica.Spedizione.Carried : null;
            sackTitle.text = hub ? "MAGAZZINO DELLA CATTEDRALE" : carried != null ? "ZAINO" : "MAGAZZINO";
            int row = 0;
            foreach (var r in Risorse.Tutte)
            {
                if (row >= SackRows) break;
                int n = hub || carried == null ? Fabbrica.Banca.Get(r.id) : carried.Get(r.id);
                if (r.grado == Grado.Moneta && !hub) n = carried != null ? carried.Get(r.id) : 0;
                if (n <= 0) continue;
                sackRows[row].text = r.nome + "  " + n;
                sackRows[row].color = r.grado >= Grado.Rara ? Color.Lerp(new Color(r.r, r.g, r.b), Ink, 0.35f) : Ink;
                sackDots[row].color = new Color(r.r, r.g, r.b, 0.95f);
                sackRows[row].gameObject.SetActive(true); sackDots[row].gameObject.SetActive(true);
                row++;
            }
            if (row == 0)
            {
                sackRows[0].text = hub ? "ancora vuoto" : "vuoto";       // in the cathedral an empty warehouse used to leave its title hanging over nothing
                sackRows[0].color = Dim;
                sackRows[0].gameObject.SetActive(true); sackDots[0].gameObject.SetActive(false);
                row = 1;
            }
            for (int i = row; i < SackRows; i++) { sackRows[i].gameObject.SetActive(false); sackDots[i].gameObject.SetActive(false); }
            // la piastrina copre il titolo e le righe (lo zaino del giocatore: titolo 18, un po' di respiro, una riga ciascuna)
            sackPlate.enabled = true;
            sackPlate.rectTransform.sizeDelta = new Vector2(220f, 34f + row * SackRowH);
            ShowProject(SackTop + 6f - (34f + row * SackRowH) - 8f, hub);
        }

        // ------------------------------------------------------------------ il progetto seguito
        void HideProject()
        {
            projPlate.enabled = false;
            projKind.gameObject.SetActive(false); projName.gameObject.SetActive(false);
            for (int i = 0; i < ProjectRows; i++) { projRows[i].gameObject.SetActive(false); projDots[i].gameObject.SetActive(false); }
            projId = null;
        }

        /// <summary>L'opera seguita, con il bordo alto a 'top': quello che manca contando magazzino e zaino. La prima volta che c'e' tutto
        /// (non quando la si comincia a seguire gia' pronta) lo dice un rintocco.</summary>
        void ShowProject(float top, bool hub)
        {
            string id = Fabbrica.Seguita;
            var def = id != "" ? Opere.Of(id) : null;
            if (def == null) { HideProject(); return; }
            var manca = Progetto.Mancano(def.costo, Fabbrica.Totale);
            bool open = Fabbrica.Albero.Unlocked(id);
            bool ready = manca.IsEmpty && open;
            if (id == projId && ready && !projReady)
            {
                Toast(hub ? $"Hai tutto per «{def.nome}»: costruiscila quando vuoi." : $"Hai tutto per «{def.nome}»: riportalo alla cattedrale.");
                Sfx.UI(SoundBank.Toll, 0.35f, 1.35f);
            }
            projId = id; projReady = ready;

            projKind.gameObject.SetActive(true); projName.gameObject.SetActive(true);
            projKind.rectTransform.anchoredPosition = new Vector2(-28f, top - 5f);
            projName.text = def.nome;
            projName.rectTransform.anchoredPosition = new Vector2(-28f, top - 20f);
            int row = 0;
            void Line(string text, Color color, Color? dot)
            {
                if (row >= ProjectRows) return;
                projRows[row].text = text;
                projRows[row].color = color;
                projRows[row].rectTransform.anchoredPosition = new Vector2(dot.HasValue ? -44f : -28f, top - 41f - row * SackRowH);
                projRows[row].gameObject.SetActive(true);
                projDots[row].gameObject.SetActive(dot.HasValue);
                if (dot.HasValue) { projDots[row].color = dot.Value; projDots[row].rectTransform.anchoredPosition = new Vector2(-28f, top - 44f - row * SackRowH); }
                row++;
            }
            if (!manca.IsEmpty)
            {
                int kinds = 0, shown = 0, space = open ? ProjectRows : ProjectRows - 1;         // un'opera ancora chiusa tiene l'ultima riga per quella che viene prima
                foreach (var r in Risorse.Tutte) if (manca[r.id] > 0) kinds++;
                foreach (var r in Risorse.Tutte)
                {
                    if (manca[r.id] <= 0) continue;
                    if (kinds > space && shown == space - 1) { Line("e altro ancora", Dim, null); break; }
                    Line("mancano " + manca[r.id] + " " + (manca[r.id] == 1 ? r.uno : r.nome.ToLowerInvariant()), Ink, new Color(r.r, r.g, r.b, 0.95f));
                    shown++;
                }
            }
            else if (open) Line(hub ? "c'è tutto: si può costruire" : "c'è tutto: torna su", new Color(0.52f, 0.82f, 0.42f), null);
            if (!open)
                foreach (var q in def.richiede)
                    if (!Fabbrica.InPiedi(q)) { Line("prima: " + Opere.Of(q).nome, Dim, null); break; }
            for (int i = row; i < ProjectRows; i++) { projRows[i].gameObject.SetActive(false); projDots[i].gameObject.SetActive(false); }
            projPlate.enabled = true;
            projPlate.rectTransform.anchoredPosition = new Vector2(-20f, top);
            projPlate.rectTransform.sizeDelta = new Vector2(Mathf.Max(220f, projName.preferredWidth + 24f), 46f + row * SackRowH);
        }
    }
}
