using System.Collections.Generic;
using System.Linq;

namespace BaseAnalytics.Core
{
    /// <summary>Facts read from the game's prefabs once per session, used by the build guides.</summary>
    public sealed class GameFacts
    {
        public bool Loaded;
        public List<SolarPanelFact> SolarPanels = new List<SolarPanelFact>();
        public List<WindowFact> Windows = new List<WindowFact>();
        public List<string> Errors = new List<string>();

        /// <summary>True if at least one window type lets sunlight reach solar panels; null if unknown.</summary>
        public bool? SomeGlassPassesSun => Windows.Count == 0 ? (bool?)null : Windows.Any(w => !w.BlocksSun);

        public IEnumerable<WindowFact> SunWindows => Windows.Where(w => !w.BlocksSun);

        public IEnumerable<SolarPanelFact> StormProofPanels => SolarPanels.Where(p => p.StormProof);

        /// <summary>Power each cable type carries before it burns ("normal", "heavy", "superHeavy"), in W.</summary>
        public Dictionary<string, float> CableLimitW = new Dictionary<string, float>();

        /// <summary>Heat exchange multiplier of a regular and an insulated gas pipe (NaN if unknown).</summary>
        public float PipeHeatScale = float.NaN, InsulatedPipeHeatScale = float.NaN;

        /// <summary>Gas pipes burst above this pressure difference to their surroundings (game constant).</summary>
        public const float GasPipeMaxKPa = 60795f;
        public const float LiquidPipeMaxKPa = 6079.5f;
        /// <summary>Pipes count as stressed above this share of their limit (game constant).</summary>
        public const float StressedRatio = 0.8f;
        /// <summary>A gas pipe is damaged once liquid fills more than this share of it (game constant).</summary>
        public const float LiquidInGasPipeRatio = 0.02f;

        public float CableLimit(string type, float fallback) => CableLimitW.TryGetValue(type, out var w) && w > 0 ? w : fallback;
    }

    public sealed class SolarPanelFact
    {
        public string Prefab = "";
        /// <summary>Multiplier on storm damage; 0 means storms never damage it.</summary>
        public float WeatherDamageScale;
        public bool StormProof => WeatherDamageScale <= 0f;
    }

    public sealed class WindowFact
    {
        public string Prefab = "";
        /// <summary>True if its solid collider is on a layer the solar panels' sun ray checks.</summary>
        public bool BlocksSun;
        public List<int> Layers = new List<int>();
    }
}
