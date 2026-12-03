using UnityEngine;
using UnityEngine.UI;
using PryingEyes.Proc;

namespace PryingEyes
{
    /// <summary>Tabellone (tenendo premuto Tab; F8 sulla sabbia): la partita in cifre, al centro dello schermo su un pannello scuro dal filo d'oro.
    /// Dove si e' (<see cref="PlaceLine"/>), punti, uccisioni e quante alla testa, precisione, prove superate, morti, tempo, equipaggiamento,
    /// occhi di vetro e, in cooperativa, quanti siete. Nel deserto, dove non ci sono prove di ondata ne' occhi da cercare, al loro posto i
    /// dungeon vinti e i boss abbattuti. Si aggiorna mentre lo guardi; mentre e' aperto, il cartello d'uso e l'annuncio al centro si fanno da parte.</summary>
    public partial class HUD
    {
        Image scoreBack, scoreFrame;
        Text scoreTitle, scoreLeft, scoreRight;
        float scoreA;

        void BuildScoreUI()
        {
            scoreFrame = MakeImage("TabelloneFilo", new Color(0.96f, 0.78f, 0.30f, 0f));
            PlaceCenter(scoreFrame.rectTransform, new Vector2(0, 10), new Vector2(624, 334));
            scoreBack = MakeImage("Tabellone", new Color(0.03f, 0.025f, 0.02f, 0f));
            PlaceCenter(scoreBack.rectTransform, new Vector2(0, 10), new Vector2(620, 330));
            scoreTitle = MakeText("TabelloneTitolo", new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(600, 40), 28, TextAnchor.MiddleCenter, "", Ink, FontStyle.Normal);
            scoreTitle.font = Serif();
            scoreLeft = MakeText("TabelloneSinistra", new Vector2(0.5f, 0.5f), new Vector2(-140, -10), new Vector2(260, 250), 16, TextAnchor.UpperRight, "", Dim, FontStyle.Normal);
            scoreRight = MakeText("TabelloneDestra", new Vector2(0.5f, 0.5f), new Vector2(140, -10), new Vector2(260, 250), 16, TextAnchor.UpperLeft, "", Ink, FontStyle.Bold);
            scoreLeft.lineSpacing = 1.35f; scoreRight.lineSpacing = 1.35f;
            SetScoreAlpha(0f);
        }

        static void PlaceCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        void SetScoreAlpha(float a)
        {
            if (scoreBack == null) return;
            scoreFrame.color = new Color(0.96f, 0.78f, 0.30f, 0.55f * a);
            scoreBack.color = new Color(0.03f, 0.025f, 0.02f, 0.88f * a);
            var c = Ink; c.a = a; scoreTitle.color = c; scoreRight.color = c;
            var d = Dim; d.a = a * Dim.a; scoreLeft.color = d;
        }

        /// <summary>Dove si e', detto allo stesso modo dal tabellone e dalla pausa, ogni modalita' con le sue parole: nel deserto il giorno e l'ora,
        /// nella cattedrale il suo nome (li' non c'e' nessun piano), altrove l'ondata e il piano.</summary>
        public static string PlaceLine(string sep = " · ")
        {
            if (Deserto.DesertMode.OnSurface)
            {
                var clock = Deserto.DesertMode.Clock;
                int h = (int)clock.hour, m = (int)((clock.hour - h) * 60f);
                return $"Il deserto{sep}Giorno {clock.day + 1}{sep}{h:00}:{m:00}";
            }
            var fd = FloorDirector.I;
            if (fd != null && fd.InHub) return "La cattedrale";
            int round = RoundDirector.Round, floor = fd != null ? fd.floor : 0;
            return round > 0 ? $"Ondata {Roman(round)}{sep}Piano {floor}" : $"Piano {floor}";
        }

        /// <summary>Quanto si vede una scritta che il tabellone copre (si moltiplica col suo colore, che resta di chi la scrive).</summary>
        static void StandAside(Graphic g, float seen) { if (g != null) g.canvasRenderer.SetAlpha(seen); }

        /// <summary>Il tabellone e' aperto (per le prove).</summary>
        public bool ScoreboardOpen => scoreA > 0.5f;
        /// <summary>Quanto si vedono il cartello d'uso e l'annuncio al centro, 1 col tabellone chiuso (per le prove).</summary>
        public float CentreWritingSeen => promptText != null ? promptText.canvasRenderer.GetAlpha() : 0f;
        /// <summary>Le prove lo aprono senza tastiera.</summary>
        public static bool forceScoreboard;

        void UpdateScoreUI(float dt)
        {
            if (scoreBack == null) return;
            KeyCode scoreKey = Deserto.DesertMode.OnSurface ? KeyCode.F8 : KeyCode.Tab;
            bool want = forceScoreboard || (!GameMenu.Blocked && (SeatInput.GetKey(scoreKey) || TouchControls.Held(TouchControls.Action.Scoreboard)));
            scoreA = Mathf.MoveTowards(scoreA, want ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            SetScoreAlpha(scoreA);
            // il cartello d'uso ("... [F]") e l'annuncio al centro stanno dove si apre il tabellone: gli cedono il posto, e tornano quando si chiude
            StandAside(promptText, 1f - scoreA); StandAside(bannerText, 1f - scoreA); StandAside(bannerSub, 1f - scoreA); StandAside(bannerBand, 1f - scoreA);
            if (scoreA <= 0f) return;
            var gm = GameManager.I;
            if (gm == null) return;
            scoreTitle.text = PlaceLine();
            int fired = GameManager.shotsFired, hit = GameManager.shotsHit, kills = gm.kills, heads = GameManager.headshots;
            float acc = fired > 0 ? 100f * hit / fired : 0f;
            int secs = Mathf.FloorToInt(Time.timeSinceLevelLoad);
            var eq = Equipment.I;
            var he = HiddenEyes.I;
            // due righe cambiano con la modalita': nel deserto non ci sono prove di ondata ne' occhi di vetro, ci sono i dungeon e i boss
            bool desert = Deserto.DesertMode.OnSurface;
            string feats = desert ? "Dungeon vinti" : "Prove superate", featCount = (desert ? Deserto.DesertMode.DungeonsWon.Count : Prove.completed).ToString();
            string finds = desert ? "Boss abbattuti" : "Occhi di vetro";
            string findCount = desert ? Deserto.DesertMode.BossesDown.Count.ToString() : he != null ? $"{he.Found}/{he.Total}" : "-";
            scoreLeft.text = $"Punti\nUccisioni\nAlla testa\nPrecisione\n{feats}\nMedaglie\nMorti\nTempo\nEquipaggiamento\n{finds}" + (Coop.Active ? "\nGiocatori" : "");
            scoreRight.text = $"{gm.score.ToString("N0", It)}\n{kills}\n{heads} ({(kills > 0 ? 100 * heads / kills : 0)}%)\n{acc:F0}%  ({hit}/{fired})\n" +
                              $"{featCount}\n{Medals.Count}\n{GameManager.deaths}\n{secs / 60}:{secs % 60:00}\n" +
                              (eq != null ? $"acquasanta {eq.grenades}, carillon {eq.lures}, mine {eq.mines}" : "-") + "\n" + findCount +
                              (Coop.Active ? $"\n{Targets.Count}" : "");
        }
    }
}
