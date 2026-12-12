namespace BaseAnalytics.Core
{
    /// <summary>
    /// Alert thresholds. Defaults come from the game's own limits where one exists
    /// (Chemistry.Limits, Thing.StressedRatio); the rest are sensible starting points.
    /// The mod binds every field to its BepInEx config file so players can change them.
    /// </summary>
    public sealed class Settings
    {
        // Seconds a condition must hold before it becomes an alert (stops flicker near a limit).
        public float HoldSeconds = 6f;
        public float PlantHoldSeconds = 30f;

        // Rooms (game safe range is 20..607.95 kPa).
        public float RoomPressureLowKPa = 20f;
        public float RoomPressureHighKPa = 607.95f;
        public float RoomO2LowKPa = 16f;
        public float RoomCO2HighKPa = 2f;
        // Pollutants, N2O and volatiles should be kept out completely (they harm you and plants),
        // so these only leave room for traces. Older versions used 0.5 / 5 / 5.
        public float RoomPollutantHighKPa = 0.1f;
        public float RoomN2OHighKPa = 0.5f;
        public float RoomVolatilesHighKPa = 0.5f;
        public float RoomTempLowC = 5f;
        public float RoomTempHighC = 40f;
        /// <summary>A habitat losing this much pressure within LeakWindowSeconds counts as a leak.</summary>
        public float LeakDropKPa = 10f;
        public float LeakWindowSeconds = 10f;

        // Pipes.
        public float PipeDamagedRatio = 0.5f;
        public float PipeLiquidInGasRatio = 0.02f;

        // Power.
        public float BatteryLowRatio = 0.2f;
        public float BatteryEmptySoonMinutes = 10f;

        // Devices.
        public float DeviceDamagedRatio = 0.5f;
        public bool DeviceErrorAlerts = true;

        // Player (ratios 0..1).
        public float FoodLow = 0.2f;
        public float WaterLow = 0.2f;
        public float HealthLow = 0.5f;
        public float SuitAirLowKPa = 500f;
        public float SuitBatteryLow = 0.2f;

        // Weather.
        public bool StormAlerts = true;
        /// <summary>Warn when a network carries this share of its weakest cable's limit.</summary>
        public float CableWarnRatio = 0.8f;
    }
}
