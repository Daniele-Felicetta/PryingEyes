using System;
using System.Text;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>Tipi di messaggio della cooperativa. Un solo pacchetto di rete (CoopPacket: tipo + byte) porta tutti: cosi' il formato
    /// e' tutto qui, sotto il nostro controllo, e la generazione di codice di FishNet vede una sola struttura.
    /// Cambiando il formato di un messaggio va alzata CoopProtocol.Revision: chi ha una versione diversa viene rifiutato all'ingresso.</summary>
    public enum CoopKind : byte
    {
        // ---- giocatore -> ospite
        PlayerState = 1,      // non affidabile, ~15 Hz: posa e dati furtivi
        Hello,                // appena ammesso: il mio nome
        FloorReady,           // ho costruito il piano (epoca)
        UseCandle,            // indice della candela
        UseExit,              // sono entrato nell'ascensore aperto
        HitClaim,             // ho colpito un nemico (id, danno, testa, fonte)
        NoiseEvt,             // ho fatto rumore (posizione, raggio, tipo)
        DropClaim,            // ho preso una goccia
        BuyRoom,
        PlayerEvent,          // morto / rinato
        UseTrap,              // voglio accendere la trappola (richiesta, indice; punti gia' riservati)
        BarrelHit,            // ho colpito una botte d'olio santo (indice)
        UsePower,             // ho tirato la leva del quadro elettrico (epoca)
        ChandelierHit,        // ho colpito un lampadario (indice)
        LampHit,              // ho colpito una lampada (indice a 16 bit)
        SpellCast,            // ho lanciato una magia o tracciato un sigillo (agli altri solo grafica: nodo, mano, mira, bersagli)
        StatusClaim,          // ho messo uno stato su un pupazzo (fuoco, sangue, acido, stordito, lento, freddo): lo applica l'ospite
        AnnexUse,             // ho aperto un annesso o tirato una sua leva (indice dell'annesso, cosa)
        ReviveClaim,          // ho rialzato il compagno a terra nello slot indicato (0.7.2)
        PistaPose,            // la moto su pista: non affidabile, ~20 Hz: la posa della mia moto (epoca, id del pilota, posa)
        // ---- ospite -> giocatore
        Welcome = 64,         // slot, seme, piano, epoca
        PlayerJoined,
        PlayerLeft,
        PlayersState,         // non affidabile: le pose degli altri
        FloorChange,          // nuovo piano: seme, numero, epoca
        EnemySpawn,
        EnemyGone,
        EnemyState,           // non affidabile, ~10 Hz
        EnemyEvent,           // attacco, lancio, grido
        AwardPoints,
        HurtPlayer,
        SedatePlayer,
        CandleLit,
        ExitState,
        RoundState,
        DropSpawn,
        DropTaken,
        Announce,             // riga di testo per tutti (toast / banner)
        Bolt,                 // dardo magico (solo grafica sui giocatori)
        KillCredit,           // un'uccisione a tuo nome: fonte e testa; punti, conteggio e cura li calcola chi la riceve (GameManager.CreditKill)
        Teleport,             // l'ospite ti sposta (una serranda che cala sulla soglia): epoca e posizione
        RoomsState,
        RoomReply,
        TrapsState,           // stato di tutte le trappole delle soglie (con epoca)
        TrapReply,            // risposta alla richiesta di una trappola
        BarrelGone,           // una botte e' scoppiata (indice, senza effetti per chi entra tardi)
        PowerState,           // la corrente del piano e' accesa (epoca; anche a chi entra tardi)
        ChandelierDrop,       // un lampadario crolla (indice; 'silent' = gia' a terra, per chi entra tardi)
        LampBroken,           // una lampada si rompe (indice a 16 bit; 'silent' = gia' rotta, per chi entra tardi)
        SpellFx,              // la magia o il sigillo di un altro giocatore (solo grafica: chi, nodo, mano, mira, bersagli)
        AnnexState,           // un annesso aperto o una sua leva tirata (indice, cosa; 'instant' per chi entra tardi)
        Revived,              // un compagno ti ha rialzato (chi; 0.7.2)
        DesertBossDown,       // il deserto (0.9.1): un boss e' caduto (cella del luogo: cx, cz); il trofeo va nel magazzino di ognuno
        DesertClock,          // il deserto: l'ora e il giorno dell'ospite (si riallinea l'orologio di chi e' scarto)
        PistaRoster,          // la moto su pista: chi corre (epoca, regole della gara, e per ognuno id, chi e', moto, colori, posto in griglia); si rimanda se cambia chi c'e'
        PistaStart,           // la moto su pista: l'ospite da' il via, parte il semaforo (epoca)
        PistaPoses,           // la moto su pista: non affidabile, ~20 Hz: le pose di tutti i piloti tranne il tuo (i compagni e i piloti del computer, che gira l'ospite)
        PistaOver,            // la moto su pista: la gara e' finita e la classifica la dice l'ospite (per ognuno arrivato, ritirato, ordine, tempo, miglior giro)
        // ---- in tutte e due le direzioni
        Test = 120,           // solo per la prova a due processi (CoopTest, con -cooptest): senza quel flag chi lo riceve lo butta
    }

    public static class CoopProtocol
    {
        /// <summary>Versione del protocollo + contenuto: da alzare a ogni cambio di formato dei messaggi o delle regole del piano.</summary>
        public const string Revision = "pe-coop-48";       // 48: the gunmen (new enemy types, aim/lock/shot/lower events, their aim pitch in the enemy state); 47: PlayerNet adds slide and mantle flags, plus the mantle phase and world-space ledge when active; 46: Sentinel type, charge and fire events, and the Bolt style flag; 45: PlayerNet carries the grapple state (traversal byte values 4 and 8) and the hook position, after the swim data; 44: Libeccio uses PlayerNet vehicle codes 14 (ground) and 15 (air); 43: meadow relief, ice ridges and lake shores; 42: seeded outdoor biomes and terrain; 41: synchronized swim phase and effort; 40: seeded lakes and the swimming bit in PlayerNet; 39: new tower windows and the wingsuit flag in PlayerNet; 38: tower balcony openings, roof access and the climbing pose in PlayerNet flags bit 7; 37: le moto del deserto (PlayerNet porta quale moto guida il giocatore, nei bit 3-6 del secondo byte dei flag: i compagni lo vedono sulla sua moto, non su quella di casa; una macchina vecchia leggerebbe quei bit come niente e disegnerebbe la moto sbagliata); 36: la pioggia su pista (il roster della gara porta un byte in piu', il tempo: una macchina vecchia leggerebbe storto tutto il resto); 35: la moto su pista (Welcome porta il modo pista, nuovi messaggi PistaPose/PistaRoster/PistaStart/PistaPoses/PistaOver: una macchina vecchia non li capirebbe); 34: arena covers stand in motivated groups; 33: la moto investe chi cammina (nuova fonte di danno Moto, il byte 7 di HitClaim, EnemyDied e KillCredit: una macchina vecchia non la capirebbe); 32: la moto del deserto (PlayerNet porta se il giocatore e' in sella e verso dove punta la moto: i compagni lo vedono sulla sua moto); 31: il deserto in cooperativa (Welcome porta il modo di gioco; DesertBossDown, DesertClock; lo stato dei nemici dice se riposano); 30: il personaggio di ognuno nel saluto (Hello/Welcome/PlayerJoined portano aspetto e livello oltre al nome); 29: arma in mano, mira e ricarica nello stato dei giocatori (PlayerNet.gun/ads/reloading: i corpi dei compagni); 28: a terra e rianimazione (PlayerNet.downed/bleed, ReviveClaim, Revived); 27: magie e sigilli visibili agli altri, stati dei nemici chiesti dagli ospitati, stato nei nemici, annessi di tutti; 26: sacrario del grimorio nel piano, fonte di danno Magia; 25: lampade che si rompono; 24: lampadari che crollano
        public static string ContentRevision => Revision + "-" + WeaponDefs.ContentHash;
        public const ushort DefaultPort = 7807;
        public const int MaxPlayers = 4;
        /// <summary>Un pacchetto non affidabile resta sotto l'MTU di Tugboat (1023 byte): lasciamo margine per l'intestazione di FishNet.</summary>
        public const int MaxUnreliable = 900;
        /// <summary>Quanti secondi senza pacchetti prima di considerare perso l'altro (LiteNetLib manda un ping al secondo; la costruzione di un
        /// piano ferma il gioco per qualche decimo di secondo, non per quindici).</summary>
        public const float TimeoutSeconds = 15f;

        public static byte QuantYaw(float yawRad)
        {
            float t = Mathf.Repeat(yawRad / (Mathf.PI * 2f), 1f);
            return (byte)Mathf.Clamp(Mathf.RoundToInt(t * 255f), 0, 255);
        }
        public static float DequantYaw(byte b) => b / 255f * Mathf.PI * 2f;
        public static byte QuantPitch(float pitchRad)
        {
            float t = Mathf.Clamp(pitchRad / (Mathf.PI * 0.5f), -1f, 1f) * 0.5f + 0.5f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(t * 255f), 0, 255);
        }
        public static float DequantPitch(byte b) => (b / 255f - 0.5f) * 2f * Mathf.PI * 0.5f;
    }

    /// <summary>Scrive un messaggio in un buffer che cresce da solo.</summary>
    public sealed class NetWriter
    {
        byte[] buf = new byte[128];
        int n;
        public int Length => n;
        public NetWriter Reset() { n = 0; return this; }
        void Ensure(int k) { if (n + k > buf.Length) Array.Resize(ref buf, Mathf.Max(buf.Length * 2, n + k)); }
        public NetWriter U8(int v) { Ensure(1); buf[n++] = (byte)v; return this; }
        public NetWriter Bool(bool v) => U8(v ? 1 : 0);
        public NetWriter U16(int v) { Ensure(2); buf[n++] = (byte)v; buf[n++] = (byte)(v >> 8); return this; }
        public NetWriter I32(int v) { Ensure(4); buf[n++] = (byte)v; buf[n++] = (byte)(v >> 8); buf[n++] = (byte)(v >> 16); buf[n++] = (byte)(v >> 24); return this; }
        public NetWriter F32(float v) => I32(BitConverter.SingleToInt32Bits(v));
        public NetWriter V3(Vector3 v) => F32(v.x).F32(v.y).F32(v.z);
        public NetWriter Str(string s)
        {
            if (s == null) s = "";
            var b = Encoding.UTF8.GetBytes(s.Length > 40 ? s.Substring(0, 40) : s);
            U8(b.Length); Ensure(b.Length); Buffer.BlockCopy(b, 0, buf, n, b.Length); n += b.Length;
            return this;
        }
        public byte[] ToArray() { var r = new byte[n]; Buffer.BlockCopy(buf, 0, r, 0, n); return r; }
    }

    /// <summary>Legge un messaggio senza mai lanciare eccezioni: i dati arrivano da un'altra macchina, quindi un messaggio corto o
    /// storto non deve far cadere il gioco. Dopo una lettura oltre la fine Ok resta falso e tutto vale zero.</summary>
    public struct NetReader
    {
        readonly byte[] b;
        int p;
        public bool Ok { get; private set; }
        public int Left => b == null ? 0 : b.Length - p;
        public NetReader(byte[] data) { b = data; p = 0; Ok = data != null; }
        bool Need(int k)
        {
            if (b == null || p + k > b.Length) { Ok = false; return false; }
            return true;
        }
        public int U8() => Need(1) ? b[p++] : 0;
        public bool Bool() => U8() != 0;
        public int U16() { if (!Need(2)) return 0; int v = b[p] | (b[p + 1] << 8); p += 2; return v; }
        public int I32() { if (!Need(4)) return 0; int v = b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24); p += 4; return v; }
        public float F32()
        {
            float v = BitConverter.Int32BitsToSingle(I32());
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        }
        public Vector3 V3() => new Vector3(F32(), F32(), F32());
        public string Str()
        {
            int len = U8();
            if (!Need(len)) return "";
            string s = Encoding.UTF8.GetString(b, p, len);
            p += len;
            return s;
        }
    }
}
