using System.Collections.Generic;
using System.Text;
using Production.Economy;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Cattedrale
{
    /// <summary>Le cose della cattedrale con cui si interagisce con F (come le armi a muro): i cantieri delle opere, gli oggetti sui banchi
    /// del mercato, i ceri dell'altare, i cancelli dei rami, il registro della Fabbrica. Cantieri, banchi, cancelli murati e registro aprono la
    /// finestra della Fabbrica (HUD.Fabbrica.cs) sulla loro voce. Le crea RoomKits.Hub.cs mentre arreda.</summary>
    public abstract class HubCosa : MonoBehaviour, IInteract
    {
        public Vector3 point;
        public float radius = 2.2f;
        /// <summary>Where it is used, in the world: 'point' was set when the cathedral was built, at the plan's own coordinates; on the flying island the cathedral is carried away from the origin
        /// (<see cref="Deserto.DesertIslandBody.HubOffset"/>, zero everywhere else).</summary>
        public Vector3 Point => point + Deserto.DesertIslandBody.HubOffset;
        public virtual float Radius => radius;
        public abstract string Prompt { get; }
        public abstract void Use();
        protected virtual void OnEnable() { Interact.Add(this); }
        protected virtual void OnDisable() { Interact.Remove(this); }
        protected static HUD Hud => GameManager.I != null ? GameManager.I.hud : null;

        /// <summary>"Legno 32/50 · Acciaio 30/30": quello che hai (magazzino) contro quello che serve.</summary>
        public static string Costo(Bundle cost)
        {
            var sb = new StringBuilder();
            foreach (var r in Risorse.Tutte)
            {
                int need = cost[r.id];
                if (need <= 0) continue;
                if (sb.Length > 0) sb.Append("  ·  ");
                int have = Fabbrica.Banca.Get(r.id);
                sb.Append(r.nome).Append(' ').Append(Mathf.Min(have, need)).Append('/').Append(need);
            }
            return sb.ToString();
        }
    }

    /// <summary>Il cantiere di un'opera: un'impalcatura con il cartello. F apre la pianta della Fabbrica su quest'opera (e, se il magazzino
    /// basta, con la domanda gia' aperta); costruita, la cattedrale si rifa' con l'opera nuova al suo posto.</summary>
    public sealed class CantiereOpera : HubCosa
    {
        public string opera;
        OperaDef Def => Opere.Of(opera);

        public override string Prompt
        {
            get
            {
                var d = Def;
                if (d == null || Fabbrica.InPiedi(opera)) return null;
                string nome = d.nome.ToUpperInvariant();
                switch (Fabbrica.Albero.CanBuild(opera, Fabbrica.Banca))
                {
                    case WorkTree.Check.Locked:
                        var serve = new List<string>();
                        foreach (var r in d.richiede) if (!Fabbrica.InPiedi(r)) serve.Add(Opere.Of(r).nome);
                        return $"{nome} — prima: {string.Join(", ", serve)}";
                    case WorkTree.Check.Ok:
                        return $"COSTRUISCI {nome} — {Costo(d.costo)}\n{d.Effetto(Deserto.DesertMode.Active)}";
                    default:
                        return $"{nome} — {Costo(d.costo)}\n{d.Effetto(Deserto.DesertMode.Active)}";
                }
            }
        }

        public override void Use() { Hud?.OpenWorks(opera, true); }
    }

    /// <summary>Un oggetto sul banco di un mercante: F apre la bottega (Cattedrale/HUD.Fabbrica.Botteghe.cs) con quell'offerta scelta.</summary>
    public sealed class BancoOfferta : HubCosa
    {
        public string offerta;
        public override float Radius => 1.9f;

        BancoDef Banco
        {
            get { foreach (var b in Listino.Banchi) if (System.Array.IndexOf(b.offerte, offerta) >= 0) return b; return null; }
        }

        public override string Prompt
        {
            get
            {
                var m = Fabbrica.Mercato;
                if (!m.Exists(offerta)) return null;
                var o = m.Get(offerta);
                var banco = Banco;
                bool desert = Deserto.DesertMode.Active;
                bool vendi = o.Goods[Risorse.Oboli] > 0;
                int left = m.Left(offerta);
                string scorta = left < 0 ? "" : left == 0 ? (desert ? "  ·  esaurito fino all'alba" : "  ·  esaurito fino al prossimo ritorno") : $"  ·  ne restano {left}";
                if (vendi)
                {
                    string cosa = Risorse.Testo(o.Price);
                    int have = 0; foreach (var e in o.Price) have = Fabbrica.Banca.Get(e.Key);
                    return $"BOTTEGA — VENDI {cosa.ToUpperInvariant()}: {o.Goods[Risorse.Oboli]} OBOLI  (ne hai {have})";
                }
                string merce = Risorse.Testo(o.Goods);
                string affare = banco != null && Fabbrica.Affare(banco) == offerta ? "  ·  affare di questo giro" : "";
                string effetto = "";
                foreach (var e in o.Goods) { var r = Risorse.Of(e.Key); if (r != null && r.grado == Grado.Rifornimento) effetto = "\n" + r.descrizione + (desert ? "" : " (per la prossima spedizione)"); }
                return $"BOTTEGA — {merce.ToUpperInvariant()}: {o.Price[Risorse.Oboli]} OBOLI{affare}{scorta}{effetto}";
            }
        }

        public override void Use()
        {
            var banco = Banco;
            if (banco != null) Hud?.OpenMarket(banco.id, offerta);
        }
    }

    /// <summary>Uno dei tre ceri davanti all'altare maggiore: acceso, da' la sua benedizione alla prossima spedizione (nel deserto, subito e fino all'alba).</summary>
    public sealed class CeroBenedizione : HubCosa
    {
        public string benedizione;
        public Light flame;
        public Renderer flameMesh;

        public override string Prompt
        {
            get
            {
                var b = Benedizioni.Of(benedizione);
                if (b == null) return null;
                bool acceso = Fabbrica.D.benedizione == benedizione;
                return acceso ? $"{b.Cero.ToUpperInvariant()} È ACCESO — {b.effetto}, " + (Deserto.DesertMode.Active ? "fino all'alba" : "per la prossima discesa")
                              : $"ACCENDI {b.Cero.ToUpperInvariant()} — {b.effetto}";
            }
        }

        public override void Use()
        {
            Fabbrica.Benedici(benedizione);
            Sfx.UI(SoundBank.Ignite, 0.7f);
            foreach (var c in FindObjectsByType<CeroBenedizione>(FindObjectsSortMode.None)) c.Refresh();
            var b = Benedizioni.Of(benedizione);
            bool desert = Deserto.DesertMode.Active;
            if (desert) FloorDirector.I?.CathedralImproved(null);          // la grazia e le porte d'oro valgono subito
            Hud?.Banner(b.nome, b.effetto + (desert ? ". La benedizione vale fino all'alba." : ". La benedizione ti accompagna nella prossima discesa."));
        }

        /// <summary>L'alba nel deserto (FloorDirector.DesertMarketDay): sull'altare tre ceri nuovi, spenti.</summary>
        public static void Rinnova()
        {
            var all = new List<CeroBenedizione>(FindObjectsByType<CeroBenedizione>(FindObjectsSortMode.None));
            if (all.Count == 0) return;
            all.Sort((a, b) => a.point.x.CompareTo(b.point.x));          // nell'ordine in cui li mette RoomKits.Hub
            var ceri = Fabbrica.Ceri();
            for (int i = 0; i < all.Count && i < ceri.Length; i++) { all[i].benedizione = ceri[i]; all[i].Refresh(); }
        }

        public void Refresh()
        {
            bool on = Fabbrica.D.benedizione == benedizione;
            if (flame != null) flame.enabled = on;
            if (flameMesh != null) flameMesh.enabled = on;
        }

        void Start() { Refresh(); }
    }

    /// <summary>Il cancello di un ramo nella discesa alle catacombe. Aperto: F scende al primo livello. Chiuso: e' il cantiere della sua opera.</summary>
    public sealed class CancelloRamo : HubCosa
    {
        public int ramo;
        public override float Radius => 2.6f;

        public override string Prompt
        {
            get
            {
                var r = Rami.Tutti[ramo];
                if (Fabbrica.RamoAperto(ramo))
                {
                    string boss = ramo == Rami.Abisso ? "senza fondo, un boss ogni tre livelli" : $"3 livelli, in fondo {r.bossTitolo}";
                    string spoglie = Fabbrica.D.spoglieRamo == ramo ? "  ·  le tue spoglie sono laggiù" : "";
                    string bene = Fabbrica.D.benedizione != "" ? $"  ·  benedizione: {Benedizioni.Of(Fabbrica.D.benedizione)?.nome}" : "";
                    return $"SCENDI: {r.nome.ToUpperInvariant()} — {boss}{spoglie}{bene}";
                }
                var d = Opere.Of(r.cancello);
                if (d == null) return null;
                bool can = Fabbrica.Albero.CanBuild(d.id, Fabbrica.Banca) == WorkTree.Check.Ok;
                if (!Fabbrica.Albero.Unlocked(d.id))
                {
                    var serve = new List<string>();
                    foreach (var q in d.richiede) if (!Fabbrica.InPiedi(q)) serve.Add(Opere.Of(q).nome);
                    return $"{r.nome.ToUpperInvariant()} — il cancello è murato. Prima: {string.Join(", ", serve)}";
                }
                return $"{(can ? "COSTRUISCI " : "")}{d.nome.ToUpperInvariant()} — {Costo(d.costo)}\n{d.effetto}";
            }
        }

        public override void Use()
        {
            if (Fabbrica.RamoAperto(ramo)) { FloorDirector.I?.BeginExpedition(ramo); return; }
            Hud?.OpenWorks(Rami.Tutti[ramo].cancello, true);
        }
    }

    /// <summary>Il registro della Fabbrica, sul leggio del nartece: F apre la finestra della Fabbrica (HUD.Fabbrica.cs) sulla pianta delle
    /// opere, da cui si passa alle botteghe e all'officina.</summary>
    public sealed class RegistroFabbrica : HubCosa
    {
        public override string Prompt => "APRI IL REGISTRO DELLA FABBRICA — le opere, le botteghe, l'officina";
        public override void Use() { Hud?.OpenFabbrica(0); }
    }
}
