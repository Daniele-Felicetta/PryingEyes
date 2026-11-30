using Production.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>The two bottom corners. Left: the health in a brass medallion (a ring that empties, a pale trail that follows it a moment after a hit, a thin blue ring outside it for the shield
    /// and the number in the middle), with the round, the points and the torch to its right. Right: the ammunition (the big number, the reserve and a slim bar of the magazine), the name of the
    /// weapon in the colour of its grade and two diamonds for the two slots; above them, the equipment you hold (HUD.Equip.cs).</summary>
    public partial class HUD
    {
        // ------------------------------------------------------------------ left: the health
        const float VitalSize = 156f, VitalX = 28f, VitalY = 28f;
        /// <summary>The ring of the health runs in the groove of the medallion (HudArt.Medallion: 0.54 to 0.80 of the half side).</summary>
        const float RingIn = 0.565f, RingOut = 0.78f;
        RectTransform vitalRoot;
        Image vitalTrail, vitalArc, vitalShield;
        float hpMax = 100f, hpFrac = 1f, trailFrac = 1f, trailHold, shieldFrac;
        bool vitalsInit, hpLow;

        /// <summary>The largest health the ring stands for (100; 150 with Stone Skin): the ring itself does not grow, the number does.</summary>
        public float HealthMaxShown => hpMax;

        Image VitalLayer(string name, Sprite sprite, Color color)
        {
            var go = SubChild(vitalRoot.gameObject, name);
            var rt = Comp<RectTransform>(go);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = Comp<Image>(go);
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

        Image VitalArc(string name, float inner, float outer, Color color)
        {
            var img = VitalLayer(name, HudArt.Ring(inner, outer), color);
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true; img.fillAmount = 1f;
            return img;
        }

        void BuildVitals()
        {
            var go = Child("Vitali");
            vitalRoot = Comp<RectTransform>(go);
            Pin(vitalRoot, Vector2.zero, new Vector2(VitalX, VitalY), new Vector2(VitalSize, VitalSize));
            VitalLayer("Medaglione", HudArt.Medallion(), Color.white);
            vitalTrail = VitalArc("Scia", RingIn, RingOut, new Color(0.86f, 0.30f, 0.20f, 0.85f));
            vitalArc = VitalArc("Arco", RingIn, RingOut, Ink);
            vitalShield = VitalArc("Scudo", 0.945f, 0.985f, ShieldCol);
            var cross = VitalLayer("Croce", HudArt.Icon(HudArt.Glyph.Cross), new Color(Brass.r, Brass.g, Brass.b, 0.75f));
            Pin(cross.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -27f), new Vector2(11f, 11f));
            // the number is in the middle of the medallion
            healthText = MakeText("Health", new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(104f, 52f), 40, TextAnchor.MiddleCenter, "100", Ink, FontStyle.Bold);
            healthText.transform.SetParent(vitalRoot, false);
        }

        public void SetBars(float hp, float shield)
        {
            if (vitalArc == null) return;
            hpNow = hp;
            // Stone Skin: the largest health goes up to 150 and the ring is 150 when it is full; the number says how much there is
            float mx = Perks.MaxHp;
            hpMax = mx;
            float frac = Mathf.Clamp01(hp / mx);
            if (!vitalsInit) { vitalsInit = true; trailFrac = frac; }
            else if (frac < hpFrac - 0.001f) { trailHold = 0.5f; trailFrac = Mathf.Max(trailFrac, hpFrac); }
            hpFrac = frac;
            shieldFrac = Mathf.Clamp01(shield / 50f);
            hpLow = hp < mx * 0.35f;
            healthText.text = Mathf.CeilToInt(Mathf.Max(0f, hp)).ToString();
            healthText.color = hpLow ? RoundHot : Ink;
            vitalArc.fillAmount = hpFrac;
            vitalTrail.fillAmount = Mathf.Max(trailFrac, hpFrac);
            vitalShield.fillAmount = shieldFrac;
            vitalShield.enabled = shieldFrac > 0.001f;
            var c = hpLow ? RoundHot : Ink;
            vitalArc.color = c;
        }

        void UpdateVitals(float dt)
        {
            if (vitalArc == null) return;
            if (trailHold > 0f) trailHold -= dt;
            else if (trailFrac > hpFrac) trailFrac = Mathf.Max(hpFrac, trailFrac - dt * 0.45f);
            vitalTrail.fillAmount = Mathf.Max(trailFrac, hpFrac);
            // a low health breathes
            var c = hpLow ? RoundHot : Ink;
            c.a = hpLow ? 0.68f + 0.32f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f)) : 1f;
            vitalArc.color = c;
        }

        // ------------------------------------------------------------------ right: the weapon
        const float PanelX = 28f, MagWidth = 176f, MagHeight = 4f;
        /// <summary>A magazine of up to this many rounds is drawn one segment per round; a bigger one (a drum) is a plain bar.</summary>
        const int MagSegmentsMax = 40;
        Image magBack, magFill;
        int magSegments = -1;
        readonly Image[] slotPip = new Image[2];

        void BuildWeaponPanel()
        {
            magBack = MakeImage("CaricatoreFondo", new Color(1f, 1f, 1f, 0.16f));
            magBack.sprite = PerkIcons.White();
            Pin(magBack.rectTransform, new Vector2(1f, 0f), new Vector2(-PanelX, 24f), new Vector2(MagWidth, MagHeight));
            magFill = MakeImage("Caricatore", Ink);
            magFill.sprite = PerkIcons.White();
            magFill.type = Image.Type.Filled; magFill.fillMethod = Image.FillMethod.Horizontal; magFill.fillOrigin = (int)Image.OriginHorizontal.Right; magFill.fillAmount = 1f;
            Pin(magFill.rectTransform, new Vector2(1f, 0f), new Vector2(-PanelX, 24f), new Vector2(MagWidth, MagHeight));
            // the two slots: a diamond each, the one in your hand is full
            for (int i = 0; i < 2; i++)
            {
                slotPip[i] = MakeImage("Posto" + i, Dim);
                slotPip[i].sprite = HudArt.Icon(HudArt.Glyph.Diamond);
                Pin(slotPip[i].rectTransform, new Vector2(1f, 0f), new Vector2(-PanelX - (1 - i) * 19f, 138f), new Vector2(15f, 18f));
            }
        }

        void SetPip(int i, WeaponDef weapon, bool upgraded, bool active)
        {
            var pip = slotPip[i];
            if (pip == null) return;
            pip.enabled = weapon != null;
            var c = upgraded ? Gold : Ink;
            c.a = active ? 1f : 0.38f;
            pip.color = c;
            pip.rectTransform.localScale = Vector3.one * (active ? 1f : 0.8f);
        }

        /// <summary>The bar under the ammunition: the magazine, as a fraction of its capacity.</summary>
        void UpdateMagazineBar(bool low)
        {
            if (magFill == null) return;
            int segments = clipCapacity > 1 && clipCapacity <= MagSegmentsMax ? clipCapacity : 0;
            if (segments != magSegments)
            {
                magSegments = segments;
                var sprite = segments > 0 ? HudArt.Segments(segments) : PerkIcons.White();
                magFill.sprite = sprite; magBack.sprite = sprite;
            }
            magFill.fillAmount = clipCapacity > 0 ? Mathf.Clamp01(ammoNow / (float)clipCapacity) : 0f;
            var c = low ? RoundHot : Ink;
            c.a = 0.9f;
            magFill.color = c;
        }
    }
}
