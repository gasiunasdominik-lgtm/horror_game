using System.Collections.Generic;
using UnityEngine;

namespace Vchod.World
{
    /// <summary>
    /// Stencil floor numbers as seven segments (a top, b upper right, c lower right, d bottom,
    /// e lower left, f upper left, g middle). Ground floor is "P" (přízemí), as on Czech stairwells.
    /// Boxes are in the number's local frame: +Z out of the wall, +Y up, centred.
    /// </summary>
    public static class FloorNumber
    {
        public const float Height = 0.5f, Width = 0.28f, Stroke = 0.06f, Depth = 0.012f;

        private const int A = 1, B = 2, C = 4, D = 8, E = 16, F = 32, G = 64;

        public static int Segments(int floor) => floor switch
        {
            0 => A | B | F | G | E,           // P
            1 => B | C,
            2 => A | B | G | E | D,
            3 => A | B | G | C | D,
            4 => F | G | B | C,
            5 => A | F | G | C | D,
            _ => 0,
        };

        public static int StrokeCount(int segments)
        {
            var n = 0;
            for (var m = segments; m != 0; m >>= 1) n += m & 1;
            return n;
        }

        public static IEnumerable<(Vector3 pos, Vector3 size)> Boxes(int segments)
        {
            const float hw = Width * 0.5f, hh = Height * 0.5f, z = Depth * 0.5f;
            var horizontal = new Vector3(Width, Stroke, Depth);
            var vertical = new Vector3(Stroke, hh + Stroke * 0.5f, Depth);
            // Mirrored in x: the number faces out of the wall (+Z), so the viewer's right is −X.
            if ((segments & A) != 0) yield return (new Vector3(0f, hh, z), horizontal);
            if ((segments & G) != 0) yield return (new Vector3(0f, 0f, z), horizontal);
            if ((segments & D) != 0) yield return (new Vector3(0f, -hh, z), horizontal);
            if ((segments & B) != 0) yield return (new Vector3(-hw, hh * 0.5f, z), vertical);
            if ((segments & C) != 0) yield return (new Vector3(-hw, -hh * 0.5f, z), vertical);
            if ((segments & F) != 0) yield return (new Vector3(hw, hh * 0.5f, z), vertical);
            if ((segments & E) != 0) yield return (new Vector3(hw, -hh * 0.5f, z), vertical);
        }
    }
}
