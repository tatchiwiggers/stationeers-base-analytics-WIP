using System;
using System.Collections.Generic;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    /// <summary>One line of the Supplies card: how long something lasts, or how a body need is doing.</summary>
    public sealed class Need
    {
        public string Key = "";
        public string Label = "";
        /// <summary>ok, warn, bad or info.</summary>
        public string Status = "ok";
        /// <summary>Short value: "2.5 days", "40% full".</summary>
        public string Value = "";
        /// <summary>One or two plain sentences: what it means and what to do.</summary>
        public string Detail = "";
        /// <summary>Game seconds until it runs out or needs action (null = not running out).</summary>
        public double? Seconds;
    }

    /// <summary>
    /// Estimates how long the player's air, food and water last, and how the toilet, hygiene and mood
    /// needs are going. Keeps a short history to measure rates the game doesn't state directly
    /// (suit tank use, stomach waste). Use from one thread only.
    /// </summary>
    public sealed class Survival
    {
        readonly RateTracker _tankO2 = new RateTracker { MinSpanSeconds = 30 };
        double _lastO2Rate;
        bool _wasOnTank;
        readonly RateTracker _waste = new RateTracker(rising: true);

        public const float ToiletUsableAt = 0.25f;
        public const float HygieneLowAt = 0.25f;
        public const float MoodLowAt = 0.25f;

        public List<Need> Evaluate(Snapshot s)
        {
            var list = new List<Need>();
            var p = s.Player;
            var b = s.Body;
            if (!p.Present || p.Dead || !b.Known) return list;
            var day = Math.Max(60, s.DayLengthSeconds);

            if (b.BreathingFromTank != _wasOnTank) { _tankO2.Clear(); _wasOnTank = b.BreathingFromTank; }
            if (b.SuitO2Mol >= 0 && b.BreathingFromTank) _tankO2.Add(s.SimTime, b.SuitO2Mol); else _tankO2.Clear();
            if (b.SanitationOn) _waste.Add(s.SimTime, b.Waste); else _waste.Clear();

            list.Add(Air(s, day));
            list.Add(Food(s, day));
            list.Add(Water(s, day));
            if (b.SanitationOn) list.Add(Toilet(s, day));
            list.Add(Hygiene(s, day));
            list.Add(Mood(s));
            list.RemoveAll(n => n == null);
            return list;
        }

        /// <summary>The suit uses about this much more oxygen than the lungs alone (measured in game: 1.6-2x).</summary>
        public const float SuitUseFactor = 1.6f;

        Need Air(Snapshot s, int day)
        {
            var b = s.Body; var sup = s.Supplies;
            if (b.SuitO2Mol < 0)
                return new Need { Key = "air", Label = "Air", Status = s.Player.HasSuit ? "warn" : "info", Value = "no tank",
                    Detail = s.Player.HasSuit ? "Your suit has no air tank. Put an oxygen tank in it before going outside." : "You're not wearing a suit, so you're breathing the air around you." };
            var total = b.SuitO2Mol + sup.O2Mol;
            var inUse = b.BreathingFromTank;
            // The suit uses more than the lungs (it leaks a little, more when moving, and tops itself up), so
            // only the tank's measured drain is trusted. In game it was ~1.6x the lungs-only formula.
            var measured = _tankO2.Slope(); // mol per second, negative while in use
            if (inUse && measured < -1e-5) _lastO2Rate = -measured;
            // Only the suit tank and the big portable tanks count (small canisters are left out on purpose).
            var spare = sup.O2Tanks > 0
                ? Invariant($" plus {sup.O2Tanks} portable tank{(sup.O2Tanks > 1 ? "s" : "")} (refill your suit tank from {(sup.O2Tanks > 1 ? "them" : "it")})")
                : "";
            if (_lastO2Rate <= 0)
            {
                // Not measured yet (new session, or the helmet hasn't been closed): estimate from the lungs'
                // rate times what the suit was measured to use on top of it, and say so.
                var guess = b.O2MolPerSec * SuitUseFactor;
                if (guess <= 0)
                    return new Need { Key = "air", Label = "Air", Status = "info", Value = Invariant($"{total:0} mol O2"),
                        Detail = "Your suit tank" + spare + ". Close your helmet for half a minute and this shows how long it lasts." };
                var est = Timed("air", "Air", total / guess, day);
                est.Value = "about " + est.Value;
                est.Detail = "Your suit tank" + spare + ". " + (inUse
                    ? "Estimated for now: measuring how fast your suit really uses it, ready in about 30 seconds of play."
                    : "Estimated: close your helmet for half a minute to measure how fast your suit really uses it.");
                if (!inUse && est.Status != "bad") est.Status = "ok";
                return est;
            }
            var secs = total / _lastO2Rate;
            var n = Timed("air", "Air", secs, day);
            n.Detail = inUse
                ? "Your suit tank" + spare + ", at the rate your suit uses it now. Running and jetpacking use more."
                : "Your suit tank" + spare + ". Your helmet is open, so the tank isn't being used right now: this is how long it lasts once you close it.";
            if (!inUse && n.Status != "bad") n.Status = "ok";
            return n;
        }

        static Need Food(Snapshot s, int day)
        {
            var b = s.Body; var sup = s.Supplies;
            if (b.FoodBarsPerSec <= 0) return null;
            var total = Math.Max(0, s.Player.Food) + sup.FoodBars;
            var n = Timed("food", "Food", total / b.FoodBarsPerSec, day);
            n.Detail = Invariant($"Your stomach plus {Items(sup.FoodItems, "food item")}{Where(sup.CarriedFood, sup.FoodItems, sup.RadiusM)}{Kinds(sup.FoodKinds)}.");
            if (b.Mood < MoodLowAt) n.Detail += " Low mood makes you hungry 10% faster.";
            return n;
        }

        static Need Water(Snapshot s, int day)
        {
            var b = s.Body; var sup = s.Supplies;
            if (b.WaterBarsPerSec <= 0) return null;
            var total = Math.Max(0, s.Player.Water) + sup.WaterBars;
            var n = Timed("water", "Water", total / b.WaterBarsPerSec, day);
            n.Detail = Invariant($"What you've drunk plus {Items(sup.WaterItems, "water bottle or packet", "water bottles or packets")}{Where(sup.CarriedWater, sup.WaterItems, sup.RadiusM)}{Kinds(sup.WaterKinds)}.");
            if (sup.TankWaterL >= 1) n.Detail += Invariant($" Not counted: {sup.TankWaterL:0} L of water stored in tanks and canisters.");
            if (b.ThirstTempC > 30) n.Detail += Invariant($" It's {b.ThirstTempC:0} °C where you are: heat makes you thirsty faster.");
            return n;
        }

        Need Toilet(Snapshot s, int day)
        {
            var b = s.Body; var sup = s.Supplies;
            var pct = Invariant($"{Math.Min(1, b.Waste) * 100:0}% full");
            var noToilet = sup.Toilets == 0 ? " You don't have a toilet yet: build one (it needs a water pipe in and a waste pipe out)." : "";
            if (b.Soiled || b.Waste >= 1)
                return new Need { Key = "toilet", Label = "Toilet", Status = "bad", Value = "accident",
                    Detail = "You couldn't hold it: your suit is soiled, so hygiene drops fast and you move a bit slower. Flush your suit or take a shower." + noToilet };
            var rate = _waste.Slope();
            double? secs = rate > 1e-6 ? (1 - b.Waste) / rate : (double?)null;
            var when = secs.HasValue ? " · full in " + Duration(secs.Value, day) : "";
            var status = b.Waste >= 0.8f ? "bad" : b.Waste >= 0.5f ? "warn" : "ok";
            string detail;
            if (b.Waste < ToiletUsableAt) detail = "Food and drink slowly fill up. You can use a toilet from 25%.";
            else if (status == "ok") detail = "You can use a toilet now (take your suit off first).";
            else detail = "Find a toilet soon. At 100% you wet yourself, which soils your suit and crashes your hygiene.";
            return new Need { Key = "toilet", Label = "Toilet", Status = status, Value = pct + when, Seconds = secs, Detail = detail + noToilet };
        }

        static Need Hygiene(Snapshot s, int day)
        {
            var b = s.Body; var sup = s.Supplies;
            var h = Math.Min(1f, b.Hygiene);
            var status = b.Hygiene < HygieneLowAt ? "bad" : b.Hygiene < 0.5f ? "warn" : "ok";
            double? secs = null;
            string value = Invariant($"{h * 100:0}%");
            if (b.HygienePerSec < -1e-7 && b.Hygiene > HygieneLowAt)
            {
                secs = (b.Hygiene - HygieneLowAt) / -b.HygienePerSec;
                value += " · low in " + Duration(secs.Value, day);
            }
            string detail;
            if (b.Soiled) detail = "Your suit is soiled: hygiene is dropping fast. Flush your suit or take a shower.";
            else if (b.HygienePerSec < 0) detail = "Wearing a suit or helmet slowly lowers hygiene. Take it off in a breathable room to recover, or use a shower.";
            else if (b.HygienePerSec > 0) detail = "Recovering: you're out of your suit.";
            else detail = "Steady.";
            if (status != "ok") detail += " Low hygiene lowers your mood.";
            if (status != "ok" && sup.Showers == 0) detail += " You don't have a shower yet.";
            return new Need { Key = "hygiene", Label = "Hygiene", Status = status, Value = value, Seconds = secs, Detail = detail };
        }

        static Need Mood(Snapshot s)
        {
            var b = s.Body;
            var status = b.Mood < MoodLowAt ? "bad" : b.Mood < 0.5f ? "warn" : "ok";
            var trend = b.MoodPerSec > 1e-6 ? "rising" : b.MoodPerSec < -1e-6 ? "falling" : "steady";
            var detail = b.MoodPerSec < -1e-6
                ? "Falling because your hygiene is low. Get clean to turn it around."
                : "Good hygiene raises it, and so does being in a breathable room.";
            if (b.Mood < MoodLowAt) detail = "Low mood makes you hungry 10% faster. " + detail;
            return new Need { Key = "mood", Label = "Mood", Status = status, Value = Invariant($"{b.Mood * 100:0}% · {trend}"), Detail = detail };
        }

        static Need Timed(string key, string label, double secs, int day)
        {
            var days = secs / day;
            return new Need
            {
                Key = key, Label = label, Seconds = secs, Value = Duration(secs, day),
                Status = days < 1 ? "bad" : days < 2 ? "warn" : "ok",
            };
        }

        /// <summary>" (12 carried, 6 nearby)", " (all carried)", " (all nearby)".</summary>
        static string Where(int carried, int total, float radius = 60f)
        {
            if (total <= 0) return "";
            if (carried >= total) return " (all carried)";
            if (carried <= 0) return Invariant($" (all within {radius:0} m)");
            return Invariant($" ({carried} carried, {total - carried} nearby)");
        }

        /// <summary>": 12× Cereal Bar, 6× Canned Food" (biggest first, up to 4 kinds).</summary>
        static string Kinds(Dictionary<string, int> kinds)
        {
            if (kinds == null || kinds.Count == 0) return "";
            var list = new List<KeyValuePair<string, int>>(kinds);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            for (var i = 0; i < list.Count && i < 4; i++) parts.Add(Invariant($"{list[i].Value}× {list[i].Key}"));
            if (list.Count > 4) parts.Add(Invariant($"{list.Count - 4} more kinds"));
            return ": " + string.Join(", ", parts);
        }

        static string Items(int n, string one, string many = null) =>
            n == 0 ? "no " + (many ?? one + "s") : n == 1 ? "1 " + one : Invariant($"{n} {many ?? one + "s"}");

        /// <summary>"2.5 days (50 min of play)", "0.4 days (8 min)".</summary>
        public static string Duration(double secs, int day)
        {
            if (double.IsInfinity(secs) || double.IsNaN(secs)) return "-";
            var days = secs / Math.Max(60, day);
            var play = secs < 3600 ? Invariant($"{Math.Max(1, Math.Round(secs / 60)):0} min") : Invariant($"{secs / 3600:0.#} h");
            var d = days >= 10 ? Invariant($"{days:0} days") : Invariant($"{days:0.#} day{(Math.Abs(days - 1) < 0.05 ? "" : "s")}");
            return Invariant($"{d} ({play} of play)");
        }
    }

    /// <summary>Change per second over the last few minutes of game time; restarts after a refill.</summary>
    public sealed class RateTracker
    {
        readonly List<(double t, float v)> _samples = new List<(double, float)>();
        readonly bool _rising;
        public double WindowSeconds = 300;
        public double MinSpanSeconds = 60;

        /// <param name="rising">True when the value normally goes up (stomach waste): a drop means it was emptied.
        /// False when it normally goes down (a tank): a jump up means it was refilled.</param>
        public RateTracker(bool rising = false) { _rising = rising; }

        public void Clear() => _samples.Clear();

        public void Add(double t, float v)
        {
            if (_samples.Count > 0)
            {
                var last = _samples[_samples.Count - 1];
                var jump = Math.Max(0.02f, Math.Abs(last.v) * 0.02f);
                if (t < last.t) _samples.Clear();
                else if (_rising ? v < last.v - jump : v > last.v + jump) _samples.Clear();
            }
            _samples.Add((t, v));
            while (_samples.Count > 2 && t - _samples[0].t > WindowSeconds) _samples.RemoveAt(0);
        }

        /// <summary>Per second; 0 until at least MinSpanSeconds of samples.</summary>
        public double Slope()
        {
            if (_samples.Count < 2) return 0;
            var a = _samples[0]; var z = _samples[_samples.Count - 1];
            var span = z.t - a.t;
            return span < MinSpanSeconds ? 0 : (z.v - a.v) / span;
        }
    }
}
