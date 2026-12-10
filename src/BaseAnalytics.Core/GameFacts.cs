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
