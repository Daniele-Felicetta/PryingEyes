using System.Collections.Generic;
using Production.Economy;
using PryingEyes.Cattedrale;
using PryingEyes.Deserto;
using PryingEyes.Proc;
using UnityEngine;
using UnityEngine.UI;

namespace PryingEyes
{
    public partial class HUD
    {
        /// <summary>Le botteghe del sagrato in una pagina: a sinistra i quattro mercanti (con l'affare del giro e lo stato della commissione), a destra la commissione, il banco con le sue
        /// offerte (l'affare con il prezzo di prima sbarrato), "vendi l'avanzo" (tutto quello che nessuna opera da fare richiede) e, nel deserto, la cassetta dell'offertorio che fa dei punti degli
        /// oboli. Nel deserto, dove non si torna a casa, quello che si compra finisce subito addosso.</summary>
        public sealed class FabBotteghePage : FabPage
        {
            const float SignW = 220f, SignH = 70f, RightX = 232f, RightW = HubContentW - RightX, CardY = 46f, CardH = 70f, RowY = 124f, RowPitch = 34f, StockY = 402f;
            const int Rows = 8;

            enum Genere { Commissione, Offerta, Avanzo, Offertorio }

            sealed class Insegna
            {
                public Rect rect;
                public Image back, edge;
                public Text name, deal, order;
            }

            sealed class Riga
            {
                public Rect rect;
                public Image back, dot, strike;
                public Text name, detail, old, price;
                public FabButton act;
            }

            sealed class Cosa
            {
                public Genere genere;
                public string id, name, detail = "", price = "", old, button, why = "", info = "";
                public Color dot;
                public bool can;
            }

            readonly List<Insegna> signs = new List<Insegna>();
            readonly List<Riga> rows = new List<Riga>();
            readonly List<Cosa> things = new List<Cosa>();       // la prima e' la commissione, poi le righe del banco
            Text title, round, orderHead, orderText, orderPay, info;
            Image orderBack;
            Rect orderRect;
            FabButton deliver;
            StockStrip stock;
            int bench, sel;
            float armed, stale;

            /// <summary>Per le prove: il mercante aperto e la cosa scelta (l'id di un'offerta, di una commissione, "avanzo" o "offertorio").</summary>
            public string Bench => Listino.Banchi[bench].id;
            public string Selected => sel >= 0 && sel < things.Count ? things[sel].id : null;
            public override string Hint => "Su / giù: scegli · Sinistra / destra: mercante · Invio / A: compra o vendi · Q E / LB RB: pagina · Esc / B: chiudi";

