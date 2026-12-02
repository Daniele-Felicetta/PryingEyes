using System.Collections.Generic;

namespace PryingEyes
{
    /// <summary>Quello che si ha una volta per piano: i quattro potenziamenti che possono cadere (Drops), la Rinascita del libro (Perks) e il
    /// rialzarsi da soli (PlayerController.Downed). Nel deserto il piano non cambia mai: li' il giorno fa le veci del piano. Un posto solo per
    /// rinnovarle e per dirlo: una regola nuova di questo genere si aggiunge qui e vale nelle due modalita'.</summary>
    public static class FloorAllowances
    {
        static readonly List<PlayerController> players = new List<PlayerController>();

        /// <summary>Piano nuovo, uscita da un dungeon o giorno nuovo nel deserto: tutto torna disponibile, a ogni giocatore di questo schermo.</summary>
        public static void Renew()
        {
            Drops.ResetCap();
            Seats.EachOrOnce(_ => Perks.NewFloor());      // la Rinascita e' di nuovo pronta; il Velo e l'Occhio, se accesi, si spengono
            Seats.Players(players);
            foreach (var p in players) p.RenewSelfRevive();
        }

        /// <summary>"una volta per piano" o, nel deserto sulla sabbia, "una volta al giorno": per le frasi a schermo.</summary>
        public static string Once => Deserto.DesertMode.OnSurface ? "una volta al giorno" : "una volta per piano";

        /// <summary>"su questo piano" o, nel deserto sulla sabbia, "oggi".</summary>
        public static string Here => Deserto.DesertMode.OnSurface ? "oggi" : "su questo piano";
    }
}
