using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace BaseAnalytics.Core
{
    /// <summary>What the game says about one item: its name, where it's made and from what, and what kit builds it.</summary>
    public sealed class ItemFacts
    {
        public string Prefab = "";
        public string Name = "";
        public string Description = "";
        /// <summary>Machine that fabricates it, e.g. "Electronics Printer". Empty if not fabricated.</summary>
        public string MadeIn = "";
        /// <summary>"TierOne" (default) or "TierTwo" (needs an upgraded machine).</summary>
        public string Tier = "";
        public List<(string material, double amount)> Ingredients = new List<(string, double)>();
        /// <summary>Furnace alloys: the window the furnace atmosphere must be in. NaN when not set.</summary>
        public (double start, double stop) TempRangeK = (double.NaN, double.NaN);
        public (double start, double stop) PressureRangeKPa = (double.NaN, double.NaN);
        /// <summary>For structures: the kit item that builds it.</summary>
        public string BuiltWithKit = "";
        /// <summary>For kits: the structures it can build.</summary>
        public List<string> Builds = new List<string>();
    }

    /// <summary>
    /// Names, recipes and kit mappings read from the player's own game install at runtime.
    /// Nothing from the game is stored in the mod or the repository.
    /// </summary>
    public sealed class Catalog
    {
        readonly Dictionary<string, ItemFacts> _items = new Dictionary<string, ItemFacts>(StringComparer.Ordinal);

        public static Catalog Empty => new Catalog();

        /// <summary>Recipe file -> the machine that uses it.</summary>
        public static readonly Dictionary<string, string> Machines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["electronics.xml"] = "Electronics Printer",
            ["PipeBender.xml"] = "Hydraulic Pipe Bender",
            ["autolathe.xml"] = "Autolathe",
            ["toolmanufacturer.xml"] = "Tool Manufactory",
            ["advancedfurnace.xml"] = "Advanced Furnace",
            ["arcfurnace.xml"] = "Arc Furnace",
            ["furnace.xml"] = "Furnace",
            ["security.xml"] = "Security Printer",
            ["rocketmanufactory.xml"] = "Rocket Manufactory",
        };

        public int Count => _items.Count;

        public bool Has(string prefab) => _items.ContainsKey(prefab);

        public ItemFacts Get(string prefab)
        {
            if (!_items.TryGetValue(prefab, out var f))
                _items[prefab] = f = new ItemFacts { Prefab = prefab, Name = prefab };
            return f;
        }

        public string NameOf(string prefab) => _items.TryGetValue(prefab, out var f) ? f.Name : prefab;

        public IEnumerable<ItemFacts> Items => _items.Values;

        /// <summary>Loads english.xml and the machine recipe files from the game's StreamingAssets folder.</summary>
        public static Catalog Load(string streamingAssets)
        {
            var c = new Catalog();
            var lang = Path.Combine(streamingAssets, "Language", "english.xml");
            if (File.Exists(lang)) c.LoadNames(lang);
            var data = Path.Combine(streamingAssets, "Data");
            foreach (var kv in Machines)
            {
                var file = Path.Combine(data, kv.Key);
                if (File.Exists(file)) c.LoadRecipes(file, kv.Value);
            }
            return c;
        }

        static readonly Regex Markup = new Regex(@"\{[A-Z]+:[^;}]*;([^}]*)\}|\{[A-Z]+:([^}]*)\}", RegexOptions.Compiled);

        /// <summary>Strips the game's {THING:..}/{LINK:..;text} markup to plain text.</summary>
        public static string Plain(string s) =>
            string.IsNullOrEmpty(s) ? "" : Markup.Replace(s, m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();

        /// <summary>The game's description of a prefab with links turned into readable names.</summary>
        public string Describe(string prefab)
        {
            if (!_items.TryGetValue(prefab, out var f) || string.IsNullOrEmpty(f.Description)) return "";
            var text = Markup.Replace(f.Description, m =>
            {
                if (m.Groups[1].Success) return m.Groups[1].Value;
                var v = m.Groups[2].Value;
                return m.Value.StartsWith("{THING:", StringComparison.Ordinal) ? NameOf(v) : v;
            });
            return Regex.Replace(text, @"<[^>]+>", "").Trim();
        }

        void LoadNames(string path)
        {
            var doc = new XmlDocument();
            doc.Load(path);
            // Only the "Things" section holds items; other sections are UI text, tutorials and tips.
            var things = doc.DocumentElement?["Things"];
            if (things == null) return;
            foreach (XmlNode n in things.SelectNodes(".//*[Key]"))
            {
                var key = n["Key"]?.InnerText;
                if (string.IsNullOrEmpty(key)) continue;
                var f = Get(key);
                var name = n["Value"]?.InnerText;
                if (!string.IsNullOrEmpty(name)) f.Name = name;
                var desc = n["Description"]?.InnerText;
                if (!string.IsNullOrEmpty(desc)) f.Description = desc;
            }
        }

        static readonly HashSet<string> NotIngredients = new HashSet<string>(StringComparer.Ordinal) { "Time", "Energy" };

        void LoadRecipes(string path, string machine)
        {
            var doc = new XmlDocument();
            doc.Load(path);
            foreach (XmlNode rd in doc.SelectNodes("//RecipeData"))
            {
                var prefab = rd["PrefabName"]?.InnerText;
                var recipe = rd["Recipe"];
                if (string.IsNullOrEmpty(prefab) || recipe == null) continue;
                var f = Get(prefab);
                if (!string.IsNullOrEmpty(f.MadeIn)) continue; // first machine wins (e.g. Kit (Pipe) is in two)
                f.MadeIn = machine;
                f.Tier = rd["RecipeTier"]?.InnerText ?? "";
                foreach (XmlNode m in recipe.ChildNodes)
                {
                    if (m.NodeType != XmlNodeType.Element || NotIngredients.Contains(m.Name)) continue;
                    if (m.Name == "Temperature" || m.Name == "Pressure")
                    {
                        // Furnace alloys only form inside a temperature/pressure window.
                        var range = (Num(m["Start"]), Num(m["Stop"]));
                        if (m.Name == "Temperature") f.TempRangeK = range; else f.PressureRangeKPa = range;
                        continue;
                    }
                    if (m.HasChildNodes && m.FirstChild.NodeType == XmlNodeType.Element) continue;
                    if (double.TryParse(m.InnerText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var amount) && amount > 0)
                        f.Ingredients.Add((m.Name, amount));
                }
            }
        }

        static double Num(XmlNode n) =>
            n != null && double.TryParse(n.InnerText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

        /// <summary>Records that a kit builds these structures (read from the game's prefabs at runtime).</summary>
        public void AddKit(string kit, IEnumerable<string> structures)
        {
            var k = Get(kit);
            foreach (var s in structures)
            {
                if (!k.Builds.Contains(s)) k.Builds.Add(s);
                var st = Get(s);
                if (string.IsNullOrEmpty(st.BuiltWithKit)) st.BuiltWithKit = kit;
            }
        }

        /// <summary>"Electronics Printer: 10 Steel, 10 Invar, 2 Electrum, 10 Copper (tier two)".</summary>
        public string HowToMake(string prefab)
        {
            if (!_items.TryGetValue(prefab, out var f)) return "";
            if (string.IsNullOrEmpty(f.MadeIn))
                return string.IsNullOrEmpty(f.BuiltWithKit) ? "" : "Build with " + NameOf(f.BuiltWithKit) + (HowToMake(f.BuiltWithKit) is var k && k.Length > 0 ? " (" + k + ")" : "");
            var parts = string.Join(", ", f.Ingredients.Select(i => FormattableString.Invariant($"{i.amount:0.##} {i.material}")));
            var tier = f.Tier == "TierTwo" ? " (needs an upgraded machine)" : f.Tier == "TierThree" ? " (needs a tier-three machine)" : "";
            var window = "";
            if (!double.IsNaN(f.TempRangeK.start))
                window += " at " + Range(f.TempRangeK, "K");
            if (!double.IsNaN(f.PressureRangeKPa.start))
                window += (window.Length > 0 ? " and " : " at ") + Range(f.PressureRangeKPa, "kPa");
            return f.MadeIn + ": " + parts + window + tier;
        }

        static string Range((double start, double stop) r, string unit) =>
            r.stop >= 99999 || double.IsNaN(r.stop)
                ? FormattableString.Invariant($"{r.start:0}+ {unit}")
                : FormattableString.Invariant($"{r.start:0}-{r.stop:0} {unit}");
    }
}
