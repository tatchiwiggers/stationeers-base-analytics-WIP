using System;
using System.Collections.Generic;
using System.Linq;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    /// <summary>
    /// Says where something is in words a player can follow: "14 m north-east of you, 3 m below".
    /// Directions use the game's own grid: north = +Z, east = +X (Grid3.Face in the game code).
    /// </summary>
    public static class Where
    {
        static readonly string[] Compass = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

        public static string Describe(Vec3 target, PlayerInfo player)
        {
            if (player == null || !player.Present)
                return Invariant($"at {target.X:0}, {target.Y:0}, {target.Z:0}");
            return Describe(target, player.Pos);
        }

        public static string Describe(Vec3 target, Vec3 from)
        {
            float dx = target.X - from.X, dy = target.Y - from.Y, dz = target.Z - from.Z;
            var flat = (float)Math.Sqrt(dx * dx + dz * dz);
            var height = Math.Abs(dy) >= 2f ? Invariant($", {Math.Abs(dy):0} m {(dy > 0 ? "above" : "below")} you") : "";
            if (flat < 2.5f)
                return Math.Abs(dy) >= 2f ? Invariant($"{Math.Abs(dy):0} m {(dy > 0 ? "above" : "below")} you") : "right next to you";
            return Invariant($"{flat:0} m {Direction(dx, dz)} of you{height}");
        }

        /// <summary>8-point compass direction for a horizontal offset (dx east, dz north).</summary>
        public static string Direction(float dx, float dz)
        {
            var angle = Math.Atan2(dx, dz) * 180.0 / Math.PI; // 0 = north, 90 = east
            if (angle < 0) angle += 360;
            return Compass[(int)Math.Round(angle / 45.0) % 8];
        }

        public static float Distance(Vec3 a, Vec3 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Groups names for a short label: "Main bank, 2× Station Battery".</summary>
        public static string Group(IEnumerable<string> names, int maxGroups = 3)
        {
            var groups = names.Where(n => !string.IsNullOrEmpty(n)).GroupBy(n => n).Select(g => g.Count() > 1 ? Invariant($"{g.Count()}× {g.Key}") : g.Key).ToList();
            if (groups.Count == 0) return "";
            return string.Join(", ", groups.Take(maxGroups)) + (groups.Count > maxGroups ? Invariant($" +{groups.Count - maxGroups} more") : "");
        }
    }
}
