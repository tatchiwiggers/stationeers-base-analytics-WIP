using System.Linq;
using System.Text.Json;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class AirlockTests
    {
        // An airlock of 8 cells (2 m each) = 64 000 L. Pipe network volume: 10 pipes x 10 L.
        static AirlockInfo Lock(string state, float pressure, float pipeKPa, float pipeL = 100f, float volumeL = 64000f, string flow = "Max", bool powered = true) => new AirlockInfo
        {
            Id = 7, Name = "Console", State = state, PressureKPa = pressure, VolumeL = volumeL, AirTempK = 293.15f,
            Vents =
            {
                new AirlockVent { Id = 70, Name = "Active Vent", On = true, Powered = powered, Outward = true, Flow = flow,
                    PipeId = 5, PipeKPa = pipeKPa, PipeVolumeL = pipeL, PipeTempK = 293.15f },
            },
        };

        [Fact]
        public void Supply_is_counted_as_pressure_in_the_airlock()
        {
            // 6 400 kPa in 1 000 L of pipe, spread over a 64 000 L airlock = 100 kPa: just short of the
            // 100.3 kPa (99% of one atmosphere) the game waits for. 6 500 kPa is enough.
            var r = AirlockCheck.Assess(Lock("Depressurized", 0f, 6400f, pipeL: 1000f));
            Assert.True(r.Known);
            Assert.Equal(100f, r.SupplyKPa, 1);
            Assert.False(r.Enough);
            Assert.True(AirlockCheck.Assess(Lock("Depressurized", 0f, 6500f, pipeL: 1000f)).Enough);
        }

        [Fact]
        public void Recycling_airlock_at_full_pressure_is_fine_with_an_empty_pipe()
        {
            // The air is in the airlock now; it goes back into the pipe when it cycles.
            var r = AirlockCheck.Assess(Lock("Pressurized", 101f, 0f));
            Assert.True(r.Enough);
            Assert.Empty(AirlockCheck.Alerts(Lock("Pressurized", 101f, 0f)));
        }

        [Fact]
        public void Short_supply_warns_before_you_cycle()
        {
            var a = Lock("Depressurized", 0f, 1700f, pipeL: 1000f); // enough for about 27 kPa
            var alert = Assert.Single(AirlockCheck.Alerts(a));
            Assert.Equal("short", alert.key);
            Assert.Equal(Severity.Warning, alert.sev);
            Assert.Contains("enough for 27 of 100 kPa", alert.title);
            Assert.Contains("pipe #5", alert.hint);
        }

        [Fact]
        public void Stuck_pressurizing_is_critical_and_says_where_it_stopped()
        {
            var a = Lock("Pressurizing", 27f, 0.5f, flow: "OutwardsVeryLimited");
            var alert = Assert.Single(AirlockCheck.Alerts(a));
            Assert.Equal("stalled", alert.key);
            Assert.Equal(Severity.Critical, alert.sev);
            Assert.Contains("stuck at 27 of 100 kPa", alert.title);
        }

        [Fact]
        public void Unknown_size_still_catches_a_starved_vent()
        {
            // Size not measured yet (a door was open), but the game's own flow light says the pipe is empty.
            var a = Lock("Pressurizing", 27f, 0.5f, volumeL: 0f, flow: "OutwardsVeryLimited");
            Assert.False(AirlockCheck.Assess(a).Known);
            Assert.Equal("stalled", Assert.Single(AirlockCheck.Alerts(a)).key);
        }

        [Fact]
        public void Unpowered_vent_while_pressurizing_is_critical_and_blames_power_first()
        {
            // Plenty of air in the pipe, but the vent has no power: nothing moves (the player's base, Dec 2026).
            var a = Lock("Pressurizing", 10f, 9000f, pipeL: 1000f, powered: false);
            var alert = Assert.Single(AirlockCheck.Alerts(a));
            Assert.Equal("stalled", alert.key);
            Assert.Equal(Severity.Critical, alert.sev);
            Assert.Contains("isn't pressurizing: stuck at 10 of 100 kPa", alert.title);
            Assert.StartsWith("Its vent (Active Vent) has no power", alert.hint);
        }

        [Fact]
        public void Unpowered_vent_at_rest_warns_before_you_need_it()
        {
            var a = Lock("Pressurized", 101f, 0f, powered: false);
            var alert = Assert.Single(AirlockCheck.Alerts(a));
            Assert.Equal("power", alert.key);
            Assert.Equal(Severity.Warning, alert.sev);
        }

        [Fact]
        public void Pressure_not_rising_for_ten_seconds_counts_as_stuck()
        {
            // Air and power look fine, but it isn't getting anywhere (a gap in the walls, a vent facing outside...).
            var a = Lock("Pressurizing", 40f, 9000f, pipeL: 1000f);
            a.StuckSeconds = 4f;
            Assert.Empty(AirlockCheck.Alerts(a));
            a.StuckSeconds = 10f;
            var alert = Assert.Single(AirlockCheck.Alerts(a));
            Assert.Equal("stalled", alert.key);
            Assert.StartsWith("The pressure stopped rising", alert.hint);
        }

        [Fact]
        public void Advanced_airlock_only_counts_the_side_that_fills()
        {
            var a = Lock("PressurizingInternal", 0f, 0f);
            a.Advanced = true;
            a.Vents[0].Fills = false; // the exterior vent's pipe doesn't count
            a.Vents.Add(new AirlockVent { Id = 71, Fills = true, On = true, Powered = true, PipeId = 6, PipeKPa = 9000f, PipeVolumeL = 1000f, PipeTempK = 293.15f });
            var r = AirlockCheck.Assess(a);
            Assert.Single(r.Pipes);
            Assert.True(r.Enough);
        }

        [Fact]
        public void Alert_engine_raises_it_under_atmosphere_with_a_hidden_fix()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = new Snapshot { SimTime = 0 };
            s.Airlocks.Add(Lock("Pressurizing", 27f, 0.5f, flow: "OutwardsVeryLimited"));
            var a = Assert.Single(e.Evaluate(s).active);
            Assert.Equal("airlock.stalled.7", a.Key);
            Assert.Equal("Atmosphere", a.Category);

            var json = JsonDocument.Parse(StateJson.State(new BaseState { Snapshot = s, Alerts = { a } }, "test")).RootElement;
            var al = json.GetProperty("airlocks")[0];
            Assert.False(al.GetProperty("ok").GetBoolean());
            Assert.Contains("pressure regulator", al.GetProperty("fix").GetString());
        }

        [Fact]
        public void Fix_now_item_has_a_stable_key_and_ranks_high()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = new Snapshot { SimTime = 0 };
            s.Airlocks.Add(Lock("Pressurizing", 27f, 0.5f, flow: "OutwardsVeryLimited"));
            var fix = Assert.Single(NextSteps.FixNow(s, e.Evaluate(s).active));
            Assert.Equal("airlock.stalled", fix.Key);
            Assert.True(fix.Priority >= 80);
        }

        [Fact]
        public void Labeled_console_uses_its_name()
        {
            var a = Lock("Pressurized", 101f, 0f);
            Assert.Equal("Airlock #7", AirlockCheck.Name(a));
            a.Name = "North lock"; a.Labeled = true;
            Assert.Equal("Airlock \"North lock\"", AirlockCheck.Name(a));
        }
    }
}
