using System.Linq;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class WhereTests
    {
        static PlayerInfo At(float x, float y, float z) => new PlayerInfo { Present = true, Pos = new Vec3(x, y, z) };

        [Theory]
        [InlineData(0, 10, "north")]
        [InlineData(10, 0, "east")]
        [InlineData(0, -10, "south")]
        [InlineData(-10, 0, "west")]
        [InlineData(10, 10, "north-east")]
        [InlineData(-10, -10, "south-west")]
        public void Direction_follows_the_game_grid(float dx, float dz, string expected)
        {
            Assert.Equal(expected, Where.Direction(dx, dz));
        }

        [Fact]
        public void Describe_gives_distance_direction_and_height()
        {
            var text = Where.Describe(new Vec3(10, -5, 10), At(0, 0, 0));
            Assert.Equal("14 m north-east of you, 5 m below you", text);
        }

        [Fact]
        public void Describe_close_by_says_next_to_you()
        {
            Assert.Equal("right next to you", Where.Describe(new Vec3(1, 0, 1), At(0, 0, 0)));
            Assert.Equal("6 m above you", Where.Describe(new Vec3(0, 6, 0), At(0, 0, 0)));
        }

        [Fact]
        public void Describe_without_player_gives_coordinates()
        {
            Assert.Equal("at 12, 3, -40", Where.Describe(new Vec3(12, 3, -40), new PlayerInfo { Present = false }));
        }

        [Fact]
        public void Group_counts_repeated_names()
        {
            Assert.Equal("Main bank, 2× Station Battery", Where.Group(new[] { "Main bank", "Station Battery", "Station Battery" }));
            Assert.Equal("A, B +2 more", Where.Group(new[] { "A", "B", "C", "D" }, 2));
        }

        static PowerNetInfo Bank() => new PowerNetInfo
        {
            Id = 42, Devices = 4, Batteries = 2, StoredJ = 300_000, CapacityJ = 3_600_000,
            BatteryRateW = -1000, SupplyW = 1000, DemandW = 1000,
            BatteryUnits =
            {
                new BatteryUnit { Id = 1, Name = "Main bank", Labeled = true, Pos = new Vec3(5, 0, 5), StoredJ = 200_000, CapacityJ = 1_800_000 },
                new BatteryUnit { Id = 2, Name = "Station Battery", Pos = new Vec3(6, 0, 5), StoredJ = 100_000, CapacityJ = 1_800_000 },
            },
        };

        [Fact]
        public void Network_is_named_after_its_batteries()
        {
            var p = Bank();
            Assert.Equal("Power network with Main bank, Station Battery (#42)", PowerDiagnosis.NetName(p));
            Assert.Equal("the network with Main bank, Station Battery", PowerDiagnosis.ShortName(p));
            Assert.Equal("Power network #7", PowerDiagnosis.NetName(new PowerNetInfo { Id = 7 }));
        }

        [Fact]
        public void Battery_list_names_each_battery_emptiest_first()
        {
            Assert.Equal("Station Battery 6%, Main bank 11%", PowerDiagnosis.BatteryList(Bank()));
        }

        [Fact]
        public void Battery_alerts_say_which_battery_and_where()
        {
            var e = new AlertEngine(new Settings { HoldSeconds = 0 });
            var s = new Snapshot { SimTime = 0, SunUp = false };
            s.Power.Add(Bank());
            var active = e.Evaluate(s).active;
            var empty = Assert.Single(active, a => a.Key == "power.emptySoon.42");
            Assert.Contains("Main bank", empty.Title + empty.Hint);
            Assert.Contains("Station Battery 6%", empty.Hint);
            Assert.True(empty.HasPos);
            Assert.Equal(5, empty.Pos.X);
        }
    }
}
