using System;
using UnityEngine;

namespace PryingEyes
{
    /// <summary>The sounds of the flying island (<c>DesertIslandBody.Sound.cs</c> plays them), made by code like all the others: the deep rumble of the rock on the move and the groans it gives,
    /// the ropes of the men creaking under their load, the calls of the men as they haul, and the winch of the harness on the climbing rope. The two loops (the rumble and the winch) close on
    /// themselves.</summary>
    public static partial class SoundGen
    {
        /// <summary>The rock on the move: a deep rumble that swells and sinks, a grinding middle that pulses as stone drags on stone (that is what small speakers hear), and a few grains that
        /// give way. Loop of 9 s.</summary>
        public static float[] IslandRumble()
        {
            var r = new System.Random(61);
            var s = Buf(10f);
            var low = Biquad.LowPass(95f, 0.9f);
            var low2 = Biquad.LowPass(130f, 0.7f);
            var cut = Biquad.HighPass(34f, 0.7f);
            var cut2 = Biquad.HighPass(30f, 0.7f);
            var body = Biquad.BandPass(125f, 2f);
            var grind = new Biquad();
            float brown = 0f, p1 = U(r, 0f, 6f), p2 = U(r, 0f, 6f), p3 = U(r, 0f, 6f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                brown = brown * 0.995f + N(r) * 0.1f;
                float swell = 0.72f + 0.18f * Mathf.Sin(TwoPi * t / 3.7f + p1) + 0.1f * Mathf.Sin(TwoPi * t / 1.45f + p2);
                if ((i & 63) == 0) grind.SetBandPass(260f + 90f * Mathf.Sin(TwoPi * t / 4.9f + p3), 2.2f, Rate);
                float drag = 0.5f + 0.5f * Mathf.Sin(TwoPi * 7.3f * t + 2.5f * Mathf.Sin(TwoPi * t / 2.3f));
                float deep = cut2.Run(cut.Run(low2.Run(low.Run(brown))));
                s[i] = (deep * 3f + body.Run(N(r)) * (0.7f + 0.3f * drag) * 7f + grind.Run(N(r)) * drag * drag * 11f + Mathf.Sin(TwoPi * 41f * t) * 0.08f) * swell;
            }
            for (int k = 0; k < 16; k++) Burst(s, U(r, 0.05f, 9.5f), U(r, 650f, 1600f), 3f, U(r, 0.005f, 0.018f), U(r, 1.5f, 4f), r);
            s = LoopSeamless(s, Rate);
            Normalize(s, 0.65f);
            return s;
        }

