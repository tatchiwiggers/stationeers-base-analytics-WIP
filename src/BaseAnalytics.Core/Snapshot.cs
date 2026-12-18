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
        /// <summary>Hunger, thirst, breathing, toilet, hygiene and mood: levels and how fast they change.</summary>
        public BodyInfo Body = new BodyInfo();
        /// <summary>Food, water and oxygen carried or stored near the player.</summary>
        public SupplyInfo Supplies = new SupplyInfo();
        public List<PlantInfo> Plants = new List<PlantInfo>();
        public WeatherInfo Weather = new WeatherInfo();
        /// <summary>Airlock consoles (Airlock Control and Advanced Airlock boards), with their vents and supply pipes.</summary>
        public List<AirlockInfo> Airlocks = new List<AirlockInfo>();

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
        /// <summary>Air around the player (outside the helmet). False when the game has no atmosphere cell there.</summary>
        public bool AirKnown;
        public float AirPressureKPa;
        public float AirTempK;
        public float AirO2KPa;
        public Vec3 Pos;
    }

    /// <summary>
    /// The player's body, with rates taken from the game's own rules (Human.LifeNutrition, LifeDehydrate,
    /// CalculateHygieneChange, CalculateMoodChange, Stomach). Rates are per second of game time;
    /// "bar" = one full food or water bar (food 50 nutrition, water 5 hydration).
    /// </summary>
    public sealed class BodyInfo
    {
        public bool Known;
        /// <summary>Full food bars used per second (positive).</summary>
        public float FoodBarsPerSec;
        /// <summary>Full water bars used per second (positive). Faster when it's hot.</summary>
        public float WaterBarsPerSec;
        /// <summary>Temperature the game uses for thirst (inside the suit when the helmet is closed), °C.</summary>
        public float ThirstTempC = 20f;
        /// <summary>Oxygen in the suit's air tank, mol (-1 = no tank).</summary>
        public float SuitO2Mol = -1f;
        /// <summary>Oxygen the lungs take per second at full breath, mol.</summary>
        public float O2MolPerSec;
        /// <summary>True when the player breathes from the suit tank (helmet closed).</summary>
        public bool BreathingFromTank;

        /// <summary>False when the world was started with sanitation turned off.</summary>
        public bool SanitationOn;
        /// <summary>Waste in the stomach, 0..1. The toilet works from 0.25; at 1 the player wets themself.</summary>
        public float Waste;
        public bool Soiled;
        /// <summary>0..1.5 (a shower can push it above 1). Low below 0.25.</summary>
        public float Hygiene = 1f;
        public float HygienePerSec;
        /// <summary>0..1. Below 0.25 the player gets hungry 10% faster.</summary>
        public float Mood = 1f;
        public float MoodPerSec;
        public bool Sleeping;
    }

    public sealed class SupplyInfo
    {
        public bool Scanned;
        /// <summary>Items counted if carried, or lying or stored within this many metres of the player.</summary>
        public float RadiusM = 60f;
        /// <summary>Food in full food bars (nutrition / 50).</summary>
        public float FoodBars;
        public int FoodItems;
        /// <summary>Drinkable water in full water bars (1 litre = 1 bar).</summary>
        public float WaterBars;
        public int WaterItems;
        /// <summary>Oxygen in the big portable gas tanks, mol (the suit tank is in BodyInfo; small canisters are not counted).</summary>
        public float O2Mol;
        /// <summary>Portable gas tanks holding oxygen.</summary>
        public int O2Tanks;
        /// <summary>Liquid water stored in canisters and portable tanks, litres. Not counted in the water days.</summary>
        public float TankWaterL;
        public int Toilets, Showers;
        /// <summary>What was counted, by item name, e.g. "Cereal Bar" -> 12 (stacks count their quantity).</summary>
        public Dictionary<string, int> FoodKinds = new Dictionary<string, int>();
        public Dictionary<string, int> WaterKinds = new Dictionary<string, int>();
        /// <summary>How many of the counted items are carried by the player (the rest are nearby).</summary>
        public int CarriedFood, CarriedWater;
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

    /// <summary>
    /// One airlock console. To pressurize, the game turns its vents to Outward and they push gas from their
    /// pipe into the airlock until its gas sensors read 99% of the target (one atmosphere, or the Advanced
    /// board's setting). Each tick a vent moves at most what its pipe holds, so a nearly empty pipe stalls it.
    /// </summary>
    public sealed class AirlockInfo
    {
        public long Id;
        public string Name = "";
        public bool Labeled;
        public Vec3 Pos;
        /// <summary>The board's state: Pressurizing, Pressurized, Depressurizing, Depressurized, Disabled (Advanced: ...Internal / ...External).</summary>
        public string State = "";
        public bool Advanced;
        /// <summary>Average of its gas sensors, kPa.</summary>
        public float PressureKPa;
        /// <summary>Pressure it fills to, kPa (the game stops at 99% of it).</summary>
        public float TargetKPa = 101.325f;
        public int Sensors;
        public int Doors;
        public bool DoorOpen;
        /// <summary>The airlock's own room, measured with both doors shut (0 = not known yet).</summary>
        public long RoomId;
        public float VolumeL;
        public float AirTempK;
        public List<AirlockVent> Vents = new List<AirlockVent>();
        /// <summary>While pressurizing: seconds since the pressure last rose by 1 kPa (0 otherwise).</summary>
        public float StuckSeconds;

        public bool Pressurizing => State.StartsWith("Pressurizing", System.StringComparison.Ordinal);
    }

    public sealed class AirlockVent
    {
        public long Id;
        public string Name = "";
        public Vec3 Pos;
        public bool On, Powered;
        public bool Outward;
        /// <summary>True for the vents that fill the airlock (all of them, or the chosen side on an Advanced board).</summary>
        public bool Fills = true;
        /// <summary>The game's flow light: Max, Idle, OutwardsLimited, OutwardsVeryLimited, ... ("None" when off).</summary>
        public string Flow = "";
        /// <summary>The pipe network behind the vent (0 = not connected).</summary>
        public long PipeId;
        public float PipeKPa, PipeVolumeL, PipeTempK;
    }

    public sealed class WeatherInfo
    {
        public string State = "None";
        /// <summary>
        /// The specific weather event's name (e.g. "SolarStorm", "MarsDustStorm"). The game's
        /// <see cref="State"/> collapses every non-rain/snow event to a generic "Storm", so this is
        /// what tells the player which one it actually is. Empty when there's no event.
        /// </summary>
        public string Name = "";
        /// <summary>
        /// True only when this world has a weather event that actually damages exposed things
        /// (Mars dust storms, Europa snow, Vulcan ash/fire, Venus storms). False when the world's
        /// only weather is harmless — e.g. the Moon's SolarStorm (DamageMultiplier 0) — or none at all,
        /// so there's no reason to suggest storm-proof panels.
        /// </summary>
        public bool WorldHasStorms;
        public bool Scheduled;
        public bool Running;
        /// <summary>Seconds until the event starts (negative once running).</summary>
        public float SecondsUntil;
        public float LengthSeconds;

        /// <summary>Best human label for the event: its specific name if known, else the generic state
        /// with the "Scheduled" suffix stripped (so "StormScheduled" reads as "Storm").</summary>
        public string Display => string.IsNullOrEmpty(Name) ? State.Replace("Scheduled", "") : Name;
    }
}
