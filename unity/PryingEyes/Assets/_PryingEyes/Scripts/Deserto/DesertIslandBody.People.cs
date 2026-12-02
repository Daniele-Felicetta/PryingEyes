using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>Who is about the island and who is told what: the players of this machine (the seats of a split screen, or the one player), how near they are, and the ways the island speaks
    /// to them (to whoever acts, to everybody, to one in particular).</summary>
    public sealed partial class DesertIslandBody
    {
        static readonly List<PlayerController> everyone = new List<PlayerController>(4);

        /// <summary>The bodies of the players of this machine (<see cref="Seats.Players"/>). One list, filled again at every call: read it at once and do not keep it
        /// (<see cref="MovePlatform"/>, which sifts it, has its own).</summary>
        static List<PlayerController> Everyone() { Seats.Players(everyone); return everyone; }

        /// <summary>Is a player alive within 'r' metres of a world point?</summary>
        static bool AnyoneNear(Vector3 at, float r)
        {
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) if (ps[i].alive && (ps[i].transform.position - at).sqrMagnitude <= r * r) return true;
            return false;
        }

        /// <summary>How far the nearest player is from a world point (m); a huge number if there is none.</summary>
        public static float NearestPlayerDistance(Vector3 p)
        {
            float best = float.MaxValue;
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) best = Mathf.Min(best, Vector3.Distance(ps[i].transform.position, p));
            return best;
        }

        /// <summary>How far the nearest eye (the camera of a player, one for each seat of a split screen) is from a world point (m); a huge number if there is none.</summary>
        public static float NearestEyeDistance(Vector3 p)
        {
            float best = float.MaxValue;
            var ps = Everyone();
            for (int i = 0; i < ps.Count; i++) best = Mathf.Min(best, Vector3.Distance(ps[i].cam != null ? ps[i].cam.position : ps[i].transform.position + Vector3.up * 1.6f, p));
            return best;
        }

        /// <summary>A line to whoever is acting now: a lever pulled, a bell rung (Interact runs in that player's seat).</summary>
        static void Say(string s) { var gm = GameManager.I; if (gm != null && gm.hud != null) gm.hud.Toast(s); }

        /// <summary>No: the dull note of a refusal, and why, to whoever is acting.</summary>
        internal static void Refuse(string why) { Sfx.UI(SoundBank.BookNo, 0.6f); Say(why); }

        /// <summary>News of the island's machines (it landed, it is back up, it cannot be done): it comes while nobody is acting, so every player reads it on their own screen. (In split screen
        /// it went to the first player alone.)</summary>
        static void News(string s) => Seats.ForHuds(h => h.Toast(s));

        /// <summary>A line for one player in particular, on their own screen.</summary>
        static void Tell(PlayerController p, string s)
        {
            var seat = Seats.OfPlayer(p);
            var hud = seat != null ? seat.hud : GameManager.I != null ? GameManager.I.hud : null;
            if (hud != null) hud.Toast(s);
        }
    }
}
