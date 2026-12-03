using System;
using UnityEngine;

namespace PryingEyes.Proc
{
    /// <summary>The cycle of the Tower: global waves that start by themselves, areas to open with points, faster enemies; no candles to light and no stealth
    /// (CoD Zombies style, the user's request of 2026-11-13). It is the only cycle of the procedural mode. The old candle cycle (candles to light, zone shutters,
    /// stealth) was switched on by a list of legacy flags that only its own tests used; T24 removed the flags (its code goes in the later slices of the task), and
    /// <c>ee23d802</c> is the last commit where that cycle can still be run. -nowaves keeps the waves still: the plan, the doors and the points stay the ones of the
    /// wave cycle (it serves to photograph and to measure without enemies).</summary>
    public static class SurvivalMode
    {
        static bool? noWaves;

        /// <summary>Where the procedural tower runs (a <c>FloorDirector</c> exists) the wave cycle is the game. The classic hall (<c>Hotel.unity</c>, editor only) and
        /// the city prototype have no director, so it is <c>false</c> there: three readers (<c>Enemy.cs</c>, <c>HUD.Stealth.cs</c>, <c>Stealth.cs</c>) run in those
        /// scenes too and rely on that.</summary>
        public static bool Enabled => GameManager.proc;

        /// <summary>Only for the tests: the wave cycle with no waves (no enemy is born by itself). It holds with -nowaves and -noenemies; with -cooptest the waves
        /// start still there too and the script frees them when it needs to (Hold(false)), so that they do not cover the steps that count points and enemies one by
        /// one.</summary>
        public static bool HoldWaves => noWaves ??= Has("-nowaves") || Has("-noenemies") || Has("-cooptest");

        /// <summary>Only for the tests: stops or frees the waves by hand.</summary>
        public static void Hold(bool on) => noWaves = on;

        static bool Has(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;

        // The pressure grows up to the tenth wave; it is still possible to outrun the horde by running.
        public static float SpeedMultiplier(int round, bool flying) =>
            flying ? 1.15f : Mathf.Lerp(1.6f, 2.2f, Mathf.Clamp01((round - 1) / 9f));

        /// <summary>The candles stay in the plan as furniture (light and flame) but they are not lit any more and do not count as an objective.</summary>
        public static void DecorationOnly(FloorInstance floor)
        {
            foreach (var candle in floor.candles)
            {
                candle.objective = false; candle.Setup(true); Interact.Remove(candle);
            }
            floor.candles.Clear();
        }
    }
}
