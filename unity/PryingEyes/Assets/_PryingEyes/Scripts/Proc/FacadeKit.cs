using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>I materiali e le abitudini di una facciata del deserto: il muro (il materiale del kit, tinto per sito), le rifiniture di pietra, i tetti (tegole,
    /// ardesia, piombo, catrame), le persiane, i vetri, i sassi dei crolli. Gli edifici del deserto si vedono da fuori e da lontano: le stanze dei piani hanno
    /// soffitti che guardano solo in basso e muri che guardano solo dentro, quindi l'esterno lo disegna <see cref="FloorBuilder"/> (FloorBuilder.Facade.cs) con questi.</summary>
    public sealed class FacadeStyle
    {
        public string name;
        public Material wall, trim, plinth, roofFlat, roofPitch, parapet, shutter, glass, glassLit, metal, rubble;
        public bool shutters, pilasters, buttresses, blind;
        public float plinthH = 0.55f;
        /// <summary>Only the cathedral's: the stone cut block by block, one material per tone (Ashlar.Tones); 'wall' is then the mortar between them.</summary>
        public Material[] stones;
        /// <summary>Only the towers' (FloorBuilder.Tower.cs): the rubble walled into a window, the dark of an opening with nothing behind it, the copper of a dome, bare boards, the repairs of the facing.</summary>
        public Material infill, dark, dome, plank, patch;
        /// <summary>The towers' and the theatres': the dressed stones of their foot and of their pinnacles ('stones' are its tones, 'wall' its mortar). A style with 'stones' of its own is the cathedral's.</summary>
        public FacadeStyle dressed;
        /// <summary>Only the theatres' (FloorBuilder.Theatre.cs): the stone of the columns, the gilt, the letters of the sign (which glow at night), the red cloth behind them and the playbills.</summary>
        public Material column, gold, sign, velvet;
        public Material[] posters;
    }

    public static class FacadeKit
    {
        static readonly Dictionary<int, FacadeStyle> cache = new Dictionary<int, FacadeStyle>();
        static Material litGlass;
        static readonly List<Object> owned = new List<Object>();

        // le tinte dei muri (si moltiplicano al colore del materiale del kit): sabbia, ocra, terracotta, calce, azzurro slavato, oliva
        // L'intonaco del kit ha lo stesso difetto della pietra (albedo di 0.1, fatto per il buio degli alberghi) e non era stato schiarito: al sole del deserto una casa o una torre era color cioccolato
        // scuro accanto alla sabbia (misurato sulle foto dei muri da vicino, -desertonly muri: 37-54 su 255 sui muri a sud a mezzogiorno e mezza, contro 135-182 delle chiese). Il colore di un materiale
        // si moltiplica in spazio sRGB e arriva allo shader elevato a 2,2: un guadagno di 2,6 sul colore sono circa otto volte in luce lineare. L'interno non cambia.
        // Col guadagno pieno (2,6) sulle tinte di prima l'ocra diventava arancione e l'oliva giallo limone (il sole e' caldo e l'albedo ora e' alto): le tinte si portano di un terzo verso il grigio e il
        // guadagno scende a 2,3.
        const float PlasterGain = 2.3f;
        static Color Wash(float r, float g, float b)
        {
            float m = (r + g + b) / 3f;
            return new Color(Mathf.Lerp(r, m, 0.35f) * PlasterGain, Mathf.Lerp(g, m, 0.35f) * PlasterGain, Mathf.Lerp(b, m, 0.35f) * PlasterGain);
        }
        static readonly Color[] Plaster =
        {
            Wash(1.00f, 0.88f, 0.70f), Wash(0.96f, 0.78f, 0.52f), Wash(0.94f, 0.66f, 0.56f),
            Wash(1.05f, 1.02f, 0.97f), Wash(0.72f, 0.82f, 0.92f), Wash(0.82f, 0.84f, 0.62f),
        };
        // la pietra del kit e' scura (albedo 0.12 in lineare, fatta per il buio dei corridoi): al sole del deserto una chiesa era un blocco nero accanto alla sabbia. Qui si schiarisce
        // (circa 2 volte: pietra calcarea sbiadita, 0.25) con le stesse tinte di prima; l'interno usa il materiale del kit com'e'.
        const float StoneGain = 2.05f;
        static readonly Color[] Stone =
        {
            new Color(1.10f * StoneGain, 1.00f * StoneGain, 0.88f * StoneGain), new Color(0.90f * StoneGain, 0.95f * StoneGain, 1.00f * StoneGain),
            new Color(0.68f * StoneGain, 0.68f * StoneGain, 0.72f * StoneGain), new Color(1.20f * StoneGain, 1.02f * StoneGain, 0.78f * StoneGain),
        };
        // lo stesso per l'intonaco freddo del sanatorio (39-69 su 255 al sole): schiarito un po' meno, perche' il suo colore di base e' gia' piu' chiaro
        const float ColdGain = 2.3f;
        static readonly Color[] Cold =
        {
            new Color(1.00f * ColdGain, 1.00f * ColdGain, 1.00f * ColdGain), new Color(1.10f * ColdGain, 1.06f * ColdGain, 0.82f * ColdGain), new Color(0.86f * ColdGain, 0.96f * ColdGain, 1.08f * ColdGain),
        };
        // i teatri sono intonacati e dipinti (l'interno non cambia): rosa antico, ocra, verde mare. Con l'intonaco nero di prima erano scatole scure con le cornici arancioni
        static readonly Color[] TheatreWash = { Wash(0.98f, 0.60f, 0.48f), Wash(1.02f, 0.78f, 0.42f), Wash(0.60f, 0.80f, 0.72f) };

        static Material Tinted(string kitName, Color tint, string suffix)
        {
            var src = ProcKit.Mat(kitName);
            var m = new Material(src) { name = kitName + "_" + suffix };
            string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
            if (prop != null)
            {
                var c = src.GetColor(prop);
                m.SetColor(prop, new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a));
            }
            owned.Add(m);
            return m;
        }

        /// <summary>Lo stile della facciata di un tipo di stanza (teatro, sanatorio, albergo, chiesa) con la tavolozza di un sito (0..n). Si fa una volta sola per combinazione.</summary>
        public static FacadeStyle For(Theme theme, bool church, int palette)
        {
            palette = palette < 0 ? -palette : palette;
            int key = ((int)theme * 2 + (church ? 1 : 0)) * 64 + (palette & 63);
            if (cache.TryGetValue(key, out var st)) return st;
            st = new FacadeStyle { name = $"{theme}{(church ? "/chiesa" : "")}/{palette}" };
            string sfx = "f" + key;
            if (church)
            {
                var t = Stone[palette % Stone.Length];
                st.wall = Tinted("mur_pietra", t, sfx);
                st.trim = Tinted("cornice_pietra", t * 1.08f, sfx);
                st.plinth = Tinted("mur_pietra", t * 0.62f, sfx + "z");
                st.parapet = st.trim;
                st.roofPitch = Slate(new Color(0.34f, 0.37f, 0.40f), palette);
                st.roofFlat = Lead();
                st.shutters = false; st.pilasters = false; st.buttresses = true; st.blind = true;
                st.plinthH = 0.8f;
            }
            else if (theme == Theme.Teatro)
            {
                // painted stucco over stone, pale mouldings, a rusticated foot, tiled roofs and a copper cupola (FloorBuilder.Theatre.cs)
                var t = TheatreWash[Deserto.TheatreDress.Wash(palette)];
                st.wall = Tinted("mur_intonaco", t, sfx);
                st.trim = Tinted("cornice_pietra", new Color(1.14f * StoneGain, 1.12f * StoneGain, 1.07f * StoneGain), sfx);
                st.plinth = Tinted("mur_pietra", new Color(0.72f * StoneGain, 0.66f * StoneGain, 0.58f * StoneGain), sfx + "z");
                st.parapet = Tinted("mur_intonaco", t * 0.9f, sfx + "p");
                st.roofPitch = Tiles(new Color(0.60f, 0.29f, 0.19f), palette);
                st.roofFlat = Tar();
                st.shutters = false; st.pilasters = true; st.buttresses = false; st.blind = true;
                st.plinthH = 0.7f;
                // the drums of the arena columns where the scene has that material (a game built from the committed scene has not: it showed the pink of a missing material)
                st.column = ProcKit.HasMat("colonna_pietra") ? Tinted("colonna_pietra", new Color(2.35f, 2.28f, 2.12f), sfx + "k") : Tinted("cornice_pietra", new Color(2.62f, 2.58f, 2.46f), sfx + "k");
                st.velvet = Tinted("mur_velluto", new Color(1.5f, 1.3f, 1.3f), sfx + "v");
                st.gold = Plain("ottone_teatro_" + sfx, new Color(0.88f, 0.66f, 0.24f), 0.55f, 0.85f);
                st.sign = Sign("insegna_teatro_" + sfx, new Color(0.88f, 0.66f, 0.24f), 0.55f, 0.85f);
                st.dome = Plain("rame_cupola_" + sfx, new Color(0.23f, 0.42f, 0.36f), 0.45f, 0.55f);
                st.plank = Tinted("quercia_portale", new Color(1.5f, 1.35f, 1.25f), sfx + "q");
                st.dark = Dim();
                st.posters = Playbills();
                var stones = new[] { Tinted("cornice_pietra", new Color(2.08f, 2.00f, 1.84f), sfx + "c0"), Tinted("cornice_pietra", new Color(2.28f, 2.20f, 2.03f), sfx + "c1"), Tinted("cornice_pietra", new Color(1.86f, 1.78f, 1.64f), sfx + "c2") };
                var lime = Tinted("mur_intonaco", new Color(1.78f, 1.72f, 1.60f), sfx + "m");
                lime.name = "pietra_malta_teatro_" + sfx;
                st.dressed = new FacadeStyle { name = st.name + "/conci", stones = new[] { stones[0], stones[1], stones[0], stones[2], stones[1] }, wall = lime, trim = st.trim, roofPitch = st.roofPitch, roofFlat = st.roofFlat };
            }
            else if (theme == Theme.Sanatorio)
            {
                var t = Cold[palette % Cold.Length];
                st.wall = Tinted("mur_intonaco_freddo", t, sfx);
                st.trim = Tinted("cornice_pietra", new Color(1.1f * StoneGain, 1.1f * StoneGain, 1.08f * StoneGain), sfx);
                st.plinth = Tinted("mur_pietra", new Color(0.55f * StoneGain, 0.58f * StoneGain, 0.58f * StoneGain), sfx + "z");
                st.parapet = st.trim;
                st.roofPitch = Tiles(new Color(0.55f, 0.30f, 0.24f), palette);
                st.roofFlat = Tar();
                st.shutters = false; st.pilasters = true; st.buttresses = false; st.blind = true;
            }
            else
            {
                var t = Plaster[palette % Plaster.Length];
                st.wall = Tinted("mur_intonaco", t, sfx);
                st.trim = Tinted("cornice_pietra", new Color(1.1f * StoneGain, 1.04f * StoneGain, 0.92f * StoneGain), sfx);
                st.plinth = Tinted("mur_pietra", new Color(0.62f * StoneGain, 0.55f * StoneGain, 0.48f * StoneGain), sfx + "z");
                st.parapet = Tinted("mur_intonaco", t * 0.94f, sfx + "p");
                st.roofPitch = Tiles(new Color(0.72f, 0.36f, 0.24f), palette);
                st.roofFlat = Tar();
                st.shutters = (palette % 3) != 2; st.pilasters = true; st.buttresses = false; st.blind = true;
            }
            st.shutter = Shutter(palette);
            st.glass = Glass();
            st.glassLit = !church && theme == Theme.Teatro ? WarmGlass() : LitGlass();
            st.metal = Plain("metallo", new Color(0.18f, 0.17f, 0.16f), 0.45f, 0.7f);
            st.rubble = Tinted("mur_pietra", new Color(0.7f, 0.64f, 0.56f) * 1.7f, sfx + "r");
            cache[key] = st;
            return st;
        }

        // ------------------------------------------------------------------ the towers
        static readonly Dictionary<int, FacadeStyle> towers = new Dictionary<int, FacadeStyle>();
        static Material darkMat;
        // the colours of the stone or brick of each kind of tower, three apiece (they multiply the colour of the kit's material)
        static readonly Vector3[] KeepTint = { new Vector3(1.16f, 1.00f, 0.80f), new Vector3(1.02f, 0.90f, 0.74f), new Vector3(0.92f, 0.92f, 0.90f) };
        static readonly Vector3[] BelfryTint = { new Vector3(1.14f, 1.14f, 1.16f), new Vector3(1.22f, 1.14f, 0.98f), new Vector3(1.06f, 1.10f, 1.14f) };
        static readonly Vector3[] PalaceTint = { new Vector3(1.22f, 1.00f, 0.87f), new Vector3(1.19f, 1.08f, 0.87f), new Vector3(1.18f, 1.15f, 1.05f) };
        static readonly Vector3[] WardTint = { new Vector3(1.75f, 1.62f, 1.55f), new Vector3(1.55f, 1.58f, 1.60f), new Vector3(2.00f, 1.70f, 1.45f) };
        static Color Times(Vector3 v, float k) => new Color(v.x * k, v.y * k, v.z * k);
        /// <summary>The dark of an opening with nothing behind it.</summary>
        static Material Dim()
        {
            if (darkMat == null) darkMat = Plain("buio_finestra", new Color(0.014f, 0.012f, 0.011f), 0.05f, 0f);
            return darkMat;
        }

        static Material[] playbills;
        /// <summary>The playbills of the theatres, painted from their maps of colours (TheatreDress.Poster), faded and stained by the sun.</summary>
        static Material[] Playbills()
        {
            if (playbills != null) return playbills;
            Color[] inks = { new Color(0.76f, 0.69f, 0.53f), new Color(0.11f, 0.09f, 0.08f), new Color(0.48f, 0.10f, 0.07f), new Color(0.66f, 0.49f, 0.18f), new Color(0.50f, 0.44f, 0.33f) };
            int W = Deserto.TheatreDress.PosterW, H = Deserto.TheatreDress.PosterH;
            var made = new Material[Deserto.TheatreDress.Posters];
            for (int k = 0; k < made.Length; k++)
            {
                var map = Deserto.TheatreDress.Poster(k);
                var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        var c = inks[map[(H - 1 - y) * W + x]];
                        float stain = Mathf.PerlinNoise(x * 0.045f + k * 7f, y * 0.045f + 3f), grain = Hash(x, y, 17 + k);
                        c = Color.Lerp(c, inks[0], 0.12f + 0.45f * Mathf.Clamp01((stain - 0.55f) * 3f));          // faded in blotches
                        c *= 0.86f + 0.12f * grain + 0.18f * Mathf.PerlinNoise(x * 0.11f, y * 0.02f + k);
                        c.a = 1f;
                        px[y * W + x] = c;
                    }
                t.SetPixels(px); t.Apply(true);
                made[k] = Textured("manifesto_teatro_f" + (9000 + k), t, Color.white, 0.1f);
            }
            return playbills = made;
        }

        /// <summary>The materials of the outside of a desert tower (FloorBuilder.Tower.cs): its stone or brick, tinted once per kind and tint, the dressed stones of its foot, mouldings, roofs, shutters,
        /// boards and iron. 'stones' stays empty (that would make it the cathedral's): the dressed stones are in 'dressed'.</summary>
        public static FacadeStyle Tower(Deserto.TowerLook k)
        {
            int t = k.tint % Deserto.TowerDress.Tints, key = (int)k.kind * 8 + t;
            if (towers.TryGetValue(key, out var st)) return st;
            st = new FacadeStyle { name = $"torre/{k.kind}/{t}", plinthH = 0.8f };
            string sfx = "f" + (2000 + key);
            Vector3 stone;                  // the tint of the dressed stones of the foot
            Color a, b, c, mortar;          // their three tones and the mortar between them
            switch (k.kind)
            {
                case Deserto.TowerKind.Keep:
                    stone = KeepTint[t];
                    st.wall = Tinted("mur_pietra", Times(stone, 2.10f), sfx);
                    st.trim = Tinted("cornice_pietra", Times(stone, 2.22f), sfx);
                    st.plinth = Tinted("mur_pietra", Times(stone, 1.50f), sfx + "z");
                    st.infill = Tinted("mur_pietra", Times(stone, 1.66f), sfx + "i");
                    st.patch = Tinted("sof_volta", new Color(1.90f, 1.70f, 1.50f), sfx + "v");
                    st.roofPitch = Slate(new Color(0.24f, 0.24f, 0.26f), 2);
                    st.roofFlat = Tar();
                    st.shutter = Shutter(3); st.plank = st.shutter;
                    st.metal = Plain("metallo_torre", new Color(0.10f, 0.09f, 0.085f), 0.40f, 0.70f);
                    a = Times(stone, 2.00f); b = Times(stone, 2.16f); c = Times(stone, 1.78f); mortar = Times(stone, 1.72f);
                    break;
                case Deserto.TowerKind.Belfry:
                    stone = BelfryTint[t];
                    st.wall = Tinted("mur_pietra", Times(stone, 2.10f), sfx);
                    st.trim = Tinted("cornice_pietra", Times(stone, 2.35f), sfx);
                    st.plinth = Tinted("mur_pietra", Times(stone, 1.68f), sfx + "z");
                    st.infill = Tinted("mur_pietra", Times(stone, 1.72f), sfx + "i");
                    st.patch = Tinted("sof_volta", new Color(1.80f, 1.65f, 1.50f), sfx + "v");
                    st.roofPitch = Slate(new Color(0.27f, 0.30f, 0.34f), 1);
                    st.roofFlat = Lead();
                    st.shutter = Shutter(3); st.plank = st.shutter;
                    st.metal = Plain("metallo_torre", new Color(0.10f, 0.09f, 0.085f), 0.40f, 0.70f);
                    a = Times(stone, 2.05f); b = Times(stone, 2.22f); c = Times(stone, 1.84f); mortar = Times(stone, 1.80f);
                    break;
                case Deserto.TowerKind.Palace:
                    stone = PalaceTint[t];
                    st.wall = Tinted("mur_pietra", Times(stone, 2.10f), sfx);
                    st.trim = Tinted("cornice_pietra", new Color(2.50f, 2.42f, 2.25f), sfx);
                    st.plinth = Tinted("mur_pietra", Times(stone, 1.55f), sfx + "z");
                    st.infill = Tinted("mur_pietra", Times(stone, 1.78f), sfx + "i");          // walled up in rough stone: a flat plaster panel read as a sticker
                    st.patch = Tinted("sof_volta", new Color(1.90f, 1.70f, 1.50f), sfx + "v");
                    st.roofPitch = Tiles(new Color(0.66f, 0.34f, 0.22f), 0);
                    st.roofFlat = Tar();
                    st.dome = Plain("rame_cupola", new Color(0.24f, 0.42f, 0.36f), 0.45f, 0.35f);
                    st.shutter = Shutter(t == 0 ? 0 : t == 1 ? 2 : 1); st.plank = Shutter(3);
                    st.metal = Plain("metallo_torre", new Color(0.10f, 0.09f, 0.085f), 0.40f, 0.70f);
                    a = Times(stone, 2.12f); b = Times(stone, 2.30f); c = Times(stone, 1.92f); mortar = Times(stone, 1.90f);
                    break;
                default:
                    stone = new Vector3(1.00f, 0.99f, 0.97f);
                    st.wall = EvenBricks(Tinted("sof_volta", Times(WardTint[t], 1f), sfx));
                    st.trim = Tinted("cornice_pietra", new Color(2.25f, 2.22f, 2.15f), sfx);
                    st.plinth = Tinted("mur_pietra", new Color(1.35f, 1.36f, 1.38f), sfx + "z");
                    st.infill = Tinted("mur_intonaco_freddo", new Color(2.0f, 2.0f, 2.0f), sfx + "i");
                    st.patch = Tinted("mur_intonaco", new Color(1.42f, 1.30f, 1.16f), sfx + "v");          // what is left of an old render, grey-brown: the pale green blobs read as stickers
                    st.roofPitch = Slate(new Color(0.22f, 0.23f, 0.26f), 3);
                    st.roofFlat = Tar();
                    st.shutter = Shutter(4); st.plank = st.shutter;
                    st.metal = Plain("metallo_torre_ruggine", new Color(0.16f, 0.10f, 0.075f), 0.30f, 0.60f);
                    a = Times(stone, 2.10f); b = Times(stone, 2.30f); c = Times(stone, 1.86f); mortar = Times(stone, 1.74f);
                    break;
            }
            st.parapet = st.wall;
            st.rubble = st.infill;
            st.glass = Glass();
            st.glassLit = WarmGlass();
            st.dark = Dim();
            var s0 = Tinted("cornice_pietra", a, sfx + "c0");
            var s1 = Tinted("cornice_pietra", b, sfx + "c1");
            var s2 = Tinted("cornice_pietra", c, sfx + "c2");
            var lime = Tinted("mur_intonaco", mortar, sfx + "m");
            lime.name = "pietra_malta_torre_" + sfx;          // "pietra": shots and steps on it sound like stone (Surfaces)
            // three tones in the five places of the courses (Ashlar.Tones): fewer materials, fewer draw calls
            st.dressed = new FacadeStyle { name = st.name + "/conci", stones = new[] { s0, s1, s0, s2, s1 }, wall = lime, trim = st.trim, roofPitch = st.roofPitch, roofFlat = st.roofFlat, metal = st.metal };
            towers[key] = st;
            return st;
        }

        static FacadeStyle cathedral;
        /// <summary>The tones of the cathedral's stone (Ashlar: wall, pale, honey, grey, weathered): a pale limestone, cooler than the sun that lights it. The kit's stone times the old gain of the desert
        /// churches (2.05, warm) reached the screen as a saturated yellow, like a toy castle.</summary>
        static readonly Color[] Limestone =
        {
            new Color(1.50f, 1.53f, 1.62f), new Color(1.68f, 1.74f, 1.88f), new Color(1.62f, 1.55f, 1.52f), new Color(1.32f, 1.40f, 1.56f), new Color(1.12f, 1.15f, 1.24f),
        };

        /// <summary>The stone of the desert cathedral, which is built block by block (FloorBuilder.Masonry): five tones of dressed limestone, the lime mortar behind them, the pale stone of the
        /// mouldings, grey slate for the spires, lead for the flat roofs and leaded glass.</summary>
        public static FacadeStyle Cathedral()
        {
            if (cathedral != null) return cathedral;
            var st = new FacadeStyle { name = "cattedrale" };
            st.stones = new Material[Deserto.Ashlar.Tones];
            for (int i = 0; i < st.stones.Length; i++) st.stones[i] = Tinted("cornice_pietra", Limestone[i], "concio" + i);
            // the mortar: the plaster of the kit lifted to lime; its name keeps "pietra" so that shots and steps on it sound like stone (Surfaces)
            st.wall = Tinted("mur_intonaco", new Color(1.62f, 1.56f, 1.46f), "malta");
            st.wall.name = "pietra_malta_cattedrale";
            st.trim = Tinted("cornice_pietra", new Color(1.70f, 1.74f, 1.86f), "cattedrale");
            st.parapet = st.trim;
            st.plinth = Tinted("cornice_pietra", new Color(1.20f, 1.22f, 1.30f), "zoccolo_cattedrale");
            st.rubble = st.stones[4];
            st.roofPitch = Slate(new Color(0.27f, 0.30f, 0.34f), 1);
            st.roofFlat = LeadRoof();
            st.shutter = Shutter(3);
            st.glass = LeadedGlass();
            st.glassLit = LitGlass();
            st.metal = Plain("metallo_pietra_cattedrale", new Color(0.12f, 0.11f, 0.10f), 0.42f, 0.75f);
            st.shutters = false; st.pilasters = false; st.buttresses = true; st.blind = true;
            st.plinthH = 0.8f;
            return cathedral = st;
        }

        /// <summary>The sheets of lead of the cathedral's flat roofs and vaults: grey-blue, patched, streaked by the water and whitened by the oxide.</summary>
        static Material LeadRoof()
        {
            var tex = Gen(256, (u, v) =>
            {
                int col = Mathf.FloorToInt(u * 3f), row = Mathf.FloorToInt(v * 2f + col * 0.37f);
                float sheet = 0.88f + 0.22f * Hash(col, row, 71);
                float patch = Mathf.PerlinNoise(u * 7f + 3f, v * 7f + 1f);
                float streak = Mathf.PerlinNoise(u * 46f, v * 3.5f + 5f);
                float oxide = Mathf.Clamp01((Mathf.PerlinNoise(u * 4f + 9f, v * 4f + 2f) - 0.55f) * 3f);
                float g = 0.42f * sheet * (0.86f + 0.24f * patch) * (0.90f + 0.18f * streak);
                var lead = new Color(g * 0.93f, g * 0.97f, g * 1.04f, 1f);
                return Color.Lerp(lead, new Color(0.60f, 0.62f, 0.60f, 1f), oxide * 0.5f);
            });
            var m = Textured("PiomboCattedrale", tex, Color.white, 0.36f);
            m.SetFloat("_Metallic", 0.35f);
            return m;
        }

        /// <summary>Diamond panes in their lead cames: dark, with a faint tint that changes from pane to pane (the windows of the cathedral that are not stained glass, and the blind ones).</summary>
        static Material LeadedGlass()
        {
            var tex = Gen(128, (u, v) =>
            {
                float a = (u * 8f + v * 8f) % 1f, b = (u * 8f - v * 8f + 8f) % 1f;
                bool came = a < 0.085f || b < 0.085f;
                if (came) return new Color(0.16f, 0.15f, 0.14f, 1f);
                float h = Hash(Mathf.FloorToInt(u * 8f + v * 8f), Mathf.FloorToInt(u * 8f - v * 8f + 8f), 53);
                var cold = new Color(0.07f, 0.09f, 0.11f, 1f); var warm = new Color(0.12f, 0.09f, 0.06f, 1f);
                var c = Color.Lerp(cold, warm, h * h);
                return c * (0.8f + 0.45f * Hash(Mathf.FloorToInt(u * 8f + v * 8f), Mathf.FloorToInt(u * 8f - v * 8f + 8f), 59));
            });
            var m = Textured("VetroPiombato", tex, Color.white, 0.86f);
            m.SetFloat("_Metallic", 0.05f);
            m.mainTextureScale = new Vector2(0.9f, 0.9f);
            return m;
        }

        static Material sandMat;

        /// <summary>La sabbia accumulata contro i muri (FloorBuilder.Drift): lo shader della sabbia del terreno (stessi colori, stesse increspature, stessa ombra delle nuvole), con la tinta della regione
        /// nei colori dei vertici. Null se lo shader non c'e'.</summary>
        public static Material Sand()
        {
            if (sandMat != null) return sandMat;
            var shader = Shader.Find("PryingEyes/DesertSand");
            if (shader == null) return null;
            sandMat = new Material(shader) { name = "SabbiaAlMuro" };
            sandMat.SetTexture("_SandGrain", Resources.Load<Texture2D>("Deserto/SandGrain"));
            owned.Add(sandMat);
            return sandMat;
        }

        /// <summary>Finestre accese: 0 di giorno, 1 di notte (DesertSky la aggiorna con l'ora).</summary>
        public static void SetNight(float k)
        {
            k = Mathf.Clamp01(k);
            if (litGlass != null) litGlass.SetColor("_EmissionColor", new Color(1.55f, 1.0f, 0.5f) * k * 1.1f);
            // the towers and the theatres: amber on the screen. The night grade and the tone mapping carry any light much over these values to a cream white
            // (measured: (1.45, 0.62, 0.15) came out as (250, 240, 219)), mostly by lifting the green and the blue
            if (warmGlass != null) warmGlass.SetColor("_EmissionColor", new Color(1.05f, 0.2f, 0.025f) * k);
            foreach (var m in signs) if (m != null) m.SetColor("_EmissionColor", new Color(0.8f, 0.26f, 0.035f) * k);
        }

        /// <summary>Libera materiali e texture del deserto (a fine partita).</summary>
        public static void Clear()
        {
            cache.Clear();
            towers.Clear();
            cathedral = null;
            litGlass = null; warmGlass = null; evenBricks = null; signs.Clear();
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
            glassMat = null; leadMat = null; tarMat = null; sandMat = null; darkMat = null; playbills = null;
            tilesCache.Clear(); slateCache.Clear(); shutterCache.Clear();
        }

        // ------------------------------------------------------------------ materiali procedurali
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material Plain(string name, Color c, float smooth, float metal)
        {
            var m = new Material(Lit) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            owned.Add(m);
            return m;
        }

        static Material Textured(string name, Texture2D tex, Color tint, float smooth)
        {
            var m = new Material(Lit) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.mainTextureScale = Vector2.one;
            owned.Add(m); owned.Add(tex);
            return m;
        }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
            }
        }

        static Texture2D Gen(int size, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        static readonly Dictionary<int, Material> tilesCache = new Dictionary<int, Material>(), slateCache = new Dictionary<int, Material>(), shutterCache = new Dictionary<int, Material>();
        static Material glassMat, leadMat, tarMat;

        /// <summary>Tegole a coppo: file sfalsate di scaglie con il colore di ognuna un po' diverso e l'ombra sotto il bordo. Una ripetizione = un metro (4 x 4 tegole).</summary>
        static Material Tiles(Color baseColor, int palette)
        {
            int k = (palette % 4) * 1000 + Mathf.RoundToInt(baseColor.r * 100f);
            if (tilesCache.TryGetValue(k, out var have)) return have;
            var tex = Gen(128, (u, v) =>
            {
                float rows = 4f, cols = 4f;
                float ry = v * rows; int row = Mathf.FloorToInt(ry); float fy = ry - row;
                float cx = u * cols + (row % 2) * 0.5f; int col = Mathf.FloorToInt(cx); float fx = cx - col;
                float h = Hash(col, row, 11 + palette);
                float shade = 0.82f + 0.30f * h;
                float edge = Mathf.Clamp01(1.0f - fy * fy * 0.55f);                 // piu' scura verso il bordo basso (la tegola sopra la ombreggia)
                float round = fx < 0.07f || fx > 0.93f ? 0.55f : 1f;                  // il giunto tra due tegole
                float g = shade * (0.55f + 0.45f * edge) * round;
                float n = 0.94f + 0.06f * Mathf.PerlinNoise(u * 23f + palette, v * 23f);
                return new Color(g * n, g * n * 0.97f, g * n * 0.95f, 1f);
            });
            var m = Textured("TegoleDeserto", tex, baseColor, 0.18f);
            tilesCache[k] = m;
            return m;
        }

        /// <summary>Ardesia: lastre rettangolari sfalsate, grigio-verde con il bordo chiaro e il giunto scuro.</summary>
        static Material Slate(Color baseColor, int palette)
        {
            int k = (palette % 4) * 1000 + Mathf.RoundToInt(baseColor.g * 100f);
            if (slateCache.TryGetValue(k, out var have)) return have;
            var tex = Gen(128, (u, v) =>
            {
                float rows = 8f, cols = 5f;
                float ry = v * rows; int row = Mathf.FloorToInt(ry); float fy = ry - row;
                float cx = u * cols + (row % 2) * 0.5f; int col = Mathf.FloorToInt(cx); float fx = cx - col;
                float h = Hash(col, row, 31 + palette);
                float shade = 0.78f + 0.34f * h;
                float joint = (fx < 0.05f || fy < 0.07f) ? 0.45f : 1f;
                float rim = fy > 0.86f ? 1.12f : 1f;
                float n = 0.92f + 0.08f * Mathf.PerlinNoise(u * 40f, v * 40f + palette);
                float g = shade * joint * rim * n;
                return new Color(g * 0.96f, g, g * 1.04f, 1f);
            });
            var m = Textured("ArdesiaDeserto", tex, baseColor * 1.8f, 0.25f);
            slateCache[k] = m;
            return m;
        }

        /// <summary>Lamiera di piombo o di rame ossidato: cuciture verticali ogni 25 cm.</summary>
        static Material Lead()
        {
            if (leadMat != null) return leadMat;
            var tex = Gen(128, (u, v) =>
            {
                float s = (u * 4f) % 1f;
                float seam = s < 0.04f || s > 0.96f ? 1.22f : 1f;
                float n = 0.84f + 0.16f * Mathf.PerlinNoise(u * 9f, v * 3f);
                float g = 0.50f * seam * n;
                return new Color(g * 0.82f, g * 1.0f, g * 0.92f, 1f);
            });
            leadMat = Textured("PiomboDeserto", tex, Color.white, 0.32f);
            return leadMat;
        }

        /// <summary>Catrame e ghiaietto dei tetti piani: grigio scuro macchiato.</summary>
        static Material Tar()
        {
            if (tarMat != null) return tarMat;
            var tex = Gen(128, (u, v) =>
            {
                float n = 0.55f + 0.30f * Mathf.PerlinNoise(u * 12f, v * 12f) + 0.15f * Hash(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 128f), 5);
                float stain = Mathf.PerlinNoise(u * 3f + 4f, v * 3f + 9f);
                float g = 0.26f * n * (0.8f + 0.4f * stain);
                return new Color(g, g * 0.97f, g * 0.93f, 1f);
            });
            tarMat = Textured("CatramaDeserto", tex, Color.white, 0.08f);
            return tarMat;
        }

        /// <summary>Assi verticali di persiana: verde bosco, rosso scuro, blu-grigio o legno secondo la tavolozza.</summary>
        static Material Shutter(int palette)
        {
            int k = palette % 5;
            if (shutterCache.TryGetValue(k, out var have)) return have;
            Color[] cols = { new Color(0.22f, 0.34f, 0.24f), new Color(0.42f, 0.16f, 0.14f), new Color(0.24f, 0.30f, 0.38f), new Color(0.34f, 0.24f, 0.15f), new Color(0.16f, 0.22f, 0.18f) };
            var tex = Gen(64, (u, v) =>
            {
                float s = (u * 6f) % 1f;
                float slat = s < 0.07f ? 0.55f : 1f;
                float n = 0.86f + 0.14f * Mathf.PerlinNoise(u * 30f, v * 4f);
                float g = slat * n;
                return new Color(g, g, g, 1f);
            });
            var m = Textured("PersianaDeserto", tex, cols[k] * 1.5f, 0.15f);
            shutterCache[k] = m;
            return m;
        }

        static Material Glass()
        {
            if (glassMat != null) return glassMat;
            glassMat = Plain("VetroSpento", new Color(0.035f, 0.042f, 0.05f), 0.92f, 0.1f);
            return glassMat;
        }

        static Material LitGlass() => litGlass != null ? litGlass : litGlass = Glowing("VetroAcceso", new Color(0.05f, 0.045f, 0.03f), 0.8f, 0.05f);

        static Material warmGlass;
        static Material WarmGlass() => warmGlass != null ? warmGlass : warmGlass = Glowing("VetroCaldo", new Color(0.06f, 0.045f, 0.025f), 0.8f, 0.05f);

        static readonly List<Material> signs = new List<Material>();
        static Material Sign(string name, Color c, float smooth, float metal)
        {
            var m = Glowing(name, c, smooth, metal);
            signs.Add(m);
            return m;
        }

        /// <summary>A material that SetNight makes glow: dark until then.</summary>
        static Material Glowing(string name, Color c, float smooth, float metal)
        {
            var m = Plain(name, c, smooth, metal);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        static Texture2D evenBricks;
        /// <summary>The brick of the vaults carries a great patch of soot: on a whole tower it came back every few metres, as rows of dark diamonds. The slow changes of brightness of its own
        /// texture are evened out (divided by a blur of its brightness that wraps round the edges): the bricks, the mortar, the grain and the average stay. The texture is read back through the
        /// graphics card; with none (runs without graphics) the material keeps its own.</summary>
        static Material EvenBricks(Material m)
        {
            var src = m.GetTexture("_BaseMap") as Texture2D;
            if (src == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return m;
            if (evenBricks == null) { evenBricks = Even(src); owned.Add(evenBricks); }
            m.SetTexture("_BaseMap", evenBricks);
            return m;
        }

        static Texture2D Even(Texture2D src)
        {
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = src.name + "_pari", wrapMode = TextureWrapMode.Repeat, filterMode = src.filterMode, anisoLevel = src.anisoLevel };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            var low = new float[px.Length];
            double sum = 0;
            for (int i = 0; i < px.Length; i++) { low[i] = 0.299f * px[i].r + 0.587f * px[i].g + 0.114f * px[i].b; sum += low[i]; }
            float mean = (float)(sum / px.Length);
            int radius = Mathf.Max(8, w / 11);
            Blur(low, w, h, radius);
            Blur(low, w, h, radius);
            for (int i = 0; i < px.Length; i++)
            {
                float k = Mathf.Clamp(mean / Mathf.Max(1f, low[i]), 0.65f, 1.8f);
                px[i] = new Color32((byte)Mathf.Min(255f, px[i].r * k), (byte)Mathf.Min(255f, px[i].g * k), (byte)Mathf.Min(255f, px[i].b * k), px[i].a);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>A box blur of radius r that wraps round the edges, rows then columns, with running sums.</summary>
        static void Blur(float[] v, int w, int h, int r)
        {
            var line = new float[Mathf.Max(w, h)];
            void Pass(int n, int start, int step)
            {
                for (int i = 0; i < n; i++) line[i] = v[start + i * step];
                float s = 0f;
                for (int i = -r; i <= r; i++) s += line[(i % n + n) % n];
                for (int i = 0; i < n; i++)
                {
                    v[start + i * step] = s / (2 * r + 1);
                    s += line[(i + r + 1) % n] - line[((i - r) % n + n) % n];
                }
            }
            for (int y = 0; y < h; y++) Pass(w, y * w, 1);
            for (int x = 0; x < w; x++) Pass(h, x, w);
        }
    }
}
