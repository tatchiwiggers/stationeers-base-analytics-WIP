using System.Linq;
using System.Text.Json;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class SurvivalTests
    {
        // Game rules at normal difficulty, 0.5 s ticks: a food bar lasts 1 h; a water bar lasts
        // 1800 / (0.75 x (1 + 0.2)) = 2000 s at 20 °C.
        const float FoodPerSec = 1f / 3600f;
        const float WaterPerSec = 0.75f / 1800f * 1.2f;

        static Snapshot Snap(double t = 0)
        {
            var s = new Snapshot { SimTime = t, DayLengthSeconds = 1200 };
            s.Player.Present = true; s.Player.HasSuit = true;
            s.Player.Food = 0.5f; s.Player.Water = 0.5f;
            s.Body = new BodyInfo
            {
                Known = true, FoodBarsPerSec = FoodPerSec, WaterBarsPerSec = WaterPerSec, ThirstTempC = 20,
                SuitO2Mol = 10, O2MolPerSec = 0.0192f, BreathingFromTank = false,
                SanitationOn = true, Waste = 0.1f, Hygiene = 1f, HygienePerSec = 0, Mood = 1f,
            };
            s.Supplies = new SupplyInfo { Scanned = true, FoodBars = 2, FoodItems = 4, WaterBars = 1, WaterItems = 2, Toilets = 1, Showers = 1 };
            return s;
        }

        static Need Get(System.Collections.Generic.List<Need> list, string key) => Assert.Single(list, n => n.Key == key);

        [Fact]
        public void Food_and_water_count_the_body_plus_supplies()
        {
            var needs = new Survival().Evaluate(Snap());
            var food = Get(needs, "food");
            Assert.Equal(9000, food.Seconds.Value, 0);            // (0.5 + 2) bars x 3600 s
            Assert.Equal("7.5 days (2.5 h of play)", food.Value);
            Assert.Equal("ok", food.Status);
            Assert.Contains("4 food items", food.Detail);
            Assert.Contains("(all within 60 m)", food.Detail);

            var water = Get(needs, "water");
            Assert.Equal(3000, water.Seconds.Value, 0);           // (0.5 + 1) bars x 2000 s
            Assert.Equal("2.5 days (50 min of play)", water.Value);
        }

        [Fact]
        public void Food_lists_what_was_counted_and_where()
        {
            var s = Snap();
            s.Supplies.FoodItems = 18; s.Supplies.CarriedFood = 12;
            s.Supplies.FoodKinds = new System.Collections.Generic.Dictionary<string, int> { ["Cereal Bar"] = 12, ["Canned Food"] = 6 };
            var food = Get(new Survival().Evaluate(s), "food");
            Assert.Contains("18 food items (12 carried, 6 nearby): 12× Cereal Bar, 6× Canned Food.", food.Detail);
        }

        [Fact]
        public void Portable_tanks_and_stored_water_are_mentioned()
        {
            var sv = new Survival();
            Need air = null, water = null;
            for (var t = 0; t <= 40; t += 2)
            {
                var s = Snap(t);
                s.Body.BreathingFromTank = true; s.Body.SuitO2Mol = 10f - 0.02f * t;
                s.Supplies.O2Tanks = 1; s.Supplies.O2Mol = 300; s.Supplies.TankWaterL = 90;
                var needs = sv.Evaluate(s);
                air = Get(needs, "air"); water = Get(needs, "water");
            }
            Assert.Contains("plus 1 portable tank (refill your suit tank from it)", air.Detail);
            Assert.DoesNotContain("canister", air.Detail);
            Assert.Equal((9.2 + 300) / 0.02, air.Seconds.Value, 0);
            Assert.Contains("Not counted: 90 L of water", water.Detail);
        }

        [Fact]
        public void Short_supplies_turn_yellow_then_red()
        {
            var s = Snap();
            s.Supplies.WaterBars = 0; s.Player.Water = 0.5f;        // 1000 s = 0.8 days
            Assert.Equal("bad", Get(new Survival().Evaluate(s), "water").Status);
            s.Supplies.WaterBars = 0.5f;                             // 2000 s = 1.7 days
            Assert.Equal("warn", Get(new Survival().Evaluate(s), "water").Status);
        }

        [Fact]
        public void Heat_is_explained_for_water()
        {
            var s = Snap(); s.Body.ThirstTempC = 40;
            Assert.Contains("thirsty faster", Get(new Survival().Evaluate(s), "water").Detail);
        }

        [Fact]
        public void Air_uses_the_measured_tank_rate_while_breathing_from_it()
        {
            var sv = new Survival();
            Need air = null;
            for (var t = 0; t <= 120; t += 2)
            {
                var s = Snap(t);
                s.Body.BreathingFromTank = true;
                s.Body.SuitO2Mol = 10f - 0.01f * t;                  // 0.01 mol/s measured
                air = Get(sv.Evaluate(s), "air");
            }
            Assert.Equal((10 - 1.2) / 0.01, air.Seconds.Value, 0);
            Assert.Contains("rate your suit uses it now", air.Detail);
        }

        [Fact]
        public void Air_shows_an_estimate_in_days_until_the_tank_rate_is_known()
        {
            var sv = new Survival();
            var s = Snap(0); s.Body.BreathingFromTank = true;
            s.Supplies.O2Mol = 2500; s.Supplies.O2Tanks = 1;
            var air = Get(sv.Evaluate(s), "air");
            Assert.Equal(2510 / (0.0192 * Survival.SuitUseFactor), air.Seconds.Value, 0);
            Assert.StartsWith("about ", air.Value);
            Assert.Contains("days", air.Value);
            Assert.Contains("measuring how fast", air.Detail);
        }

        [Fact]
        public void Air_with_helmet_open_keeps_the_last_measured_rate()
        {
            var sv = new Survival();
            for (var t = 0; t <= 40; t += 2)
            {
                var s = Snap(t); s.Body.BreathingFromTank = true; s.Body.SuitO2Mol = 10f - 0.02f * t;
                sv.Evaluate(s);
            }
            var open = Snap(50); open.Body.SuitO2Mol = 9.2f;    // helmet open: tank not draining
            var air = Get(sv.Evaluate(open), "air");
            Assert.Contains("isn't being used", air.Detail);
            Assert.Equal(9.2 / 0.02, air.Seconds.Value, 0);
            Assert.Equal("bad", air.Status);                     // 0.4 days is still short, helmet open or not
        }

        [Fact]
        public void Air_without_any_measurement_and_helmet_open_still_shows_days()
        {
            var s = Snap(); s.Supplies.O2Mol = 2500; s.Supplies.O2Tanks = 1;
            var air = Get(new Survival().Evaluate(s), "air");
            Assert.Equal("ok", air.Status);
            Assert.StartsWith("about ", air.Value);
            Assert.Contains("close your helmet", air.Detail);
        }

        [Fact]
        public void Toilet_measures_how_fast_it_fills()
        {
            var sv = new Survival();
            Need toilet = null;
            for (var t = 0; t <= 120; t += 2)
            {
                var s = Snap(t);
                s.Body.Waste = 0.3f + 0.0005f * t;
                s.Supplies.Toilets = 0;
                toilet = Get(sv.Evaluate(s), "toilet");
            }
            Assert.Equal((1 - 0.36) / 0.0005, toilet.Seconds.Value, 0);
            Assert.StartsWith("36% full · full in", toilet.Value);
            Assert.Contains("don't have a toilet", toilet.Detail);
        }

        [Fact]
        public void Toilet_restarts_the_rate_after_using_it()
        {
            var t = new RateTracker(rising: true);
            t.Add(0, 0.5f); t.Add(100, 0.6f);
            Assert.True(t.Slope() > 0);
            t.Add(102, 0.0f);                                        // flushed
            Assert.Equal(0, t.Slope());
        }

        [Fact]
        public void Accident_and_sanitation_off()
        {
            var s = Snap(); s.Body.Soiled = true;
            var toilet = Get(new Survival().Evaluate(s), "toilet");
            Assert.Equal("bad", toilet.Status);
            Assert.Contains("shower", toilet.Detail);

            s = Snap(); s.Body.SanitationOn = false;
            Assert.DoesNotContain(new Survival().Evaluate(s), n => n.Key == "toilet");
        }

        [Fact]
        public void Hygiene_and_mood()
        {
            var s = Snap();
            s.Body.Hygiene = 0.45f; s.Body.HygienePerSec = -0.0001f; s.Supplies.Showers = 0;
            s.Body.Mood = 0.2f; s.Body.MoodPerSec = -0.0001f;
            var needs = new Survival().Evaluate(s);
            var hy = Get(needs, "hygiene");
            Assert.Equal("warn", hy.Status);
            Assert.Equal(2000, hy.Seconds.Value, 0);                 // (0.45 - 0.25) / 0.0001
            Assert.Contains("Wearing a suit", hy.Detail);
            Assert.Contains("don't have a shower", hy.Detail);
            var mood = Get(needs, "mood");
            Assert.Equal("bad", mood.Status);
            Assert.Contains("10% faster", mood.Detail);
            Assert.Contains("10% faster", Get(needs, "food").Detail);
        }

        [Fact]
        public void Nothing_shown_without_a_player()
        {
            var s = Snap(); s.Player.Present = false;
            Assert.Empty(new Survival().Evaluate(s));
        }

        [Fact]
        public void Needs_are_in_the_state_json()
        {
            var st = new Analyzer(new Settings { HoldSeconds = 0 }).Process(Snap());
            using var doc = JsonDocument.Parse(StateJson.State(st, "1.3.0"));
            var needs = doc.RootElement.GetProperty("needs");
            Assert.Equal(6, needs.GetArrayLength());
            Assert.Equal("air", needs[0].GetProperty("key").GetString());
            Assert.True(doc.RootElement.GetProperty("supplies").GetProperty("scanned").GetBoolean());
        }
    }
}
