#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes.Deserto
{
    /// <summary>Fase "coerenza": quello che il deserto ha in comune con la modalita' standard. Il tabellone (e la pausa, che usa la stessa riga) dice
    /// giorno e ora, non "Piano 0", e ha le righe del deserto; i quattro potenziamenti per piano qui sono quattro al giorno; le tre cose che si
    /// raccolgono (oggetti del deserto, risorse, potenziamenti) hanno la stessa colonna di luce. Con -desertshots: coerenza-tabellone e coerenza-oggetti.</summary>
    public sealed partial class DesertTest
    {
        static string HudText(string part)
        {
            var t = Gm.hud.Part(part);
            var text = t != null ? t.GetComponent<Text>() : null;
            return text != null ? text.text : "";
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

            // il tabellone e la riga della pausa
            HUD.forceScoreboard = true;
            yield return new WaitForSeconds(0.4f);
            string today = $"Giorno {DesertMode.Clock.day + 1}", title = HudText("TabelloneTitolo"), rows = HudText("TabelloneSinistra"), pause = HUD.PlaceLine("  ·  ");
            Check("coerenza: il tabellone nel deserto dice giorno e ora", title.StartsWith("Il deserto") && title.Contains(today), title);
            Check("coerenza: il tabellone nel deserto conta dungeon e boss al posto di prove e occhi",
                rows.Contains("Dungeon vinti") && rows.Contains("Boss abbattuti") && !rows.Contains("Prove superate") && !rows.Contains("Occhi di vetro"), rows.Replace('\n', '|'));
            Check("coerenza: la pausa dice dove si e' con le stesse parole", pause.StartsWith("Il deserto  ·  " + today), pause);
            Shot("coerenza-tabellone");
            yield return null; yield return null;
            HUD.forceScoreboard = false;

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
            DesertMode.Clock.day = day;
            yield return null; yield return null;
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
        }
    }
}
#endif
