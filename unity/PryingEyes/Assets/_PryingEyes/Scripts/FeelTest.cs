#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using UnityEngine;
using PryingEyes.Proc;
using PryingEyes.Testing;

namespace PryingEyes
{
    /// <summary>-autotest -nofire -noenemies -feeltest [-feelshots]: rifiniture di grafica e di comandi sul piano vero. Le sonde dei riflessi
    /// sono fotografate (una per stanza); il tabellone si apre e mostra i numeri; l'ispezione dell'arma parte, gira l'arma e torna;
    /// sparare la interrompe; il corpo di un monaco ucciso sprofonda e sparisce. Foto (tabellone, ispezione) con -feelshots.</summary>
    public sealed class FeelTest : PlayerTest
    {
        protected override string Suite { get { return "feeltest"; } }
        protected override string PhotoFlag { get { return "-feelshots"; } }
        protected override string OutFolder { get { return "rifiniture"; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { InstallWhen<FeelTest>("-feeltest"); }

        protected override void Finish()
        {
            HUD.forceScoreboard = false;
        }

        protected override IEnumerator Run()
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while ((FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning) && Time.realtimeSinceStartup < deadline) yield return null;
            var gm = GameManager.I; var player = gm.player; var hud = gm.hud;
            PlayerController.holdLook = true; PlayerController.botDir = Vector3.zero;
            deadline = Time.realtimeSinceStartup + 20;
            int rooms = FloorDirector.I.cur.plan.rooms.Count;
            while (RoomProbes.Baked < rooms / 2 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSeconds(0.5f);
            int probes = FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length;
            Check($"le sonde dei riflessi sono fotografate ({RoomProbes.Baked} su {rooms} stanze, {probes} sonde)", RoomProbes.Baked >= rooms / 2 && probes >= RoomProbes.Baked);
            Check("finite le foto il pool delle luci torna alla camera", LightPool.HoldPoint == null);

            // tabellone
            gm.score = 1234; gm.kills = 7; GameManager.headshots = 3;
            HUD.forceScoreboard = true;
            yield return new WaitForSeconds(0.4f);
            Check("il tabellone si apre", hud.ScoreboardOpen);
            var right = hud.transform.Find("TabelloneDestra")?.GetComponent<UnityEngine.UI.Text>();
            Check("il tabellone mostra punti e uccisioni", right != null && right.text.Contains("1.234") && right.text.Contains("3 (42%)"));
            Photo("tabellone");
            HUD.forceScoreboard = false;
            yield return new WaitForSeconds(0.4f);
            Check("lasciato Tab il tabellone si chiude", !hud.ScoreboardOpen);

            // ispezione dell'arma
            var w = player.weapon;
            w.Inspect();
            yield return new WaitForSeconds(1.1f);
            Check("l'ispezione e' in corso", w.Inspecting);
            Photo("ispezione");
            yield return new WaitForSeconds(1.8f);
            Check("l'ispezione finisce da sola", !w.Inspecting);

            // il corpo sprofonda
            Check("c'e' spazio per la prova del corpo", MeleeTest.FindArena(out Vector3 arena, out Vector3 forward));
            Enemy.debugFreeze = true;
            var monk = Enemy.Spawn(Enemy.EnemyType.Monaco, arena + forward * 4f);
            yield return null;
            Vector3 p0 = monk.transform.position;
            monk.Damage(monk.hp + 5f, monk.AimPoint, false, false);
            yield return new WaitForSeconds(4.3f);
            bool sunk = monk == null || monk.transform.position.y < p0.y - 0.3f;
            Check("il corpo sprofonda nel pavimento", sunk);
            yield return new WaitForSeconds(1.2f);
            Check("e poi sparisce", monk == null);
            Enemy.debugFreeze = false;

            // the sway of the weapon rides the steps: walking, the weapon's own vertical offset on the view follows the phase that bobs the camera and times the footsteps (once for every
            // step), and not a pace of its own as it did when it ran on the clock: the offset is fitted with the step's cosine and sine, and the fit has to explain most of it
            if (GameSettings.Motion < 0.3f) yield break;
            player.Teleport(arena - forward * 3f + Vector3.up * 0.05f);
            player.invulnerable = true;
            yield return new WaitForSeconds(0.3f);
            PlayerController.holdLook = false;
            PlayerController.botDir = forward * 0.8f;
            yield return new WaitForSeconds(0.5f);
            var phis = new System.Collections.Generic.List<float>();
            var ys = new System.Collections.Generic.List<float>();
            float speedSum = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                yield return null;
                phis.Add(player.bobPhase);
                ys.Add(player.weapon.DebugViewOffset.y);
                speedSum += player.SpeedH;
            }
            PlayerController.botDir = Vector3.zero; PlayerController.holdLook = true;
            SwayFit(phis, ys, out float cos2, out float sin2, out float r2);
            float walked = speedSum / Mathf.Max(1, ys.Count);
            Check($"camminando ({walked:F1} m/s) l'arma oscilla al passo del giocatore: R2 {r2:F2}, {cos2 * 1000f:F1} mm sul coseno e {sin2 * 1000f:F1} sul seno della fase del passo",
                walked > 1.5f && r2 > 0.45f && cos2 < -0.0008f && Mathf.Abs(sin2) < Mathf.Abs(cos2));
        }

        /// <summary>Least squares of the offsets on 1, cos(2 phase) and sin(2 phase) (two sways for every cycle of the phase, one for every step): the weights of the cosine and of the
        /// sine, and the share of the variance the three explain.</summary>
        static void SwayFit(System.Collections.Generic.List<float> phis, System.Collections.Generic.List<float> ys, out float cosW, out float sinW, out float r2)
        {
            int n = ys.Count;
            cosW = sinW = r2 = 0f;
            if (n < 8) return;
            double[,] m = new double[3, 4];
            for (int i = 0; i < n; i++)
            {
                double[] row = { 1.0, Mathf.Cos(2f * phis[i]), Mathf.Sin(2f * phis[i]) };
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < 3; c++) m[r, c] += row[r] * row[c];
                    m[r, 3] += row[r] * ys[i];
                }
            }
            for (int col = 0; col < 3; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < 3; r++) if (System.Math.Abs(m[r, col]) > System.Math.Abs(m[pivot, col])) pivot = r;
                if (System.Math.Abs(m[pivot, col]) < 1e-12) return;
                for (int c = 0; c < 4; c++) { double tmp = m[col, c]; m[col, c] = m[pivot, c]; m[pivot, c] = tmp; }
                for (int r = 0; r < 3; r++)
                {
                    if (r == col) continue;
                    double f = m[r, col] / m[col, col];
                    for (int c = col; c < 4; c++) m[r, c] -= f * m[col, c];
                }
            }
            double a = m[0, 3] / m[0, 0], b = m[1, 3] / m[1, 1], s = m[2, 3] / m[2, 2];
            double mean = 0.0, sst = 0.0, sse = 0.0;
            for (int i = 0; i < n; i++) mean += ys[i];
            mean /= n;
            for (int i = 0; i < n; i++)
            {
                double fit = a + b * Mathf.Cos(2f * phis[i]) + s * Mathf.Sin(2f * phis[i]);
                sst += (ys[i] - mean) * (ys[i] - mean);
                sse += (ys[i] - fit) * (ys[i] - fit);
            }
            cosW = (float)b; sinW = (float)s;
            r2 = sst > 1e-12 ? (float)(1.0 - sse / sst) : 0f;
        }
    }
}
#endif
