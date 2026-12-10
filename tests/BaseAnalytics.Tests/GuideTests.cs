using System.IO;
using System.Linq;
using BaseAnalytics.Core;
using Xunit;

namespace BaseAnalytics.Tests
{
    public class GuideTests
    {
        // The player's own install; tests that need it pass trivially when it is missing (e.g. CI).
        const string Streaming = @"C:\Program Files (x86)\Steam\steamapps\common\Stationeers\rocketstation_Data\StreamingAssets";
        static Catalog _real;
        static Catalog Real => _real ??= Directory.Exists(Streaming) ? Catalog.Load(Streaming) : null;

        [Fact]
        public void Heavy_solar_kit_comes_from_the_electronics_printer()
        {
            if (Real == null) return;
            var kit = Real.Get("ItemKitSolarPanelBasicReinforced");
            Assert.Equal("Electronics Printer", kit.MadeIn);
            Assert.Equal("TierTwo", kit.Tier);
            Assert.Contains(kit.Ingredients, i => i.material == "Invar");
        }

        [Fact]
        public void Invar_shows_its_furnace_window()
        {
            if (Real == null) return;
            var how = Real.HowToMake("ItemInvarIngot");
            Assert.Contains("Furnace", how);
            Assert.Contains("1200-1500 K", how);
            Assert.Contains("18000-20000 kPa", how);
        }

        [Fact]
        public void Every_prefab_in_the_guides_exists_in_the_game()
        {
            if (Real == null) return;
            foreach (var glassPasses in new bool?[] { null, true, false })
            {
                var facts = FactsWith(glassPasses);
                foreach (var g in Guides.All(facts))
                    foreach (var prefab in Guides.Prefabs(g))
                        Assert.True(Real.Has(prefab), $"guide '{g.Id}' uses unknown prefab {prefab}");
            }
        }

        [Fact]
        public void Rendered_guides_have_no_leftover_tokens()
        {
            if (Real == null) return;
            var json = GuideJson.All(Real, FactsWith(true));
            Assert.DoesNotContain("{Item", json);
            Assert.DoesNotContain("{Structure", json);
            Assert.Contains("\"id\":\"solar\"", json);
        }

        [Fact]
        public void Every_guide_id_used_by_suggestions_exists()
        {
            var ids = Guides.All(new GameFacts()).Select(g => g.Id).ToHashSet();
            foreach (var id in new[] { "solar", "battery", "filtration", "filtration-check", "greenhouse", "heating", "cooling", "power-check", "power-deficit", "gas-sensor" })
                Assert.Contains(id, ids);
        }

        [Fact]
        public void Guides_work_without_game_data()
        {
            var json = GuideJson.All(Catalog.Empty, new GameFacts());
            Assert.Contains("\"guides\":[", json);
            var facts = GuideJson.Facts(Catalog.Empty, new GameFacts());
            Assert.Contains("\"someGlassPassesSun\":null", facts);
        }

        static GameFacts FactsWith(bool? glassPasses)
        {
            var f = new GameFacts { Loaded = glassPasses.HasValue };
            f.SolarPanels.Add(new SolarPanelFact { Prefab = "StructureSolarPanelReinforced", WeatherDamageScale = 0 });
            if (glassPasses.HasValue)
                f.Windows.Add(new WindowFact { Prefab = "StructureCompositeWindow", BlocksSun = !glassPasses.Value });
            return f;
        }
    }
}
