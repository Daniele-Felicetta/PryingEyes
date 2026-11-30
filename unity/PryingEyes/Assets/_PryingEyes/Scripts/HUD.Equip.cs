using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>Equipaggiamento e Prova nell'HUD: sopra le armi, a destra, un riquadro per ognuna delle cose che hai (acquasanta [Z], carillon [4], mina [5]) con il suo simbolo e quante ne restano;
    /// quelle che non hai non si vedono, e se non hai niente non c'e' niente. In basso al centro, sopra i messaggi, la Prova dell'ondata col suo contatore (in oro).</summary>
    public partial class HUD
    {
        sealed class EquipChip { public RectTransform root; public Text count; }
        EquipChip[] equip;
        Text provaText;
        const float ChipW = 76f, ChipH = 28f, ChipY = 158f, ChipGap = 6f;

        void BuildEquipUI()
        {
            equip = new[]
            {
                MakeChip("Acquasanta", HudArt.Glyph.Holy, "Z"),
                MakeChip("Carillon", HudArt.Glyph.Bell, "4"),
                MakeChip("Mina", HudArt.Glyph.Mine, "5"),
            };
            provaText = MakeText("Prova", new Vector2(0.5f, 0f), new Vector2(0, 128), new Vector2(760, 24), 16, TextAnchor.MiddleCenter, "", Gold, FontStyle.Bold);
        }

        /// <summary>Il tasto in piccolo, il simbolo d'osso e il numero. Nasce spento: lo accende SetEquipment.</summary>
        EquipChip MakeChip(string name, HudArt.Glyph glyph, string key)
        {
            var chip = new EquipChip();
            var go = Child("Eq" + name);
            chip.root = Comp<RectTransform>(go);
            Pin(chip.root, new Vector2(1f, 0f), new Vector2(-28f, ChipY), new Vector2(ChipW, ChipH));
            // a dark pill with a brass edge: the chip reads on the white of the salt as well as in a dark room
            var plate = Img(chip.root, "Piastra", Vector2.zero, new Vector2(ChipW, ChipH), new Color(0.03f, 0.025f, 0.02f, 0.55f), HudArt.PlateFill());
            plate.type = Image.Type.Sliced;
            var edge = Img(chip.root, "Filo", Vector2.zero, new Vector2(ChipW, ChipH), new Color(Brass.r, Brass.g, Brass.b, 0.45f), HudArt.PlateEdge());
            edge.type = Image.Type.Sliced;
            var k = Txt(chip.root, "Tasto", new Vector2(6f, -6f), new Vector2(12f, 16f), 11, TextAnchor.MiddleCenter, Dim, FontStyle.Bold);
            k.text = key;
            Img(chip.root, "Icona", new Vector2(21f, -4f), new Vector2(20f, 20f), Bone, HudArt.Icon(glyph));
            chip.count = Txt(chip.root, "Numero", new Vector2(44f, -3f), new Vector2(29f, 22f), 16, TextAnchor.MiddleLeft, Ink, FontStyle.Bold);
            go.SetActive(false);
            return chip;
        }

        public void SetEquipment(int grenades, int lures, int mines = 0)
        {
            if (equip == null) return;
            int[] n = { grenades, lures, mines };
            float x = -28f;
            for (int i = equip.Length - 1; i >= 0; i--)          // l'ultima (la mina) sta contro il bordo
            {
                var c = equip[i];
                bool has = n[i] > 0;
                if (c.root.gameObject.activeSelf != has) c.root.gameObject.SetActive(has);
                if (!has) continue;
                c.count.text = "×" + n[i];
                c.root.anchoredPosition = new Vector2(x, ChipY);
                x -= ChipW + ChipGap;
            }
        }

        public void SetProva(string s)
        {
            if (provaText == null) return;
            provaText.text = s ?? "";
        }
    }
}
