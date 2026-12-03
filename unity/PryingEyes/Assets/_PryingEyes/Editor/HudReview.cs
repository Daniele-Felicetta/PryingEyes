using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Production.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes.EditorTools
{
    /// <summary>Renders the HUD in an empty scene, without running the game, and checks the picture it gives: the standard game (a calm moment, a fight, a wave banner) and the desert
    /// (noon, bright salt, dusk, night), each at 1280x720, 1920x1080 and 3440x1440, over a real photograph of the game. The photographs of the backgrounds come from the folder named
    /// by <c>-hudBg</c> (files hotel, navata, meadow, sand, salt, night: png); without them a flat colour is used. It needs graphics (no -nographics), takes about 30 s and exits by itself.
    /// <code>Unity -batchmode -projectPath unity\PryingEyes -executeMethod PryingEyes.EditorTools.HudReview.Run [-hudBg dir] [-hudOut dir] [-hudOnly name]</code>
    /// Output: <c>unity_logs/hud-review/</c> (the photographs and <c>result.txt</c>). The checks are the information budget of the HUD (what is on screen in each state and what must not
    /// be), that no text overflows its box, that every part stays inside the screen and that the parts of the corners do not overlap.</summary>
    public static class HudReview
    {
        static int failures, checks;
        static string output, bgDir;

        static void Check(string label, bool ok, string detail = "")
        {
            checks++;
            if (!ok) failures++;
            Debug.Log("HUD REVIEW " + (ok ? "PASS " : "FAIL ") + label + (detail.Length > 0 && !ok ? "  [" + detail + "]" : ""));
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        // ------------------------------------------------------------------ reflection helpers
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static object Call(object o, string method, params object[] args)
        {
            var t = o as Type ?? o.GetType();
            var m = t.GetMethod(method, Any);
            if (m == null) throw new MissingMethodException(t.Name, method);
            return m.Invoke(o is Type ? null : o, args);
        }
        static void Set(object o, string field, object value)
        {
            var f = o.GetType().GetField(field, Any);
            if (f != null) { f.SetValue(o, value); return; }
            var p = o.GetType().GetProperty(field, Any);
            if (p == null) throw new MissingFieldException(o.GetType().Name, field);
            p.SetValue(o, value);
        }
        static T Get<T>(object o, string field)
        {
            var f = o.GetType().GetField(field, Any);
            if (f != null) return (T)f.GetValue(o);
            var p = o.GetType().GetProperty(field, Any);
            if (p == null) throw new MissingFieldException(o.GetType().Name, field);
            return (T)p.GetValue(o);
        }
        static bool Has(object o, string member) => o.GetType().GetField(member, Any) != null || o.GetType().GetProperty(member, Any) != null || o.GetType().GetMethod(member, Any) != null;

        // ------------------------------------------------------------------ scenarios
        sealed class Scenario
        {
            public string name, background;
            public bool desert;
            public Vector2Int[] sizes;
            public Action<HUD> setup;
            /// <summary>What this state must show and what it must not (the information budget), asked after the picture is made; the second argument is the tag of the picture.</summary>
            public Action<HUD, string> verify;
        }

        /// <summary>Words of the old HUD that were cut because they said what the picture already says (the ring is the health, the diamonds are the slots, the chips are the equipment...).</summary>
        static readonly string[] Gone = { "VITA", "SCUDO", "T torcia", "Y cambia", "G coltello", "[1]", "[2]", "ACQUASANTA", "CARILLON", "MINA ", "FUCILE", "PISTOLA", "ROUND", "ONDATA VII" };

        static bool On(HUD h, string part) { var t = h.Part(part); return t != null && t.gameObject.activeInHierarchy; }

        static readonly Vector2Int HD = new Vector2Int(1920, 1080), Ref = new Vector2Int(1280, 720), Wide = new Vector2Int(3440, 1440);

        static WeaponDef Def(string id) { int i = WeaponDefs.IndexOf(id); return i >= 0 ? WeaponDefs.All[i] : WeaponDefs.All[0]; }

        static Scenario[] Scenarios() => new[]
        {
            new Scenario { name = "standard-calm", background = "hotel", sizes = new[] { HD, Ref, Wide }, setup = h =>
            {
                Perks.Add(PerkId.PelleDiPietra); Perks.Add(PerkId.DoppioColpo); Perks.Add(PerkId.Velo);
                h.SetWaveLabel("piano"); h.SetWave(2); h.SetRound(7, false);
                h.SetBars(150f, 50f);
                var smg = Def("smg_vesper9");
                h.SetWeapon(smg, smg.ModeLabel(FireMode.Auto), 0, smg, Def("p9_pieta"));
                h.SetAmmo(36, 320); h.SetScore(1250); h.SetEquipment(2, 1, 1);
                h.SetObjective("Ondata VII in corso  ·  3 ondate per l’ascensore");
                h.SetEnemiesLeft(9);
                h.SetTorch(true, 0.6f, 2, false, 0f); h.SetPingCooldown(0.5f);
                h.SetExitArrow(true, -35f, 42f, false); Set(h, "arrowAngle", -35f); Set(h, "arrowAlpha", 1f);
            }, verify = (h, tag) =>
            {
                Check(tag + " three perks, three kinds of equipment", On(h, "PerkIcona2") && !On(h, "PerkIcona3") && On(h, "EqAcquasanta") && On(h, "EqCarillon") && On(h, "EqMina"));
                Check(tag + " nine enemies are not counted (only the last five are)", h.Part("Enemies").GetComponent<Text>().text.Length == 0);
                Check(tag + " the torch battery shows while the torch is on", On(h, "Pila"));
                Check(tag + " the standard game has no shade in the top left corner", h.Part("OmbraInAlto").GetComponent<Image>().color.a < 0.01f);
                Check(tag + " the chip shows the flame", h.Part("ChipSimbolo").GetComponent<Image>().sprite == HudArt.Icon(HudArt.Glyph.Flame));
                RoundClearOfThePoints(h, tag);
            } },
            new Scenario { name = "standard-fight", background = "navata", sizes = new[] { HD, Wide }, setup = h =>
            {
                Perks.Add(PerkId.Rinascita); Perks.Add(PerkId.ManiSvelte);
                h.SetWaveLabel("livello"); h.SetWave(3); h.SetRound(12, false);
                h.SetBars(31f, 0f);
                var ar = Def("ar9_malleus");
                h.SetWeapon(ar, ar.ModeLabel(FireMode.Auto), 1, Def("p9_pieta"), ar, false, false, false);
                h.SetAmmo(4, 90); h.SetScore(18340); h.SetEquipment(0, 0, 2);
                h.SetPrompt("ACQUISTA ARCANGELO-47 — 1500 PUNTI   [F]");
                h.SetProva("PROVA · Colpi alla testa  3/6");
                h.Toast("Munizioni ripristinate: −250 punti");
                h.PointFeed(130, true); h.PointFeed(60, false); h.PointFeed(10, false);
                h.Hitmarker(true, true);
                h.SetEnemiesLeft(3);
                Set(h, "toastT", 3.2f);
            }, verify = (h, tag) =>
            {
                Check(tag + " two perks only, and only the mines in the equipment", On(h, "PerkIcona1") && !On(h, "PerkIcona2") && !On(h, "EqAcquasanta") && !On(h, "EqCarillon") && On(h, "EqMina"));
                Check(tag + " the health shows its number and the ring is a third full", h.Part("Health").GetComponent<Text>().text == "31" && Mathf.Abs(h.Part("Arco").GetComponent<Image>().fillAmount - 0.31f) < 0.01f, h.Part("Health").GetComponent<Text>().text);
                Check(tag + " the shield ring is off without shield", !h.Part("Scudo").GetComponent<Image>().enabled);
                Check(tag + " the last three enemies are counted", h.Part("Enemies").GetComponent<Text>().text == "ultime 3 presenze", h.Part("Enemies").GetComponent<Text>().text);
                EquipKeys(h, tag, ("Z", false), ("4", false), ("5", false));
            } },
            // the same fight with a controller in the hands: the boxes of the equipment name its buttons, not the keyboard's
            new Scenario { name = "standard-pad", background = "navata", sizes = new[] { HD }, setup = h =>
            {
                PadControls.Primary.connected = PadControls.Primary.preferred = true;
                h.SetWaveLabel("livello"); h.SetWave(3); h.SetRound(12, false);
                h.SetBars(100f, 0f);
                var ar = Def("ar9_malleus");
                h.SetWeapon(ar, ar.ModeLabel(FireMode.Auto), 1, Def("p9_pieta"), ar, false, false, false);
                h.SetAmmo(30, 90); h.SetScore(2400); h.SetEquipment(2, 1, 1);
                h.SetPrompt("APRI LA PORTA — 750 PUNTI   [tieni X]");      // what a door of the waves says to a controller (Interact.cs)
                Call(h, "UpdateEquipKeys");
            }, verify = (h, tag) =>
            {
                try { EquipKeys(h, tag, ("RB", false), ("", true), ("▮", true)); }
                finally { PadControls.Primary.connected = PadControls.Primary.preferred = false; }
            } },
            new Scenario { name = "standard-banner",background = "hotel", sizes = new[] { HD }, setup = h =>
            {
                h.SetWaveLabel("piano"); h.SetWave(4); h.SetRound(8, false);
                h.SetBars(100f, 0f);
                var rv = Def("rv_cardinale");
                h.SetWeapon(rv, rv.ModeLabel(FireMode.Semi), 0, rv, null, true, true, false);
                h.SetAmmo(6, 48); h.SetScore(5200);
                h.Banner("Ondata VIII", "Il campanello della reception suona. Al banco non c’è nessuno.");
                h.ShowMedal("TRIPLETTA", 150);
                Set(h, "bannerT", 3.2f); Set(h, "medalT", 1.2f);
            }, verify = (h, tag) =>
            {
                Check(tag + " no perks and no equipment: none of it is on screen", !On(h, "PerkIcona0") && !On(h, "EqAcquasanta") && !On(h, "EqCarillon") && !On(h, "EqMina"));
                Check(tag + " the second slot is empty, so its diamond is off", On(h, "Posto0") && !h.Part("Posto1").GetComponent<Image>().enabled);
            } },
            new Scenario { name = "desert-day", background = "sand", desert = true, sizes = new[] { HD, Ref, Wide }, setup = h => DesertSetup(h, 12.4f, "giorno"), verify = (h, tag) => DesertVerify(h, tag, HudArt.Glyph.Sun) },
            // the way in: the announcement over a morning sky, the brightest place a title is ever shown
            new Scenario { name = "desert-arrival", background = "salt", desert = true, sizes = new[] { HD, Wide }, setup = h =>
            {
                DesertSetup(h, 7.0f, "giorno");
                h.Banner("IL DESERTO", "La cattedrale vola ma da sola non va: la campana sul molo assolda gli uomini che la tirano.");
                Set(h, "bannerT", 3.2f);
            }, verify = (h, tag) =>
            {
                Reads(h, tag, "Banner"); Reads(h, tag, "BannerSub");
                Reads(h, tag, "Objective"); Reads(h, tag, "ObjectiveSub");
            } },
            // the same announcement in a dark room: what is behind the title must not turn it into a box
            new Scenario { name = "standard-arrival", background = "navata", sizes = new[] { HD }, setup = h =>
            {
                h.SetWaveLabel("piano"); h.SetWave(1); h.SetRound(1, false);
                h.SetBars(100f, 0f);
                var p9 = Def("p9_pieta");
                h.SetWeapon(p9, p9.ModeLabel(FireMode.Semi), 0, p9, null);
                h.SetAmmo(15, 90); h.SetScore(500);
                h.Banner("PIANO I", "Le porte si comprano con i punti: le aree aperte restano per tutti.");
                Set(h, "bannerT", 3.2f);
            }, verify = (h, tag) => { Reads(h, tag, "Banner"); Reads(h, tag, "BannerSub"); TitleClearOfItsLine(h, tag); } },
            // the arrival of a boss: its announcement and its health bar ask for the same place in the sky
            new Scenario { name = "standard-boss", background = "navata", sizes = new[] { HD }, setup = h =>
            {
                h.SetWaveLabel("piano"); h.SetWave(3); h.SetRound(8, false);
                h.SetBars(100f, 0f);
                var p9 = Def("p9_pieta");
                h.SetWeapon(p9, p9.ModeLabel(FireMode.Semi), 0, p9, null);
                h.SetAmmo(15, 90); h.SetScore(4200);
                h.Banner("IL CARDINALE", "Il capo dell’ordine è sceso nel piano.");
                Set(h, "bannerT", 3.2f);
                FakeBoss(true);
                Call(h, "UpdateBossUI", 5f);
            }, verify = (h, tag) =>
            {
                try
                {
                    var name = h.Part("BossName").GetComponent<Text>();
                    Check(tag + " the health bar of the boss waits for its announcement", name.color.a < 0.05f && h.Part("BossFill").GetComponent<Image>().color.a < 0.05f, name.color.a.ToString("F2"));
                    Set(h, "bannerT", 0f); Call(h, "UpdateBossUI", 5f);
                    Check(tag + " and comes when the announcement has gone", name.color.a > 0.95f && name.text.Length > 0 && h.Part("BossFill").GetComponent<Image>().color.a > 0.95f, name.color.a.ToString("F2"));
                }
                finally { FakeBoss(false); }
            } },
            // the brightest background with the full-day shades: the worst case for the cream letters
            new Scenario { name = "desert-salt", background = "salt", desert = true, sizes = new[] { HD }, setup = h => DesertSetup(h, 14.0f, "giorno"), verify = (h, tag) => DesertVerify(h, tag, HudArt.Glyph.Sun) },
            // 17.6 is a daylight of about 0.4: the half sun, and shades half way between the day's and the night's
            new Scenario { name = "desert-dusk", background = "sand", desert = true, sizes = new[] { HD }, setup = h => DesertSetup(h, 17.6f, "tramonto"), verify = (h, tag) => DesertVerify(h, tag, HudArt.Glyph.Dawn) },
            new Scenario { name = "desert-night", background = "night", desert = true, sizes = new[] { HD }, setup = h => DesertSetup(h, 23.5f, "notte"), verify = (h, tag) => DesertVerify(h, tag, HudArt.Glyph.Moon) },
            // the longest the desert says with the flying island: the first line takes two, the second goes under it, and neither runs into the label of the arrow
            new Scenario { name = "desert-far", background = "sand", desert = true, sizes = new[] { HD, Ref, Wide }, setup = h =>
            {
                DesertSetup(h, 17.6f, "tramonto");
                h.SetObjective("17:36  ·  tramonto  ·  praterie  ·  dungeon a 1200 m, davanti a sinistra  ·  la corda dell'isola a 1400 m, dietro a sinistra\n"
                    + "<color=#b8ae9c>La corda dell'isola pende dal molo: agganciati e ti tira su  ·  moto: maniglia dell'ascensore</color>");
                h.SetGuideArrow(true, -150f, 1400f, "corda dell'isola  ·  1,4 km", new Color(1f, 0.80f, 0.42f));
                Set(h, "arrowAngle", -150f);
            }, verify = (h, tag) =>
            {
                var head = h.Part("Objective").GetComponent<Text>();
                var sub = h.Part("ObjectiveSub").GetComponent<Text>();
                Check(tag + " the long first line takes two lines", head.preferredHeight > 24f, head.preferredHeight.ToString("F0"));
                float headBottom = head.rectTransform.anchoredPosition.y - Mathf.Min(head.preferredHeight, head.rectTransform.rect.height);
                Check(tag + " the second line sits under the first", sub.rectTransform.anchoredPosition.y <= headBottom + 0.5f, $"second at {sub.rectTransform.anchoredPosition.y:F0}, the first ends at {headBottom:F0}");
            } },
            // the longest lines of the flying island: a prompt of three lines (the lever of the lift) and, one after the other, what its machines say in the message box
            new Scenario { name = "island-lines", background = "sand", desert = true, sizes = new[] { HD, Wide }, setup = h =>
            {
                DesertSetup(h, 12.4f, "giorno");
                h.SetPrompt("SCENDI CON L'ASCENSORE\nPorta giù la piattaforma con tutto ciò che c'è sopra (moto, aereo, persone): circa 25 s\nL'isola si ferma finché la piattaforma è giù");
                h.Toast(Deserto.DesertIslandBody.NoLanding);
                Set(h, "toastT", 3.2f);
            }, verify = (h, tag) =>
            {
                var box = h.Part("Toast").GetComponent<Text>();
                foreach (var line in IslandMessages())
                {
                    h.Toast(line); Set(h, "toastT", 3.2f); Canvas.ForceUpdateCanvases();
                    Check(tag + " fits the message box: " + line, box.preferredHeight <= box.rectTransform.rect.height + 2f, $"needs {box.preferredHeight:F0}, has {box.rectTransform.rect.height:F0}");
                }
            } },
        };

        // ------------------------------------------------------------------ measures on the picture
        static Camera view;

        /// <summary>The letters of a text as drawn (the quads of its glyphs, descenders included, not the box it is given), in the units of the HUD.</summary>
        static Rect Glyphs(HUD h, Text t)
        {
            var verts = t.cachedTextGenerator.verts;
            var root = h.transform;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i + 3 < verts.Count; i += 4)
            {
                if ((verts[i].position - verts[i + 2].position).sqrMagnitude < 0.01f) continue;      // a space
                for (int k = 0; k < 4; k++)
                {
                    Vector2 p = root.InverseTransformPoint(t.rectTransform.TransformPoint(verts[i + k].position / t.pixelsPerUnit));
                    min = Vector2.Min(min, p); max = Vector2.Max(max, p);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>The red numeral of the round sits over the word PUNTI: whatever the figures, even the ones that hang below the line in an old-style face, there is air between the two.</summary>
        static void RoundClearOfThePoints(HUD h, string tag)
        {
            var round = h.Part("Round").GetComponent<Text>();
            var label = h.Part("ScoreLabel").GetComponent<Text>();
            string kept = round.text;
            float worst = float.MaxValue; int worstAt = 0;
            for (int n = 1; n <= 40; n++)
            {
                h.SetRound(n, false); Canvas.ForceUpdateCanvases(); view.Render(); Canvas.ForceUpdateCanvases();
                float gap = Glyphs(h, round).yMin - Glyphs(h, label).yMax;
                if (gap < worst) { worst = gap; worstAt = n; }
            }
            round.text = kept; Canvas.ForceUpdateCanvases();
            Check(tag + " every round numeral keeps clear of PUNTI (the closest is " + worstAt + " at " + worst.ToString("F1") + " units)", worst >= 6f);
        }

        /// <summary>The announcement's title and the line under it: whatever the letters, even the ones that hang below the line (g, p, q) over the tall ones of the second line, there is air
        /// between the two.</summary>
        static void TitleClearOfItsLine(HUD h, string tag)
        {
            var title = h.Part("Banner").GetComponent<Text>();
            var line = h.Part("BannerSub").GetComponent<Text>();
            string keptTitle = title.text, keptLine = line.text;
            title.text = "Campana · Sguardo · In piedi"; line.text = "Le dita lunghe, le labbra d’oro: È l’ultima, davvero.";
            Canvas.ForceUpdateCanvases(); view.Render(); Canvas.ForceUpdateCanvases();
            float gap = Glyphs(h, title).yMin - Glyphs(h, line).yMax;
            title.text = keptTitle; line.text = keptLine; Canvas.ForceUpdateCanvases();
            Check(tag + " the title keeps clear of the line under it, descenders and all (" + gap.ToString("F1") + " units)", gap >= 4f);
        }

        /// <summary>The key on each box of the equipment (holy water, carillon, mine): the written one, wide enough for its own room, and the d-pad drawn where the button is its lower arm.
        /// Neither reaches into the symbol of the box, nor into the other.</summary>
        static void EquipKeys(HUD h, string tag, params (string text, bool cross)[] expected)
        {
            string[] boxes = { "EqAcquasanta", "EqCarillon", "EqMina" };
            for (int i = 0; i < boxes.Length; i++)
            {
                if (!On(h, boxes[i])) continue;
                var (text, cross) = expected[i];
                var key = h.Part(boxes[i] + "/Tasto").GetComponent<Text>();
                bool drawn = On(h, boxes[i] + "/Croce");
                float room = key.rectTransform.rect.width, wide = key.preferredWidth;
                Check(tag + " " + boxes[i] + " names '" + (cross ? "d-pad down " : "") + text + "'", key.text == text && drawn == cross
                    && (text.Length == 0 || wide > 3f && wide <= room + 0.5f && Glyphs(h, key).width > 3f), "'" + key.text + "', " + wide.ToString("F1") + " of " + room.ToString("F0") + ", d-pad " + drawn);
                var symbol = ScreenRect((RectTransform)h.Part(boxes[i] + "/Icona"), view);
                var parts = new List<Rect>();
                if (text.Length > 0) parts.Add(ScreenRect(key.rectTransform, view));
                if (drawn) parts.Add(ScreenRect((RectTransform)h.Part(boxes[i] + "/Croce"), view));
                bool clear = parts.TrueForAll(r => r.xMax <= symbol.xMin + 0.0001f) && (parts.Count < 2 || parts[1].xMax <= parts[0].xMin + 0.0001f);
                Check(tag + " " + boxes[i] + " keeps its key off the symbol", clear);
            }
        }

        static GameObject fakeBoss;

        /// <summary>A boss that is only a name and a health, for the picture of its bar: the component never wakes up in the editor.</summary>
        static void FakeBoss(bool on)
        {
            var set = typeof(Enemy).GetProperty("Boss", Any).GetSetMethod(true);
            if (fakeBoss != null) UnityEngine.Object.DestroyImmediate(fakeBoss);
            if (!on) { set.Invoke(null, new object[] { null }); return; }
            fakeBoss = new GameObject("FalsoCardinale");
            var boss = fakeBoss.AddComponent<Enemy>();
            boss.maxHp = 3200f; boss.hp = 2100f;
            set.Invoke(null, new object[] { boss });
        }

        static float Linear(Color c) => 0.2126f * Mathf.GammaToLinearSpace(c.r) + 0.7152f * Mathf.GammaToLinearSpace(c.g) + 0.0722f * Mathf.GammaToLinearSpace(c.b);

        /// <summary>A writing reads when its letters stand out from what is behind them: the picture is taken again without any writing, and the ratio of the luminances (as in the accessibility
        /// guidelines, 3 for large letters) is worked out between the colour of the letters, laid with their alpha, and the mean of the area they fill. The brightest tenth is logged too.</summary>
        static void Reads(HUD h, string tag, string part)
        {
            var text = h.Part(part).GetComponent<Text>();
            if (text.text.Length == 0) return;
            var ink = text.color;
            var area = TightRect(text, view);
            var texts = h.GetComponentsInChildren<Text>(true);
            var colours = new Color[texts.Length];
            for (int i = 0; i < texts.Length; i++) { colours[i] = texts[i].color; var c = colours[i]; c.a = 0f; texts[i].color = c; }
            Canvas.ForceUpdateCanvases(); view.Render(); Canvas.ForceUpdateCanvases(); view.Render();
            var target = view.targetTexture;
            int x = Mathf.Clamp(Mathf.FloorToInt(area.xMin * target.width), 0, target.width - 2), y = Mathf.Clamp(Mathf.FloorToInt(area.yMin * target.height), 0, target.height - 2);
            int w = Mathf.Clamp(Mathf.CeilToInt(area.width * target.width), 1, target.width - x), hh = Mathf.Clamp(Mathf.CeilToInt(area.height * target.height), 1, target.height - y);
            var before = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(w, hh, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(x, y, w, hh), 0, 0); image.Apply(); RenderTexture.active = before;
            var pixels = image.GetPixels();
            UnityEngine.Object.DestroyImmediate(image);
            for (int i = 0; i < texts.Length; i++) texts[i].color = colours[i];
            Canvas.ForceUpdateCanvases();
            var light = new float[pixels.Length]; float sum = 0f;
            for (int i = 0; i < pixels.Length; i++) { light[i] = Linear(pixels[i]); sum += light[i]; }
            Array.Sort(light);
            float mean = sum / light.Length, bright = light[(int)(0.9f * (light.Length - 1))];
            float letters = Linear(ink);
            float Ratio(float back) { float front = Mathf.Lerp(back, letters, ink.a); return (Mathf.Max(front, back) + 0.05f) / (Mathf.Min(front, back) + 0.05f); }
            Debug.Log($"HUD REVIEW {tag} contrast of {part}: mean {Ratio(mean):F2}, over the brightest tenth {Ratio(bright):F2}");
            Check(tag + " " + part + " reads against what is behind it (" + Ratio(mean).ToString("F2") + ", 3 wanted)", Ratio(mean) >= 3f);
        }

        static IEnumerable<string> IslandMessages()
        {
            yield return Deserto.DesertIslandBody.MoveAway;
            yield return Deserto.DesertIslandBody.LandedLine(true);
            yield return Deserto.DesertIslandBody.LandedLine(false);
            yield return Deserto.DesertIslandBody.BellPulled;
            yield return Deserto.DesertIslandBody.LiftBlockedBySlide;
            yield return Deserto.DesertIslandBody.SlideBlockedByLift;
            yield return Deserto.DesertIslandBody.SlideDownLine(400f);
            foreach (var why in new[] { Deserto.DesertSlide.WhyBuilding, Deserto.DesertSlide.WhyLake, Deserto.DesertSlide.WhySteep, Deserto.DesertSlide.WhyNoSand })
                yield return Deserto.DesertIslandBody.NoSlideLine(why);
            yield return Deserto.DesertIslandBody.NoMenToStop;
            yield return Deserto.DesertIslandBody.NoMaterialsLine("12 legno, 9 acciaio, 3 brace dell'inferno");
        }

        static void DesertVerify(HUD h, string tag, HudArt.Glyph glyph)
        {
            Check(tag + " the chip shows the " + glyph, h.Part("ChipSimbolo").GetComponent<Image>().sprite == HudArt.Icon(glyph));
            Check(tag + " the desert has no round numeral", h.Part("Round").GetComponent<Text>().text.Length == 0);
            Check(tag + " the objective is two lines, the advice on the second", h.Part("Objective").GetComponent<Text>().text.Length > 0 && h.Part("ObjectiveSub").GetComponent<Text>().text.Length > 0 && h.ObjectiveShown.Contains("\n"));
            var sub = h.Part("ObjectiveSub").GetComponent<Text>();
            Check(tag + " the second line carries no colour tag (a tag would keep it from fading)", !sub.text.Contains("<color") && sub.text.Contains("Torri"));
            Check(tag + " the second line is in full strength just after it changes", sub.color.a > 0.99f);
            // fourteen seconds and a half later it is gone, and the first line rests at half strength
            Set(h, "objectiveAge", 20f);
            Call(h, "UpdateObjective", 0.016f);
            Check(tag + " the second line has faded out after the hold", sub.color.a < 0.01f, sub.color.a.ToString("F2"));
            float rest = 0.96f * Mathf.Lerp(0.55f, 0.85f, Mathf.Clamp01(Deserto.DesertMode.Clock.Now.daylight));
            Check(tag + " the first line rests at half strength by night, nearly whole in the glare of the day", Mathf.Abs(h.Part("Objective").GetComponent<Text>().color.a - rest) < 0.02f, h.Part("Objective").GetComponent<Text>().color.a.ToString("F2") + " wanted " + rest.ToString("F2"));
            Check(tag + " the top left corner is shaded for the sky", h.Part("OmbraInAlto").GetComponent<Image>().color.a > 0.15f);
            Check(tag + " no letter carries an outline any more", h.GetComponentsInChildren<Outline>(true).Length == 0);
        }

        static void DesertSetup(HUD h, float hour, string phase)
        {
            Deserto.DesertMode.Clock.hour = hour;
            h.SetWaveLabel("giorno"); h.SetWave(1); h.SetRound(0, false);
            h.SetBars(100f, 50f);
            var p9 = Def("p9_pieta");
            h.SetWeapon(p9, p9.ModeLabel(FireMode.Semi), 0, p9, null);
            h.SetAmmo(15, 90); h.SetScore(500); h.SetEquipment(2, 1, 1);
            int hh = (int)hour, mm = (int)((hour - hh) * 60f);
            h.SetObjective($"{hh:00}:{mm:00}  ·  {phase}  ·  una torre a 110 m, davanti\n<color=#b8ae9c>Torri e catacombe custodiscono i boss; i libri e le armi buone stanno nella cattedrale</color>");
            h.SetGuideArrow(true, 24f, 350f, "cattedrale  ·  350 m", new Color(1f, 0.80f, 0.42f));
            Set(h, "arrowAngle", 24f); Set(h, "arrowAlpha", 1f);       // (the time does not pass in the editor: the arrow would still be fading in)
        }

        // ------------------------------------------------------------------ run
        public static void Run()
        {
            output = Arg("-hudOut") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../unity_logs/hud-review"));
            bgDir = Arg("-hudBg");
            Directory.CreateDirectory(output);
            foreach (var old in Directory.GetFiles(output, "*.png")) File.Delete(old);
            var only = Arg("-hudOnly");
            var desertState = typeof(Deserto.DesertMode).GetProperty("Active", Any);
            float clock0 = Deserto.DesertMode.Clock.hour;
            try
            {
                RunAll(only);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Check("the review itself ran to the end", false, e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                Deserto.DesertMode.Clock.hour = clock0;
                desertState.SetValue(null, false);
                GameManager.proc = false;
                Perks.State.ResetRun();
            }
            File.WriteAllText(Path.Combine(output, "result.txt"), (failures == 0 ? "PASS" : "FAIL " + failures) + " (" + checks + " checks)");
            Debug.Log("HUD REVIEW " + (failures == 0 ? "PASS" : "FAIL " + failures) + " (" + checks + " checks)");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static void RunAll(string only)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraGo = new GameObject("Review camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 1f);
            camera.nearClipPlane = 0.01f; camera.farClipPlane = 10f;
            view = camera;
            var desertState = typeof(Deserto.DesertMode).GetProperty("Active", Any);

            foreach (var sc in Scenarios())
            {
                if (!string.IsNullOrEmpty(only) && !sc.name.StartsWith(only)) continue;
                foreach (var size in sc.sizes)
                {
                    Perks.State.ResetRun();
                    GameManager.proc = true;
                    desertState.SetValue(null, sc.desert);
                    var go = new GameObject("HUD");
                    var hud = go.AddComponent<HUD>();
                    try
                    {
                        Call(hud, "EnsureBuilt");
                        var canvas = go.GetComponent<Canvas>();
                        go.GetComponent<CanvasScaler>().enabled = false;
                        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
                        var rt = new RenderTexture(size.x, size.y, 24); rt.Create(); camera.targetTexture = rt;
                        canvas.scaleFactor = Mathf.Min(size.x / 1280f, size.y / 720f);
                        AddBackground(go.transform, sc.background, size);
                        sc.setup(hud);
                        Settle(hud);
                        Canvas.ForceUpdateCanvases();
                        string tag = sc.name + "-" + size.x + "x" + size.y;
                        Capture(camera, size, tag);       // first: the canvas of a camera takes its place in the world when it is rendered, and the checks measure where things are
                        Inspect(hud, sc, size, camera, tag);
                        rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }
            }
        }

        /// <summary>Runs the update of the HUD once or twice, so what the setters left to be shown on the next frame is on screen (the time does not pass in the editor).</summary>
        static void Settle(HUD hud)
        {
            for (int i = 0; i < 2; i++)
            {
                try { Call(hud, "UpdateBody"); }
                catch (TargetInvocationException e) { Debug.LogWarning("HUD REVIEW update threw (kept going): " + e.InnerException?.GetType().Name + ": " + e.InnerException?.Message); }
            }
        }

        static void AddBackground(Transform hud, string name, Vector2Int size)
        {
            var go = new GameObject("ReviewBackground", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(hud, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = go.GetComponent<RawImage>(); image.raycastTarget = false;
            string path = bgDir != null ? Path.Combine(bgDir, name + ".png") : null;
            if (path != null && File.Exists(path))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                tex.LoadImage(File.ReadAllBytes(path));
                image.texture = tex;
                // cover the screen without stretching: crop the sides or the top and bottom
                float want = size.x / (float)size.y, have = tex.width / (float)tex.height;
                image.uvRect = have > want ? new Rect((1f - want / have) * 0.5f, 0f, want / have, 1f) : new Rect(0f, (1f - have / want) * 0.5f, 1f, have / want);
            }
            else image.color = new Color(0.25f, 0.25f, 0.28f, 1f);
            go.transform.SetAsFirstSibling();
        }

        static void Capture(Camera camera, Vector2Int size, string tag)
        {
            Canvas.ForceUpdateCanvases();
            camera.Render(); Canvas.ForceUpdateCanvases();      // the first render builds the glyphs of the fonts, the second draws them
            camera.Render();
            var before = RenderTexture.active; RenderTexture.active = camera.targetTexture;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); image.Apply(); RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(output, tag + ".png"), image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }

        // ------------------------------------------------------------------ checks on the picture
        static Rect ScreenRect(RectTransform rt, Camera camera)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var w in c)
            {
                var v = camera.WorldToViewportPoint(w);
                x0 = Mathf.Min(x0, v.x); y0 = Mathf.Min(y0, v.y); x1 = Mathf.Max(x1, v.x); y1 = Mathf.Max(y1, v.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static void Inspect(HUD hud, Scenario sc, Vector2Int size, Camera camera, string tag)
        {
            // every text that is on screen fits its box and stays inside the screen
            int shown = 0;
            foreach (var text in hud.GetComponentsInChildren<Text>(false))
            {
                if (!text.gameObject.activeInHierarchy || text.text.Length == 0 || text.color.a < 0.05f) continue;
                shown++;
                float need = text.preferredHeight, have = text.rectTransform.rect.height;
                Check(tag + " text fits: " + NodePath(text.transform, hud.transform), need <= have + 2f, $"needs {need:F0}, has {have:F0}: '{text.text}'");
                var r = ScreenRect(text.rectTransform, camera);
                Check(tag + " text inside the screen: " + NodePath(text.transform, hud.transform), r.xMin > -0.001f && r.yMin > -0.001f && r.xMax < 1.001f && r.yMax < 1.001f, r.ToString());
            }
            Debug.Log("HUD REVIEW " + tag + ": " + shown + " texts on screen");
            Debug.Log("HUD REVIEW " + tag + ": shades left " + hud.Part("FondoVita").GetComponent<Image>().color.a.ToString("F2") + ", right " + hud.Part("FondoArma").GetComponent<Image>().color.a.ToString("F2")
                + ", top " + hud.Part("OmbraInAlto").GetComponent<Image>().color.a.ToString("F2") + ", daylight " + Deserto.DesertMode.Clock.Now.daylight.ToString("F2") + ", frame " + hud.FrameInset.ToString("F0"));

            // what was cut does not come back
            var visible = new List<Text>();
            foreach (var text in hud.GetComponentsInChildren<Text>(false))
                if (text.gameObject.activeInHierarchy && text.text.Length > 0 && text.color.a >= 0.05f) visible.Add(text);
            var found = new List<string>();
            foreach (var text in visible)
                foreach (var gone in Gone)
                    if (text.text.Contains(gone)) found.Add("'" + gone + "' in " + NodePath(text.transform, hud.transform));
            Check(tag + " nothing that was cut comes back", found.Count == 0, string.Join("; ", found));

            // no two texts sit on each other (the box each one really fills, by its alignment, not the box it is given)
            var tight = new List<Rect>();
            foreach (var text in visible) tight.Add(TightRect(text, camera));
            var overlaps = new List<string>();
            for (int i = 0; i < visible.Count; i++)
                for (int j = i + 1; j < visible.Count; j++)
                {
                    var a = tight[i]; var b = tight[j];
                    // a hair of tolerance (a thousandth of the screen): lines that touch are not on top of each other
                    float tol = 0.0015f;
                    if (a.xMin < b.xMax - tol && b.xMin < a.xMax - tol && a.yMin < b.yMax - tol && b.yMin < a.yMax - tol)
                        overlaps.Add(NodePath(visible[i].transform, hud.transform) + " '" + visible[i].text + "' " + a + " (box " + visible[i].rectTransform.rect.size + ", wants " + visible[i].preferredWidth.ToString("F0") + "x" + visible[i].preferredHeight.ToString("F0") + ") / "
                            + NodePath(visible[j].transform, hud.transform) + " '" + visible[j].text + "' " + b + " (box " + visible[j].rectTransform.rect.size + ", wants " + visible[j].preferredWidth.ToString("F0") + "x" + visible[j].preferredHeight.ToString("F0") + ")");
                }
            Check(tag + " no two texts overlap", overlaps.Count == 0, string.Join("; ", overlaps));

            // the safe frame: in on a screen wider than 2:1, the whole of it on a 16:9 one, and the medallion is inside it
            float want = Mathf.Max(0f, (size.x / (float)size.y * 720f - 1440f) * 0.5f);
            Check(tag + " the safe frame is " + want.ToString("F0") + " units", Mathf.Abs(hud.FrameInset - want) < 1f, "is " + hud.FrameInset.ToString("F1"));
            var shade = hud.Part("FondoVita") as RectTransform;
            var shadeTop = hud.Part("OmbraInAlto") as RectTransform;
            Check(tag + " the corner shades reach as far into a wide frame as on 16:9", shade != null && shadeTop != null && Mathf.Abs(shade.sizeDelta.x - (700f + want)) < 1f && Mathf.Abs(shadeTop.sizeDelta.x - (820f + want)) < 1f,
                shade == null || shadeTop == null ? "no shade" : shade.sizeDelta.x.ToString("F0") + " and " + shadeTop.sizeDelta.x.ToString("F0"));
            var medallion = hud.Part("Vitali");
            if (medallion != null)
            {
                var r = ScreenRect((RectTransform)medallion, camera);
                float edge = (want + 24f) * (size.y / 720f) / size.x;
                Check(tag + " the medallion keeps clear of the edge of the frame", r.xMin >= edge - 0.002f, $"{r.xMin:F3} < {edge:F3}");
            }
            sc.verify?.Invoke(hud, tag);
        }

        /// <summary>The part of a text's box that its letters fill: the size the text wants, put where its alignment puts it. In viewport units.</summary>
        static Rect TightRect(Text t, Camera camera)
        {
            var rt = t.rectTransform;
            var r = rt.rect;
            float w = Mathf.Min(t.preferredWidth, r.width), h = Mathf.Min(t.preferredHeight, r.height);
            int col = (int)t.alignment % 3, row = (int)t.alignment / 3;      // TextAnchor: Upper/Middle/Lower x Left/Center/Right, in that order
            float x0 = col == 0 ? r.xMin : col == 1 ? r.center.x - w * 0.5f : r.xMax - w;
            float y0 = row == 0 ? r.yMax - h : row == 1 ? r.center.y - h * 0.5f : r.yMin;
            var a = camera.WorldToViewportPoint(rt.TransformPoint(new Vector3(x0, y0, 0f)));
            var b = camera.WorldToViewportPoint(rt.TransformPoint(new Vector3(x0 + w, y0 + h, 0f)));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static string NodePath(Transform t, Transform root)
        {
            var s = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
