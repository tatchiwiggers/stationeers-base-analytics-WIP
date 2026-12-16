using System.Linq;
using System.Text.Json;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    /// <summary>
    /// Built from a real base reading: three Stirling engines charge two batteries on one network,
    /// and the batteries power the base on another. The game counts "room left in the batteries" as
    /// demand on the charging side; the collector moves that into ChargingW, so none of this is a
    /// shortage. With no solar panels anywhere, the drain is a deficit that daytime won't fix.
    /// </summary>
    public class PowerDiagnosisTests
    {
        static Snapshot TwoNetworkBase(int solarPanels)
        {
            var s = new Snapshot { SimTime = 100, SunUp = false };
            var chargingSide = new PowerNetInfo
            {
                Id = 130526, Devices = 6, SupplyW = 732, UsedW = 732, GeneratedW = 732, SolarW = 0,
                SolarPanels = solarPanels, DemandW = 0, ChargingW = 151_135,
            };
            chargingSide.Feeds.Add(169250);
            var baseSide = new PowerNetInfo
            {
                Id = 169250, Devices = 20, SupplyW = 7_048_865, UsedW = 1680, DemandW = 1680,
                Batteries = 2, StoredJ = 7_048_865, CapacityJ = 7_200_000, BatteryRateW = -2087,
            };
            baseSide.FedBy.Add(130526);
            s.Power.Add(chargingSide);
            s.Power.Add(baseSide);
            return s;
        }

        [Fact]
        public void Charging_side_is_not_a_shortage()
        {
            var s = TwoNetworkBase(solarPanels: 0);
            var v = PowerDiagnosis.Diagnose(s.Power[0], s);
            Assert.Equal(PowerStatus.Charging, v.Status);
            Assert.StartsWith("OK: charging side of the batteries for network #169250", v.Text);
        }

        [Fact]
        public void No_solar_and_generation_below_use_is_a_deficit()
        {
            var s = TwoNetworkBase(solarPanels: 0);
            var v = PowerDiagnosis.Diagnose(s.Power[1], s);
            Assert.Equal(PowerStatus.Deficit, v.Status);
            Assert.Contains("generators feeding this network make 732 W but this network uses 1.7 kW", v.Text);
            Assert.Contains("drain day and night", v.Text);
            Assert.Contains("about 56 min left", v.Text); // 7.05 MJ / 2087 W = 3378 s
            Assert.Equal(PowerStatus.Deficit, PowerDiagnosis.Overall(s).Status);
        }

        [Fact]
        public void Deficit_raises_a_warning_but_no_shortage()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var power = e.Evaluate(TwoNetworkBase(solarPanels: 0)).active.Where(a => a.Category == "Power").ToList();
            var a = Assert.Single(power);
            Assert.Equal("power.deficit.169250", a.Key);
            Assert.Equal(Severity.Warning, a.Severity);
            Assert.Contains("daytime won't refill", a.Hint);
        }

        [Fact]
        public void With_solar_panels_night_drain_is_normal()
        {
            var s = TwoNetworkBase(solarPanels: 6);
            var v = PowerDiagnosis.Diagnose(s.Power[1], s);
            Assert.Equal(PowerStatus.OnBatteries, v.Status);
            Assert.Equal("OK: running on batteries at night (98%), draining 2.1 kW, about 56 min left.", v.Text);

            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            Assert.DoesNotContain(e.Evaluate(s).active, al => al.Category == "Power");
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
            s.Power.Add(new PowerNetInfo { Id = 1, Devices = 3, SupplyW = 1500, DemandW = 900, UsedW = 900, GeneratedW = 1500, SolarW = 1500, SolarPanels = 3 });
            var v = PowerDiagnosis.Diagnose(s.Power[0], s);
            Assert.Equal(PowerStatus.Ok, v.Status);
            Assert.Equal("OK: generators make 1.5 kW, devices use 900 W.", v.Text);
        }

        [Fact]
        public void State_json_exposes_solar_and_wind_counts_for_the_buffer_card()
        {
            var s = new Snapshot { SunUp = true };
            s.Power.Add(new PowerNetInfo
            {
                Id = 1, Devices = 4, SolarW = 1800, SolarPanels = 4, StormProofPanels = 2,
                WindW = 500, WindTurbines = 1,
            });
            using var doc = JsonDocument.Parse(StateJson.State(new BaseState { Snapshot = s }, "test"));
            var net = doc.RootElement.GetProperty("power").EnumerateArray().First();
            Assert.Equal(4, net.GetProperty("solarPanels").GetInt32());
            Assert.Equal(2, net.GetProperty("stormProofPanels").GetInt32());
            Assert.Equal(500, net.GetProperty("wind").GetDouble());
            Assert.Equal(1, net.GetProperty("windTurbines").GetInt32());
        }
    }
}
