using UnityEngine;

namespace PryingEyes
{
    /// <summary>The sounds of the people who shoot back (2026-12-02): a bullet going by close (a thin tearing hiss that drops in pitch) and the faint ring of a sniper's
    /// glass taking the player. Made here, like all the others.</summary>
    public static partial class SoundGen
    {
        public static float[] Whizz(int seed)
        {
            var r = new System.Random(seed);
            var s = Buf(0.3f);
            var band = Biquad.BandPass(5500f, 3.2f);
            float from = U(r, 5200f, 6800f), to = U(r, 1300f, 2000f), peak = U(r, 0.07f, 0.1f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                if ((i & 31) == 0) band.SetBandPass(Mathf.Lerp(from, to, Mathf.Clamp01((t - peak + 0.08f) / 0.18f)), 3.2f, Rate);
                float k = (t - peak) / 0.045f;
                s[i] = band.Run(N(r)) * Mathf.Exp(-k * k) * 2.4f;
            }
            Burst(s, peak - 0.008f, U(r, 7000f, 9000f), 1.5f, 0.004f, 0.35f, r);
            Normalize(s, 0.85f);
            return s;
        }

        public static float[] ScopeTone()
        {
            var s = Buf(0.6f);
            Chime(s, 0f, 2350f, 0.16f, new[] { 1f, 1.5f, 2.01f }, new[] { 1f, 0.4f, 0.22f }, 0.5f);
            Chime(s, 0.09f, 3140f, 0.14f, new[] { 1f, 2f }, new[] { 1f, 0.28f }, 0.4f);
            Normalize(s, 0.6f);
            return s;
        }
    }

    public static partial class SoundBank
    {
        static AudioClip[] whizzes;
        static AudioClip scopeTone;

        public static AudioClip Whizz => Pick(ref whizzes, 3, "sibilo", i => SoundGen.Whizz(910 + i));
        public static AudioClip ScopeTone => One(ref scopeTone, "mirino", SoundGen.ScopeTone);

        public static void WarmGunmen() { _ = Whizz; _ = ScopeTone; }
    }
}
