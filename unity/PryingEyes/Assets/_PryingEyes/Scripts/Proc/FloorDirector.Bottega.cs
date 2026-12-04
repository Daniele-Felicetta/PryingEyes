using System.Collections.Generic;
using PryingEyes.Cattedrale;
using PryingEyes.Deserto;
using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>Quello che le opere e le botteghe danno a chi gioca. Nelle catacombe tutto arriva alla discesa dopo (ResetSeatForExpedition); nel deserto la spedizione dura tutta la partita,
    /// quindi le opere nuove, le tempre, i ceri e i rifornimenti valgono nel momento in cui si prendono, e a ogni alba il mercato si rinnova (DesertDawn).</summary>
    public partial class FloorDirector
    {
        /// <summary>Un'opera costruita, una tempra o un cero ('opera' null) nel deserto (altrove non fa niente): prezzi e vita subito, i perk delle cappelle, l'acqua santa della Fonte, i punti
        /// delle Volte. Lo si chiama a nome di chi ha costruito.</summary>
        public void CathedralImproved(OperaDef opera)
        {
            if (!DesertMode.Active || gm == null || gm.player == null) return;
            var pl = gm.player;
            float before = PlayerPerks.BonusHp;
            ApplyCathedralPrices();
            switch (opera != null && Fabbrica.Costruita(opera.id) ? opera.id : null)
            {
                case "cappella_pietra": Perks.Add(PerkId.PelleDiPietra); break;
                case "cappella_mani": Perks.Add(PerkId.ManiSvelte); break;
                case "volte": gm.score += 250; gm.hud?.SetScore(gm.score); break;
                case "fonte": FillFont(); break;
            }
            pl.OnPerksChanged(false);
            if (PlayerPerks.BonusHp > before) pl.Heal((PlayerPerks.BonusHp - before) * Perks.MaxHpMult);        // la vita in piu' arriva piena
        }

        /// <summary>La festa di un'opera (Cattedrale/OperaCompiuta.cs) e' finita: chi guardava torna vulnerabile, se nel frattempo non e' cominciato un passaggio.</summary>
        public void CeremonyOver() { if (!transitioning) SetInvulnerable(false); }

        int marketDay = -1;

        /// <summary>Il giorno del deserto (DesertDirector, anche uscendo da un dungeon): se dall'ultima volta e' passata la mezzanotte, ogni posto ha il mercato nuovo (Fabbrica.Alba) e i suoi
        /// bonus di adesso. Vero se il mercato si e' rinnovato.</summary>
        public bool DesertMarketDay(int day)
        {
            bool dawn = marketDay >= 0 && day > marketDay;
            marketDay = day;
            if (!dawn) return false;
            Seats.EachOrOnce(_ => { Fabbrica.Alba(); string worn = DesertDawn(); if (worn != "") gm.hud?.Toast(worn); });
            CeroBenedizione.Rinnova();
            return true;
        }

        /// <summary>L'acqua santa della Fonte: almeno tre ampolle.</summary>
        void FillFont()
        {
            if (gm == null || gm.player == null) return;
            var eq = Equipment.Ensure(gm.player);
            if (eq == null || eq.grenades >= Fabbrica.AcquasantaMinima) return;
            eq.grenades = Fabbrica.AcquasantaMinima;
            gm.hud?.SetEquipment(eq.grenades, eq.lures, eq.mines);
        }

        /// <summary>Nel deserto i rifornimenti del magazzino passano addosso a chi gira, fin dove ci stanno; la lettera di credito diventa punti, il cero votivo la Rinascita (quando manca).
        /// Restituisce una riga che dice che cosa si e' preso (vuota se niente, e fuori dal deserto).</summary>
        public string TakeSupplies()
        {
            if (!DesertMode.Active || gm == null || gm.player == null) return "";
            var eq = Equipment.Ensure(gm.player);
            var got = new List<string>();
            int water = Fabbrica.Prendi(Rifornimenti.Acquasanta, Equipment.MaxGrenades - eq.grenades);
            if (water > 0) { eq.grenades += water; got.Add(water == 1 ? "un'ampolla d'acqua santa" : water + " ampolle d'acqua santa"); }
            int boxes = Fabbrica.Prendi(Rifornimenti.Carillon, Equipment.MaxLures - eq.lures);
            if (boxes > 0) { eq.lures += boxes; got.Add(boxes == 1 ? "un carillon" : boxes + " carillon"); }
            int mines = Fabbrica.Prendi(Rifornimenti.Mina, Equipment.MaxMines - eq.mines);
            if (mines > 0) { eq.mines += mines; got.Add(mines == 1 ? "una mina" : mines + " mine"); }
            int letters = Fabbrica.Prendi(Rifornimenti.Lettera, 99);
            if (letters > 0) { gm.score += 500 * letters; gm.hud?.SetScore(gm.score); got.Add((500 * letters) + " punti"); }          // senza l'Offerta che raddoppia: la lettera vale quello che dice
            if (Fabbrica.Banca.Get(Rifornimenti.Cero) > 0 && !Perks.Has(PerkId.Rinascita) && Perks.Add(PerkId.Rinascita))
            {
                Fabbrica.Prendi(Rifornimenti.Cero, 1);
                gm.player.OnPerksChanged(false);
                got.Add("la Rinascita");
            }
            if (got.Count == 0) return "";
            gm.hud?.SetEquipment(eq.grenades, eq.lures, eq.mines);
            return "Addosso: " + string.Join(", ", got) + ".";
        }

        /// <summary>Un'alba nel deserto, a nome di chi gira (dopo Fabbrica.Alba: il mercato nuovo e il cero di ieri spento): i bonus di adesso, la Fonte e quello che aspettava nel magazzino.</summary>
        public string DesertDawn()
        {
            if (!DesertMode.Active) return "";
            CathedralImproved(null);
            FillFont();
            return TakeSupplies();
        }
    }
}
