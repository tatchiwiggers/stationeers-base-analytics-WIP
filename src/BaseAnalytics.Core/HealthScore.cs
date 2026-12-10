using System;
using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    /// <summary>0-100 base health: each active alert takes points off its category and the total.</summary>
    public static class HealthScore
    {
        public static readonly string[] Categories = { "Atmosphere", "Pipes", "Power", "Devices", "Weather", "Player", "Plants" };

        public static int Penalty(Severity s) => s switch
        {
            Severity.Critical => 20,
            Severity.Warning => 7,
            _ => 2,
        };

        public static (int score, string grade, Dictionary<string, int> perCategory) Compute(IEnumerable<Alert> alerts)
        {
            var cat = new Dictionary<string, int>();
            foreach (var c in Categories) cat[c] = 100;
            var total = 100;
            foreach (var a in alerts)
            {
                var pen = Penalty(a.Severity);
                total -= pen;
                if (!cat.ContainsKey(a.Category)) cat[a.Category] = 100;
                // A category feels a problem more than the whole base does.
                cat[a.Category] = Math.Max(0, cat[a.Category] - pen * 2);
            }
            total = Math.Max(0, Math.Min(100, total));
            return (total, Grade(total), cat);
        }

        public static string Grade(int score) =>
            score >= 90 ? "A" : score >= 75 ? "B" : score >= 60 ? "C" : score >= 40 ? "D" : "F";
    }
}
