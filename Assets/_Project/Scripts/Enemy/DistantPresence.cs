namespace Vchod.Enemy
{
    public enum DistantCue
    {
        None,
        Steps,  // boots crossing the floor above/below, through the ceiling
        Door,   // a heavy door shut somewhere on his floor
        Stairs, // a few steps in the stairwell, then nothing
    }

    /// <summary>
    /// FEEL #4: "no fear when I know he is not on my floor". While he is a floor away you keep
    /// hearing him, muffled, from his real floor (fair: the sound is true, its meaning is not
    /// certain). Two or more floors away: silence, which is not proof of safety either.
    /// </summary>
    public static class DistantPresence
    {
        public static DistantCue Pick(int hisFloor, int playerFloor, double roll)
        {
            var gap = System.Math.Abs(hisFloor - playerFloor);
            if (gap != 1) return DistantCue.None;
            if (roll < 0.55) return DistantCue.Steps;
            if (roll < 0.8) return DistantCue.Stairs;
            return DistantCue.Door;
        }

        /// <summary>Seconds until the next cue: often enough that a quiet floor never feels safe.</summary>
        public static float Interval(float min, float max, double roll) => min + (float)roll * System.Math.Max(0f, max - min);
    }
}
