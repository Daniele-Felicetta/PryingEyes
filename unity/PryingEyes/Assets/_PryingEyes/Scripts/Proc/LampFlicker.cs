using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>Lampada stanca: ronzio di luce con qualche calo improvviso (applique, lampadari). Si ferma se la luce e' spenta dal pool.</summary>
    public class LampFlicker : MonoBehaviour
    {
        /// <summary>Quanti cali improvvisi al secondo (a luce accesa), qualunque sia la frequenza dei fotogrammi. Era una probabilita' per fotogramma (0,003): 0,18 al secondo a 60 fotogrammi, ma
        /// 0,43 a 144 e 0,6 a 200, cioe' i lampadari di una sala si spegnevano e riaccendevano due o tre volte piu' spesso a chi gioca con una scheda veloce (e con loro le ombre che portano).</summary>
        public const float DropsPerSecond = 0.18f;

        /// <summary>La probabilita' che un calo cominci in un fotogramma lungo 'dt' secondi: proporzionale alla durata del fotogramma, cosi' i cali al secondo sono gli stessi a qualunque frequenza.</summary>
        public static float DropChance(float dt) => DropsPerSecond * dt;

        PoolLight pl;
        float baseI, phase, off;

        public void Init(PoolLight p)
        {
            pl = p;
            baseI = p.l.intensity;
            phase = Random.value * 100f;
        }

        void Update()
        {
            if (pl == null || pl.l == null || !pl.l.enabled) return;
            float dt = Time.deltaTime;
            if (off > 0f) { off -= dt; pl.l.intensity = baseI * 0.08f; return; }
            float n = Mathf.PerlinNoise(Time.time * 11f + phase, phase);
            pl.l.intensity = baseI * (0.82f + 0.3f * n);
            if (Random.value < DropChance(dt)) off = Random.Range(0.05f, 0.35f);
        }
    }
}
