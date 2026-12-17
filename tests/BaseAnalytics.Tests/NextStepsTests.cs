using System.Linq;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class NextStepsTests
    {
        /// <summary>Shaped like a real base: Stirling engines and weak wind, no solar, CO2 building up, hungry player.</summary>
        static Snapshot RealBase(bool withFiltration = true)
        {
            var s = new Snapshot { SimTime = 100, SunUp = false, DayLengthSeconds = 1200 };
            s.Weather.WorldHasStorms = true; // a world with storms (and wind), e.g. Mars
            s.Rooms.Add(new RoomInfo { Id = 2, Cells = 15, PressureKPa = 75.6f, O2KPa = 61.3f, CO2KPa = 8.9f, TempK = 297 });
            s.Rooms.Add(new RoomInfo { Id = 3, Cells = 22, PressureKPa = 2.2f, TempK = 230 });

            var charging = new PowerNetInfo { Id = 130526, Devices = 6, GeneratedW = 732, SupplyW = 732, UsedW = 732, ChargingW = 151_000 };
            charging.Feeds.Add(169250);
            var main = new PowerNetInfo { Id = 169250, Devices = 20, DemandW = 1680, UsedW = 1680, SupplyW = 7_000_000, Batteries = 2, StoredJ = 7_000_000, CapacityJ = 7_200_000, BatteryRateW = -2100 };
            main.FedBy.Add(130526);
            var wind = new PowerNetInfo { Id = 82297, Devices = 11, GeneratedW = 20, WindW = 20, WindTurbines = 10, DemandW = 15, UsedW = 15, SupplyW = 20 };
            s.Power.AddRange(new[] { charging, main, wind });

            s.Devices.Add(new DeviceInfo { Id = 555, Name = "Powered Vent", Error = true, Powered = false });
            s.DeviceTypes["StructureStirlingEngine"] = 3;
            s.DeviceTypes["StructureWindTurbine"] = 10;
            s.DeviceTypes["StructureBatteryLarge"] = 2;
            if (withFiltration) s.DeviceTypes["StructureFiltration"] = 1;

            for (var i = 0; i < 5; i++) s.Plants.Add(new PlantInfo { Id = 900 + i, Name = "Potato" });
            s.Player = new PlayerInfo { Present = true, Food = 0.12f, Water = 0.57f, Health = 1, HasSuit = true, SuitAirKPa = 4000, SuitBattery = 0.7f };
            return s;
        }

        static BaseState Process(Snapshot s) => new Analyzer(new Settings { HoldSeconds = 0 }).Process(s);

        [Fact]
        public void Fix_now_is_ranked_and_actionable()
        {
            var st = Process(RealBase());
            var titles = st.FixNow.Select(f => f.Title).ToList();
            Assert.Equal("Eat something (12% left)", titles[0]);
            Assert.StartsWith("Close the power gap: about 948 W more generation needed", titles[1]);
            Assert.StartsWith("Scrub CO2 in room #2 (11.8%)", titles[2]);
            Assert.Equal("Check Powered Vent with an error light", titles[3]);
            Assert.Contains("(no power)", st.FixNow[3].Why);
        }

        [Fact]
        public void Co2_advice_depends_on_whether_a_filtration_unit_exists()
        {
            var with = Process(RealBase(withFiltration: true)).FixNow.Single(f => f.Title.StartsWith("Scrub CO2"));
            Assert.Contains("isn't keeping up", with.Why);
            var without = Process(RealBase(withFiltration: false)).FixNow.Single(f => f.Title.StartsWith("Scrub CO2"));
            Assert.Contains("Build a Filtration unit", without.Why);
        }

        [Fact]
        public void Build_next_suggests_solar_first_and_flags_weak_wind()
        {
            var b = NextSteps.BuildNext(RealBase());
            Assert.Equal("Build storm-proof solar panels", b[0].Title);
            Assert.Equal("solar", b[0].GuideId);
            Assert.Contains("together make 752 W (732 W generators + 20 W wind)", b[0].Why);
            Assert.Contains(b, x => x.Title == "Rethink your 10 wind turbines" && x.Why.Contains("only 20 W"));
            // 7.2 MJ at 1.7 kW lasts over an hour, more than a 10 minute night: no battery advice.
            Assert.DoesNotContain(b, x => x.Title.Contains("battery"));
            // Plants exist, filtration exists: neither suggested.
            Assert.DoesNotContain(b, x => x.Title.Contains("greenhouse") || x.Title.Contains("Filtration"));
        }

        [Fact]
        public void Solar_suggestion_drops_storm_wording_without_damaging_weather()
        {
            var s = RealBase();
            s.Weather.WorldHasStorms = false; // e.g. the Moon: only a harmless (0-damage) SolarStorm
            var b = NextSteps.BuildNext(s);
            var solar = b.Single(x => x.Title.StartsWith("Build solar"));
            Assert.Equal("Build solar panels", solar.Title);
            Assert.Contains("no storms", solar.Why);
            Assert.DoesNotContain(b, x => x.Title.Contains("storm-proof"));
        }

        [Fact]
        public void Small_battery_bank_is_flagged()
        {
            var s = RealBase();
            var main = s.Power.Single(p => p.Id == 169250);
            main.CapacityJ = 600_000; main.StoredJ = 300_000; // ~6 min at 1.7 kW
            var b = NextSteps.BuildNext(s);
            Assert.Contains(b, x => x.Title == "Add more battery storage" && x.Why.Contains("a night lasts about 10 min"));
        }

        [Fact]
        public void Similar_problems_are_grouped_into_one_step()
        {
            var s = new Snapshot { SimTime = 0 };
            for (var i = 0; i < 3; i++)
            {
                var p = new PlantInfo { Id = i + 1, Name = "Corn" };
                p.Problems.Add("dry");
                s.Plants.Add(p);
            }
            s.Plants[0].Problems.Add("cold");
            var e = new AlertEngine(new Settings { PlantHoldSeconds = 0 });
            var active = e.Evaluate(s).active;
            var fix = Assert.Single(NextSteps.FixNow(s, active));
            Assert.Equal("Water plants", fix.Title.Replace("3 ", ""));
            Assert.Contains("3 plants", fix.Title);
            Assert.Contains("cold (1)", fix.Why);
        }

        [Fact]
        public void Healthy_new_base_gets_starter_suggestions()
        {
            var s = new Snapshot { SunUp = true };
            var b = NextSteps.BuildNext(s);
            Assert.Contains(b, x => x.Title == "Build a pressurised, breathable room");
            Assert.Contains(b, x => x.Title == "Start a greenhouse");
            Assert.Empty(NextSteps.FixNow(s, new Alert[0]));
        }

        /// <summary>A fresh start: suit, starting tanks and food/water, a generator with no fuel, no shelter yet.</summary>
        static Snapshot FreshStart()
        {
            var s = new Snapshot { SunUp = true, DayLengthSeconds = 1200 };
            s.Weather.WorldHasStorms = true; // a world with storms, e.g. Mars
            s.Player = new PlayerInfo { Present = true, HasSuit = true, Food = 1, Water = 1 };
            s.Body = new BodyInfo { Known = true, O2MolPerSec = 0.0192f, SuitO2Mol = 100, WaterBarsPerSec = 0.0005f, FoodBarsPerSec = 1f / 3600f };
            s.Supplies = new SupplyInfo { Scanned = true, O2Mol = 2500, O2Tanks = 1, WaterBars = 6, FoodBars = 17 };
            s.Power.Add(new PowerNetInfo { Id = 1, Devices = 3, DemandW = 1000 });
            s.DeviceTypes["StructureSolidFuelGenerator"] = 1;
            return s;
        }

        [Fact]
        public void Build_next_goes_shelter_power_greenhouse_water_oxygen()
        {
            var titles = NextSteps.BuildNext(FreshStart()).Select(x => x.Title).ToList();
            Assert.Equal(new[]
            {
                "Build a pressurised, breathable room",
                "Build storm-proof solar panels",
                "Start a greenhouse",
                "Plan a water supply",
                "Plan a way to make oxygen",
            }, titles);
        }

        [Fact]
        public void A_supply_running_out_soon_jumps_above_power()
        {
            var s = FreshStart();
            s.Supplies.WaterBars = 1;                                  // 2 bars / 0.0005 / 1200 = 3.3 days
            var titles = NextSteps.BuildNext(s).Select(x => x.Title).ToList();
            Assert.True(titles.IndexOf("Plan a water supply") < titles.IndexOf("Build storm-proof solar panels"));
        }

        [Fact]
        public void Greenhouse_says_to_start_early_and_how_long_food_lasts()
        {
            var g = NextSteps.BuildNext(FreshStart()).Single(x => x.Title == "Start a greenhouse");
            Assert.Contains("Start early: plants take a while to grow. Your food lasts about 54 days.", g.Why);
        }

        [Fact]
        public void Air_and_water_say_how_long_the_starting_supplies_last()
        {
            var b = NextSteps.BuildNext(FreshStart());
            Assert.Contains("about 71 days left", b.Single(x => x.Title == "Plan a way to make oxygen").Why);
            Assert.Contains("about 12 days left", b.Single(x => x.Title == "Plan a water supply").Why);   // 7 bars / 0.0005 / 1200
        }

        [Fact]
        public void Air_and_water_are_not_suggested_once_the_base_makes_them()
        {
            var s = FreshStart();
            s.DeviceTypes["StructureElectrolyzer"] = 1;
            s.DeviceTypes["StructureWaterBottleFiller"] = 1;
            var b = NextSteps.BuildNext(s);
            Assert.DoesNotContain(b, x => x.Title.Contains("oxygen") || x.Title.Contains("water supply"));
        }

        [Fact]
        public void Filtration_waits_until_co2_reaches_the_warning_level()
        {
            var s = FreshStart();
            s.Rooms.Add(new RoomInfo { Id = 1, Cells = 20, PressureKPa = 80, O2KPa = 40, CO2KPa = 1.5f, TempK = 293 });
            Assert.DoesNotContain(NextSteps.BuildNext(s), x => x.Title.Contains("Filtration"));
            s.Rooms[0].CO2KPa = 3f;
            var b = NextSteps.BuildNext(s);
            var f = b.Single(x => x.Title == "Build a Filtration unit");
            Assert.True(b.IndexOf(f) > b.FindIndex(x => x.Title == "Plan a water supply"));
        }

        [Fact]
        public void Lists_are_capped()
        {
            var s = new Snapshot();
            var alerts = Enumerable.Range(0, 20).Select(i => new Alert { Key = $"custom{i}", Title = "x", Severity = Severity.Info, Category = "Devices" }).ToList();
            Assert.Equal(NextSteps.MaxFix, NextSteps.FixNow(s, alerts).Count);
        }
    }
}
