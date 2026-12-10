using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    /// <summary>
    /// One reading of the whole base. Plain data only (no game or Unity types), built on the
    /// simulation thread and never changed after it is published.
    /// Units: pressure kPa, temperature Kelvin, power W, energy J, volume L, positions in metres.
    /// </summary>
    public sealed class Snapshot
    {
        /// <summary>Simulation time in seconds (game ticks x 0.5 s). Stops while paused.</summary>
        public double SimTime;
        public uint Tick;

        public string SaveName = "";
        public string World = "";
        public uint Day;
        /// <summary>0..1 fraction of the day.</summary>
        public float TimeOfDay;
        public int DayLengthSeconds = 1200;
        public bool SunUp;

        public List<RoomInfo> Rooms = new List<RoomInfo>();
        public List<PipeNetInfo> Pipes = new List<PipeNetInfo>();
        public List<PowerNetInfo> Power = new List<PowerNetInfo>();
        /// <summary>Only devices with a problem (error light, damage, broken).</summary>
        public List<DeviceInfo> Devices = new List<DeviceInfo>();
        public int DeviceCount;
        /// <summary>How many of each device the base has, by prefab name (e.g. "StructureSolarPanel").</summary>
        public Dictionary<string, int> DeviceTypes = new Dictionary<string, int>();
        public List<FireInfo> Fires = new List<FireInfo>();
        public PlayerInfo Player = new PlayerInfo();
        public List<PlantInfo> Plants = new List<PlantInfo>();
        public WeatherInfo Weather = new WeatherInfo();

        /// <summary>Errors met while reading the game (kept short), for diagnostics.</summary>
        public List<string> ReadErrors = new List<string>();
    }

    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public override string ToString() => $"{X:0},{Y:0},{Z:0}";
    }

    public sealed class RoomInfo
    {
        public long Id;
        public Vec3 Pos;
        public int Cells;
        public float VolumeL;
        public float PressureKPa;
        public float TempK;
        public float O2KPa, N2KPa, CO2KPa, VolatilesKPa, PollutantKPa, N2OKPa;
        public bool Fire;

        /// <summary>A room someone made breathable: worth checking for O2, toxins and comfort.</summary>
        public bool IsHabitat => PressureKPa >= 50f && O2KPa >= 5f;
    }

    public sealed class PipeNetInfo
    {
        public long Id;
        /// <summary>Gas, Liquid or All.</summary>
        public string Content = "Gas";
        public Vec3 Pos;
        public float PressureKPa;
        public float TempK;
        /// <summary>Lowest pipe MaxPressure in the network (the weakest member).</summary>
        public float MaxPressureKPa;
        public int PipeCount;
        public int Stressed;
        public int Burst;
        /// <summary>Pipes with more than half their damage taken.</summary>
        public int Damaged;
        public float WorstDamage;
        /// <summary>Share of the network volume taken by liquid.</summary>
        public float LiquidRatio;
        public bool Fault;
    }

    public sealed class PowerNetInfo
    {
        public long Id;
        /// <summary>Generated + stored power available this tick.</summary>
        public float SupplyW;
        /// <summary>Power wanted by devices, not counting batteries charging.</summary>
        public float DemandW;
        /// <summary>Power batteries on this network's input side would take to charge.</summary>
        public float ChargingW;
        public float UsedW;
        public float ShortfallW;
        public float GeneratedW;
        public float SolarW;
        /// <summary>Solar panels on this network, producing or not (they make 0 W at night).</summary>
        public int SolarPanels;
        public float WindW;
        public int WindTurbines;
        public int Batteries;
        public float StoredJ;
        public float CapacityJ;
        /// <summary>Battery charge rate (negative = draining), from the change since the last snapshot.</summary>
        public float BatteryRateW;
        public int Devices;
        /// <summary>Generators on this network with their current output, biggest first.</summary>
        public List<PowerDeviceInfo> Generators = new List<PowerDeviceInfo>();
        /// <summary>Biggest power users on this network (not counting batteries charging).</summary>
        public List<PowerDeviceInfo> Consumers = new List<PowerDeviceInfo>();
        /// <summary>Each battery that powers this network (its output side), with name and position.</summary>
        public List<BatteryUnit> BatteryUnits = new List<BatteryUnit>();
        /// <summary>Networks this one feeds through batteries, transformers or APCs.</summary>
        public List<long> Feeds = new List<long>();
        /// <summary>Networks feeding this one.</summary>
        public List<long> FedBy = new List<long>();

        /// <summary>Power actually flowing on this network, as the game compares it with cable limits (charging included).</summary>
        public float LoadW;
        /// <summary>Limit of the weakest cable on this network (0 = unknown / no cables). Above it, cables burn.</summary>
        public float CableLimitW;
        public int NormalCables, HeavyCables, SuperHeavyCables, Fuses;
        /// <summary>Solar panels on this network that storms don't damage.</summary>
        public int StormProofPanels;

        public float StoredRatio => CapacityJ > 0 ? StoredJ / CapacityJ : 0f;
        public float CableUse => CableLimitW > 0 ? LoadW / CableLimitW : 0f;
    }

    public sealed class BatteryUnit
    {
        public long Id;
        public string Name = "";
        /// <summary>True when the player gave it a name with the Labeller.</summary>
        public bool Labeled;
        public Vec3 Pos;
        public float StoredJ, CapacityJ;
        public float Ratio => CapacityJ > 0 ? StoredJ / CapacityJ : 0f;
    }

    public sealed class PowerDeviceInfo
    {
        public long Id;
        public string Name = "";
        public bool Labeled;
        public Vec3 Pos;
        public float W;
        public bool On;
        /// <summary>Another network on the far side (transformer, battery, APC), 0 if none.</summary>
        public long LinkedNetwork;
    }

    public sealed class DeviceInfo
    {
        public long Id;
        public string Name = "";
        public string Prefab = "";
        public Vec3 Pos;
        public bool Error;
        public bool Broken;
        /// <summary>0..1</summary>
        public float Damage;
        public bool On;
        public bool Powered;
        /// <summary>True when the player gave it a name with the Labeller.</summary>
        public bool Labeled;
    }

    public sealed class FireInfo
    {
        public Vec3 Pos;
        public long RoomId;
        public float TempK;
    }

    public sealed class PlayerInfo
    {
        public bool Present;
        public bool Dead;
        public bool Unconscious;
        /// <summary>0..1 ratios.</summary>
        public float Food = 1, Water = 1, Oxygen = 1, Health = 1;
        public bool HasSuit;
        /// <summary>-1 when there is no tank.</summary>
        public float SuitAirKPa = -1;
        /// <summary>0..1, -1 when there is no battery.</summary>
        public float SuitBattery = -1;
        public bool HelmetClosed;
        public float AirPressureKPa;
        public float AirTempK;
        public float AirO2KPa;
        public Vec3 Pos;
    }

    public sealed class PlantInfo
    {
        public long Id;
        public string Name = "";
        public Vec3 Pos;
        public int Stage;
        public float Maturity;
        public bool Mature;
        public bool Dead;
        public int EfficiencyPercent;
        public List<string> Problems = new List<string>();
    }

    public sealed class WeatherInfo
    {
        public string State = "None";
        public bool Scheduled;
        public bool Running;
        /// <summary>Seconds until the event starts (negative once running).</summary>
        public float SecondsUntil;
        public float LengthSeconds;
    }
}
