using System;
using System.Collections.Generic;
using System.Linq;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    public sealed class Suggestion
    {
        /// <summary>Stable id for Fix now items (the alert kind, e.g. "airlock.stalled"); the title's numbers change, this doesn't.</summary>
        public string Key = "";
        public string Title = "";
        public string Why = "";
        public string Category = "";
        /// <summary>Higher comes first.</summary>
        public int Priority;
        /// <summary>Id of a build guide that explains how to do it, or empty.</summary>
        public string GuideId = "";
        /// <summary>Where to go first (from the first alert behind it that has a position).</summary>
        public bool HasPos;
        public Vec3 Pos;
        /// <summary>How many places this action covers (e.g. 3 devices).</summary>
        public int Places;
    }

    /// <summary>
    /// Two to-do lists for the player:
    /// FixNow turns active alerts into grouped, ranked actions;
    /// BuildNext looks at what the base has (and lacks) and suggests what to build.
    /// </summary>
    public static class NextSteps
    {
        public const int MaxFix = 6;
        public const int MaxBuild = 5;
        /// <summary>A supply (air, water, food) running out within this many game days jumps above power.</summary>
        public const double UrgentDays = 5;
        const float K = 273.15f;

        // ------------------------------------------------------------------ fix now

        public static List<Suggestion> FixNow(Snapshot s, IReadOnlyList<Alert> alerts)
        {
            var result = new List<Suggestion>();
            foreach (var group in alerts.GroupBy(Kind))
            {
                var list = group.ToList();
                var sug = FixFor(group.Key, list, s);
                if (sug == null) continue;
                sug.Key = group.Key;
                var placed = list.Where(x => x.HasPos).ToList();
                if (placed.Count > 0) { sug.HasPos = true; sug.Pos = placed[0].Pos; sug.Places = placed.Count; }
                result.Add(sug);
            }
            return result.OrderByDescending(x => x.Priority).Take(MaxFix).ToList();
        }

        /// <summary>"room.lowO2.12" -> "room.lowO2"; keys without an id stay as they are.</summary>
        public static string Kind(Alert a)
        {
            var parts = a.Key.Split('.');
            return parts.Length >= 3 ? parts[0] + "." + parts[1] : a.Key;
        }

        static string Id(Alert a)
        {
            var parts = a.Key.Split('.');
            return parts.Length >= 3 ? parts[2] : "";
        }

        static string Ids(List<Alert> list, string prefix) =>
            string.Join(", ", list.Take(3).Select(a => prefix + Id(a))) + (list.Count > 3 ? Invariant($" and {list.Count - 3} more") : "");

        /// <summary>Power networks named by what is on them: "the network with Main bank".</summary>
        static string Nets(List<Alert> list, Snapshot s)
        {
            var names = list.Take(2).Select(a => s.Power.FirstOrDefault(p => p.Id.ToString() == Id(a)) is PowerNetInfo p ? PowerDiagnosis.ShortName(p) : "network #" + Id(a));
            return string.Join(" and ", names) + (list.Count > 2 ? Invariant($" (+{list.Count - 2} more)") : "");
        }

        static string Plural(int n, string one, string many) => n == 1 ? one : Invariant($"{n} {many}");

        static Suggestion S(int priority, string category, string title, string why, string guide = "") =>
            new Suggestion { Priority = priority, Category = category, Title = title, Why = why, GuideId = guide };

        static Suggestion FixFor(string kind, List<Alert> list, Snapshot s)
        {
            var a = list[0];
            var n = list.Count;
            switch (kind)
            {
                case "room.fire":
                    return S(100, "Atmosphere", Invariant($"Put out the fire in {Ids(list, "room #")}"), a.Hint);
                case "player.health":
                    return S(96, "Player", "Get to safety and heal", a.Title + ".");
                case "room.leak":
                    return S(92, "Atmosphere", Invariant($"Find and seal the leak in {Ids(list, "room #")}"), "Look for an open door or airlock, or a missing wall/window. " + a.Hint);
                case "pipe.burst":
                    return S(90, "Pipes", Invariant($"Replace burst pipes on {Ids(list, "network #")}"), a.Hint);
                case "power.short":
                    return S(88, "Power", Invariant($"Fix the power shortage on {Nets(list, s)}"), a.Hint);
                case "room.pollutant":
                case "room.volatiles":
                    return S(86, "Atmosphere", a.Title, a.Hint);
                case "player.water":
                    return S(84, "Player", Invariant($"Drink water ({a.Title.Replace("Water low: ", "")} left)"), a.Hint);
                case "player.food":
                    return S(83, "Player", Invariant($"Eat something ({a.Title.Replace("Food low: ", "")} left)"), a.Hint);
                case "power.emptySoon":
                    return S(80, "Power", a.Title.Replace("Power network", "Network") + ": cut use or add power now", a.Hint);
                case "room.lowO2":
                    return S(76, "Atmosphere", Invariant($"Add oxygen to {Ids(list, "room #")}"), "An electrolyzer (from ice/water) or O2 canisters through a vent. " + a.Title + ".");
                case "room.lowP":
                    return S(74, "Atmosphere", Invariant($"Re-pressurise {Ids(list, "room #")}"), a.Title + ". " + a.Hint);
                case "power.deficit":
                    return DeficitFix(list, s);
                case "power.cable":
                    return S(list.Any(x => x.Severity == Severity.Critical) ? 90 : 72, "Power", Invariant($"Upgrade cables on {Nets(list, s)} before they burn"), a.Hint, "topic:cables");
                case "player.suitAir":
                case "player.suitBattery":
                    return S(66, "Player", a.Title.Replace(" low", "") + ": refill/swap it", a.Hint);
                case "pipe.stressed":
                    return S(64, "Pipes", Invariant($"Lower the pressure on {Ids(list, "pipe network #")}"), a.Hint);
                case "power.batteryLow":
                    return S(62, "Power", Invariant($"Recharge batteries on {Nets(list, s)}"), a.Hint);
                case "pipe.damaged":
                    return S(60, "Pipes", Invariant($"Replace damaged pipes on {Ids(list, "network #")}"), a.Hint);
                case "pipe.liquid":
                    return S(58, "Pipes", Invariant($"Get the liquid out of {Ids(list, "gas network #")}"), a.Hint);
                case "room.highCO2":
                {
                    var hasFilter = CountLike(s, "Filtration") > 0;
                    var why = hasFilter
                        ? "Your filtration unit isn't keeping up: check it has power, a CO2 filter, and an output. Plants also eat CO2."
                        : "Build a Filtration unit with a CO2 filter (or add plants, which breathe CO2).";
                    return S(56, "Atmosphere", Invariant($"Scrub CO2 in {Ids(list, "room #")} ({a.Title.Split(':').Last().Trim()})"), why, hasFilter ? "filtration-check" : "filtration");
                }
                case "room.n2o":
                    return S(55, "Atmosphere", a.Title, a.Hint);
                case "room.cold":
                case "room.hot":
                    return S(50, "Atmosphere", Invariant($"{(kind == "room.cold" ? "Heat" : "Cool")} {Ids(list, "room #")}"), a.Title + ". " + a.Hint, kind == "room.cold" ? "heating" : "cooling");
                case "device.broken":
                    return S(48, "Devices", Invariant($"Repair or replace {Plural(n, Name(a), "broken devices")}"), DeviceList(list, s));
                case "device.error":
                    var anyUnpowered = list.Any(x => s.Devices.Any(d => d.Id.ToString() == Id(x) && !d.Powered));
                    return S(45, "Devices", Invariant($"Check {Plural(n, Name(a), "devices")} with an error light"), DeviceList(list, s), anyUnpowered ? "power-check" : "");
                case "device.damaged":
                    return S(40, "Devices", Invariant($"Repair {Plural(n, Name(a), "damaged devices")}"), DeviceList(list, s));
                case "plant.dead":
                    return S(35, "Plants", Invariant($"Replant {Plural(n, "a dead plant", "dead plants")}"), "Clear the tray and plant a new seed.");
                case "plant.stress":
                    return PlantFix(list, s);
                case "airlock.stalled":
                    // You may be standing in it with the outside door shut.
                    return S(84, "Atmosphere", a.Title, a.Hint);
                case "airlock.power":
                    return S(60, "Atmosphere", a.Title, a.Hint);
                case "weather.running":
                case "weather.scheduled":
                    return S(kind == "weather.running" ? 70 : 30, "Weather", a.Title, a.Hint);
                default:
                    return S((int)a.Severity * 10, a.Category, a.Title, a.Hint);
            }
        }

        static string Name(Alert a)
        {
            // Device titles start with the device name: "Powered Vent shows an error".
            foreach (var cut in new[] { " shows an error", " is broken", " damaged " })
            {
                var i = a.Title.IndexOf(cut, StringComparison.Ordinal);
                if (i > 0) return a.Title.Substring(0, i);
            }
            return "a device";
        }

        static string DeviceList(List<Alert> list, Snapshot s)
        {
            var lines = new List<string>();
            foreach (var a in list.Take(4))
            {
                var d = s.Devices.FirstOrDefault(x => x.Id.ToString() == Id(a));
                var note = d == null ? "" : !d.Powered ? " (no power)" : d.Broken ? " (broken)" : d.Damage > 0 ? Invariant($" ({d.Damage * 100:0}% damaged)") : "";
                lines.Add(Name(a) + note);
            }
            var more = list.Count > 4 ? Invariant($", and {list.Count - 4} more") : "";
            var unpowered = list.Count(a => s.Devices.Any(d => d.Id.ToString() == Id(a) && !d.Powered));
            var tip = unpowered > 0 ? " Unpowered devices: check the cable, the APC, and that the network has power." : "";
            return string.Join(", ", lines) + more + "." + tip;
        }

        static Suggestion DeficitFix(List<Alert> list, Snapshot s)
        {
            float gap = 0;
            foreach (var a in list)
            {
                var p = s.Power.FirstOrDefault(x => x.Id.ToString() == Id(a));
                if (p == null) continue;
                gap += Math.Max(0f, p.DemandW - PowerDiagnosis.Upstream(p, s).generated);
            }
            var title = gap > 0
                ? Invariant($"Close the power gap: about {PowerDiagnosis.Watts(gap)} more generation needed")
                : "Close the power gap";
            return S(70, "Power", title, list[0].Hint, "power-deficit");
        }

        static Suggestion PlantFix(List<Alert> list, Snapshot s)
        {
            // Group by the most common problem: "Water 3 plants", "Warm 2 plants".
            var counts = new Dictionary<string, int>();
            foreach (var a in list)
            {
                var plant = s.Plants.FirstOrDefault(p => p.Id.ToString() == Id(a));
                if (plant == null) continue;
                foreach (var pr in plant.Problems) { counts.TryGetValue(pr, out var c); counts[pr] = c + 1; }
            }
            if (counts.Count == 0) return S(30, "Plants", Invariant($"Check {Plural(list.Count, "a struggling plant", "struggling plants")}"), list[0].Hint);
            var top = counts.OrderByDescending(kv => kv.Value).First();
            var verb = top.Key switch
            {
                "dry" => "Water",
                "cold" => "Warm up",
                "hot" => "Cool down",
                "suffocating" => "Give CO2 to",
                "low pressure" => "Raise the pressure around",
                "high pressure" => "Lower the pressure around",
                "bad gas" => "Clear the bad gas around",
                "water cold" => "Warm the water for",
                "water hot" => "Cool the water for",
                _ => "Check",
            };
            var others = counts.Count > 1 ? " Also: " + string.Join(", ", counts.Where(kv => kv.Key != top.Key).Select(kv => Invariant($"{kv.Key} ({kv.Value})"))) + "." : "";
            return S(30, "Plants", Invariant($"{verb} {Plural(top.Value, "1 plant", "plants")}"), list[0].Hint + others);
        }

        // ------------------------------------------------------------------ build next

        public static int CountLike(Snapshot s, string part)
        {
            var n = 0;
            foreach (var kv in s.DeviceTypes)
                if (kv.Key.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) n += kv.Value;
            return n;
        }

        public static List<Suggestion> BuildNext(Snapshot s)
        {
            var list = new List<Suggestion>();
            var habitats = s.Rooms.Where(r => r.IsHabitat).ToList();
            var nets = s.Power.Where(p => p.Devices > 0 || p.Batteries > 0).ToList();
            var solarPanels = nets.Sum(p => p.SolarPanels);
            var generated = nets.Sum(p => p.GeneratedW);
            var deficit = nets.Any(p => PowerDiagnosis.IsDeficit(p, s));
            // Battery networks' demand already includes what they pass on through APCs/transformers.
            var batteryNets = nets.Where(p => p.Batteries > 0).ToList();
            var baseDemand = batteryNets.Count > 0 ? batteryNets.Sum(p => p.DemandW) : nets.Sum(p => p.DemandW);
            var capacity = nets.Sum(p => p.CapacityJ);
            var nightMinutes = s.DayLengthSeconds / 2f / 60f;

            // Order (agreed with players): shelter, power (it runs everything else), a greenhouse (plants
            // take long to grow), water, oxygen, and filtration only once CO2 is actually a problem.
            // Any supply under UrgentDays jumps above power.
            var day = s.DayLengthSeconds > 0 ? s.DayLengthSeconds : 1200f;

            // Shelter.
            if (habitats.Count == 0)
                list.Add(S(95, "Atmosphere", "Build a pressurised, breathable room",
                    "Shelter comes first: no room has breathable air yet. Seal a room, then fill it with oxygen and nitrogen so you can take your helmet off."));

            // Air: anything that makes oxygen.
            var makesO2 = CountLike(s, "Electroly") + CountLike(s, "IceCrusher") > 0;
            if (!makesO2 && s.Player.Present && s.Body.Known)
            {
                var o2Rate = s.Body.O2MolPerSec * Survival.SuitUseFactor;
                var airDays = o2Rate > 0 ? (Math.Max(0, s.Body.SuitO2Mol) + s.Supplies.O2Mol) / o2Rate / day : double.PositiveInfinity;
                var left = double.IsInfinity(airDays) ? "" : Invariant($" (about {airDays:0} days left)");
                list.Add(S(airDays < UrgentDays ? 93 : 76, "Atmosphere", "Plan a way to make oxygen",
                    "Your oxygen only comes from the tanks you started with" + left + ". Oxygen can be made from ice or water with the right machine: search the How-to tab when you're ready."));
            }

            // Water: anything that makes or refills drinking water.
            var makesWater = CountLike(s, "IceCrusher") + CountLike(s, "WaterBottleFiller") + CountLike(s, "WaterPurifier") > 0;
            if (!makesWater && s.Player.Present && s.Body.Known && s.Body.WaterBarsPerSec > 0)
            {
                var waterDays = (Math.Max(0, s.Player.Water) + s.Supplies.WaterBars) / s.Body.WaterBarsPerSec / day;
                list.Add(S(waterDays < UrgentDays ? 92 : 78, "Player", "Plan a water supply",
                    Invariant($"Your drinking water is only what you started with (about {waterDays:0} days left). Ice melts into water, and machines can bottle it for you: search the How-to tab when you're ready.")));
            }

            // Power: generation. Only mention storm-proofing where the weather can actually damage
            // panels (Mars/Europa/Vulcan/Venus). The Moon's SolarStorm does no damage, so there a
            // regular panel is fine out in the open.
            if (solarPanels == 0 && (deficit || generated < baseDemand))
            {
                var hasStorms = s.Weather.WorldHasStorms;
                var title = hasStorms ? "Build storm-proof solar panels" : "Build solar panels";
                var stormNote = hasStorms
                    ? " This world has storms that damage exposed panels: use heavy (storm-resistant) panels or shelter them."
                    : " This world has no storms, so regular panels are fine out in the open.";
                list.Add(S(90, "Power", title,
                    Invariant($"You have none, and all your generators together make {PowerDiagnosis.Watts(generated)}{Breakdown(generated, nets.Sum(p => p.WindW))} while the base uses {PowerDiagnosis.Watts(baseDemand)}. Solar refills your batteries every day for free.") + stormNote, "solar"));
            }
            else if (solarPanels == 0 && generated > 0)
                list.Add(S(35, "Power", "Add solar panels", "Free daytime power that keeps your batteries topped up, and a backup if the other generators stop.", "solar"));

            // Power: storage.
            if (capacity <= 0 && generated > 0)
                list.Add(S(60, "Power", "Build a station battery", "Nothing stores power yet: when generation dips, everything stops at once.", "battery"));
            else if (capacity > 0 && baseDemand > 1f)
            {
                var reserveMin = capacity / baseDemand / 60f;
                if (reserveMin < nightMinutes * 1.5f)
                    list.Add(S(70, "Power", "Add more battery storage",
                        Invariant($"Full batteries ({FormatJ(capacity)}) run the base ({PowerDiagnosis.Watts(baseDemand)}) for about {AlertEngine.FormatMinutes(reserveMin)}; a night lasts about {AlertEngine.FormatMinutes(nightMinutes)}."), "battery"));
            }

            // Power: wind turbines that barely work here.
            var turbines = nets.Sum(p => p.WindTurbines);
            var wind = nets.Sum(p => p.WindW);
            if (turbines >= 2 && wind / turbines < 20f)
                list.Add(S(50, "Power", Invariant($"Rethink your {turbines} wind turbines"),
                    Invariant($"Together they make only {PowerDiagnosis.Watts(wind)} here (thin air or low wind). Solar panels or a fuel generator would do far more with the same materials."), "solar"));

            // Solar tracking.
            if (solarPanels >= 2 && CountLike(s, "DaylightSensor") == 0)
                list.Add(S(30, "Power", "Add a daylight sensor to aim your solar panels",
                    "Panels facing the sun make much more power. A daylight sensor plus a logic/IC10 setup can turn them automatically."));

            // Filtration: not an early priority. Only once CO2 reaches the warning level (or pollutants appear).
            var hasFilter = CountLike(s, "Filtration") > 0;
            var stuffy = habitats.Where(r => r.CO2KPa > 2f || r.PollutantKPa > 0.1f).ToList();
            if (!hasFilter && stuffy.Count > 0)
                list.Add(S(45, "Atmosphere", "Build a Filtration unit",
                    Invariant($"{string.Join(", ", stuffy.Take(3).Select(r => "Room #" + r.Id))} {(stuffy.Count == 1 ? "has" : "have")} CO2 or pollutants building up and nothing removes them. Plants also eat CO2."), "filtration"));

            var uncomfortable = habitats.Any(r => r.TempK - K < 5f || r.TempK - K > 40f);
            var hasHvac = CountLike(s, "AirConditioner") + CountLike(s, "WallHeater") + CountLike(s, "WallCooler") > 0;
            if (uncomfortable && !hasHvac)
                list.Add(S(55, "Atmosphere", "Add heating or cooling",
                    "A breathable room is too cold or too hot and nothing controls its temperature. A wall heater/cooler or an air conditioner fixes that.", habitats.Any(r => r.TempK - K < 5f) ? "heating" : "cooling"));

            if (habitats.Count > 0 && CountLike(s, "GasSensor") == 0)
                list.Add(S(20, "Atmosphere", "Add a gas sensor to your main room",
                    "Lets logic and IC10 chips react on their own (open vents, start filtration) before things go wrong.", "gas-sensor"));

            // Food.
            if (s.Plants.Count == 0)
            {
                var foodDays = s.Player.Present && s.Body.Known && s.Body.FoodBarsPerSec > 0
                    ? (Math.Max(0, s.Player.Food) + s.Supplies.FoodBars) / s.Body.FoodBarsPerSec / day
                    : double.PositiveInfinity;
                var hungry = s.Player.Present && (foodDays < UrgentDays || (!s.Body.Known && s.Player.Food < 0.3f));
                var left = double.IsInfinity(foodDays) ? "" : Invariant($" Your food lasts about {foodDays:0} days.");
                list.Add(S(hungry ? 91 : 80, "Plants", "Start a greenhouse",
                    (hungry ? "You're running low on food." : "Start early: plants take a while to grow.") + left + " Hydroponics trays with grow lights give you a steady food supply, and plants turn CO2 into oxygen.", "greenhouse"));
            }

            return list.OrderByDescending(x => x.Priority).Take(MaxBuild).ToList();
        }

        static string Breakdown(float total, float wind) =>
            wind >= 1f && total - wind >= 1f ? Invariant($" ({PowerDiagnosis.Watts(total - wind)} generators + {PowerDiagnosis.Watts(wind)} wind)") : "";

        static string FormatJ(float j) => j >= 3.6e6f ? Invariant($"{j / 3.6e6f:0.0} kWh") : Invariant($"{j / 3600f:0} Wh");
    }
}
