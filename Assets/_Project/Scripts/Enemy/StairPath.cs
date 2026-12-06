using System.Collections.Generic;
using UnityEngine;

namespace Vchod.Enemy
{
    /// <summary>
    /// The firefighter's walk through the two-flight stairwell, so he never pops in or out.
    /// Points are in the stairwell frame (origin on the south wall's inner face, +Z north,
    /// y = 0 at this floor), matching GreyboxAssetBuilder's stairwell: the up flight is on the
    /// west (x = −fx), the down flight on the east (x = +fx), half-landings at the south wall.
    /// Arriving from below he climbs the lower floor's up flight, crosses the landing and comes
    /// up the down flight; from above it is the mirror. Leaving is the same walk reversed.
    /// </summary>
    public static class StairPath
    {
        public const float FlightX = 0.95f;
        public const float Landing = 1.0f;
        public const float LandingMid = 0.5f;
        public const float FlightEnd = 3.24f; // landing + 8 steps × 0.28 m

        /// <summary>Waypoints from one storey away to the top/bottom of this floor's flight.</summary>
        public static List<Vector3> Arrive(bool fromAbove, float storey)
        {
            var half = storey * 0.5f;
            // From below: start on the far flight (west, up), then the near one (east, down).
            var s = fromAbove ? 1f : -1f;
            var far = fromAbove ? FlightX : -FlightX;
            var near = -far;
            return new List<Vector3>
            {
                new(far, s * storey, FlightEnd),
                new(far, s * half, Landing),
                new(0f, s * half, LandingMid),
                new(near, s * half, Landing),
                new(near, 0f, FlightEnd),
            };
        }

        /// <summary>The same walk, out of this floor toward the one above or below.</summary>
        public static List<Vector3> Leave(bool goingUp, float storey)
        {
            var path = Arrive(goingUp, storey);
            path.Reverse();
            return path;
        }

        /// <summary>
        /// Which way he comes from. Toward the floor he was on; if that is not a real floor
        /// direction (same floor, or no flight that way), whichever side exists.
        /// </summary>
        public static bool FromAbove(int fromFloor, int toFloor, int floorCount)
        {
            var above = fromFloor > toFloor;
            if (fromFloor == toFloor) above = toFloor == 0;
            if (above && toFloor >= floorCount - 1) above = false;
            if (!above && toFloor <= 0) above = true;
            return above;
        }

        public static float Length(IReadOnlyList<Vector3> path)
        {
            var total = 0f;
            for (var i = 1; i < path.Count; i++) total += Vector3.Distance(path[i - 1], path[i]);
            return total;
        }
    }
}