        /// <summary>The rock complaining: a slow stick and slip (from some thirty catches a second to some fifteen) into three deep resonances, over a breath of rumble, muffled (it comes out of
        /// the stone). 2.4-3.4 s.</summary>
        public static float[] RockGroan(int seed)
        {
            var r = new System.Random(seed);
            float dur = U(r, 2.4f, 3.4f);
            var s = Buf(dur);
            var res = Biquad.BandPass(U(r, 85f, 115f), 7f);
            var res2 = Biquad.BandPass(U(r, 190f, 260f), 8f);
            var res3 = Biquad.BandPass(U(r, 460f, 620f), 7f);
            var air = Biquad.LowPass(150f, 0.8f);
            var stone = Biquad.LowPass(850f, 0.7f);
            var stone2 = Biquad.LowPass(1400f, 0.6f);
            float p0 = 1f / U(r, 26f, 36f), p1 = 1f / U(r, 13f, 18f), next = 0.05f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, u = t / dur, x = 0f;
                if (t >= next)
                {
                    x = U(r, 0.6f, 1.4f);
                    next = t + Mathf.Lerp(p0, p1, u) * U(r, 0.85f, 1.15f);
                }
                float env = Mathf.SmoothStep(0f, 1f, t / 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.6f) / 0.4f));
                s[i] = stone2.Run(stone.Run(res.Run(x) * 3f + res2.Run(x) * 2.2f + res3.Run(x) * 1.2f + air.Run(N(r)) * 0.03f)) * env;
            }
            Normalize(s, 0.85f);
            return s;
        }

        /// <summary>A rope taking a heavy load: the fibres catch and slip (25-70 catches a second, faster or slower as the pull goes) into two woody resonances, each catch with a dry
        /// rasp. 0.5-1.1 s.</summary>
        public static float[] RopeStrain(int seed)
        {
            var r = new System.Random(seed);
            float dur = U(r, 0.5f, 1.1f);
            var s = Buf(dur);
            var res = Biquad.BandPass(U(r, 260f, 400f), 13f);
            var res2 = Biquad.BandPass(U(r, 700f, 980f), 11f);
            var rasp = Biquad.BandPass(U(r, 1500f, 2200f), 1.4f);
            var dull = Biquad.LowPass(3200f, 0.7f);
            float p0 = 1f / U(r, 52f, 70f), p1 = 1f / U(r, 25f, 34f), next = 0f, grit = 0f;
            bool tighten = r.NextDouble() < 0.5;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, u = t / dur, x = 0f;
                if (t >= next)
                {
                    x = U(r, 0.5f, 1.5f);
                    grit = x;
                    next = t + Mathf.Lerp(tighten ? p1 : p0, tighten ? p0 : p1, u) * U(r, 0.8f, 1.2f);
                }
                grit *= 0.991f;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
                s[i] = dull.Run(res.Run(x) * 1.3f + res2.Run(x) * 0.5f + rasp.Run(N(r)) * grit * 0.009f) * env * env;
            }
            Normalize(s, 0.8f);
            return s;
        }

        /// <summary>The men hauling: a call in two beats, "hooo ... HUP", in one voice or in a few that are not quite together. About a second.</summary>
        public static float[] HaulCall(int seed, int voices)
        {
            var r = new System.Random(seed);
            var s = Buf(1.15f);
            float pitch = U(r, 0.9f, 1.12f), hold = U(r, 0.34f, 0.42f);
            for (int v = 0; v < voices; v++)
            {
                float late = v == 0 ? 0f : U(r, 0.015f, 0.075f), own = pitch * (v == 0 ? 1f : U(r, 0.88f, 1.12f)), loud = v == 0 ? 1f : U(r, 0.5f, 0.75f);
                Shout(s, 0.02f + late, hold, 108f * own, 126f * own, 460f, 820f, 0.7f * loud, r);                                          // "hooo", rising
                Shout(s, 0.14f + hold + late + U(r, 0f, 0.03f), U(r, 0.2f, 0.28f), 168f * own, 118f * own, 690f, 1180f, loud, r);           // "HUP", falling
            }
            Normalize(s, 0.85f);
            return s;
        }

        /// <summary>One rough voice of 'len' seconds from 'at', gliding from f0 to f1 (Hz): a saw with a little jitter, softened, through three formants, with a puff of breath before it (the
        /// "h").</summary>
        static void Shout(float[] s, float at, float len, float f0, float f1, float formant1, float formant2, float gain, System.Random r)
        {
            var a = Biquad.BandPass(formant1, 5f);
            var b = Biquad.BandPass(formant2, 7f);
            var c = Biquad.BandPass(2500f, 8f);
            var soft = Biquad.LowPass(1100f, 0.6f);
            var breath = Biquad.BandPass(formant2 * 1.2f, 1.2f);
            int i0 = (int)(at * Rate), n = (int)(len * Rate);
            double ph = U(r, 0f, 1f);
            float jitter = 0f;
            for (int i = 0; i < n && i0 + i < s.Length; i++)
            {
                float t = (float)i / Rate, u = (float)i / n;
                jitter = jitter * 0.997f + N(r) * 0.0016f;
                ph += Mathf.Lerp(f0, f1, u) * (1f + jitter) / Rate;
                ph -= Math.Floor(ph);
                float src = soft.Run(2f * (float)ph - 1f) + N(r) * 0.06f;
                float env = Mathf.SmoothStep(0f, 1f, (t - 0.03f) / 0.045f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.68f) / 0.32f));
                float d = (t - 0.025f) / 0.018f, huff = breath.Run(N(r)) * Mathf.Exp(-d * d) * 0.35f;
                s[i0 + i] += ((a.Run(src) * 1.4f + b.Run(src) * 1.2f + c.Run(src) * 0.45f) * env + huff) * gain;
            }
        }

        /// <summary>The winch of the harness running along the rope: the whine of its motor with the beat of the gears, the rope hissing through the clamp and the ticks of the pawl. Loop of 3 s;
        /// the speed on the rope gives its pitch and its loudness.</summary>
        public static float[] RopeWinch()
        {
            var r = new System.Random(63);
            var s = Buf(3.5f);
            var motor = Biquad.LowPass(1400f, 0.9f);
            var drum = Biquad.BandPass(430f, 3f);
            var hiss = Biquad.BandPass(2500f, 1.1f);
            double ph = 0, ph2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                float wob = 1f + 0.012f * Mathf.Sin(TwoPi * 6f * t);
                ph += 172.0 * wob / Rate; ph -= Math.Floor(ph);
                ph2 += 345.0 * wob / Rate; ph2 -= Math.Floor(ph2);
                float whine = motor.Run((float)(2.0 * ph - 1.0) * 0.5f + (ph2 < 0.5 ? 0.16f : -0.16f));
                s[i] = whine * (0.72f + 0.28f * Mathf.Sin(TwoPi * 31f * t)) * 0.5f + drum.Run(N(r)) * 0.8f
                       + hiss.Run(N(r)) * 0.35f * (0.8f + 0.2f * Mathf.Sin(TwoPi * 2f * t));
            }
            for (int k = 0; k < 35; k++) Burst(s, 0.05f + k * 0.1f, U(r, 3000f, 3600f), 4f, 0.002f, 0.9f, r);
            s = LoopSeamless(s, Rate / 2);
            Normalize(s, 0.55f);
            return s;
        }
    }

    public static partial class SoundBank
    {
        static AudioClip islandRumble, ropeWinch;
        static AudioClip[] rockGroans, ropeStrains, haulCalls, haulVoices;

        public static AudioClip IslandRumble => One(ref islandRumble, "isola_rombo", SoundGen.IslandRumble);
        public static AudioClip RopeWinch => One(ref ropeWinch, "isola_verricello", SoundGen.RopeWinch);
        public static AudioClip RockGroan => Pick(ref rockGroans, 3, "isola_roccia", i => SoundGen.RockGroan(810 + i));
        public static AudioClip RopeStrain => Pick(ref ropeStrains, 4, "isola_fune", i => SoundGen.RopeStrain(820 + i));
        /// <summary>The call of the men at the ropes: one voice for a small crew, a few together for a big one.</summary>
        public static AudioClip HaulCall(bool crew) => crew ? Pick(ref haulCalls, 3, "isola_richiamo", i => SoundGen.HaulCall(830 + i, 3))
                                                         : Pick(ref haulVoices, 2, "isola_voce", i => SoundGen.HaulCall(840 + i, 1));

        /// <summary>The island's sounds, computed ahead on the background threads from the moment the island is made (the rumble and the winch are long): nothing on it waits for them.</summary>
        public static void WarmIsland() => InPrefetch(() => { _ = IslandRumble; _ = RopeWinch; _ = RockGroan; _ = RopeStrain; _ = HaulCall(true); _ = HaulCall(false); });
    }
}
