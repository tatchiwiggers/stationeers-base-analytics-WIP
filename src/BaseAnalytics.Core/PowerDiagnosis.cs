using System;
using System.Collections.Generic;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    public enum PowerStatus { Idle, Ok, Charging, OnBatteries, Deficit, Shortage }

    public sealed class PowerVerdict
    {
        public PowerStatus Status;
        /// <summary>One plain sentence, e.g. "OK: running on batteries at night, 53 h left."</summary>
        public string Text = "";
    }

    /// <summary>Explains what one power network is doing, in words.</summary>
    public static class PowerDiagnosis
    {
        public static string StatusName(PowerStatus s) => s switch
        {
            PowerStatus.Shortage => "shortage",
            PowerStatus.Deficit => "deficit",
            PowerStatus.OnBatteries => "on batteries",
            PowerStatus.Charging => "charging",
            PowerStatus.Ok => "ok",
            _ => "idle",
        };

        public static PowerVerdict Diagnose(PowerNetInfo p, Snapshot s)
        {
            var night = !s.SunUp;
            var storm = s.Weather.Running;

            if (p.DemandW > p.SupplyW + 1f)
            {
                var why = p.SolarW < 1f && night && p.GeneratedW < 1f ? " It's night, so solar makes nothing."
                    : storm ? " A storm is cutting solar output." : "";
                return V(PowerStatus.Shortage, Invariant($"Shortage: devices want {Watts(p.DemandW)}, only {Watts(p.SupplyW)} available.{why}"));
            }

            if (p.Batteries > 0 && p.BatteryRateW < -1f)
            {
                var left = AlertEngine.FormatMinutes(p.StoredJ / -p.BatteryRateW / 60f);
                if (IsDeficit(p, s))
                    return V(PowerStatus.Deficit,
                        Invariant($"Deficit: generators feeding this network make {Watts(Upstream(p, s).generated)} but this network uses {Watts(p.DemandW)}, and no solar panels feed it. Batteries ({p.StoredRatio * 100:0}%) drain day and night, about {left} left."));
                var when = night ? " at night" : storm ? " during the storm" : "";
                return V(PowerStatus.OnBatteries,
                    Invariant($"OK: running on batteries{when} ({p.StoredRatio * 100:0}%), draining {Watts(-p.BatteryRateW)}, about {left} left."));
            }

            if (p.Batteries > 0 && p.BatteryRateW > 1f)
                return V(PowerStatus.Charging, Invariant($"OK: batteries charging at {Watts(p.BatteryRateW)} ({p.StoredRatio * 100:0}%), devices use {Watts(p.UsedW)}."));

            if (p.ChargingW > 1f)
            {
                var into = p.Feeds.Count > 0 ? Invariant($" for network #{p.Feeds[0]}") : "";
                var gen = p.GeneratedW > 0 ? Invariant($"{Watts(p.GeneratedW)} generated") : "nothing generated right now";
                return V(PowerStatus.Charging, Invariant($"OK: charging side of the batteries{into}: {gen}, devices use {Watts(p.DemandW)}."));
            }

            if (p.DemandW < 1f && p.GeneratedW < 1f)
                return V(PowerStatus.Idle, "Idle: nothing is drawing power.");

            if (p.GeneratedW + 1f >= p.DemandW)
                return V(PowerStatus.Ok, Invariant($"OK: generators make {Watts(p.GeneratedW)}, devices use {Watts(p.DemandW)}."));

            var from = p.FedBy.Count > 0 ? Invariant($" from network #{p.FedBy[0]}") : "";
            return V(PowerStatus.Ok, Invariant($"OK: supplied{from}, devices use {Watts(p.DemandW)}."));
        }

        /// <summary>Generation and solar panel count on this network and the networks feeding it directly.</summary>
        public static (float generated, int solarPanels) Upstream(PowerNetInfo p, Snapshot s)
        {
            var gen = p.GeneratedW;
            var panels = p.SolarPanels;
            foreach (var id in p.FedBy)
            {
                foreach (var other in s.Power)
                {
                    if (other.Id != id) continue;
                    gen += other.GeneratedW;
                    panels += other.SolarPanels;
                }
            }
            return (gen, panels);
        }

        /// <summary>
        /// Batteries draining while nothing that could refill them later (solar) feeds the network:
        /// waiting for daytime will not help.
        /// </summary>
        public static bool IsDeficit(PowerNetInfo p, Snapshot s)
        {
            if (p.Batteries == 0 || p.BatteryRateW >= -1f) return false;
            var (gen, panels) = Upstream(p, s);
            return panels == 0 && gen < p.DemandW;
        }

        /// <summary>The verdict for the whole base: the worst network wins.</summary>
        public static PowerVerdict Overall(Snapshot s)
        {
            PowerVerdict worst = null;
            foreach (var p in s.Power)
            {
                if (p.Devices == 0 && p.Batteries == 0) continue;
                var v = Diagnose(p, s);
                if (worst == null || Rank(v.Status) > Rank(worst.Status)) worst = v;
            }
            return worst ?? V(PowerStatus.Idle, "No power networks.");
        }

        static int Rank(PowerStatus s) => s switch
        {
            PowerStatus.Shortage => 5,
            PowerStatus.Deficit => 4,
            PowerStatus.OnBatteries => 3,
            PowerStatus.Charging => 2,
            PowerStatus.Ok => 1,
            _ => 0,
        };

        static PowerVerdict V(PowerStatus s, string t) => new PowerVerdict { Status = s, Text = t };

        public static string Watts(float w)
        {
            var a = Math.Abs(w);
            if (a >= 1_000_000) return Invariant($"{w / 1_000_000:0.0} MW");
            if (a >= 1000) return Invariant($"{w / 1000:0.0} kW");
            return Invariant($"{w:0} W");
        }
    }
}
