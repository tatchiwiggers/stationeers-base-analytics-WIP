using BepInEx.Configuration;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>Mod entry point. StationeersLaunchPad calls OnLoaded once at the splash screen.</summary>
    public class Plugin : MonoBehaviour
    {
        public const string Version = "0.1.0";

        void OnLoaded(ConfigFile config)
        {
            Debug.Log($"[BaseAnalytics] v{Version} loaded");
        }
    }
}
