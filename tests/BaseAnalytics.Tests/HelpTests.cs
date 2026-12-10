using System.IO;
using System.Linq;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class HelpTests
    {
        const string Streaming = @"C:\Program Files (x86)\Steam\steamapps\common\Stationeers\rocketstation_Data\StreamingAssets";
        static Catalog _real;
        static Catalog Real => _real ??= Directory.Exists(Streaming) ? Catalog.Load(Streaming) : null;

        static Snapshot Base()
        {
            var s = new Snapshot { SimTime = 100, SunUp = true, DayLengthSeconds = 1200 };
            s.Rooms.Add(new RoomInfo { Id = 1, Cells = 20, PressureKPa = 100, O2KPa = 21, TempK = 295 });
            s.Power.Add(new PowerNetInfo { Id = 7, Devices = 8, GeneratedW = 2000, SupplyW = 2000, DemandW = 900, UsedW = 900, Batteries = 1, StoredJ = 3e6f, CapacityJ = 3.6e6f });
            s.Player = new PlayerInfo { Present = true };
            return s;
        }

        [Fact]
        public void Search_finds_the_advanced_furnace_and_its_kit()
        {
            if (Real == null) return;
            var r = Lookup.Search(Real, "how do I build an advanced furnace");
            Assert.NotEmpty(r);
            Assert.Equal("StructureAdvancedFurnace", r[0].Prefab);
            Assert.Equal("Kit (Advanced Furnace)", r[0].Kit);
            Assert.StartsWith("Build it with Kit (Advanced Furnace).", r[0].Make);
            Assert.True(r[0].MakesCount > 0, "the advanced furnace should list what it makes");
            Assert.DoesNotContain(r, x => x.Prefab == "ItemKitAdvancedFurnace"); // folded into the structure
        }

        [Fact]
        public void Search_folds_shapes_and_skips_tutorial_text()
        {
            if (Real == null) return;
            var r = Lookup.Search(Real, "insulated pipe");
            Assert.Single(r, x => x.Kind == "Structure" && x.Name.StartsWith("Insulated Pipe ("));
            Assert.Contains(r, x => x.Variants.Count >= 3);
            Assert.DoesNotContain(Lookup.Search(Real, "advanced furnace"), x => x.Name.StartsWith("Build "));
        }

        [Fact]
        public void Search_shows_alloy_windows()
        {
            if (Real == null) return;
            var r = Lookup.Search(Real, "invar");
            Assert.Contains(r, x => x.Prefab == "ItemInvarIngot" && x.Make.Contains("18000-20000 kPa"));
        }

        [Fact]
        public void Descriptions_turn_links_into_names()
        {
            if (Real == null) return;
            var d = Real.Describe("StructurePipeStraight");
            Assert.Contains("Insulated Pipe (Straight)", d);
            Assert.DoesNotContain("{THING", d);
        }

        [Fact]
        public void Every_prefab_in_the_topics_exists_in_the_game()
        {
            if (Real == null) return;
            var facts = new GameFacts();
            facts.CableLimitW["superHeavy"] = 500000;
            foreach (var t in Topics.All(facts))
                foreach (var prefab in Topics.Prefabs(t))
                    Assert.True(Real.Has(prefab), $"topic '{t.Id}' uses unknown prefab {prefab}");
        }

        [Fact]
        public void Topic_rows_say_how_to_get_each_part()
        {
            if (Real == null) return;
            // Rows that name their kit must say how to make it; the rest get their kit from the prefabs in-world.
            foreach (var t in Topics.All(new GameFacts()))
                foreach (var r in t.Sections.SelectMany(s => s.Rows))
                    if (r.Kit.Length > 0 || r.Prefab.StartsWith("Item"))
                        Assert.False(string.IsNullOrEmpty(Real.HowToMake(r.Kit.Length > 0 ? r.Kit : r.Prefab)), $"{t.Id}: no recipe for {r.Kit} {r.Prefab}");
            Assert.DoesNotContain("{Structure", GuideJson.Topics(Real, new GameFacts()));
        }

        [Fact]
        public void Related_topics_match_the_question()
        {
            var f = new GameFacts();
            Assert.Contains("pipes", Lookup.RelatedTopics("insulated pipes vs regular", f));
            Assert.Contains("valves", Lookup.RelatedTopics("which valve do I need", f));
            Assert.Contains("cables", Lookup.RelatedTopics("heavy cable", f));
        }

        [Fact]
        public void Cable_limits_come_from_the_game_when_known()
        {
            var f = new GameFacts();
            Assert.Contains("5.0 kW", Topics.Cables(f).Intro);
            f.CableLimitW["normal"] = 6000;
            Assert.Contains("6.0 kW", Topics.Cables(f).Intro);
        }

        [Fact]
        public void Overloaded_cable_raises_an_alert_and_a_fix()
        {
            var s = Base();
            var net = s.Power[0];
            net.CableLimitW = 5000; net.LoadW = 4600; net.NormalCables = 3; net.HeavyCables = 40;
            var state = new Analyzer(new Settings { HoldSeconds = 0 }).Process(s);
            var alert = Assert.Single(state.Alerts, a => a.Key.StartsWith("power.cable."));
            Assert.Contains("3 normal cable piece(s)", alert.Hint);
            Assert.Contains(state.FixNow, x => x.GuideId == "topic:cables");
        }

        [Fact]
        public void Diagnostics_lists_passes_and_problems()
        {
            var s = Base();
            var net = s.Power[0];
            net.CableLimitW = 5000; net.LoadW = 1000; net.NormalCables = 10;
            var checks = Diagnostics.Run(s, new Alert[0]);
            var cable = Assert.Single(checks, c => c.Title == "Cables can carry the load");
            Assert.Equal(CheckStatus.Pass, cable.Status);
            Assert.Contains("20% used", cable.Detail);
            Assert.Contains(checks, c => c.Group == "Life support");
            Assert.All(checks, c => Assert.False(string.IsNullOrEmpty(c.Detail)));

            net.LoadW = 4900;
            cable = Diagnostics.Run(s, new Alert[0]).Single(c => c.Title == "Cables can carry the load");
            Assert.Equal(CheckStatus.Fail, cable.Status);
        }

        [Fact]
        public void Diagnostics_json_counts_statuses()
        {
            var state = new Analyzer(new Settings { HoldSeconds = 0 }).Process(Base());
            var json = GuideJson.Diagnostics(state);
            Assert.Contains("\"inWorld\":true", json);
            Assert.Contains("\"checks\":[", json);
            Assert.Contains("\"inWorld\":false", GuideJson.Diagnostics(null));
        }
    }
}
