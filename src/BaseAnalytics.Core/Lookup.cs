using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BaseAnalytics.Core
{
    public sealed class LookupResult
    {
        public string Prefab = "";
        public string Name = "";
        /// <summary>Structure, Kit or Item.</summary>
        public string Kind = "";
        public string Description = "";
        /// <summary>How to get it: machine and ingredients, or the kit that builds it.</summary>
        public string Make = "";
        public string Kit = "";
        public List<string> Builds = new List<string>();
        /// <summary>For machines: what they can make.</summary>
        public List<string> Makes = new List<string>();
        public int MakesCount;
        /// <summary>Other shapes of the same thing (corner, T junction...), built the same way.</summary>
        public List<string> Variants = new List<string>();
        public int Score;
    }

    /// <summary>"How do I build X?": searches the game's own item names and recipes.</summary>
    public static class Lookup
    {
        public const int MaxResults = 8;

        public static List<LookupResult> Search(Catalog c, string query)
        {
            var q = Norm(query);
            if (q.Length < 2) return new List<LookupResult>();
            var words = q.Split(' ');
            var scored = new List<(ItemFacts item, int score)>();
            foreach (var f in c.Items)
            {
                if (string.IsNullOrEmpty(f.Name) || f.Name == f.Prefab) continue;
                if (f.Name.IndexOf("Burnt", StringComparison.Ordinal) >= 0 || f.Name.IndexOf("Wreckage", StringComparison.Ordinal) >= 0) continue;
                var n = Norm(f.Name);
                int score;
                if (n == q) score = 100;
                else if (n.StartsWith(q, StringComparison.Ordinal)) score = 80;
                else if (words.All(w => n.Contains(w))) score = 60;
                else if (words.All(w => f.Prefab.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) score = 30;
                else continue;
                score -= Math.Min(20, Math.Max(0, n.Length - q.Length) / 3);
                if (f.Prefab.StartsWith("Structure", StringComparison.Ordinal)) score += 5;
                if (IsKit(f)) score -= 2;
                scored.Add((f, score));
            }

            var top = scored.OrderByDescending(x => x.score).ThenBy(x => x.item.Name.Length).Take(MaxResults * 6).ToList();
            var shown = new HashSet<string>(top.Select(x => x.item.Prefab));
            var results = new List<LookupResult>();
            var byFamily = new Dictionary<string, LookupResult>();
            foreach (var (item, score) in top)
            {
                // A kit is shown inside the structure it builds when both matched.
                if (IsKit(item) && StructuresOf(c, item).Any(shown.Contains)) continue;
                // Shapes of one structure ("Insulated Pipe (Corner)", "(T Junction)"...) and same-named duplicates fold together.
                var family = Family(item);
                if (byFamily.TryGetValue(family, out var first))
                {
                    if (item.Name != first.Name && !first.Variants.Contains(item.Name) && first.Variants.Count < 12) first.Variants.Add(item.Name);
                    continue;
                }
                if (results.Count == MaxResults) continue;
                var r = Describe(c, item, score);
                byFamily[family] = r;
                results.Add(r);
            }
            return results;
        }

        static string Family(ItemFacts f)
        {
            if (!f.Prefab.StartsWith("Structure", StringComparison.Ordinal)) return "name:" + f.Name;
            var i = f.Name.IndexOf(" (", StringComparison.Ordinal);
            return "structure:" + (i > 0 ? f.Name.Substring(0, i) : f.Name);
        }

        public static LookupResult Describe(Catalog c, ItemFacts f, int score = 0)
        {
            var r = new LookupResult
            {
                Prefab = f.Prefab,
                Name = f.Name,
                Kind = IsKit(f) ? "Kit" : f.Prefab.StartsWith("Structure", StringComparison.Ordinal) ? "Structure" : "Item",
                Description = c.Describe(f.Prefab),
                Score = score,
            };
            var kit = r.Kind == "Structure" ? KitOf(c, f) : "";
            if (kit.Length > 0)
            {
                r.Kit = c.NameOf(kit);
                var how = c.HowToMake(kit);
                r.Make = "Build it with " + r.Kit + (how.Length > 0 ? ". " + how : "");
            }
            else r.Make = c.HowToMake(f.Prefab);
            if (r.Kind == "Kit") r.Builds = StructuresOf(c, f).Select(c.NameOf).Distinct().Take(10).ToList();

            var makes = c.Items.Where(i => i.MadeIn == f.Name).Select(i => i.Name).Distinct().OrderBy(x => x).ToList();
            r.MakesCount = makes.Count;
            r.Makes = makes.Take(15).ToList();
            return r;
        }

        static bool IsKit(ItemFacts f) => f.Name.StartsWith("Kit (", StringComparison.Ordinal) || f.Builds.Count > 0;

        /// <summary>The kit that builds a structure: from the loaded prefabs, else by the game's "Kit (Name)" naming.</summary>
        public static string KitOf(Catalog c, ItemFacts structure)
        {
            if (!string.IsNullOrEmpty(structure.BuiltWithKit)) return structure.BuiltWithKit;
            var want = "Kit (" + structure.Name + ")";
            return c.Items.FirstOrDefault(i => i.Name == want && !i.Prefab.StartsWith("Structure", StringComparison.Ordinal))?.Prefab ?? "";
        }

        public static IEnumerable<string> StructuresOf(Catalog c, ItemFacts kit)
        {
            if (kit.Builds.Count > 0) return kit.Builds;
            if (!kit.Name.StartsWith("Kit (", StringComparison.Ordinal) || !kit.Name.EndsWith(")", StringComparison.Ordinal)) return Enumerable.Empty<string>();
            var inner = kit.Name.Substring(5, kit.Name.Length - 6);
            return c.Items.Where(i => i.Name == inner && i.Prefab.StartsWith("Structure", StringComparison.Ordinal)).Select(i => i.Prefab).ToList();
        }

        /// <summary>Explainer topics and guides that match the words of a question.</summary>
        public static List<string> RelatedTopics(string query, GameFacts facts)
        {
            var words = Norm(query).Split(' ').Where(w => w.Length >= 4).Select(Stem).ToList();
            if (words.Count == 0) return new List<string>();
            return Topics.All(facts)
                .Where(t => words.Any(w => Norm(t.Title + " " + string.Join(" ", t.Sections.Select(s => s.Heading))).Contains(w)))
                .Select(t => t.Id).ToList();
        }

        static string Stem(string w) => w.EndsWith("s", StringComparison.Ordinal) ? w.Substring(0, w.Length - 1) : w;

        static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "").ToLowerInvariant())
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            var t = " " + sb + " ";
            t = t.Replace(" kit ", " ").Replace(" how ", " ").Replace(" to ", " ").Replace(" build ", " ").Replace(" make ", " ").Replace(" a ", " ").Replace(" an ", " ").Replace(" the ", " ").Replace(" do ", " ").Replace(" i ", " ");
            return string.Join(" ", t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
