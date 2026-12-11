using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    public enum Severity { Info = 1, Warning = 2, Critical = 3 }

    public sealed class Alert
    {
        /// <summary>Stable identity, e.g. "room.lowO2.123". One alert per key.</summary>
        public string Key = "";
        public Severity Severity;
        /// <summary>Atmosphere, Pipes, Power, Devices, Weather, Player, Plants.</summary>
        public string Category = "";
        public string Title = "";
        /// <summary>Plain-language likely cause or next step.</summary>
        public string Hint = "";
        public bool HasPos;
        public Vec3 Pos;
        /// <summary>Simulation time when the alert was raised.</summary>
        public double RaisedAt;

        public Alert Clone() => (Alert)MemberwiseClone();
    }

    public sealed class AlertEvent
    {
        public double Time;
        /// <summary>"raised" or "cleared".</summary>
        public string Kind = "";
        public Severity Severity;
        public string Category = "";
        public string Title = "";
    }

    /// <summary>Everything the UI and dashboard need for one moment. Immutable once published.</summary>
    public sealed class BaseState
    {
        public Snapshot Snapshot;
        public List<Alert> Alerts = new List<Alert>();
        /// <summary>Alerts raised in this evaluation (for toasts).</summary>
        public List<Alert> NewAlerts = new List<Alert>();
        public List<AlertEvent> Log = new List<AlertEvent>();
        public int Score = 100;
        public string Grade = "A";
        public Dictionary<string, int> CategoryScores = new Dictionary<string, int>();
        public HistoryPoint[] History = new HistoryPoint[0];
        public List<Suggestion> FixNow = new List<Suggestion>();
        public List<Suggestion> BuildNext = new List<Suggestion>();
        /// <summary>Supplies card: how long air, food and water last, and toilet, hygiene, mood.</summary>
        public List<Need> Needs = new List<Need>();
        /// <summary>Increments with every published state.</summary>
        public long Sequence;
    }
}
