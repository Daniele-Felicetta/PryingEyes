using System;

namespace PryingEyes.Deserto
{
    /// <summary>The leap off a moving desert bike, as numbers. Nothing here knows the engine, a bike or a player: <see cref="PlayerController"/> asks it how high to throw the rider and how much of the
    /// bike's speed the rider keeps, and <see cref="DesertBike"/> asks it how a bike with nobody on it slows down. The height grows with the speed at which the rider leaves (the faster bike is the dearer
    /// one, so the old rule of the store, "the dearer the bike the higher the leap", is still true), but the way it grows is a ramp with a floor and a ceiling and not a doubling at each price: in the first
    /// version of this rule the dearest bike threw the rider 1,280 m up.
    /// <list type="bullet">
    /// <item>Under <see cref="MinSpeed"/> (14 km/h) the rider steps off, there is no leap.</item>
    /// <item>The height is <see cref="HeightPerSpeed"/> metres for every m/s of speed, from <see cref="MinHeight"/> to <see cref="MaxHeight"/>: 2.5 m at the 23 m/s (83 km/h) that the first bike reaches, 3.6 m at the
    /// 33 m/s of the fastest, never more than 4 m, not even with the turbo.</item>
    /// <item>The rider keeps the speed of the bike up to <see cref="MaxCarry"/>: the leap is a long arc and not a shot.</item>
    /// </list></summary>
    public static class BikeJump
    {
        /// <summary>Slowest speed (m/s) at which Use leaps instead of stepping off.</summary>
        public const float MinSpeed = 4f;
        /// <summary>Height (m above the take-off point) for every m/s of speed: 2.5 m at 23 m/s, the speed of the first bike.</summary>
        public const float HeightPerSpeed = 2.5f / 23f;
        /// <summary>The lowest and the highest leap, in metres above the take-off point.</summary>
        public const float MinHeight = 1f, MaxHeight = 4f;
        /// <summary>The most horizontal speed (m/s, 108 km/h) the rider keeps from the bike.</summary>
        public const float MaxCarry = 30f;
        /// <summary>The seconds, from the take-off, in which the flying rider catches a wall that is in reach by holding forward (the parkour of PlayerController.Parkour.cs).</summary>
        public const float WallCatchWindow = 1.4f;
        /// <summary>The seconds after a leap in which the first landing is a roll that keeps the speed (PlayerController.Landing.cs).</summary>
        public const float RollWindow = 4f;

        /// <summary>How high the rider goes (metres above the take-off point) when leaving a bike that runs at <paramref name="speed"/> m/s.</summary>
        public static float Height(float speed) => Math.Min(MaxHeight, Math.Max(MinHeight, HeightPerSpeed * Math.Abs(speed)));

        /// <summary>The upward speed that reaches <see cref="Height"/> under <paramref name="gravity"/>.</summary>
        public static float TakeoffVelocity(float speed, float gravity) => (float)Math.Sqrt(2f * gravity * Height(speed));

        /// <summary>The horizontal speed the rider keeps: all of the bike's, up to <see cref="MaxCarry"/>.</summary>
        public static float CarriedSpeed(float speed) => Math.Min(Math.Abs(speed), MaxCarry);

        /// <summary>Whether Use at this speed (m/s, along the heading) is a leap. A bike on its wheels only: in the air there is nothing to push off.</summary>
        public static bool Leaps(float speed, bool grounded) => grounded && Math.Abs(speed) >= MinSpeed;

        /// <summary>How hard a bike with nobody on it slows down (m/s squared): the engine brakes, the front wheel is free and the bike drags a handlebar in the sand, so it is more than a ridden bike coasting.</summary>
        public static float CoastDeceleration(float speed) => 6f + 0.20f * Math.Abs(speed);

        /// <summary>How long a riderless bike rolls at most (seconds): from the full speed of the fastest bike it stops well before this.</summary>
        public const float CoastMaxTime = 4.5f;
    }
}
