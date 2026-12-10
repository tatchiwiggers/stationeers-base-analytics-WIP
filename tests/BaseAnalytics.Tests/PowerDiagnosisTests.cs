using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    /// <summary>
    /// Built from a real base reading: solar charges two batteries on one network, and the batteries
    /// power the base on another. The game counts "room left in the batteries" as demand on the
    /// charging side; the collector moves that into ChargingW, so none of this is a shortage.
    /// </summary>
    public class PowerDiagnosisTests
    {
        static Snapshot NightBase()
        {
            var s = new Snapshot { SimTime = 100, SunUp = false };
            var chargingSide = new PowerNetInfo
            {
                Id = 130526, Devices = 6, SupplyW = 672, UsedW = 672, GeneratedW = 672, SolarW = 0,
                DemandW = 0, ChargingW = 171_732,
            };
            chargingSide.Feeds.Add(169250);
            var baseSide = new PowerNetInfo
            {
                Id = 169250, Devices = 20, SupplyW = 7_028_943, UsedW = 1680, DemandW = 1680,
                Batteries = 2, StoredJ = 7_027_263, CapacityJ = 7_200_000, BatteryRateW = -2207,
            };
            baseSide.FedBy.Add(130526);
            s.Power.Add(chargingSide);
            s.Power.Add(baseSide);
            return s;
        }

        [Fact]
        public void Charging_side_is_not_a_shortage()
        {
            var s = NightBase();
            var v = PowerDiagnosis.Diagnose(s.Power[0], s);
            Assert.Equal(PowerStatus.Charging, v.Status);
            Assert.StartsWith("OK: charging side of the batteries for network #169250", v.Text);
        }

        [Fact]
        public void Base_side_runs_on_batteries_at_night_with_time_left()
        {
            var s = NightBase();
            var v = PowerDiagnosis.Diagnose(s.Power[1], s);
            Assert.Equal(PowerStatus.OnBatteries, v.Status);
            Assert.Contains("at night", v.Text);
            Assert.Contains("98%", v.Text);
            Assert.Contains("2.2 kW", v.Text);
            Assert.Contains("about 53 min left", v.Text); // 7.03 MJ / 2207 W = 3184 s
        }

        [Fact]
        public void Night_base_raises_no_power_alerts()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var active = e.Evaluate(NightBase()).active;
            Assert.DoesNotContain(active, a => a.Category == "Power");
        }

        [Fact]
        public void Overall_verdict_reports_the_most_important_network()
        {
            var v = PowerDiagnosis.Overall(NightBase());
            Assert.Equal(PowerStatus.OnBatteries, v.Status);
        }

        [Fact]
        public void Real_shortage_is_reported_with_the_cause()
        {
            var s = new Snapshot { SunUp = false };
            s.Power.Add(new PowerNetInfo { Id = 1, Devices = 3, SupplyW = 600, DemandW = 2100, UsedW = 600 });
            var v = PowerDiagnosis.Diagnose(s.Power[0], s);
            Assert.Equal(PowerStatus.Shortage, v.Status);
            Assert.Equal("Shortage: devices want 2.1 kW, only 600 W available. It's night, so solar makes nothing.", v.Text);
            Assert.Equal(PowerStatus.Shortage, PowerDiagnosis.Overall(s).Status);
        }

        [Fact]
        public void Generators_covering_demand_is_ok()
        {
            var s = new Snapshot { SunUp = true };
            s.Power.Add(new PowerNetInfo { Id = 1, Devices = 3, SupplyW = 1500, DemandW = 900, UsedW = 900, GeneratedW = 1500, SolarW = 1500 });
            var v = PowerDiagnosis.Diagnose(s.Power[0], s);
            Assert.Equal(PowerStatus.Ok, v.Status);
            Assert.Equal("OK: generators make 1.5 kW, devices use 900 W.", v.Text);
        }
    }
}
