using System.Linq;

namespace BaseAnalytics.Core
{
    /// <summary>JSON for /api/guides and /api/facts: guides with names, kits and recipes filled in from the game data.</summary>
    public static class GuideJson
    {
        public static string All(Catalog c, GameFacts f)
        {
            var w = new JsonWriter();
            w.BeginObject();
            w.Prop("catalogItems", c.Count);
            w.Prop("factsLoaded", f.Loaded);
            w.Name("guides").BeginArray();
            foreach (var g in Guides.All(f)) Guide(w, g, c);
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }

        static void Guide(JsonWriter w, Guide g, Catalog c)
        {
            w.BeginObject().Prop("id", g.Id).Prop("title", g.Title).Prop("goal", Core.Guides.Fill(g.Goal, c));
            w.Name("parts").BeginArray();
            foreach (var p in g.Parts)
            {
                var item = c.Has(p.Prefab) ? c.Get(p.Prefab) : null;
                w.BeginObject().Prop("prefab", p.Prefab).Prop("name", c.NameOf(p.Prefab)).Prop("qty", p.Qty)
                    .Prop("role", Core.Guides.Fill(p.Role, c)).Prop("make", c.HowToMake(p.Prefab));
                if (item != null && item.Builds.Count > 0)
                {
                    w.Name("builds").BeginArray();
                    foreach (var b in item.Builds.Take(8)) w.Value(c.NameOf(b));
                    w.EndArray();
                }
                w.EndObject();
            }
            w.EndArray();
            w.Name("steps").BeginArray();
            foreach (var s in g.Steps) w.Value(Core.Guides.Fill(s, c));
            w.EndArray();
            w.Name("tips").BeginArray();
            foreach (var t in g.Tips) w.Value(Core.Guides.Fill(t, c));
            w.EndArray();
            w.EndObject();
        }

        public static string Facts(Catalog c, GameFacts f)
        {
            var w = new JsonWriter();
            w.BeginObject();
            w.Prop("loaded", f.Loaded);
            w.Prop("catalogItems", c.Count);
            w.Name("someGlassPassesSun");
            if (f.SomeGlassPassesSun.HasValue) w.Value(f.SomeGlassPassesSun.Value); else w.Value((string)null);
            w.Name("solarPanels").BeginArray();
            foreach (var p in f.SolarPanels)
                w.BeginObject().Prop("prefab", p.Prefab).Prop("name", c.NameOf(p.Prefab)).Prop("weatherDamageScale", p.WeatherDamageScale, 3)
                    .Prop("stormProof", p.StormProof).Prop("kit", c.Has(p.Prefab) ? c.NameOf(c.Get(p.Prefab).BuiltWithKit) : "").EndObject();
            w.EndArray();
            w.Name("windows").BeginArray();
            foreach (var x in f.Windows)
            {
                w.BeginObject().Prop("prefab", x.Prefab).Prop("name", c.NameOf(x.Prefab)).Prop("blocksSun", x.BlocksSun);
                w.Name("layers").BeginArray();
                foreach (var l in x.Layers) w.Value(l);
                w.EndArray();
                w.EndObject();
            }
            w.EndArray();
            w.Name("errors").BeginArray();
            foreach (var e in f.Errors) w.Value(e);
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }
    }
}
