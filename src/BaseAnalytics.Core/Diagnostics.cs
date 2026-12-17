using System;
using System.Collections.Generic;
using System.Linq;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    public enum CheckStatus { Pass, Info, Warn, Fail }

    public sealed class Check
    {
        public string Group = "";
        public string Title = "";
        public CheckStatus Status;
        public string Detail = "";
        /// <summary>A guide id, or "topic:{id}" for an explainer.</summary>
        public string Help = "";
    }

    /// <summary>A full checklist of the base: every check with a pass/fail line, not only the problems.</summary>
    public static class Diagnostics
    {
        public static List<Check> Run(Snapshot s, IReadOnlyList<Alert> alerts)
        {
            var list = new List<Check>();
            void Add(string group, string title, CheckStatus st, string detail, string help = "") =>
                list.Add(new Check { Group = group, Title = title, Status = st, Detail = detail, Help = help });

            List<Alert> Of(params string[] kinds) =>
                alerts.Where(a => kinds.Any(k => a.Key.StartsWith(k + ".", StringComparison.Ordinal) || a.Key == k)).ToList();

            void FromAlerts(string group, string title, string okText, string help, params string[] kinds)
            {
                var found = Of(kinds);
                if (found.Count == 0) { Add(group, title, CheckStatus.Pass, okText, help); return; }
                var worst = found.Any(a => a.Severity == Severity.Critical) ? CheckStatus.Fail : CheckStatus.Warn;
                var text = string.Join("; ", found.Take(4).Select(a => a.Title)) + (found.Count > 4 ? Invariant($"; and {found.Count - 4} more") : "");
                Add(group, title, worst, text, help);
            }

            // ---------------- power
            var nets = s.Power.Where(p => p.Devices > 0 || p.Batteries > 0).ToList();
            if (nets.Count == 0)
                Add("Power", "Power networks", CheckStatus.Info, "No powered networks yet.");
            else
            {
                var v = PowerDiagnosis.Overall(s);
                var st = v.Status switch
                {
                    PowerStatus.Shortage => CheckStatus.Fail,
                    PowerStatus.Deficit => CheckStatus.Fail,
                    PowerStatus.OnBatteries => v.Text.StartsWith("OK", StringComparison.Ordinal) ? CheckStatus.Pass : CheckStatus.Warn,
                    _ => CheckStatus.Pass,
                };
                Add("Power", "Generation covers what the base uses", st, v.Text, st == CheckStatus.Pass ? "" : "power-deficit");

                var batteryNets = nets.Where(p => p.Batteries > 0).ToList();
                var demand = batteryNets.Count > 0 ? batteryNets.Sum(p => p.DemandW) : nets.Sum(p => p.DemandW);
                var capacity = nets.Sum(p => p.CapacityJ);
                var night = s.DayLengthSeconds / 2f / 60f;
                if (capacity <= 0)
                    Add("Power", "Batteries last through the night", CheckStatus.Warn, "No batteries: when generation dips, everything stops at once.", "battery");
                else if (demand < 1f)
                    Add("Power", "Batteries last through the night", CheckStatus.Pass, Invariant($"{FormatJ(capacity)} stored capacity and almost nothing drawing from it."), "battery");
                else
                {
                    var reserve = capacity / demand / 60f;
                    Add("Power", "Batteries last through the night", reserve >= night * 1.5f ? CheckStatus.Pass : CheckStatus.Warn,
                        Invariant($"Full batteries run the base ({PowerDiagnosis.Watts(demand)}) for {AlertEngine.FormatMinutes(reserve)}; a night lasts about {AlertEngine.FormatMinutes(night)}."), "battery");
                }

                var cabled = nets.Where(p => p.CableLimitW > 0).ToList();
                if (cabled.Count == 0)
                    Add("Power", "Cables can carry the load", CheckStatus.Info, "No cable data yet.", "topic:cables");
                else
                {
                    var worst = cabled.OrderByDescending(p => p.CableUse).First();
                    var pct = worst.CableUse * 100f;
                    var st2 = worst.CableUse >= 0.95f ? CheckStatus.Fail : worst.CableUse >= 0.8f ? CheckStatus.Warn : CheckStatus.Pass;
                    var cableKind = worst.NormalCables > 0 ? "normal cable" : worst.HeavyCables > 0 ? "heavy cable" : "super-heavy cable";
                    Add("Power", "Cables can carry the load", st2,
                        Invariant($"Busiest: {PowerDiagnosis.ShortName(worst)}, {PowerDiagnosis.Watts(worst.LoadW)} flowing, its weakest piece ({cableKind}) burns above {PowerDiagnosis.Watts(worst.CableLimitW)} ({pct:0}% used)."),
                        "topic:cables");
                }

                var panels = nets.Sum(p => p.SolarPanels);
                var proof = nets.Sum(p => p.StormProofPanels);
                if (panels > 0)
                {
                    // Worlds without damaging weather (e.g. the Moon, whose SolarStorm does no damage)
                    // never put a panel at risk, so a regular panel is always fine there.
                    if (!s.Weather.WorldHasStorms)
                        Add("Power", "Solar panels survive storms", CheckStatus.Pass,
                            Invariant($"This world has no damaging storms, so all {panels} panels are safe out in the open."), "solar");
                    else
                        Add("Power", "Solar panels survive storms", proof == panels ? CheckStatus.Pass : CheckStatus.Warn,
                            proof == panels ? Invariant($"All {panels} panels are a storm-proof type.")
                                            : Invariant($"{panels - proof} of {panels} panels are a regular type: storms damage them unless they're inside a sealed, pressurised room."),
                            "solar");
                }
                FromAlerts("Power", "Battery charge", "Batteries are not running low.", "battery", "power.batteryLow", "power.emptySoon");
            }

            // ---------------- life support
            var habitats = s.Rooms.Where(r => r.IsHabitat).ToList();
            Add("Life support", "A breathable room exists", habitats.Count > 0 ? CheckStatus.Pass : CheckStatus.Fail,
                habitats.Count > 0 ? Invariant($"{habitats.Count} breathable room(s).") : "No room has breathable air yet.");
            if (habitats.Count > 0)
            {
                FromAlerts("Life support", "Air is safe to breathe", Invariant($"Oxygen, CO2 and toxic gases are fine in all {habitats.Count} breathable room(s)."), "filtration",
                    "room.lowO2", "room.highCO2", "room.pollutant", "room.n2o", "room.volatiles");
                FromAlerts("Life support", "Room temperature", "All breathable rooms are between 5 and 40 °C.", "",
                    "room.cold", "room.hot");
                var filters = NextSteps.CountLike(s, "Filtration");
                Add("Life support", "Something removes CO2", filters > 0 ? CheckStatus.Pass : CheckStatus.Warn,
                    filters > 0 ? Invariant($"{filters} filtration unit(s).") : "No filtration unit: CO2 from breathing builds up over time.", "filtration");
            }
            FromAlerts("Life support", "Pressure and leaks", "No leaks or pressure problems in rooms.", "", "room.lowP", "room.highP", "room.leak");
            FromAlerts("Life support", "No fires", "No fires.", "", "room.fire");

            // ---------------- pipes
            if (s.Pipes.Count == 0)
                Add("Pipes", "Pipe networks", CheckStatus.Info, "No pipe networks yet.", "topic:pipes");
            else
            {
                FromAlerts("Pipes", "No burst pipes", Invariant($"All {s.Pipes.Sum(p => p.PipeCount)} pipe pieces are intact."), "topic:pipes", "pipe.burst");
                var worst = s.Pipes.Where(p => p.MaxPressureKPa > 0).OrderByDescending(p => p.PressureKPa / p.MaxPressureKPa).FirstOrDefault();
                FromAlerts("Pipes", "Pressure within pipe limits",
                    worst == null ? "All pipes are within their limits." : Invariant($"Highest: {worst.PressureKPa:N0} kPa on network #{worst.Id} (limit {worst.MaxPressureKPa:N0} kPa)."),
                    "topic:pipes", "pipe.stressed");
                FromAlerts("Pipes", "No liquid in gas pipes", "No gas pipe is collecting liquid.", "topic:pipes", "pipe.liquid");
                FromAlerts("Pipes", "No damaged pipes", "No damaged pipes.", "topic:pipes", "pipe.damaged");
            }

            // ---------------- devices
            var unpowered = s.Devices.Count(d => !d.Powered);
            FromAlerts("Devices", "Devices working", Invariant($"No device shows an error ({s.DeviceCount} devices)."), unpowered > 0 ? "power-check" : "", "device.error");
            FromAlerts("Devices", "Nothing broken or damaged", "No broken or damaged devices.", "", "device.broken", "device.damaged");

            // ---------------- you and food
            if (s.Player.Present)
                FromAlerts("You", "Food, water and health", "Fed, watered and healthy.", "", "player.food", "player.water", "player.health");
            if (s.Player.Present && s.Player.HasSuit)
                FromAlerts("You", "Suit air and battery", "Suit air and battery are fine.", "", "player.suitAir", "player.suitBattery");
            if (s.Plants.Count == 0)
                Add("You", "Food supply", CheckStatus.Info, "No plants growing yet.", "greenhouse");
            else
                FromAlerts("You", "Plants healthy", Invariant($"All {s.Plants.Count} plants are fine."), "greenhouse", "plant.dead", "plant.stress");

            return list;
        }

        public static string StatusName(CheckStatus st) => st switch
        {
            CheckStatus.Pass => "pass",
            CheckStatus.Info => "info",
            CheckStatus.Warn => "warn",
            _ => "fail",
        };

        static string FormatJ(float j) => j >= 3.6e6f ? Invariant($"{j / 3.6e6f:0.0} kWh") : Invariant($"{j / 3600f:0} Wh");
    }
}
