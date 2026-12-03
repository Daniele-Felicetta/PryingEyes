using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    /// <summary>Equipaggiamento e Prova nell'HUD: sopra le armi, a destra, un riquadro per ognuna delle cose che hai (acquasanta [Z], carillon [4], mina [5]) con il suo simbolo e quante ne restano;
    /// quelle che non hai non si vedono, e se non hai niente non c'e' niente. In basso al centro, sopra i messaggi, la Prova dell'ondata col suo contatore (in oro).</summary>
    public partial class HUD
    {
        sealed class EquipChip { public RectTransform root; public Text key, count; public Image cross; }
        EquipChip[] equip;
        Text provaText;
        const float ChipW = 80f, ChipH = 28f, ChipY = 158f, ChipGap = 6f;
        const float KeyX = 3f, KeyW = 22f, CrossSide = 14f;      // the room of the key, from the edge of the box to the symbol, and the side of the d-pad in it
        // the key of each box, in the order of the boxes. On a controller (PadControls.Mapper) RB throws the holy water, a tap of the d-pad down throws the carillon
        // and the d-pad down held plants the mine: those two show the d-pad with its lower arm lit, and "▮" marks a button held, as under the magic icons
        static readonly string[] EquipKeys = { "Z", "4", "5" }, EquipPadKeys = { "RB", "", "▮" };
        static readonly bool[] EquipPadCross = { false, true, true };
        int shownEquipPad = -1;

        void BuildEquipUI()
        {
            equip = new[]
            {
                MakeChip("Acquasanta", HudArt.Glyph.Holy),
                MakeChip("Carillon", HudArt.Glyph.Bell),
                MakeChip("Mina", HudArt.Glyph.Mine),
            };
            UpdateEquipKeys();
            provaText = MakeText("Prova", new Vector2(0.5f, 0f), new Vector2(0, 128), new Vector2(760, 24), 16, TextAnchor.MiddleCenter, "", Gold, FontStyle.Bold);
        }

        /// <summary>The key on each box, for who is playing this HUD: the keyboard's, or the controller's as soon as the controller is in the hands.</summary>
        void UpdateEquipKeys()
        {
            if (equip == null) return;
            int pad = PadControls.Preferred ? 1 : 0;
            if (pad == shownEquipPad) return;
            shownEquipPad = pad;
            for (int i = 0; i < equip.Length; i++)
            {
                var c = equip[i];
                c.key.text = pad == 1 ? EquipPadKeys[i] : EquipKeys[i];
                bool cross = pad == 1 && EquipPadCross[i], marked = cross && c.key.text.Length > 0;
                c.cross.gameObject.SetActive(cross);
                // a key or the d-pad alone sits in the middle of the room; together, the d-pad takes the left of it and the mark the rest
                c.cross.rectTransform.anchoredPosition = new Vector2(marked ? KeyX : KeyX + (KeyW - CrossSide) * 0.5f, -7f);
                c.key.rectTransform.anchoredPosition = new Vector2(marked ? KeyX + CrossSide : KeyX, -6f);
                c.key.rectTransform.sizeDelta = new Vector2(marked ? KeyW - CrossSide : KeyW, 16f);
            }
        }

        /// <summary>Il tasto in piccolo, il simbolo d'osso e il numero. Nasce spento: lo accende SetEquipment.</summary>
        EquipChip MakeChip(string name, HudArt.Glyph glyph)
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
            chip.key = Txt(chip.root, "Tasto", new Vector2(KeyX, -6f), new Vector2(KeyW, 16f), 11, TextAnchor.MiddleCenter, Dim, FontStyle.Bold);
            chip.cross = Img(chip.root, "Croce", new Vector2(KeyX, -7f), new Vector2(CrossSide, CrossSide), Ink, HudArt.PadDown());
            chip.cross.gameObject.SetActive(false);
            Img(chip.root, "Icona", new Vector2(KeyX + KeyW, -4f), new Vector2(20f, 20f), Bone, HudArt.Icon(glyph));
            chip.count = Txt(chip.root, "Numero", new Vector2(47f, -3f), new Vector2(30f, 22f), 16, TextAnchor.MiddleLeft, Ink, FontStyle.Bold);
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
