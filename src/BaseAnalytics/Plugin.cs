using System;
using Assets.Scripts.Networks;
using BaseAnalytics.Core;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>Mod entry point. StationeersLaunchPad calls OnLoaded once at the splash screen.</summary>
    public class Plugin : MonoBehaviour
    {
        public const string Version = "1.3.1";
        public const string HarmonyId = "tatchiwiggers.baseanalytics";

        public static ConfigEntry<KeyboardShortcut> PanelKey;
        public static ConfigEntry<KeyboardShortcut> TabKey;
        public static ConfigEntry<KeyboardShortcut> TabBackKey;
        public static ConfigEntry<bool> Toasts;
        public static ConfigEntry<float> ToastSeconds;
        public static ConfigEntry<bool> ToastInfo;
        public static ConfigEntry<bool> WebEnabled;
        public static ConfigEntry<int> WebPort;

        static bool _started;

        void OnLoaded(ConfigFile config)
        {
            if (_started) return;
            _started = true;
            try
            {
                BindConfig(config);

                var harmony = new Harmony(HarmonyId);
                var target = AccessTools.Method(typeof(ElectricityManager), nameof(ElectricityManager.ElectricityTick));
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(Collector), nameof(Collector.Postfix)));

                var go = new GameObject("BaseAnalytics");
                DontDestroyOnLoad(go);
                go.AddComponent<Overlay>();

                GameKnowledge.LoadFilesInBackground();
            if (WebEnabled.Value) WebServer.Start(WebPort.Value);

                Debug.Log($"[BaseAnalytics] v{Version} loaded");
            }
            catch (Exception e)
            {
                Debug.LogError($"[BaseAnalytics] failed to start: {e}");
            }
        }

        static void BindConfig(ConfigFile c)
        {
            PanelKey = c.Bind("Panel", "Hotkey", new KeyboardShortcut(KeyCode.F8), "Opens and closes the Base Analytics panel.");
            TabKey = c.Bind("Panel", "TabHotkey", new KeyboardShortcut(KeyCode.F9), "Next tab: Overview, Power, Life support, Diagnostics.");
            TabBackKey = c.Bind("Panel", "TabBackHotkey", new KeyboardShortcut(KeyCode.F7), "Previous tab (steps back through the same tabs).");
            Toasts = c.Bind("Panel", "Toasts", true, "Show a pop-up in the corner when a new alert appears.");
            ToastInfo = c.Bind("Panel", "ToastInfoAlerts", false, "Also pop up low-importance (info) alerts.");
            ToastSeconds = c.Bind("Panel", "ToastSeconds", 7f, "How long each pop-up stays on screen.");
            WebEnabled = c.Bind("Dashboard", "Enabled", true, "Serve the web dashboard on this PC (needs a game restart).");
            WebPort = c.Bind("Dashboard", "Port", 8780, "Dashboard address: http://localhost:<port>/ (needs a game restart).");

            var every = c.Bind("Collector", "EveryTicks", 4, "Read the base every N game ticks (1 tick = 0.5 s).");
            Collector.EveryTicks = Math.Max(1, every.Value);

            var s = new Settings();
            float F(string section, string key, float def, string desc) => c.Bind(section, key, def, desc).Value;
            bool B(string section, string key, bool def, string desc) => c.Bind(section, key, def, desc).Value;
            // A default that changed: a saved value still equal to the old default moves to the new one,
            // so players get the better limit while values they chose themselves are kept.
            float Moved(string section, string key, float def, float oldDef, string desc)
            {
                var e = c.Bind(section, key, def, desc);
                if (Math.Abs(e.Value - oldDef) < 1e-4f) e.Value = def;
                return e.Value;
            }

            s.HoldSeconds = F("Alerts", "HoldSeconds", s.HoldSeconds, "A problem must last this many seconds before it alerts.");
            s.PlantHoldSeconds = F("Alerts", "PlantHoldSeconds", s.PlantHoldSeconds, "Same, for plant problems.");

            s.RoomPressureLowKPa = F("Rooms", "PressureLowKPa", s.RoomPressureLowKPa, "Breathable rooms below this pressure alert (game safe minimum: 20).");
            s.RoomPressureHighKPa = F("Rooms", "PressureHighKPa", s.RoomPressureHighKPa, "Rooms above this pressure alert (game safe maximum: 607.95).");
            s.RoomO2LowKPa = F("Rooms", "O2LowKPa", s.RoomO2LowKPa, "Oxygen partial pressure below this alerts.");
            s.RoomCO2HighKPa = F("Rooms", "CO2HighKPa", s.RoomCO2HighKPa, "CO2 partial pressure above this alerts.");
            s.RoomPollutantHighKPa = Moved("Rooms", "PollutantHighKPa", s.RoomPollutantHighKPa, 0.5f, "Pollutant (X) partial pressure above this alerts. Keep it out completely: it harms you and plants.");
            s.RoomN2OHighKPa = Moved("Rooms", "N2OHighKPa", s.RoomN2OHighKPa, 5f, "Nitrous oxide partial pressure above this alerts. Keep it out completely: it harms you and plants.");
            s.RoomVolatilesHighKPa = Moved("Rooms", "VolatilesHighKPa", s.RoomVolatilesHighKPa, 5f, "Volatiles above this, with oxygen present, alert as a fire risk.");
            s.RoomTempLowC = F("Rooms", "TempLowC", s.RoomTempLowC, "Breathable rooms colder than this (°C) alert.");
            s.RoomTempHighC = F("Rooms", "TempHighC", s.RoomTempHighC, "Breathable rooms hotter than this (°C) alert.");
            s.LeakDropKPa = F("Rooms", "LeakDropKPa", s.LeakDropKPa, "A pressure drop this large ...");
            s.LeakWindowSeconds = F("Rooms", "LeakWindowSeconds", s.LeakWindowSeconds, "... within this many seconds counts as a leak.");

            s.PipeDamagedRatio = F("Pipes", "DamagedRatio", s.PipeDamagedRatio, "Pipes past this share of damage (0-1) alert.");
            s.PipeLiquidInGasRatio = F("Pipes", "LiquidInGasRatio", s.PipeLiquidInGasRatio, "Liquid share of a gas network that alerts (game damages pipes above 0.02).");

            s.BatteryLowRatio = F("Power", "BatteryLowRatio", s.BatteryLowRatio, "Draining batteries below this charge (0-1) alert.");
            s.BatteryEmptySoonMinutes = F("Power", "EmptySoonMinutes", s.BatteryEmptySoonMinutes, "Alert when draining batteries will be empty within this many minutes.");
            s.CableWarnRatio = F("Power", "CableWarnRatio", s.CableWarnRatio, "Warn when a network carries this share (0-1) of its weakest cable's limit; above it cables burn out.");

            s.DeviceDamagedRatio = F("Devices", "DamagedRatio", s.DeviceDamagedRatio, "Devices past this share of damage (0-1) alert.");
            s.DeviceErrorAlerts = B("Devices", "ErrorAlerts", s.DeviceErrorAlerts, "Alert when a device's error light is on.");

            s.FoodLow = F("Player", "FoodLow", s.FoodLow, "Food below this (0-1) alerts.");
            s.WaterLow = F("Player", "WaterLow", s.WaterLow, "Water below this (0-1) alerts.");
            s.HealthLow = F("Player", "HealthLow", s.HealthLow, "Health below this (0-1) alerts.");
            s.SuitAirLowKPa = F("Player", "SuitAirLowKPa", s.SuitAirLowKPa, "Suit air tank below this pressure alerts.");
            s.SuitBatteryLow = F("Player", "SuitBatteryLow", s.SuitBatteryLow, "Suit battery below this (0-1) alerts.");

            s.StormAlerts = B("Weather", "StormAlerts", s.StormAlerts, "Alert when a storm is coming or running.");
            Collector.Settings = s;
        }
    }
}
