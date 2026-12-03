using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>The look of the HUD, in one place: the palette, the safe frame, the soft shades of the corners, the chip of the top left (where you are: a glyph, a word and a numeral) and the
    /// line of the objective. The pictures are painted by <see cref="HudArt"/>.
    /// <para>What the HUD shows all the time is short: your health, the ammunition with the weapon, the points. The rest comes when it is needed and goes when it is not: the objective
    /// for the first seconds after it changes, the equipment you hold, the magic, the torch when it is on or low, the last few enemies, the perks you own.</para></summary>
    public partial class HUD
    {
        /// <summary>Brass, the metal of the medallion, the rules and the glyphs.</summary>
        static readonly Color Brass = new Color(0.80f, 0.63f, 0.33f);
        static readonly Color ShieldCol = new Color(0.50f, 0.74f, 0.96f);

        // ------------------------------------------------------------------ the safe frame
        /// <summary>On a screen wider than 2:1 the corners of the HUD move in: a 21:9 monitor would otherwise send the eyes to the far edge for the health. Everything that lives in a corner is a
        /// child of the frame; the layers of the whole screen (the red vignette, the flash, the fade) and the map are children of the root. The frame is the screen when it is 2:1 or narrower.</summary>
        const float FrameAspect = 2f;
        RectTransform frame;
        /// <summary>Where <see cref="Child"/> makes the next piece: the frame while the corners are built, the root for the layers of the whole screen.</summary>
        Transform buildParent;
        float frameInset;

        /// <summary>How far, in HUD units, the frame is in from each side of the screen (0 on 2:1 and narrower).</summary>
        public float FrameInset => frameInset;
        /// <summary>The parent of what belongs to the corners and is built later (the minimap of the desert, the speedometer).</summary>
        Transform Ui => frame != null ? (Transform)frame : transform;

        void BuildFrame()
        {
            var go = Child("Quadro");
            frame = Comp<RectTransform>(go);
            frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one; frame.pivot = new Vector2(0.5f, 0.5f);
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            buildParent = frame;
        }

        /// <summary>Builds something that is the whole screen (not a corner) at the root, whatever the frame.</summary>
        void AtRoot(System.Action build)
        {
            var keep = buildParent;
            buildParent = null;
            try { build(); }
            finally { buildParent = keep; }
        }

        void UpdateFrame()
        {
            if (frame == null) return;
            var r = ((RectTransform)transform).rect;
            float want = r.height > 1f ? Mathf.Clamp((r.width - FrameAspect * r.height) * 0.5f, 0f, r.width * 0.3f) : 0f;
            if (Mathf.Abs(want - frameInset) < 0.5f) return;
            frameInset = want;
            frame.offsetMin = new Vector2(want, 0f); frame.offsetMax = new Vector2(-want, 0f);
            WidenShades();
        }

        /// <summary>For the photos: <see cref="GameManager.CamShot"/> has just given the canvas the size of the picture. The safe frame, and the map of the rooms that is placed by it, are
        /// worked out in Update from the size of the screen: in a window of another shape (the runs without a window have one of 2556x919) the picture showed the corners of the wrong screen.</summary>
        public void RefitToCanvas()
        {
            UpdateFrame();
            if (mapView != null) mapView.Tick(0f);
        }

        /// <summary>A piece of the HUD by its name, wherever it is (the corners are in the frame): for the tests and the review. "Compagno0/Stato0" finds a child of a piece.</summary>
        public Transform Part(string path)
        {
            int cut = path.IndexOf('/');
            var head = Deep(transform, cut < 0 ? path : path.Substring(0, cut));
            if (head == null || cut < 0) return head;
            return head.Find(path.Substring(cut + 1));
        }

        static Transform Deep(Transform root, string name)
        {
            foreach (Transform c in root)
            {
                if (c.name == name) return c;
                var d = Deep(c, name);
                if (d != null) return d;
            }
            return null;
        }

        static void Pin(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        // ------------------------------------------------------------------ the shades of the corners
        Image shadeLeft, shadeRight, shadeTopLeft;

        /// <summary>A soft dark fall-off in three corners: it is what makes the figures readable on bright sand without a black outline on every letter. The top left one burns only in the
        /// desert (<see cref="SetDesertLook"/>): the rooms of the floors are dark enough.</summary>
        void BuildShades()
        {
            shadeLeft = MakeShade("FondoVita", false, false, new Vector2(ShadeW, ShadeH), 0.55f);
            shadeRight = MakeShade("FondoArma", true, false, new Vector2(ShadeW, ShadeH), 0.55f);
            shadeTopLeft = MakeShade("OmbraInAlto", false, true, new Vector2(ShadeTopW, ShadeH), 0f);
        }

        const float ShadeW = 700f, ShadeTopW = 820f, ShadeH = 330f;

        /// <summary>The shades stay in the corners of the screen, but on a wider screen the writings sit inside the safe frame: each shade reaches that much further in, so that it is as dark
        /// under them as on a 16:9 screen (without this the objective on 21:9 sat on the bright part of its own shade).</summary>
        void WidenShades()
        {
            if (shadeLeft == null) return;
            shadeLeft.rectTransform.sizeDelta = shadeRight.rectTransform.sizeDelta = new Vector2(ShadeW + frameInset, ShadeH);
            shadeTopLeft.rectTransform.sizeDelta = new Vector2(ShadeTopW + frameInset, ShadeH);
        }

        Image MakeShade(string name, bool right, bool top, Vector2 size, float alpha)
        {
            var image = MakeImage(name, new Color(1f, 1f, 1f, alpha));
            image.sprite = HudArt.Shade();
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(right ? 1f : 0f, top ? 1f : 0f);
            rt.pivot = Vector2.zero; rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
            rt.localScale = new Vector3(right ? -1f : 1f, top ? -1f : 1f, 1f);        // the picture is dark at its bottom left corner: it is turned into the corner it is in
            return image;
        }

        /// <summary>In the desert the corners follow the sun: by day (bright sand, white salt) the three are dark enough for the cream letters to read, the top left one too; by night they go
        /// back to what the rooms have. In the rooms the top left is clear.</summary>
        void SetDesertLook(bool on)
        {
            desertLook = on;
            UpdateShades();
        }

        /// <summary>How much of the desert's day is behind the writings (0 on the floors and by night): the bright sand and, up on the island, a sky that is nearly white.</summary>
        float Glare => desertLook ? Mathf.Clamp01(Deserto.DesertMode.Clock.Now.daylight) : 0f;

        void UpdateShades()
        {
            if (shadeLeft == null) return;
            float day = Glare;
            float bottom = desertLook ? Mathf.Lerp(0.55f, 0.72f, day) : 0.55f;
            float top = desertLook ? Mathf.Lerp(0.20f, 0.74f, day) : 0f;
            shadeLeft.color = shadeRight.color = new Color(1f, 1f, 1f, bottom);
            shadeTopLeft.color = new Color(1f, 1f, 1f, top);
            // the satchel's plate under the minimap has no shade behind it and, up on the island, the white sky: half-black over it (blended in linear light) stays pale grey, and its words are lost
            if (sackPlate != null) { var plate = sackPlate.color; plate.a = desertLook ? Mathf.Lerp(0.55f, 0.86f, day) : 0.5f; sackPlate.color = plate; }
        }

        // ------------------------------------------------------------------ the bands behind the writings that no corner shade reaches
        /// <summary>The announcement in the middle of the sky and the two lines of the objective run far past the dark part of the corner shade: each of the two has a soft band of its own, sized
        /// to its words. Under the announcement it is faint in the rooms and strong in the glare of the desert's day; the objective has its band in the desert by day only.</summary>
        Image bannerBand, objectiveBand;
        const float BannerBandHeight = 170f, BannerStrength = 0.82f, ObjectiveStrength = 0.74f, ObjectiveMargin = 12f;

        void BuildBands()
        {
            objectiveBand = MakeBand("FasciaObiettivo", true);
            bannerBand = MakeBand("FasciaAnnuncio", false);
            var rt = bannerBand.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -168f); rt.sizeDelta = new Vector2(1000f, BannerBandHeight);        // the middle of the two lines of the announcement
        }

        Image MakeBand(string name, bool fromEdge)
        {
            var image = MakeImage(name, new Color(1f, 1f, 1f, 0f));
            image.sprite = HudArt.Band(fromEdge);
            return image;
        }

        /// <summary>The band of the announcement is as long as its longer line: the words end inside its darker part.</summary>
        void FitBannerBand()
        {
            if (bannerBand == null) return;
            float words = Mathf.Max(bannerText.preferredWidth, bannerSub.preferredWidth);
            bannerBand.rectTransform.sizeDelta = new Vector2(Mathf.Min(words / 0.62f + 120f, 1500f), BannerBandHeight);
        }

        void SetBannerBand(float shown)
        {
            if (bannerBand == null) return;
            var c = bannerBand.color; c.a = shown * Mathf.Lerp(0.28f, BannerStrength, Glare); bannerBand.color = c;
        }

        /// <summary>One band behind the two lines of the objective (one each looked like two grey stripes with a seam of sky between them): from the edge of the screen to past the end of the
        /// longer line, as strong as the day behind it and as the lines themselves. While the advice fades the band closes up on the first line.</summary>
        void BackObjective()
        {
            if (objectiveBand == null) return;
            float first = objectiveText.text.Length == 0 ? 0f : objectiveText.color.a;
            float second = objectiveSub == null || objectiveSub.text.Length == 0 ? 0f : objectiveSub.color.a;
            float alpha = Mathf.Max(first, second) * ObjectiveStrength * Glare;
            var c = objectiveBand.color; c.a = alpha; objectiveBand.color = c;
            if (alpha <= 0f) return;
            float top = objectiveText.rectTransform.anchoredPosition.y, right = RightEnd(objectiveText, 500f), bottom = Foot(objectiveText);
            if (second > 0f)
            {
                float held = Mathf.Clamp01(second * 2f);
                right = Mathf.Lerp(right, Mathf.Max(right, RightEnd(objectiveSub, 640f)), held);
                bottom = Mathf.Lerp(bottom, Foot(objectiveSub), held);
            }
            Pin(objectiveBand.rectTransform, new Vector2(0f, 1f), new Vector2(-frameInset, top + ObjectiveMargin),
                new Vector2((frameInset + right) / HudArt.BandFull + 24f, top - bottom + 2f * ObjectiveMargin));
        }

        static float RightEnd(Text line, float widest) => line.rectTransform.anchoredPosition.x + Mathf.Min(line.preferredWidth, widest);

        static float Foot(Text line) => line.rectTransform.anchoredPosition.y - Mathf.Min(line.preferredHeight, line.rectTransform.rect.height);

        // ------------------------------------------------------------------ the chip: where you are
        Image chipGlyph, chipRule;
        int chipShown = -1;

        /// <summary>A brass glyph, the word under it (waveLabel) and the numeral (waveText), and a hairline that fades. By day in the desert the glyph is the sun, at dawn and dusk the half
        /// sun, by night the moon; on the floors it is a flame.</summary>
        void BuildChip()
        {
            chipGlyph = MakeImage("ChipSimbolo", Brass);
            chipGlyph.sprite = HudArt.Icon(HudArt.Glyph.Flame);
            Pin(chipGlyph.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(30f, 30f));
            chipRule = MakeImage("ChipFilo", new Color(Brass.r, Brass.g, Brass.b, 0.55f));
            chipRule.sprite = HudArt.RuleFade();
            Pin(chipRule.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -64f), new Vector2(250f, 4f));
        }

        void UpdateChip()
        {
            if (chipGlyph == null) return;
            var g = HudArt.Glyph.Flame;
            if (Deserto.DesertMode.Active)
            {
                float day = Deserto.DesertMode.Clock.Now.daylight;
                g = day >= 0.65f ? HudArt.Glyph.Sun : day >= 0.2f ? HudArt.Glyph.Dawn : HudArt.Glyph.Moon;
            }
            if ((int)g == chipShown) return;
            chipShown = (int)g;
            chipGlyph.sprite = HudArt.Icon(g);
        }

        // ------------------------------------------------------------------ the objective
        /// <summary>The objective is one short line that rests at half strength; the second line of the desert (the advice) and the first reading of a new one are in full strength for a
        /// while and then fade: you read it when it changes, not all the time.</summary>
        Text objectiveSub;
        float objectiveAge = 99f;
        string objectiveAdvice = "";
        const float ObjectiveHold = 14f, ObjectiveFade = 1.5f;
        /// <summary>Where the first line of the objective begins (under the chip) and how tall it may be: two lines, when the desert says the place, a dungeon and the way home at once.</summary>
        const float ObjectiveTop = -76f, ObjectiveHeadMax = 36f;
        /// <summary>The second line has been pushed down by a first line of two: it reaches where the banner comes, and steps aside while there is one.</summary>
        bool objectivePushed;

        public void SetObjective(string s)
        {
            if (objectiveText == null) return;
            // the desert writes its second line inside a <color> tag, and a tag colours the letters whatever the alpha of the text is: the line would never fade. The colour is set here.
            s = WithoutColorTags(s ?? "");
            int cut = s.IndexOf('\n');
            string head = cut < 0 ? s : s.Substring(0, cut), tail = cut < 0 ? "" : s.Substring(cut + 1);
            // what counts as "it changed" is the advice (or, with one line, the line): the clock in the first line of the desert changes every minute
            string key = cut < 0 ? s : tail;
            if (key != objectiveAdvice) { objectiveAdvice = key; objectiveAge = 0f; }
            if (objectiveText.text == head && (objectiveSub == null || objectiveSub.text == tail)) return;
            objectiveText.text = head;
            if (objectiveSub != null) objectiveSub.text = tail;
            LayoutObjective();
        }

        /// <summary>The second line goes under the first, whatever the height of the first (one line, or two of the long ones of the desert: it used to be at a fixed height and the second line of
        /// the first one was written over it).</summary>
        void LayoutObjective()
        {
            if (objectiveSub == null) return;
            float h = objectiveText.text.Length == 0 ? 0f : Mathf.Min(objectiveText.preferredHeight, ObjectiveHeadMax);
            objectivePushed = h > 20f;
            objectiveSub.rectTransform.anchoredPosition = new Vector2(28f, ObjectiveTop - Mathf.Max(h, 18f) - 3f);
        }

        static string WithoutColorTags(string s)
        {
            if (s.IndexOf("<color", System.StringComparison.Ordinal) < 0 && s.IndexOf("</color", System.StringComparison.Ordinal) < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length;)
            {
                if (s[i] == '<' && (string.CompareOrdinal(s, i, "<color", 0, 6) == 0 || string.CompareOrdinal(s, i, "</color", 0, 7) == 0))
                {
                    int close = s.IndexOf('>', i);
                    if (close > 0) { i = close + 1; continue; }
                }
                sb.Append(s[i++]);
            }
            return sb.ToString();
        }

        /// <summary>For the tests: the objective as the player reads it, the two lines of the desert joined.</summary>
        public string ObjectiveShown => objectiveText == null ? "" : objectiveSub != null && objectiveSub.text.Length > 0 ? objectiveText.text + "\n" + objectiveSub.text : objectiveText.text;

        void UpdateObjective(float dt)
        {
            if (objectiveText == null) return;
            objectiveAge += dt;
            float fresh = objectiveAge < ObjectiveHold ? 1f : 1f - Mathf.Clamp01((objectiveAge - ObjectiveHold) / ObjectiveFade);
            // at rest it is half there; in the glare of the desert's day it stays nearly whole, or it cannot be read against the sky
            SetAlpha(objectiveText, Dim, Mathf.Lerp(Mathf.Lerp(0.55f, 0.85f, Glare), 1f, fresh));
            float covered = objectivePushed && bannerT > 0f ? FadeAlpha(bannerT, BannerTime) : 0f;
            if (objectiveSub != null) SetAlpha(objectiveSub, Color.Lerp(new Color(0.84f, 0.80f, 0.72f), Ink, Glare), fresh * (1f - covered));
            BackObjective();
        }
    }
}
