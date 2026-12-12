using System.Linq;
using System.Text.Json;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class AlertEngineTests
    {
        const float K = 273.15f;

        static RoomInfo Habitat(long id = 1, float o2 = 21f, float pressure = 101f, float tempC = 22f) => new RoomInfo
        {
            Id = id, Cells = 4, PressureKPa = pressure, O2KPa = o2, N2KPa = pressure - o2, TempK = tempC + K,
        };

        static Snapshot Snap(double t, params RoomInfo[] rooms)
        {
            var s = new Snapshot { SimTime = t, SunUp = true };
            s.Rooms.AddRange(rooms);
            return s;
        }

        [Fact]
        public void Healthy_base_has_no_alerts()
        {
            var e = new AlertEngine(new Settings());
            var (active, raised) = e.Evaluate(Snap(0, Habitat()));
            Assert.Empty(active);
            Assert.Empty(raised);
        }

        [Fact]
        public void Low_oxygen_waits_for_hold_time_then_raises_once()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 6 });
            Assert.Empty(e.Evaluate(Snap(0, Habitat(o2: 10))).active);
            Assert.Empty(e.Evaluate(Snap(4, Habitat(o2: 10))).active);
            var (active, raised) = e.Evaluate(Snap(6, Habitat(o2: 10)));
            var a = Assert.Single(active);
            Assert.Equal("room.lowO2.1", a.Key);
            Assert.Single(raised);
            // Still low: stays active, not raised again.
            (active, raised) = e.Evaluate(Snap(8, Habitat(o2: 9)));
            Assert.Single(active);
            Assert.Empty(raised);
            Assert.Contains("9.0", active[0].Title);
        }

        [Fact]
        public void Toxic_gases_alert_at_a_trace_but_mars_background_does_not()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var trace = Habitat(); trace.PollutantKPa = 0.024f; trace.CO2KPa = 1.5f;    // a healthy Mars base
            Assert.Empty(e.Evaluate(Snap(0, trace)).active);

            var bad = Habitat(id: 2, o2: 25); bad.PollutantKPa = 0.2f; bad.N2OKPa = 1f; bad.VolatilesKPa = 1f;
            var keys = e.Evaluate(Snap(2, bad)).active.Select(a => a.Key).ToList();
            Assert.Contains("room.pollutant.2", keys);
            Assert.Contains("room.n2o.2", keys);
            Assert.Contains("room.volatiles.2", keys);
        }

        [Fact]
        public void Power_hint_does_not_blame_solar_when_there_is_none()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0); s.SunUp = false;
            s.Power.Add(new PowerNetInfo { Id = 8244, Devices = 3, DemandW = 1475, GeneratedW = 0, SupplyW = 0 });
            var a = e.Evaluate(s).active.First(x => x.Category == "Power");
            Assert.DoesNotContain("solar", a.Hint);
            Assert.Contains("have fuel and are switched on", a.Hint);
        }

        [Fact]
        public void Co2_alert_explains_the_target_range()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var r = Habitat(pressure: 77f); r.CO2KPa = 4.1f;
            var a = Assert.Single(e.Evaluate(Snap(0, r)).active);
            Assert.Equal("Room #1 CO2 high: 5.3%", a.Title);            // 4.1 of 77 kPa
            Assert.Contains("Aim for about 1.3–2.6% at this room's pressure", a.Hint);
        }

        [Fact]
        public void Alert_clears_when_condition_ends_and_is_logged()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            e.Evaluate(Snap(0, Habitat(o2: 10)));
            var (active, _) = e.Evaluate(Snap(2, Habitat(o2: 21)));
            Assert.Empty(active);
            Assert.Equal(new[] { "raised", "cleared" }, e.Log.Select(l => l.Kind));
        }

        [Fact]
        public void Brief_blip_shorter_than_hold_never_alerts()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 6 });
            e.Evaluate(Snap(0, Habitat(o2: 10)));
            e.Evaluate(Snap(2, Habitat(o2: 21)));
            e.Evaluate(Snap(4, Habitat(o2: 10)));
            Assert.Empty(e.Evaluate(Snap(8, Habitat(o2: 10))).active); // pending restarted at t=4
            Assert.Single(e.Evaluate(Snap(10, Habitat(o2: 10))).active);
        }

        [Fact]
        public void Vacuum_room_is_not_a_habitat_and_does_not_alert_for_oxygen()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var vacuum = new RoomInfo { Id = 2, PressureKPa = 0.5f, TempK = 200 };
            Assert.Empty(e.Evaluate(Snap(0, vacuum)).active);
        }

        [Fact]
        public void Fast_pressure_drop_is_a_leak_and_stays_visible()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 6 });
            e.Evaluate(Snap(0, Habitat(pressure: 100)));
            e.Evaluate(Snap(2, Habitat(pressure: 95)));
            var (active, raised) = e.Evaluate(Snap(4, Habitat(pressure: 70, o2: 15)));
            Assert.Contains(raised, a => a.Key == "room.leak.1" && a.Severity == Severity.Critical);
            // Pressure is now stable at a low value: the leak alert lingers for a while.
            for (var t = 6; t <= 30; t += 2) active = e.Evaluate(Snap(t, Habitat(pressure: 70, o2: 15))).active;
            Assert.Contains(active, a => a.Key == "room.leak.1");
        }

        [Fact]
        public void Slow_pressure_change_is_not_a_leak()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            for (var t = 0; t <= 60; t += 2)
            {
                var (active, _) = e.Evaluate(Snap(t, Habitat(pressure: 100 - t * 0.2f)));
                Assert.DoesNotContain(active, a => a.Key.StartsWith("room.leak"));
            }
        }

        [Fact]
        public void Fire_alerts_immediately()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 6 });
            var r = Habitat(); r.Fire = true;
            var a = Assert.Single(e.Evaluate(Snap(0, r)).active);
            Assert.Equal(Severity.Critical, a.Severity);
        }

        [Fact]
        public void Burst_pipe_is_critical_and_immediate()
        {
            var e = new AlertEngine(new Settings());
            var s = Snap(0);
            s.Pipes.Add(new PipeNetInfo { Id = 7, PipeCount = 10, Burst = 1, PressureKPa = 70000, MaxPressureKPa = 60795 });
            var a = Assert.Single(e.Evaluate(s).active);
            Assert.Equal("pipe.burst.7", a.Key);
            Assert.Equal(Severity.Critical, a.Severity);
        }

        [Fact]
        public void Liquid_in_gas_pipe_alerts_but_not_in_liquid_pipe()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0);
            s.Pipes.Add(new PipeNetInfo { Id = 1, Content = "Gas", PipeCount = 3, LiquidRatio = 0.1f });
            s.Pipes.Add(new PipeNetInfo { Id = 2, Content = "Liquid", PipeCount = 3, LiquidRatio = 0.9f });
            var a = Assert.Single(e.Evaluate(s).active);
            Assert.Equal("pipe.liquid.1", a.Key);
        }

        [Fact]
        public void Draining_battery_predicts_empty_time()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0);
            s.SunUp = false;
            // 300 kJ left, draining 1 kW -> 5 minutes. Solar panels idle at night.
            s.Power.Add(new PowerNetInfo { Id = 3, Devices = 4, Batteries = 1, SolarPanels = 4, StoredJ = 300_000, CapacityJ = 3_600_000, BatteryRateW = -1000, SupplyW = 1000, DemandW = 1000 });
            var active = e.Evaluate(s).active;
            var empty = Assert.Single(active, a => a.Key == "power.emptySoon.3");
            Assert.Contains("5 min", empty.Title);
            Assert.Contains("Night", empty.Hint);
            Assert.Contains(active, a => a.Key == "power.batteryLow.3");
        }

        [Fact]
        public void Charging_battery_does_not_alert_even_when_low()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0);
            s.Power.Add(new PowerNetInfo { Id = 3, Devices = 4, Batteries = 1, StoredJ = 100_000, CapacityJ = 3_600_000, BatteryRateW = 500, SupplyW = 2000, DemandW = 500 });
            Assert.Empty(e.Evaluate(s).active);
        }

        [Fact]
        public void Power_shortfall_is_critical()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0);
            s.Power.Add(new PowerNetInfo { Id = 9, Devices = 5, SupplyW = 500, DemandW = 2000, GeneratedW = 500 });
            var a = Assert.Single(e.Evaluate(s).active);
            Assert.Equal(Severity.Critical, a.Severity);
            Assert.Contains("2000 W needed", a.Title);
        }

        [Fact]
        public void Player_rules_only_apply_when_alive()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = Snap(0);
            s.Player = new PlayerInfo { Present = true, Food = 0.05f, Water = 0.15f, Health = 1, HasSuit = true, SuitAirKPa = 100, SuitBattery = 0.9f };
            var keys = e.Evaluate(s).active.Select(a => a.Key).ToList();
            Assert.Contains("player.food", keys);
            Assert.Contains("player.water", keys);
            Assert.Contains("player.suitAir", keys);
            Assert.DoesNotContain("player.suitBattery", keys);

            var e2 = new AlertEngine(new Settings { HoldSeconds = 0 });
            s.Player.Dead = true;
            Assert.Empty(e2.Evaluate(s).active);
        }

        [Fact]
        public void Plant_problems_use_their_own_longer_hold()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0, PlantHoldSeconds = 30 });
            Snapshot S(double t)
            {
                var s = Snap(t);
                var p = new PlantInfo { Id = 5, Name = "Potato" };
                p.Problems.Add("dry");
                s.Plants.Add(p);
                return s;
            }
            Assert.Empty(e.Evaluate(S(0)).active);
            Assert.Empty(e.Evaluate(S(20)).active);
            var a = Assert.Single(e.Evaluate(S(30)).active);
            Assert.Equal("Its tray needs water.", a.Hint);
        }

        [Fact]
        public void Alerts_are_sorted_most_severe_first()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var cold = Habitat(1, tempC: 0);
            var fire = Habitat(2); fire.Fire = true;
            var active = e.Evaluate(Snap(0, cold, fire)).active;
            Assert.Equal(Severity.Critical, active[0].Severity);
            Assert.Equal(Severity.Warning, active[^1].Severity);
        }
    }

    public class ScoreHistoryJsonTests
    {
        [Theory]
        [InlineData(100, "A")]
        [InlineData(90, "A")]
        [InlineData(89, "B")]
        [InlineData(60, "C")]
        [InlineData(40, "D")]
        [InlineData(0, "F")]
        public void Grades(int score, string grade) => Assert.Equal(grade, HealthScore.Grade(score));

        [Fact]
        public void Score_drops_with_alerts_and_never_goes_negative()
        {
            var alerts = Enumerable.Range(0, 10).Select(_ => new Alert { Severity = Severity.Critical, Category = "Power" });
            var (score, grade, cats) = HealthScore.Compute(alerts);
            Assert.Equal(0, score);
            Assert.Equal("F", grade);
            Assert.Equal(0, cats["Power"]);
            Assert.Equal(100, cats["Atmosphere"]);
        }

        [Fact]
        public void History_ring_keeps_the_newest_points_in_order()
        {
            var h = new History(3);
            for (var i = 0; i < 5; i++) h.Add(new HistoryPoint { T = i });
            Assert.Equal(new double[] { 2, 3, 4 }, h.ToArray().Select(p => p.T));
        }

        [Fact]
        public void State_json_is_valid_and_has_the_expected_shape()
        {
            var s = new Snapshot { SimTime = 10, SaveName = "My \"base\" <1>", World = "Mars", Day = 3 };
            s.Rooms.Add(new RoomInfo { Id = 1, PressureKPa = 101, O2KPa = 21, TempK = 295 });
            s.Pipes.Add(new PipeNetInfo { Id = 2, PipeCount = 1, LiquidRatio = float.NaN });
            s.Power.Add(new PowerNetInfo { Id = 3, Devices = 1, Batteries = 1, StoredJ = 1, CapacityJ = 2, BatteryRateW = -5 });
            var p = new PlantInfo { Id = 4, Name = "Corn" }; p.Problems.Add("cold"); s.Plants.Add(p);
            s.Devices.Add(new DeviceInfo { Id = 5, Name = "Pump", Error = true });
            var st = new Analyzer(new Settings { HoldSeconds = 0 }).Process(s);

            using var doc = JsonDocument.Parse(StateJson.State(st, "1.0.0"));
            var root = doc.RootElement;
            Assert.Equal("My \"base\" <1>", root.GetProperty("world").GetProperty("save").GetString());
            Assert.Equal(1, root.GetProperty("rooms").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("pipes")[0].GetProperty("liquidRatio").ValueKind);
            Assert.Equal("cold", root.GetProperty("plants")[0].GetProperty("problems")[0].GetString());
            Assert.True(root.GetProperty("alerts").GetArrayLength() > 0);
            Assert.Equal(-5, root.GetProperty("power")[0].GetProperty("rate").GetDouble());
        }

        [Fact]
        public void History_json_is_valid()
        {
            var a = new Analyzer(new Settings());
            BaseState st = null;
            for (var i = 0; i < 3; i++) st = a.Process(new Snapshot { SimTime = i * 2 });
            using var doc = JsonDocument.Parse(StateJson.History(st));
            Assert.Equal(3, doc.RootElement.GetProperty("points").GetArrayLength());
            Assert.Equal(10, doc.RootElement.GetProperty("columns").GetArrayLength());
        }
    }
}
