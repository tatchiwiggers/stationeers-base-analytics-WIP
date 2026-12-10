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

        public static string Topics(Catalog c, GameFacts f)
        {
            var w = new JsonWriter();
            w.BeginObject().Name("topics").BeginArray();
            foreach (var t in Core.Topics.All(f))
            {
                w.BeginObject().Prop("id", t.Id).Prop("title", t.Title).Prop("intro", Core.Guides.Fill(t.Intro, c));
                w.Name("sections").BeginArray();
                foreach (var s in t.Sections)
                {
                    w.BeginObject().Prop("heading", s.Heading).Name("rows").BeginArray();
                    foreach (var r in s.Rows)
                    {
                        var kit = r.Kit.Length > 0 ? r.Kit : (c.Has(r.Prefab) ? Lookup.KitOf(c, c.Get(r.Prefab)) : "");
                        var make = kit.Length > 0 && kit != r.Prefab
                            ? "Build it with " + c.NameOf(kit) + (c.HowToMake(kit) is var h && h.Length > 0 ? ". " + h : "")
                            : c.HowToMake(r.Prefab);
                        w.BeginObject().Prop("prefab", r.Prefab).Prop("name", c.NameOf(r.Prefab)).Prop("use", Core.Guides.Fill(r.Use, c))
                            .Prop("game", c.Describe(r.Prefab)).Prop("make", make).EndObject();
                    }
                    w.EndArray().EndObject();
                }
                w.EndArray();
                w.Name("tips").BeginArray();
                foreach (var tip in t.Tips) w.Value(Core.Guides.Fill(tip, c));
                w.EndArray().EndObject();
            }
            w.EndArray().EndObject();
            return w.ToString();
        }

        public static string Search(Catalog c, GameFacts f, string query)
        {
            var w = new JsonWriter();
            w.BeginObject().Prop("query", query ?? "").Prop("catalogItems", c.Count);
            w.Name("results").BeginArray();
            foreach (var r in Lookup.Search(c, query))
            {
                w.BeginObject().Prop("prefab", r.Prefab).Prop("name", r.Name).Prop("kind", r.Kind).Prop("description", r.Description)
                    .Prop("make", r.Make).Prop("kit", r.Kit).Prop("makesCount", r.MakesCount);
                w.Name("builds").BeginArray(); foreach (var b in r.Builds) w.Value(b); w.EndArray();
                w.Name("makes").BeginArray(); foreach (var m in r.Makes) w.Value(m); w.EndArray();
                w.Name("variants").BeginArray(); foreach (var v in r.Variants) w.Value(v); w.EndArray();
                w.EndObject();
            }
            w.EndArray();
            w.Name("topics").BeginArray();
            foreach (var t in Lookup.RelatedTopics(query, f)) w.Value(t);
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }

        public static string Diagnostics(BaseState st)
        {
            var w = new JsonWriter();
            w.BeginObject();
            if (st == null) { w.Prop("inWorld", false).EndObject(); return w.ToString(); }
            var checks = Core.Diagnostics.Run(st.Snapshot, st.Alerts);
            w.Prop("inWorld", true).Prop("day", st.Snapshot.Day).Prop("simTime", st.Snapshot.SimTime, 1);
            foreach (var s in new[] { CheckStatus.Pass, CheckStatus.Info, CheckStatus.Warn, CheckStatus.Fail })
                w.Prop(Core.Diagnostics.StatusName(s), checks.Count(x => x.Status == s));
            w.Name("checks").BeginArray();
            foreach (var x in checks)
                w.BeginObject().Prop("group", x.Group).Prop("title", x.Title).Prop("status", Core.Diagnostics.StatusName(x.Status))
                    .Prop("detail", x.Detail).Prop("help", x.Help).EndObject();
            w.EndArray().EndObject();
            return w.ToString();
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
            w.Name("cableLimitW").BeginObject();
            foreach (var kv in f.CableLimitW) w.Prop(kv.Key, kv.Value, 0);
            w.EndObject();
            if (!float.IsNaN(f.PipeHeatScale)) w.Prop("pipeHeatScale", f.PipeHeatScale, 4);
            if (!float.IsNaN(f.InsulatedPipeHeatScale)) w.Prop("insulatedPipeHeatScale", f.InsulatedPipeHeatScale, 4);
            w.Name("errors").BeginArray();
            foreach (var e in f.Errors) w.Value(e);
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }
    }
}