            public override void Build(HUD h, RectTransform parent)
            {
                for (int i = 0; i < Listino.Banchi.Length; i++)
                {
                    float y = i * (SignH + 4f);
                    var s = new Insegna { rect = new Rect(0f, y, SignW, SignH) };
                    s.back = HubRect(parent, "Insegna" + i, 0f, y, SignW, SignH, HubCard);
                    s.edge = HubRect(parent, "InsegnaFilo" + i, 0f, y, 4f, SignH, HubBrassC);
                    s.name = HubText(parent, "InsegnaNome" + i, 13f, y + 3f, SignW - 18f, 26f, 17, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold, true);
                    s.deal = HubText(parent, "InsegnaAffare" + i, 13f, y + 29f, SignW - 18f, 18f, 11, TextAnchor.MiddleLeft, HubBrassC, FontStyle.Normal);
                    s.order = HubText(parent, "InsegnaCommissione" + i, 13f, y + 47f, SignW - 18f, 18f, 11, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
                    signs.Add(s);
                }
                HubRect(parent, "Nota", 0f, 296f, SignW, StockY - 302f, HubCard);
                info = HubText(parent, "NotaTesto", 10f, 301f, SignW - 18f, StockY - 310f, 12, TextAnchor.UpperLeft, HubInkC, FontStyle.Normal);

                title = HubText(parent, "Banco", RightX, 0f, RightW, 28f, 21, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold, true);
                round = HubText(parent, "Giro", RightX, 26f, RightW, 18f, 12, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
                orderRect = new Rect(RightX, CardY, RightW, CardH);
                orderBack = HubRect(parent, "Commissione", RightX, CardY, RightW, CardH, HubCard);
                HubRect(parent, "CommissioneFilo", RightX, CardY, 4f, CardH, HubTealC);
                orderHead = HubText(parent, "CommissioneTitolo", RightX + 14f, CardY + 4f, 260f, 16f, 11, TextAnchor.MiddleLeft, HubTealC, FontStyle.Bold);
                orderText = HubText(parent, "CommissioneTesto", RightX + 14f, CardY + 21f, RightW - 180f, 22f, 13, TextAnchor.MiddleLeft, HubInkC, FontStyle.Italic);
                orderPay = HubText(parent, "CommissionePaga", RightX + 14f, CardY + 45f, RightW - 180f, 20f, 12, TextAnchor.MiddleLeft, HubInkC, FontStyle.Normal);
                deliver = FabButton.Make(parent, "Consegna", new Rect(RightX + RightW - 154f, CardY + 16f, 142f, 40f), 15);
                for (int k = 0; k < Rows; k++)
                {
                    float y = RowY + k * RowPitch;
                    var r = new Riga { rect = new Rect(RightX, y, RightW, RowPitch - 3f) };
                    r.back = HubRect(parent, "Riga" + k, RightX, y, RightW, RowPitch - 3f, HubCard);
                    r.dot = Img(parent, "Pallino" + k, new Vector2(RightX + 10f, -(y + 10f)), new Vector2(11f, 11f), Color.white, CircleSprite());
                    r.name = HubText(parent, "Nome" + k, RightX + 30f, y, 236f, RowPitch - 3f, 14, TextAnchor.MiddleLeft, HubInkC, FontStyle.Bold);
                    r.detail = HubText(parent, "Dettaglio" + k, RightX + 270f, y, 244f, RowPitch - 3f, 12, TextAnchor.MiddleLeft, HubDimC, FontStyle.Normal);
                    r.old = HubText(parent, "Prima" + k, RightX + 516f, y, 50f, RowPitch - 3f, 12, TextAnchor.MiddleRight, HubDimC, FontStyle.Normal);
                    r.strike = HubRect(parent, "Sbarra" + k, RightX + 543f, y + 15f, 25f, 1.6f, HubRedC);
                    r.price = HubText(parent, "Prezzo" + k, RightX + 570f, y, 100f, RowPitch - 3f, 13, TextAnchor.MiddleRight, HubInkC, FontStyle.Bold);
                    r.act = FabButton.Make(parent, "Azione" + k, new Rect(RightX + 678f, y + 2f, 114f, RowPitch - 7f), 13);
                    rows.Add(r);
                }
                stock = StockStrip.Make(parent, 0f, StockY, HubContentW, HubContentH - StockY, 7);
            }

            public override void OnShow(HUD h) { armed = 0f; Refresh(h); }
            public override void OnHide(HUD h) { armed = 0f; }

            /// <summary>Un mercante, con un'offerta gia' scelta (da un oggetto sul suo banco).</summary>
            public void Select(HUD h, string banco, string offerta)
            {
                for (int i = 0; i < Listino.Banchi.Length; i++) if (Listino.Banchi[i].id == banco) bench = i;
                armed = 0f; sel = 0;
                Refresh(h);
                for (int i = 0; i < things.Count; i++) if (things[i].id == offerta) sel = i;
                Refresh(h);
            }

            static int Listato(string offerta)
            {
                foreach (var o in Listino.Offerte) if (o.Id == offerta) return o.Price[Risorse.Oboli];
                return 0;
            }

            void Collect(HUD h)
            {
                var banco = Listino.Banchi[bench];
                var bank = Fabbrica.Banca;
                var market = Fabbrica.Mercato;
                bool desert = DesertMode.Active;
                things.Clear();
                // la commissione del giro
                var c = Fabbrica.Richiesta(banco);
                bool open = market.Exists(c.id) && market.Left(c.id) != 0;
                int have = bank.Get(c.risorsa);
                things.Add(new Cosa
                {
                    genere = Genere.Commissione, id = c.id, name = c.testo, can = open && have >= c.quanti, button = open ? "CONSEGNA" : "CONSEGNATA",
                    why = !open ? "Già consegnata: al prossimo giro ne avrà un'altra." : "Ti mancano " + Quanto(c.risorsa, c.quanti - have) + ".",
                    detail = !open ? "Consegnata. Al prossimo giro " + banco.mercante.ToLowerInvariant() + " ne cercherà un'altra."
                        : "Paga " + Oro(Quanto(Risorse.Oboli, c.oboli) + (c.regalo != null ? " e " + Risorse.Nome(c.regalo) : "")) + "   ·   consegni " + Quanto(c.risorsa, c.quanti)
                          + "  (" + (have >= c.quanti ? Verde("ne hai " + HubNum(have)) : Rosso("ne hai " + HubNum(have))) + ")",
                    info = "Una commissione vale una volta per giro e paga più di quanto il banco comprerebbe la stessa merce."
                });
                // il banco
                string deal = Fabbrica.Affare(banco);
                bool buys = false;
                foreach (string id in banco.offerte)
                {
                    if (!market.Exists(id)) continue;
                    var o = market.Get(id);
                    int left = market.Left(id);
                    if (o.Goods[Risorse.Oboli] > 0)
                    {
                        buys = true;
                        string res = Primo(o.Price);
                        int lot = o.Price[res], mine = bank.Get(res);
                        things.Add(new Cosa
                        {
                            genere = Genere.Offerta, id = id, dot = RisorsaColore(res), name = "Vendi " + Quanto(res, lot), detail = "ne hai " + HubNum(mine),
                            price = Verde("+" + Quanto(Risorse.Oboli, o.Goods[Risorse.Oboli])), button = "VENDI", can = mine >= lot && left != 0,
                            why = "Non ne hai abbastanza: " + Quanto(res, lot - mine) + " in più.", info = Risorse.Of(res).descrizione
                        });
                        continue;
                    }
                    string goods = Primo(o.Goods);
                    int n = o.Goods[goods], cost = o.Price[Risorse.Oboli], listed = Listato(id);
                    bool supply = Rifornimenti.Is(goods), useless = desert && goods == Rifornimenti.Mappa, cheap = id == deal && listed > cost;
                    var def = Risorse.Of(goods);
                    string stockText = useless ? "nel deserto non serve" : left == 0 ? "esaurito: torna al prossimo giro" : left == 1 ? "ne resta 1" : left > 0 ? "ne restano " + left : "sempre sul banco";
                    string mineText = bank.Get(goods) > 0 || !supply ? "  ·  ne hai " + HubNum(bank.Get(goods)) : "";
                    things.Add(new Cosa
                    {
                        genere = Genere.Offerta, id = id, dot = RisorsaColore(goods), name = Maiuscola(Quanto(goods, n)),
                        detail = (cheap && left != 0 ? Oro("AFFARE") + "  ·  " : "") + stockText + (useless || left == 0 ? "" : mineText), price = cheap ? Oro(Quanto(Risorse.Oboli, cost)) : Quanto(Risorse.Oboli, cost),
                        old = cheap ? listed.ToString() : null,
                        button = left == 0 ? "ESAURITO" : "COMPRA", can = !useless && left != 0 && bank.Has(o.Price),
                        why = useless ? "Nel deserto la mappa è sempre con te." : left == 0 ? "Esaurito: il banco si rifornisce al prossimo giro." : "Mancano " + Mucchio(bank.Missing(o.Price)) + ".",
                        info = supply ? Maiuscola(def.descrizione) + (desert ? ". Nel deserto finisce subito addosso." : ". Si usa alla prossima discesa.") : def.descrizione
                    });
                }
                if (buys)
                {
                    var surplus = Fabbrica.AvanzoDi(banco, out int gain);
                    things.Add(new Cosa
                    {
                        genere = Genere.Avanzo, id = "avanzo", dot = HubBrassC, name = "Vendi l'avanzo", detail = surplus.IsEmpty ? "niente: quello che hai serve alle opere" : Mucchio(surplus),
                        price = surplus.IsEmpty ? "" : Verde("+" + Quanto(Risorse.Oboli, gain)), button = armed > 0f ? "SICURO?" : "VENDI TUTTO", can = !surplus.IsEmpty,
                        why = "Niente avanzo: ogni cosa che hai serve a un'opera ancora da fare.",
                        info = "Vende al banco tutto quello che supera il costo di tutte le opere ancora da costruire: per le opere non manca niente."
                    });
                }
                if (desert)
                {
                    int score = GameManager.I != null ? GameManager.I.score : 0, manca = Fabbrica.ElemosinaMancano(score);
                    things.Add(new Cosa
                    {
                        genere = Genere.Offertorio, id = "offertorio", dot = HubInkC, name = "La cassetta dell'offertorio", detail = HubNum(Listino.Elemosina) + " punti  ·  ne hai " + HubNum(score),
                        price = Verde("+" + Quanto(Risorse.Oboli, Listino.OboliDaPunti(Listino.Elemosina, Listino.ElemosinaOgni))), button = "OFFRI", can = manca == 0,
                        why = "I punti di partenza restano a te: " + Fabbrica.TiMancano(manca) + ".",
                        info = "Nel deserto non si torna giù: i punti si offrono qui e diventano subito oboli. I " + HubNum(Fabbrica.PuntiIniziali) + " di partenza restano a te."
                    });
                }
            }

            static string Maiuscola(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

            void Refresh(HUD h)
            {
                Collect(h);
                sel = Mathf.Clamp(sel, 0, things.Count - 1);
                var market = Fabbrica.Mercato;
                var bank = Fabbrica.Banca;
                for (int i = 0; i < signs.Count; i++)
                {
                    var b = Listino.Banchi[i];
                    var s = signs[i];
                    bool on = i == bench;
                    s.back.color = on ? HubCardHi : HubCard;
                    s.edge.color = on ? HubBrassC : new Color(HubBrassC.r, HubBrassC.g, HubBrassC.b, 0.3f);
                    s.name.text = b.mercante;
                    s.name.color = on ? HubInkC : HubDimC;
                    string a = Fabbrica.Affare(b);
                    s.deal.text = a != null && market.Exists(a) ? "Affare: " + Mucchio(market.Get(a).Goods) : "";
                    var c = Fabbrica.Richiesta(b);
                    bool open = market.Exists(c.id) && market.Left(c.id) != 0;
                    s.order.text = !open ? "commissione fatta" : bank.Get(c.risorsa) >= c.quanti ? Verde("commissione: puoi consegnare") : "commissione: " + Quanto(c.risorsa, c.quanti);
                }
                var banco = Listino.Banchi[bench];
                title.text = banco.nome;
                round.text = $"Giro {Fabbrica.NumeroGiro + 1}  ·  il mercato cambia " + (DesertMode.Active ? "a ogni alba: scorte piene, altri affari, altre commissioni" : "dopo ogni discesa con un'ondata superata: scorte, affari, commissioni");
                var order = things[0];
                orderHead.text = "LA COMMISSIONE " + FabOfficinaPage.Maestro(banco.id).ToUpperInvariant();
                orderText.text = order.name;
                orderPay.text = order.detail;
                orderBack.color = sel == 0 ? HubCardHi : HubCard;
                deliver.Set(order.button, order.can, sel == 0);
                for (int k = 0; k < rows.Count; k++)
                {
                    var r = rows[k];
                    bool used = k + 1 < things.Count;
                    r.back.gameObject.SetActive(used); r.dot.gameObject.SetActive(used);
                    r.name.gameObject.SetActive(used); r.detail.gameObject.SetActive(used); r.price.gameObject.SetActive(used);
                    r.old.gameObject.SetActive(used && things[k + 1].old != null); r.strike.gameObject.SetActive(used && things[k + 1].old != null);
                    if (!used) { r.act.Show(false); continue; }
                    var t = things[k + 1];
                    bool chosen = sel == k + 1;
                    r.back.color = chosen ? HubCardHi : HubCard;
                    r.dot.color = t.can ? t.dot : new Color(t.dot.r, t.dot.g, t.dot.b, 0.4f);
                    r.name.text = t.name;
                    r.name.color = t.can ? HubInkC : HubDimC;
                    r.detail.text = t.detail;
                    r.old.text = t.old ?? "";
                    r.price.text = t.price;
                    r.act.Set(t.button, t.can, chosen);
                }
                info.text = things[sel].info;
                stock.Refresh();
                stale = 0f;
            }

            public override void Tick(HUD h, in HubInput inp, float dt)
            {
                stale += dt;
                if (armed > 0f) { armed -= dt; if (armed <= 0f) Refresh(h); }
                if (inp.nx != 0) { bench = (bench + inp.nx + Listino.Banchi.Length) % Listino.Banchi.Length; sel = 0; armed = 0f; Blip(); Refresh(h); }
                if (inp.ny != 0) Choose(h, Mathf.Clamp(sel - inp.ny, 0, things.Count - 1));
                if (inp.pointerIn)
                {
                    var m = inp.Local;
                    if (inp.click)
                        for (int i = 0; i < signs.Count; i++)
                            if (signs[i].rect.Contains(m) && i != bench) { bench = i; sel = 0; armed = 0f; Blip(); Refresh(h); return; }
                    if (orderRect.Contains(m))
                    {
                        if (inp.moved || inp.click) Choose(h, 0);
                        if (inp.click && deliver.Over(m)) { Activate(h); return; }
                    }
                    for (int k = 0; k < rows.Count && k + 1 < things.Count; k++)
                    {
                        if (!rows[k].rect.Contains(m)) continue;
                        if (inp.moved || inp.click) Choose(h, k + 1);
                        if (inp.click && rows[k].act.Over(m)) { Activate(h); return; }
                    }
                }
                if (inp.confirm) Activate(h);
                else if (stale > 0.5f) Refresh(h);           // il magazzino puo' cambiare mentre si guarda (un bottino che arriva)
            }

            void Choose(HUD h, int to)
            {
                if (to == sel) return;
                sel = to; armed = 0f;
                Blip();
                Refresh(h);
            }

            static void Blip() => Sfx.UI(SoundBank.MagiaScelta, 0.18f, 1.45f);

            public override bool Primary(HUD h) => Activate(h);

            bool Activate(HUD h)
            {
                if (sel < 0 || sel >= things.Count) return false;
                var t = things[sel];
                if (!t.can) { Sfx.UI(SoundBank.BookNo, 0.55f); h.FabSay(t.why, true); Refresh(h); return false; }
                var banco = Listino.Banchi[bench];
                if (t.genere == Genere.Avanzo)
                {
                    if (armed <= 0f)
                    {
                        armed = 3f;
                        Sfx.UI(SoundBank.MagiaScelta, 0.35f, 0.9f);
                        h.FabSay("Vendere tutto l'avanzo? Premi ancora per confermare.", false);
                        Refresh(h);
                        return true;
                    }
                    armed = 0f;
                    int got = Fabbrica.VendiAvanzo(banco, out var sold);
                    Done(h, "Venduto " + Mucchio(sold) + ": " + Quanto(Risorse.Oboli, got) + ".");
                    return true;
                }
                if (t.genere == Genere.Offertorio)
                {
                    var gm = GameManager.I;
                    if (gm == null || Fabbrica.ElemosinaMancano(gm.score) > 0) return false;
                    gm.AddPoints(-Listino.Elemosina);
                    int oboli = Fabbrica.Elemosina(Listino.Elemosina);
                    Done(h, "Offerti " + HubNum(Listino.Elemosina) + " punti: " + Quanto(Risorse.Oboli, oboli) + ".");
                    return true;
                }
                var offer = Fabbrica.Mercato.Get(t.id);
                var check = Fabbrica.Compra(t.id);
                if (check != Market.Check.Ok)
                {
                    Sfx.UI(SoundBank.BookNo, 0.55f);
                    h.FabSay(check == Market.Check.SoldOut ? "Esaurito: il banco si rifornisce al prossimo giro." : "Mancano " + Mucchio(Fabbrica.Banca.Missing(offer.Price)) + ".", true);
                    Refresh(h);
                    return false;
                }
                string said = t.genere == Genere.Commissione ? "Consegnato. Incassi " + Mucchio(offer.Goods) + "."
                    : offer.Goods[Risorse.Oboli] > 0 ? "Venduto: " + Mucchio(offer.Price) + "." : "Comprato: " + Mucchio(offer.Goods) + ".";
                Done(h, said);
                return true;
            }

            /// <summary>Dopo un affare andato: il suono, quello che e' successo (nel deserto i rifornimenti passano subito addosso) e il contatore in alto.</summary>
            void Done(HUD h, string said)
            {
                Sfx.UI(SoundBank.PickCoins, 0.55f, 1.05f);
                if (DesertMode.Active)
                {
                    string worn = FloorDirector.I != null ? FloorDirector.I.TakeSupplies() : "";
                    if (worn != "") said += " " + worn;
                }
                else h.SetScore(Fabbrica.Banca.Get(Risorse.Oboli));          // in cattedrale il contatore in alto sono gli oboli
                h.FabSay(said, false);
                Refresh(h);
            }
        }
    }
}
