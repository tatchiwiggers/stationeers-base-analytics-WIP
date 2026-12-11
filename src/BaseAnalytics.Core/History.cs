using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    /// <summary>Base-wide numbers for one snapshot, kept for the dashboard charts.</summary>
    public struct HistoryPoint
    {
        public double T;
        public float SupplyW, DemandW, GeneratedW;
        /// <summary>0..1 across all batteries, -1 when there are none.</summary>
        public float Battery;
        /// <summary>Averages over habitats; NaN when there are none.</summary>
        public float HabitatPressureKPa, HabitatO2KPa, HabitatTempC;
        public int Alerts;
        public int Score;
    }

    /// <summary>Fixed-size ring of history points (default 900 = 30 min at one point per 2 s).</summary>
    public sealed class History
    {
        readonly HistoryPoint[] _buf;
        int _start, _count;

        public History(int capacity = 900) { _buf = new HistoryPoint[capacity]; }

        public int Count => _count;

        public void Add(HistoryPoint p)
        {
            var idx = (_start + _count) % _buf.Length;
            _buf[idx] = p;
            if (_count < _buf.Length) _count++;
            else _start = (_start + 1) % _buf.Length;
        }

        public void Clear() { _start = 0; _count = 0; }

        public HistoryPoint[] ToArray()
        {
            var a = new HistoryPoint[_count];
            for (var i = 0; i < _count; i++) a[i] = _buf[(_start + i) % _buf.Length];
            return a;
        }

        public static HistoryPoint FromSnapshot(Snapshot s, int alerts, int score)
        {
            var p = new HistoryPoint { T = s.SimTime, Alerts = alerts, Score = score, Battery = -1 };
            float stored = 0, cap = 0;
            foreach (var n in s.Power)
            {
                p.SupplyW += n.SupplyW; p.DemandW += n.DemandW; p.GeneratedW += n.GeneratedW;
                stored += n.StoredJ; cap += n.CapacityJ;
            }
            if (cap > 0) p.Battery = stored / cap;

            float pr = 0, o2 = 0, t = 0; int h = 0;
            foreach (var r in s.Rooms)
            {
                if (!r.IsHabitat) continue;
                pr += r.PressureKPa; o2 += r.O2KPa; t += r.TempK - 273.15f; h++;
            }
            p.HabitatPressureKPa = h > 0 ? pr / h : float.NaN;
            p.HabitatO2KPa = h > 0 ? o2 / h : float.NaN;
            p.HabitatTempC = h > 0 ? t / h : float.NaN;
            return p;
        }
    }

    /// <summary>
    /// Runs alerts, score and history over each snapshot and produces the published BaseState.
    /// Use from one thread only.
    /// </summary>
    public sealed class Analyzer
    {
        readonly AlertEngine _engine;
        readonly History _history = new History();
        readonly Survival _survival = new Survival();
        long _seq;

        public Analyzer(Settings settings) { _engine = new AlertEngine(settings); }

        public BaseState Process(Snapshot snap)
        {
            var (active, raised) = _engine.Evaluate(snap);
            var (score, grade, perCat) = HealthScore.Compute(active);
            _history.Add(History.FromSnapshot(snap, active.Count, score));
            return new BaseState
            {
                Snapshot = snap,
                Alerts = active,
                NewAlerts = raised,
                Log = new List<AlertEvent>(_engine.Log),
                Score = score,
                Grade = grade,
                CategoryScores = perCat,
                History = _history.ToArray(),
                FixNow = NextSteps.FixNow(snap, active),
                BuildNext = NextSteps.BuildNext(snap),
                Needs = _survival.Evaluate(snap),
                Sequence = ++_seq,
            };
        }
    }
}
