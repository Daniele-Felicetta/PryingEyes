using PryingEyes.Cattedrale;
using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>Il cancello di un dungeon: un arco di pietra con la saracinesca abbassata, appoggiato al muro della sala piu' grande dell'edificio (SiteRt.PlaceGate). Si usa con il tasto
    /// di sempre, due volte (la prima avverte che dentro non si esce finche' il boss non e' caduto, la seconda entra): FloorDirector.EnterDungeon mette da parte il deserto e porta ai
    /// piani del ramo. Da soli: in cooperativa e a schermo condiviso dice di no. Un dungeon vinto ha il cancello aperto e vuoto, senza saracinesca e senza luce.</summary>
    public sealed class DungeonGate : MonoBehaviour, IInteract
    {
        [System.NonSerialized] public Site site;
        /// <summary>Dove si riappare a dungeon vinto (davanti al cancello, a sala libera) e dove si guarda uscendo (radianti).</summary>
        public Vector3 outPos;
        public float outYaw;
        Vector3 point;
        float armedAt = -100f;
        const float ArmedFor = 6f;

        /// <summary>Larghezza dell'apertura e ingombro davanti al muro che la sala deve avere libero (m): lo usa chi sceglie il posto.</summary>
        public const float OpeningW = 3.6f, ClearW = 5.4f, ClearDepth = 3.2f;

        bool Armed => Time.unscaledTime - armedAt < ArmedFor;

        public Vector3 Point => point;
        public float Radius => 3.4f;
        /// <summary>I cancelli che ci sono adesso (quelli degli edifici costruiti): la prima riga dell'obiettivo dice quanto manca a quello del dungeon in cui si e'.</summary>
        public static readonly System.Collections.Generic.List<DungeonGate> All = new System.Collections.Generic.List<DungeonGate>();
        void OnEnable() { Interact.Add(this); if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { Interact.Remove(this); All.Remove(this); }

        public string Prompt
        {
            get
            {
                var fd = FloorDirector.I;
                if (fd == null || site == null) return null;
                if (DesertMode.IsWon(site)) return "IL DUNGEON È STATO CONQUISTATO — il cancello è aperto e vuoto";
                if (!fd.CanEnterDungeon(out string why)) return "IL CANCELLO DEL DUNGEON — " + why;
                var def = Rami.Tutti[DesertMode.DungeonBranch(site)];
                return Armed ? $"PREMI ANCORA PER ENTRARE — non si esce finché {def.bossTitolo} non è caduto"
                             : $"IL CANCELLO DEL DUNGEON — {def.nome}: tre livelli, poi {def.bossTitolo}";
            }
        }

        public void Use()
        {
            var fd = FloorDirector.I;
            var hud = GameManager.I != null ? GameManager.I.hud : null;
            if (fd == null || site == null) return;
            if (DesertMode.IsWon(site)) { hud?.Toast("Questo dungeon è già stato conquistato."); return; }
            if (!fd.CanEnterDungeon(out string why)) { hud?.Toast(why); Sfx.UI(SoundBank.BookNo, 0.6f); return; }
            if (!Armed)
            {
                armedAt = Time.unscaledTime;
                hud?.Toast("Una volta dentro non si esce finché il boss non è caduto. Premi ancora per entrare.");
                Sfx.UI(SoundBank.StoneGrind, 0.4f, 1.15f);
                return;
            }
            armedAt = -100f;
            fd.EnterDungeon(site, outPos, outYaw);
        }

        /// <summary>Costruisce il cancello appoggiato a un muro: 'pos' e' il punto sulla faccia del muro (a quota del pavimento) e 'inward' dove guarda la sala. 'wallH' e' l'altezza dei muri della
        /// sala (il cancello non la supera). Lo mette sotto 'parent' (il luogo: sparisce con lui).</summary>
        public static DungeonGate Build(Transform parent, Site site, Vector3 pos, Vector3 inward, float wallH)
        {
            ShrineKit.Mats();
            bool won = DesertMode.IsWon(site);
            float h = Mathf.Clamp(wallH - 0.2f, 2.8f, 4.2f), w = OpeningW;
            var go = new GameObject("CancelloDungeon");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(inward);
            var t = go.transform;
            // i due piedritti, l'architrave e lo zoccolo
            float side = w * 0.5f + 0.35f;
            ShrineKit.Prim(t, PrimitiveType.Cube, "PiedrittoSinistro", ShrineKit.Stone, new Vector3(-side, h * 0.5f, 0.45f), new Vector3(0.7f, h, 0.85f), default, true);
            ShrineKit.Prim(t, PrimitiveType.Cube, "PiedrittoDestro", ShrineKit.Stone, new Vector3(side, h * 0.5f, 0.45f), new Vector3(0.7f, h, 0.85f), default, true);
            ShrineKit.Prim(t, PrimitiveType.Cube, "Architrave", ShrineKit.Stone, new Vector3(0f, h - 0.3f, 0.47f), new Vector3(w + 1.5f, 0.6f, 0.9f), default, true);
            ShrineKit.Prim(t, PrimitiveType.Cube, "Zoccolo", ShrineKit.StoneDark, new Vector3(0f, 0.07f, 0.62f), new Vector3(w + 1.7f, 0.14f, 1.2f), default, true);
            // il fondo nero (un vano) e la saracinesca: sbarre di ferro e due traverse
            float open = h - 0.6f;
            if (!won)
            {
                ShrineKit.Prim(t, PrimitiveType.Cube, "Fondo", ShrineKit.Dark, new Vector3(0f, open * 0.5f + 0.14f, 0.07f), new Vector3(w, open, 0.04f));
                for (int i = 0; i < 9; i++)
                {
                    float x = -w * 0.5f + (i + 0.5f) * w / 9f;
                    ShrineKit.Prim(t, PrimitiveType.Cylinder, "Sbarra" + i, ShrineKit.Iron, new Vector3(x, open * 0.5f + 0.14f, 0.45f), new Vector3(0.075f, open * 0.5f, 0.075f));
                }
                ShrineKit.Prim(t, PrimitiveType.Cube, "TraversaAlta", ShrineKit.Iron, new Vector3(0f, open * 0.72f, 0.45f), new Vector3(w, 0.09f, 0.11f));
                ShrineKit.Prim(t, PrimitiveType.Cube, "TraversaBassa", ShrineKit.Iron, new Vector3(0f, open * 0.28f, 0.45f), new Vector3(w, 0.09f, 0.11f));
                // il segno sull'architrave brilla, e dentro c'e' una luce rossa che respira
                ShrineKit.Prim(t, PrimitiveType.Cube, "Segno", ShrineKit.Emit(new Color(0.95f, 0.22f, 0.12f), 1.1f), new Vector3(0f, h - 0.3f, 0.945f), new Vector3(w * 0.8f, 0.07f, 0.03f));
                ShrineKit.PointLight(t, "Luce", new Vector3(0f, h * 0.55f, 1.0f), new Color(1f, 0.34f, 0.16f), 2.0f, 9f, 0.28f, 2.1f);
            }
            var gate = go.AddComponent<DungeonGate>();
            gate.site = site;
            gate.point = go.transform.TransformPoint(new Vector3(0f, h * 0.45f, 0.95f));
            gate.outPos = go.transform.TransformPoint(new Vector3(0f, 0.06f, 2.4f));
            gate.outYaw = Mathf.Atan2(inward.x, inward.z);
            return gate;
        }
    }
}
