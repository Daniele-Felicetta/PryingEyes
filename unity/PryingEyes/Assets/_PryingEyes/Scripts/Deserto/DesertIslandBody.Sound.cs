using System.Collections.Generic;
using UnityEngine;

namespace PryingEyes.Deserto
{
    /// <summary>What the island sounds like (the sounds themselves are made by code, <c>SoundIsola.cs</c>). While it goes the rock rumbles and now and then groans, the ropes of the men creak
    /// at their cleats, the men call the pull and tramp the sand beside whoever walks near them; it groans once as it sets off and once as it settles. The motors of the lift and of the
    /// slide are loops too: every loop of the island is made with <see cref="IslandLoop"/>, so that <see cref="Resume"/> starts them all again after a dungeon (putting an object aside
    /// stops its sounds).</summary>
    public sealed partial class DesertIslandBody
    {
        readonly List<AudioSource> loops = new List<AudioSource>();
        Transform heart;                    // where the voice of the rock comes from
        AudioSource rumble;
        float marchBlend, groanT, creakT, callT, stepBudget;
        bool marching;

        /// <summary>The middle of the rock, under the church (island frame).</summary>
        static Vector3 Heart => new Vector3(DesertIsland.PlateauCentreX, -9f, DesertIsland.PlateauCentreZ);

        /// <summary>For the tests: how strong the rumble is (0 to 1) and whether its loop plays.</summary>
        public float RumbleBlend => marchBlend;
        public bool RumblePlaying => rumble != null && rumble.isPlaying;
        /// <summary>For the tests: how many groans of the rock, creaks of the ropes, calls of the men and steps of the men have been sounded.</summary>
        public int Groans { get; private set; }
        public int Creaks { get; private set; }
        public int Calls { get; private set; }
        public int ManSteps { get; private set; }
        /// <summary>For the tests: every loop of the island that has been made is playing.</summary>
        public bool LoopsPlaying { get { foreach (var s in loops) if (s != null && !s.isPlaying) return false; return true; } }
        public int LoopCount { get { int n = 0; foreach (var s in loops) if (s != null) n++; return n; } }

        /// <summary>A loop on an object of the island (or of the slide), kept so that it can be started again after a dungeon.</summary>
        AudioSource IslandLoop(GameObject owner, AudioClip clip, float vol, float minDist, float maxDist, float pitch = 1f)
        {
            loops.RemoveAll(s => s == null);
            var loop = Sfx.Loop(owner, clip, vol, minDist, maxDist, pitch);
            if (loop != null) loops.Add(loop);
            return loop;
        }

        void RestartLoops() { foreach (var s in loops) if (s != null) s.Play(); }

        void TickSound(float dt)
        {
            if (dt <= 0f) return;
            bool going = speed > 0.02f;
            if (going != marching)
            {
                marching = going;
                Groan(going ? 1f : 0.75f, going ? 1f : 0.82f);          // the lurch as the ropes take the weight, and the last complaint as it settles
                groanT = Random.Range(9f, 18f);
                creakT = Random.Range(0.3f, 0.9f);
                callT = Random.Range(0.4f, 1.2f);
            }
            // the rumble: faint with one man, full with twelve; it comes and goes over a few seconds
            float target = going ? 0.35f + 0.65f * Mathf.Clamp01(speed / DesertIsland.TargetSpeed(DesertIsland.MaxMen)) : 0f;
            marchBlend = Mathf.MoveTowards(marchBlend, target, dt * 0.35f);
            if (marchBlend > 0f && rumble == null)
            {
                if (heart == null)
                {
                    heart = new GameObject("Voce della roccia").transform;
                    heart.SetParent(transform, false);
                    heart.localPosition = Heart;
                }
                rumble = IslandLoop(heart.gameObject, SoundBank.IslandRumble, 0f, 60f, 700f);
            }
            if (rumble != null)
            {
                rumble.volume = 0.75f * marchBlend * GameSettings.Ambience;
                rumble.pitch = 0.85f + 0.2f * marchBlend;
            }
            stepBudget = Mathf.Min(3f, stepBudget + 8f * dt);          // so many steps a second at the most, however many men are near
            if (!going) return;
            if ((groanT -= dt) <= 0f) { groanT = Random.Range(11f, 24f); Groan(Random.Range(0.45f, 0.75f), Random.Range(0.85f, 1.12f)); }
            if ((creakT -= dt) <= 0f) { creakT = Random.Range(0.7f, 2.2f); CreakARope(); }
            if ((callT -= dt) <= 0f) { callT = Random.Range(2.8f, 4.4f); CallThePull(); }
        }

        void Groan(float vol, float pitch)
        {
            Sfx.At(SoundBank.RockGroan, WorldOf(Heart), vol * GameSettings.Ambience, pitch, 55f, 700f);
            Groans++;
        }

        /// <summary>One of the ropes complains at its cleat: of three taken at random, the one nearest to a player.</summary>
        void CreakARope()
        {
            if (haulers.Count == 0) return;
            Vector3 at = default;
            float near = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                Vector3 cleat = WorldOf(CleatTie(haulers[Random.Range(0, haulers.Count)].k));
                float d = NearestPlayerDistance(cleat);
                if (d < near) { near = d; at = cleat; }
            }
            if (near > 90f) return;
            Sfx.At(SoundBank.RopeStrain, at, Random.Range(0.45f, 0.8f), Random.Range(0.85f, 1.15f), 4f, 100f);
            Creaks++;
        }

        /// <summary>The man nearest to a player calls the pull, and with four men or more others answer with him: faint from the island, high over them, loud beside them.</summary>
        void CallThePull()
        {
            Vector3 mouth = default;
            float near = float.MaxValue;
            foreach (var h in haulers)
            {
                Vector3 m = h.pos + Vector3.up * 1.55f;
                float d = NearestPlayerDistance(m);
                if (d < near) { near = d; mouth = m; }
            }
            if (near > 450f) return;
            Sfx.At(SoundBank.HaulCall(haulers.Count >= 4), mouth, 0.9f, Random.Range(0.93f, 1.07f), 26f, 480f);
            Calls++;
        }

        /// <summary>A heavy step of a man who hauls (or the splash of it, in a lake), heard by one who walks near him.</summary>
        void ManStep(Vector3 feet, float near)
        {
            if (near > 32f || stepBudget < 1f) return;
            stepBudget -= 1f;
            bool wet = DesertWorld.LakeAt(feet.x, feet.z, out _, out _);
            Sfx.At(wet ? SoundBank.Splash : SoundBank.Step(3), feet, Random.Range(0.55f, 0.75f), Random.Range(0.72f, 0.86f), 2.5f, 36f);
            ManSteps++;
        }
    }
}
