using System;
using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    /// <summary>
    /// Can an airlock pressurize, and is it actually doing it? Its vents push gas from their supply pipe into
    /// the airlock, so they need power, and they can't push more than the pipe holds. Gas is counted in kPa of the
    /// airlock: the pressure it would add if the pipes emptied into it (ideal gas, P·V/T).
    /// </summary>
    public static class AirlockCheck
    {
        /// <summary>The game stops pressurizing at 99% of the target.</summary>
        public const float DoneRatio = 0.99f;
        /// <summary>Pressurizing with no 1 kPa rise for this long counts as stuck.</summary>
        public const float StuckAfterSeconds = 10f;

        public sealed class Result
        {
            /// <summary>False when the airlock's size isn't known yet (no closed room seen) or it has no vents.</summary>
            public bool Known;
            /// <summary>kPa the supply pipes could add to the airlock.</summary>
            public float SupplyKPa;
            /// <summary>Highest pressure it can reach: what's in it now plus the supply.</summary>
            public float ReachKPa;
            public float NeedKPa;
            public bool Enough;
            /// <summary>A filling vent has no pipe connected.</summary>
            public bool NoPipe;
            /// <summary>Pressurizing, still below target, and not getting there.</summary>
            public bool Stalled;
            /// <summary>Filling vents without power: they can't move any gas.</summary>
            public List<AirlockVent> NoPower = new List<AirlockVent>();
            /// <summary>Filling vents switched off while it pressurizes.</summary>
            public List<AirlockVent> Off = new List<AirlockVent>();
            /// <summary>The supply pipes, one per network.</summary>
            public List<AirlockVent> Pipes = new List<AirlockVent>();
            /// <summary>No problem found.</summary>
            public bool Ok => !Stalled && !NoPipe && NoPower.Count == 0 && (!Known || Enough);
        }

        public static Result Assess(AirlockInfo a)
        {
            var r = new Result { NeedKPa = a.TargetKPa * DoneRatio };
            var seen = new HashSet<long>();
            double supply = 0;
            var fillers = 0;
            var starved = false;
            var roomT = a.AirTempK > 1 ? a.AirTempK : 293.15f;
            foreach (var v in a.Vents)
            {
                if (!v.Fills) continue;
                fillers++;
                if (!v.Powered) r.NoPower.Add(v);
                else if (a.Pressurizing && !v.On) r.Off.Add(v);
                if (v.Flow.StartsWith("OutwardsVeryLimited", StringComparison.Ordinal)) starved = true;
                if (v.PipeId == 0) { r.NoPipe = true; continue; }
                if (!seen.Add(v.PipeId)) continue;
                r.Pipes.Add(v);
                if (a.VolumeL > 0)
                {
                    var pipeT = v.PipeTempK > 1 ? v.PipeTempK : roomT;
                    supply += Math.Max(0f, v.PipeKPa) * v.PipeVolumeL / pipeT * roomT / a.VolumeL;
                }
            }
            if (fillers > 0 && a.VolumeL > 0)
            {
                r.Known = true;
                r.SupplyKPa = (float)supply;
                r.ReachKPa = Math.Max(0f, a.PressureKPa) + r.SupplyKPa;
                r.Enough = r.ReachKPa >= r.NeedKPa;
            }
            r.Stalled = a.Pressurizing && a.PressureKPa < r.NeedKPa &&
                (a.StuckSeconds >= StuckAfterSeconds || starved || r.NoPower.Count > 0 || r.NoPipe || (r.Known && !r.Enough));
            return r;
        }

        /// <summary>"Airlock "North lock"" when the console was named with the Labeller, else "Airlock #123".</summary>
        public static string Name(AirlockInfo a) =>
            a.Labeled && !string.IsNullOrEmpty(a.Name) ? $"Airlock \"{a.Name}\"" : $"Airlock #{a.Id}";

        static string Names(List<AirlockVent> vents)
        {
            var names = new List<string>();
            foreach (var v in vents) names.Add(string.IsNullOrEmpty(v.Name) ? "vent" : v.Name);
            return string.Join(", ", names);
        }

        static string PipeList(Result r)
        {
            var parts = new List<string>();
            foreach (var v in r.Pipes) parts.Add(FormattableString.Invariant($"#{v.PipeId} at {v.PipeKPa:0} kPa"));
            return parts.Count == 0 ? "its supply pipe" : (parts.Count == 1 ? "supply pipe " : "supply pipes ") + string.Join(", ", parts);
        }

        /// <summary>How to fix it, most likely cause first. Shown only when the player asks for it.</summary>
        public static string FixHint(AirlockInfo a, Result r)
        {
            if (r.NoPower.Count > 0)
                return $"Its vent ({Names(r.NoPower)}) has no power, so it can't move any air. " +
                       "Check the cable to the vent, and that its power network is making power: a generator with fuel, solar panels, or charged batteries.";
            if (r.Off.Count > 0)
                return $"The airlock switches its vent on to pressurize, but {Names(r.Off)} is off. " +
                       "Check that the vent isn't locked and is linked to this airlock console, then cycle again.";
            if (r.NoPipe)
                return "A vent of this airlock has no pipe connected, so it has nothing to push in. Connect it to a pipe with air in it (a tank or your base air line).";
            if (r.Known && !r.Enough)
                return FormattableString.Invariant(
                    $"To pressurize, the vents push air out of {PipeList(r)} into the airlock, and a vent can't push more than the pipe holds. ") +
                    FormattableString.Invariant($"About {Math.Max(0f, r.NeedKPa - r.ReachKPa):0} kPa more is needed. ") +
                    "Connect a tank or your base air supply to that pipe, or raise the pressure in it with a pressure regulator (stay under the pipe's limit). " +
                    "A tank on the pipe also stops it running short next time. A second vent fills faster, but only if the pipe has the air.";
            return $"The pressure stopped rising. Check that {PipeList(r)} has air in it (connect a tank or your base air line), " +
                   "that the vent faces into the airlock, and that both doors are shut with no gaps in the walls.";
        }

        /// <summary>The alerts for one airlock: (key, severity, title, hint).</summary>
        public static IEnumerable<(string key, Severity sev, string title, string hint)> Alerts(AirlockInfo a)
        {
            var r = Assess(a);
            var name = Name(a);
            if (r.Stalled)
                yield return ("stalled", Severity.Critical,
                    FormattableString.Invariant($"{name} isn't pressurizing: stuck at {a.PressureKPa:0} of {r.NeedKPa:0} kPa"), FixHint(a, r));
            else if (r.NoPower.Count > 0)
                yield return ("power", Severity.Warning, $"{name}: its vent has no power, so it can't pressurize", FixHint(a, r));
            else if (r.NoPipe)
                yield return ("short", Severity.Warning, $"{name}: a vent has no supply pipe", FixHint(a, r));
            else if (r.Known && !r.Enough)
                yield return ("short", Severity.Warning,
                    FormattableString.Invariant($"{name}: not enough air to pressurize (enough for {r.ReachKPa:0} of {r.NeedKPa:0} kPa)"), FixHint(a, r));
        }
    }
}
