#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Reflection;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes.Deserto
{
    /// <summary>Fase "coerenza": quello che il deserto ha in comune con la modalita' standard. Il tabellone (e la pausa, che usa la stessa riga) dice
    /// giorno e ora, non "Piano 0", ha le righe del deserto e la scritta al centro gli cede il posto; la morte parla del deserto; le cose una volta per
    /// piano (quattro potenziamenti, la Rinascita, rialzarsi da soli) qui tornano ogni giorno; le tre cose che si raccolgono (oggetti del deserto,
    /// risorse, potenziamenti) hanno la stessa colonna di luce; "Come si gioca" racconta il deserto.
    /// Con -desertshots: coerenza-tabellone, coerenza-giorno, coerenza-oggetti, coerenza-guida e coerenza-guida-controller.</summary>
    public sealed partial class DesertTest
    {
        static string HudText(string part)
        {
            var t = Gm.hud.Part(part);
            var text = t != null ? t.GetComponent<Text>() : null;
            return text != null ? text.text : "";
        }

        /// <summary>Quanto si vede una scritta dell'HUD quando qualcosa la copre (il tabellone), al di la' del suo colore.</summary>
        static float HudSeen(string part)
        {
            var t = Gm.hud.Part(part);
            var g = t != null ? t.GetComponent<Graphic>() : null;
            return g != null ? g.canvasRenderer.GetAlpha() : -1f;
        }

        static T MenuField<T>(GameMenu menu, string name) where T : class =>
            typeof(GameMenu).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(menu) as T;

        /// <summary>Una fotografia del menu: la sua tela sta sopra lo schermo, per la foto passa davanti alla camera (alla misura della foto, 1600x900).</summary>
        void ShotMenu(string name, GameMenu menu)
        {
            if (!shots) return;
            var canvas = menu.GetComponent<Canvas>();
            menu.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Camera.main; canvas.planeDistance = 0.2f;
            canvas.scaleFactor = 1.25f;
            Shot(name);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
        }

        /// <summary>Esegue 'there' con l'HUD come su uno schermo grande quanto la foto (1600x900, un 16:9). Lo schermo delle prove ha un'altra
        /// misura, molto piu' larga, e il quadro dell'HUD seguirebbe quella: gli angoli finirebbero stretti verso il centro, uno addosso
        /// all'altro, come non succede a chi gioca.</summary>
        IEnumerator AsOnScreen(System.Action there)
        {
            var cam = Camera.main; var canvas = Gm.hud.GetComponent<Canvas>();
            var screen = RenderTexture.GetTemporary(1600, 900, 24);
            var target = cam.targetTexture; cam.targetTexture = screen;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.2f;
            yield return null; yield return null;           // l'HUD rifa' il quadro per questa misura
            there();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
            cam.targetTexture = target; RenderTexture.ReleaseTemporary(screen);
            yield return null;
        }

        /// <summary>Quante unita' dell'HUD restano tra il bordo destro di un pezzo al centro (di una scritta, quanto e' lunga davvero) e la
        /// minimappa.</summary>
        static float RoomToMiniMap(string part)
        {
            var hud = (RectTransform)Gm.hud.transform;
            var mini = Gm.hud.Part("MinimappaDeserto") as RectTransform;
            var piece = Gm.hud.Part(part) as RectTransform;
            if (mini == null || piece == null || !mini.gameObject.activeInHierarchy) return float.NaN;
            var corners = new Vector3[4];
            mini.GetWorldCorners(corners);
            float edge = hud.InverseTransformPoint(corners[0]).x;
            piece.GetWorldCorners(corners);
            float left = hud.InverseTransformPoint(corners[0]).x, right = hud.InverseTransformPoint(corners[2]).x;
            var text = piece.GetComponent<Text>();
            if (text != null) right = (left + right) * 0.5f + Mathf.Min(text.preferredWidth, right - left) * 0.5f;
            return edge - right;
        }

        /// <summary>Quanti piani della colonna 'name' di una cosa a terra usano il materiale condiviso.</summary>
        static int ColumnPlanes(Component thing, string name)
        {
            var column = thing != null ? thing.transform.Find(name) : null;
            int n = 0;
            if (column != null) foreach (var r in column.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial == ShrineKit.ColumnMat) n++;
            return n;
        }

        IEnumerator ModeCoherence()
        {
            var pl = Pl;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            var open = OpenSand();
            yield return GoTo(open.x, open.y, 2f);

            // il tabellone e la riga della pausa; la scritta al centro, che starebbe sotto il pannello, gli cede il posto
            Gm.hud.Banner("Annuncio", "il tabellone si apre qui sopra");
            HUD.forceScoreboard = true;
            yield return new WaitForSeconds(0.4f);
            string today = $"Giorno {DesertMode.Clock.day + 1}", title = HudText("TabelloneTitolo"), rows = HudText("TabelloneSinistra"), pause = HUD.PlaceLine("  ·  ");
            Check("coerenza: il tabellone nel deserto dice giorno e ora", title.StartsWith("Il deserto") && title.Contains(today), title);
            Check("coerenza: il tabellone nel deserto conta dungeon e boss al posto di prove e occhi",
                rows.Contains("Dungeon vinti") && rows.Contains("Boss abbattuti") && !rows.Contains("Prove superate") && !rows.Contains("Occhi di vetro"), rows.Replace('\n', '|'));
            Check("coerenza: la pausa dice dove si e' con le stesse parole", pause.StartsWith("Il deserto  ·  " + today), pause);
            float covered = Mathf.Max(Gm.hud.CentreWritingSeen, HudSeen("Banner"), HudSeen("BannerSub"));
            Check("coerenza: col tabellone aperto cartello d'uso e annuncio si fanno da parte", covered >= 0f && covered < 0.05f, $"si vedono per {covered:F2}");
            yield return AsOnScreen(() =>
            {
                float room = RoomToMiniMap("TabelloneFilo");
                Check("coerenza: il tabellone sta libero dalla minimappa", room > 0f, $"restano {room:F0} unita'; schermo delle prove {Screen.width}x{Screen.height}");
                Shot("coerenza-tabellone");
            });
            HUD.forceScoreboard = false;
            yield return new WaitForSeconds(0.4f);
            float back = Mathf.Min(Gm.hud.CentreWritingSeen, HudSeen("Banner"), HudSeen("BannerSub"));
            Check("coerenza: chiuso il tabellone tornano", back > 0.95f, $"si vedono per {back:F2}");

            // morire sulla sabbia senza niente da perdere: la frase dice dove si torna, e non e' un hotel
            var perksWere = pl.PerkState.Capture();
            int pointsWere = Gm.score;
            pl.PerkState.ResetRun(); Gm.score = 0;
            string sentence = Fd.DeathPenalty() ?? "";
            Gm.score = pointsWere;
            Check("coerenza: morendo sulla sabbia a mani vuote si parla del deserto", sentence.Contains("deserto") && !sentence.Contains("hotel"), sentence);

            // la Rinascita e il rialzarsi da soli, una volta per piano: si usano tutti e due, per vederli tornare col giorno nuovo
            bool god = godMode;
            godMode = false; pl.invulnerable = false;
            pl.PerkState.Add(PerkId.Rinascita);
            pl.Hurt(99999f);
            string bookLine = HudText("BannerSub");
            bool bookUsed = pl.alive && !pl.Downed && !pl.PerkState.ReviveReady;
            yield return new WaitForSeconds(3.2f);          // la tregua della Rinascita
            pl.Hurt(99999f);
            bool down = pl.Downed;
            pl.testHoldUse = true;
            for (float t = 0f; t < PlayerController.SelfReviveTime + 2f && pl.Downed; t += Time.deltaTime) yield return null;
            pl.testHoldUse = false;
            string upLine = HudText("BannerSub");
            godMode = god; pl.invulnerable = true;
            Check("coerenza: usate la Rinascita e la possibilita' di rialzarsi da soli", bookUsed && down && pl.alive && !pl.Downed && !pl.SelfReviveAvailable,
                $"libro {bookUsed}, a terra {down}, in piedi {pl.alive && !pl.Downed}, ancora da solo {pl.SelfReviveAvailable}");
            Check("coerenza: nel deserto le frasi dicono 'al giorno' e 'oggi'", bookLine.Contains("una volta al giorno") && upLine.Contains("oggi") && !upLine.Contains("piano"), bookLine + " | " + upLine);

            // i potenziamenti: il tetto e' di quattro, e nel deserto si riapre a ogni giorno
            bool dropsWere = Drops.disabled;
            Drops.ResetRun(); Drops.disabled = true;          // niente cadute a caso mentre si conta
            for (int i = 0; i < Drops.PerFloor; i++)
                Drops.Spawn((DropKind)i, pl.transform.position + Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 9f);
            Check("coerenza: quattro potenziamenti riempiono il tetto del giorno", Drops.OnFloor == Drops.PerFloor, $"{Drops.OnFloor} su {Drops.PerFloor}");
            int day = DesertMode.Clock.day;
            DesertMode.Clock.day = day + 1;
            yield return null; yield return null;
            Check("coerenza: al giorno nuovo il tetto si riapre e quelli a terra restano", Drops.OnFloor == 0 && Drops.Live.Count == Drops.PerFloor, $"tetto {Drops.OnFloor}, a terra {Drops.Live.Count}");
            Check("coerenza: al giorno nuovo tornano la Rinascita e il rialzarsi da soli", pl.PerkState.ReviveReady && pl.SelfReviveAvailable, $"libro {pl.PerkState.ReviveReady}, da solo {pl.SelfReviveAvailable}");
            string head = HudText("Banner"), sub = HudText("BannerSub");
            Check("coerenza: il giorno nuovo si annuncia", head == $"GIORNO {day + 2}" && sub.Contains("mezzanotte"), head + " | " + sub);
            yield return new WaitForSeconds(0.6f);
            yield return AsOnScreen(() =>
            {
                float room = Mathf.Min(RoomToMiniMap("Banner"), RoomToMiniMap("BannerSub"));
                Check("coerenza: l'annuncio del giorno sta libero dalla minimappa", room > 0f, $"restano {room:F0} unita'");
                Shot("coerenza-giorno");
            });
            pl.PerkState.Restore(perksWere); pl.Heal(1000f);
            DesertMode.Clock.day = day;
            yield return null; yield return null;
            Gm.hud.Banner("", "");
            Drops.NewFloor();

            // le tre cose che si raccolgono, una accanto all'altra, fuori dalla loro portata
            Vector3 ahead = pl.cam.forward; ahead.y = 0f; ahead.Normalize();
            Vector3 mid = pl.transform.position + ahead * 5.4f, side = Vector3.Cross(Vector3.up, ahead) * 1.7f;
            Vector3 OnSand(Vector3 p) { p.y = DesertWorld.Height(p.x, p.z) + 0.05f; return p; }
            var found = DesertPickup.Spawn(null, OnSand(mid - side), PickKind.Points, 50, 0L);
            var ember = RisorsaPickup.Spawn(Bundle.One(Risorse.Brace, 1), OnSand(mid));
            var eye = Drops.Spawn(DropKind.Insta, OnSand(mid + side), false);
            yield return new WaitForSeconds(0.8f);
            int a = ColumnPlanes(found, "Colonna"), b = ColumnPlanes(ember, "Colonna"), c = ColumnPlanes(eye, "Fascio");
            Check("coerenza: oggetti, risorse e potenziamenti hanno la stessa colonna di luce", a == 2 && b == 2 && c == 3, $"piani: oggetto {a}, risorsa {b}, potenziamento {c}");
            float hour = DesertMode.Clock.hour;
            yield return Snap("coerenza-oggetti", 19.2f, mid + Vector3.up * 0.8f, 0.8f);
            if (DesertSky.I != null) DesertSky.I.SetHour(hour, false);
            if (found != null) Destroy(found.gameObject);
            if (ember != null) Destroy(ember.gameObject);
            Drops.NewFloor();
            Drops.disabled = dropsWere;

            // "Come si gioca" racconta la partita che si sta giocando (le prove girano senza menu: se ne fa uno, si legge e si butta via)
            if (GameMenu.I != null) yield break;
            GameMenu.Create();
            var menu = GameMenu.I;
            yield return null; yield return null;           // le scritte seguono la partita dal primo fotogramma del menu
            var help = MenuField<RectTransform>(menu, "helpPanel");
            menu.SendMessage("Show", help);
            menu.SendMessage("SelectHelpPage", (object)0);          // uno zero nudo si leggerebbe come SendMessageOptions, senza argomento
            yield return null; yield return null;
            var page = new System.Text.StringBuilder();
            foreach (var text in help.GetComponentsInChildren<Text>(false)) page.Append(text.text).Append('\n');
            string guide = page.ToString();
            Check("coerenza: 'Come si gioca' nel deserto parla di dungeon e non di ascensori", guide.Contains("Il deserto") && guide.Contains("I DUNGEON") && guide.Contains("rinunciano") && !guide.Contains("ascensore") && !guide.Contains("La Torre"), guide.Replace('\n', '|'));
            bool island = DesertIslandBody.Active;
            Check("coerenza: 'Come si gioca' dice della corda se la cattedrale vola, e solo allora", guide.Contains("con la corda") == island, $"isola {island}: {guide.Replace('\n', '|')}");
            string sheet = MenuField<Text>(menu, "padHelp")?.text ?? "";
            Check("coerenza: sulla sabbia il foglio dei tasti della pausa dice che Back apre il menu di Select", sheet.Contains("Back menu Select"), sheet.Replace('\n', '|'));
            yield return new WaitForSecondsRealtime(0.4f);      // il pannello entra in dissolvenza (MenuPanelFade) e il tempo del gioco e' fermo
            ShotMenu("coerenza-guida", menu);
            yield return null;
            menu.SendMessage("SelectHelpPage", 2);
            yield return null; yield return null;
            ShotMenu("coerenza-guida-controller", menu);
            yield return null;
            Destroy(menu.gameObject);
            yield return null;
            var hudCanvas = Gm.hud.GetComponent<Canvas>();
            if (hudCanvas != null) hudCanvas.enabled = true;          // il menu l'aveva spento
        }
    }
}
#endif
