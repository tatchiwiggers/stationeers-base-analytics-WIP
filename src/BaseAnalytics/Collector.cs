using System;
using System.Collections.Generic;
using Assets.Scripts;
using Assets.Scripts.Atmospherics;
using Assets.Scripts.GridSystem;
using Assets.Scripts.Networks;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Entities;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Objects.Motherboards;
using Assets.Scripts.Objects.Pipes;
using Assets.Scripts.Serialization;
using BaseAnalytics.Core;
using UnityEngine;
using Weather;
using Settings = BaseAnalytics.Core.Settings;

namespace BaseAnalytics
{
    /// <summary>
    /// Reads the base on the game's simulation thread, right after each power tick (every 0.5 s),
    /// and publishes a finished BaseState every few ticks. Never writes to the game.
    /// </summary>
    public static class Collector
    {
        public static int EveryTicks = 4;
        public static Settings Settings = new Settings();

        static Analyzer _analyzer;
        static uint _lastTick;
        static string _lastSave;
        static readonly Dictionary<long, (double t, float stored)> _lastBattery = new Dictionary<long, (double, float)>();
        static readonly HashSet<string> _reportedErrors = new HashSet<string>();
        static bool _busy;

        /// <summary>Harmony postfix on ElectricityManager.ElectricityTick.</summary>
        public static void Postfix()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (!GameManager.RunSimulation) return;
                var state = GameManager.GameState;
                if (state != GameState.Running && state != GameState.Paused) return;
                var tick = GameManager.GameTickCount;
                if (EveryTicks > 1 && tick % (uint)EveryTicks != 0) return;

                var save = XmlSaveLoad.Instance?.CurrentStationName ?? "";
                if (_analyzer == null || _resetRequested || tick < _lastTick || save != _lastSave)
                {
                    _resetRequested = false;
                    _analyzer = new Analyzer(Settings);
                    _lastBattery.Clear();
                }
                _lastTick = tick;
                _lastSave = save;

                var snap = Read(tick, save);
                Shared.Publish(_analyzer.Process(snap));
            }
            catch (Exception e)
            {
                Report("collector", e);
            }
            finally
            {
                _busy = false;
            }
        }

        static volatile bool _resetRequested;

        /// <summary>Called from the main thread when the world unloads; the reset happens on the next tick.</summary>
        public static void RequestReset() => _resetRequested = true;

        static void Report(string where, Exception e)
        {
            var key = where + ":" + e.GetType().Name + ":" + e.Message;
            lock (_reportedErrors)
            {
                if (_reportedErrors.Count > 50 || !_reportedErrors.Add(key)) return;
            }
            Debug.LogWarning($"[BaseAnalytics] {where} failed: {e}");
        }

        static void Section(Snapshot s, string name, Action read)
        {
            try { read(); }
            catch (Exception e)
            {
                if (s.ReadErrors.Count < 10) s.ReadErrors.Add($"{name}: {e.GetType().Name}: {e.Message}");
                Report(name, e);
            }
        }

        static Vec3 V(Vector3 v) => new Vec3(v.x, v.y, v.z);
        static float F(PressurekPa p) => p.ToFloat();

        static Snapshot Read(uint tick, string save)
        {
            var s = new Snapshot
            {
                Tick = tick,
                SimTime = tick * 0.5,
                SaveName = save,
            };
            Section(s, "world", () => ReadWorld(s));
            Section(s, "rooms", () => ReadRooms(s));
            Section(s, "fires", () => ReadFires(s));
            Section(s, "pipes", () => ReadPipes(s));
            Section(s, "power", () => ReadPower(s));
            Section(s, "devices", () => ReadDevices(s));
            Section(s, "player", () => ReadPlayer(s));
            Section(s, "body", () => ReadBody(s));
            Section(s, "supplies", () => ReadSupplies(s));
            Section(s, "plants", () => ReadPlants(s));
            Section(s, "weather", () => ReadWeather(s));
            Section(s, "airlocks", () => ReadAirlocks(s));
            return s;
        }

        static void ReadWorld(Snapshot s)
        {
            s.World = WorldManager.CurrentWorldName ?? "";
            s.Day = WorldManager.DaysPast;
            s.TimeOfDay = OrbitalSimulation.TimeOfDay;
            s.DayLengthSeconds = OrbitalSimulation.GetDayLengthSeconds();
            s.SunUp = OrbitalSimulation.WorldSunVector.y > 0f;
        }

        static void ReadRooms(Snapshot s)
        {
            List<Room> rooms;
            lock (Room.AllRooms) rooms = new List<Room>(Room.AllRooms);
            foreach (var r in rooms)
            {
                if (r == null || r.IsDeletionCandidate || !r.IsValid()) continue;
                var info = new RoomInfo
                {
                    Id = r.RoomId,
                    VolumeL = r.Volume.ToFloat(),
                    PressureKPa = F(r.Pressure),
                    TempK = r.Temperature.ToFloat(),
                    O2KPa = F(r.PartialPressure(Chemistry.GasType.Oxygen)),
                    N2KPa = F(r.PartialPressure(Chemistry.GasType.Nitrogen)),
                    CO2KPa = F(r.PartialPressure(Chemistry.GasType.CarbonDioxide)),
                    VolatilesKPa = F(r.PartialPressure(Chemistry.GasType.Methane)),
                    PollutantKPa = F(r.PartialPressure(Chemistry.GasType.Pollutant)),
                    N2OKPa = F(r.PartialPressure(Chemistry.GasType.NitrousOxide)),
                };
                var grids = r.Grids;
                int n = 0; double x = 0, y = 0, z = 0;
                for (var i = 0; i < grids.Count; i++)
                {
                    var g = grids[i].Value; // Grid3 is world metres x 10
                    x += g.x; y += g.y; z += g.z; n++;
                }
                info.Cells = n;
                if (n > 0) info.Pos = new Vec3((float)(x / n / 10), (float)(y / n / 10), (float)(z / n / 10));
                s.Rooms.Add(info);
            }
        }

        static void ReadFires(Snapshot s)
        {
            var fires = new List<FireInfo>();
            AtmosphericsManager.AllAtmospheres.ForEach(a =>
            {
                if (a == null || a.Mode != AtmosphereHelper.AtmosphereMode.World || !a.Inflamed) return;
                fires.Add(new FireInfo { Pos = V(a.WorldPosition), RoomId = a.Room?.RoomId ?? 0, TempK = a.Temperature.ToFloat() });
            });
            s.Fires = fires;
            if (fires.Count == 0) return;
            var byId = new Dictionary<long, RoomInfo>();
            foreach (var r in s.Rooms) byId[r.Id] = r;
            foreach (var f in fires)
                if (f.RoomId != 0 && byId.TryGetValue(f.RoomId, out var room)) room.Fire = true;
        }

        static void ReadPipes(Snapshot s)
        {
            var list = new List<PipeNetInfo>();
            PipeNetwork.AllPipeNetworks.ForEach(net =>
            {
                if (net == null) return;
                var info = new PipeNetInfo
                {
                    Id = net.ReferenceId,
                    Content = net.NetworkContentType.ToString(),
                    Fault = net.HasNetworkFault,
                    MaxPressureKPa = float.MaxValue,
                };
                var atmos = net.Atmosphere;
                if (atmos != null)
                {
                    info.PressureKPa = F(atmos.PressureGassesAndLiquids);
                    info.TempK = atmos.Temperature.ToFloat();
                    var vol = atmos.Volume.ToFloat();
                    if (vol > 0) info.LiquidRatio = atmos.TotalVolumeLiquids.ToFloat() / vol;
                }
                var members = net.StructureList;
                lock (members)
                {
                    foreach (var m in members)
                    {
                        if (!(m is Pipe pipe)) continue;
                        if (info.PipeCount == 0) info.Pos = V(pipe.Position);
                        info.PipeCount++;
                        var max = F(pipe.MaxPressure);
                        if (max > 0 && max < info.MaxPressureKPa) info.MaxPressureKPa = max;
                        if (pipe.Stressed) info.Stressed++;
                        if (pipe.IsBurst != PipeBurst.None) info.Burst++;
                        var dmg = pipe.DamageState != null ? Mathf.Clamp01(pipe.DamageState.TotalRatio) : 0f;
                        if (dmg > info.WorstDamage) info.WorstDamage = dmg;
                        if (dmg >= Settings.PipeDamagedRatio) info.Damaged++;
                    }
                }
                if (info.PipeCount == 0) return;
                if (info.MaxPressureKPa == float.MaxValue) info.MaxPressureKPa = 0;
                list.Add(info);
            });
            s.Pipes = list;
        }

        const int MaxPowerDevices = 40;

        static void AddOnce(List<long> list, long id)
        {
            if (!list.Contains(id)) list.Add(id);
        }

        static bool IsGenerator(Device d) =>
            d is SolarPanel || d is global::Objects.WindTurbineGenerator || d is TurbineGenerator || d is StirlingEngine ||
            d is PowerGeneratorPipe || d is PowerGeneratorSlot || d is RadioscopicThermalGenerator;

        static void ReadPower(Snapshot s)
        {
            var list = new List<PowerNetInfo>();
            var now = s.SimTime;
            CableNetwork.AllCableNetworks.ForEach(net =>
            {
                if (net == null) return;
                var info = new PowerNetInfo
                {
                    Id = net.ReferenceId,
                    SupplyW = net.PotentialLoad,
                    UsedW = net.CurrentLoad,
                };
                // A battery sits between two networks. On its input side the game counts
                // "room left to charge" (PowerMaximum - PowerStored) as demand, so a battery that is
                // merely charging looks like a huge shortage. Report charging separately and count
                // each battery's charge only on the network it powers (its output side).
                var batteries = new List<Battery>(net.BatteryList);
                var charging = 0f;
                foreach (var b in batteries)
                {
                    if (b == null) continue;
                    if (b.InputNetwork == net && b.OutputNetwork != net) charging += Mathf.Max(0f, b.GetUsedPower(net));
                    if (b.OutputNetwork != net) continue;
                    info.Batteries++;
                    info.StoredJ += b.PowerStored;
                    info.CapacityJ += b.PowerMaximum;
                    info.BatteryUnits.Add(new BatteryUnit { Id = b.ReferenceId, Name = SafeName(b), Labeled = IsLabeled(b), Pos = V(b.Position), StoredJ = b.PowerStored, CapacityJ = b.PowerMaximum });
                }
                info.ChargingW = charging;
                // PowerTick burns any cable whose MaxVoltage is below min(Potential, Required).
                info.LoadW = Mathf.Min(net.PotentialLoad, net.RequiredLoad);
                var cables = new List<Cable>(net.CableList);
                var limit = float.MaxValue;
                foreach (var cb in cables)
                {
                    if (cb == null) continue;
                    if (cb.MaxVoltage < limit) limit = cb.MaxVoltage;
                    switch (cb.CableType)
                    {
                        case Cable.Type.heavy: info.HeavyCables++; break;
                        case Cable.Type.superHeavy: info.SuperHeavyCables++; break;
                        default: info.NormalCables++; break;
                    }
                }
                info.CableLimitW = limit == float.MaxValue ? 0f : limit;
                info.Fuses = net.FuseList.Count;
                info.DemandW = Mathf.Max(0f, net.RequiredLoad - charging);
                info.ShortfallW = Mathf.Max(0f, info.DemandW - info.SupplyW);
                var devices = new List<Device>(net.DeviceList);
                info.Devices = devices.Count;
                var consumers = new List<PowerDeviceInfo>();
                foreach (var d in devices)
                {
                    if (d == null) continue;
                    if (IsGenerator(d))
                    {
                        var g = d.GetGeneratedPower(net);
                        if (g < 0) g = 0;
                        info.GeneratedW += g;
                        if (d is SolarPanel sp) { info.SolarW += g; info.SolarPanels++; if (sp.WeatherDamageScale <= 0f) info.StormProofPanels++; }
                        if (d is global::Objects.WindTurbineGenerator) { info.WindW += g; info.WindTurbines++; }
                        info.Generators.Add(new PowerDeviceInfo { Id = d.ReferenceId, Name = SafeName(d), Labeled = IsLabeled(d), Pos = V(d.Position), W = g, On = d.OnOff });
                        continue;
                    }
                    if (d is ElectricalInputOutput io)
                    {
                        // Batteries, transformers, APCs: they link this network to another one.
                        if (io.OutputNetwork == net && io.InputNetwork != null && io.InputNetwork != net)
                        {
                            AddOnce(info.FedBy, io.InputNetwork.ReferenceId);
                            continue;
                        }
                        if (io.InputNetwork == net && io.OutputNetwork != null && io.OutputNetwork != net)
                        {
                            AddOnce(info.Feeds, io.OutputNetwork.ReferenceId);
                            if (d is Battery) continue; // charging is reported separately
                            var pass = d.GetUsedPower(net);
                            if (pass > 0) consumers.Add(new PowerDeviceInfo { Id = d.ReferenceId, Name = SafeName(d), Labeled = IsLabeled(d), Pos = V(d.Position), W = pass, On = d.OnOff, LinkedNetwork = io.OutputNetwork.ReferenceId });
                            continue;
                        }
                        if (d is Battery) continue;
                    }
                    var used = d.GetUsedPower(net);
                    if (used > 0) consumers.Add(new PowerDeviceInfo { Id = d.ReferenceId, Name = SafeName(d), Labeled = IsLabeled(d), Pos = V(d.Position), W = used, On = d.OnOff });
                }
                info.Generators.Sort((a, b) => b.W.CompareTo(a.W));
                if (info.Generators.Count > MaxPowerDevices) info.Generators.RemoveRange(MaxPowerDevices, info.Generators.Count - MaxPowerDevices);
                consumers.Sort((a, b) => b.W.CompareTo(a.W));
                if (consumers.Count > MaxPowerDevices) consumers.RemoveRange(MaxPowerDevices, consumers.Count - MaxPowerDevices);
                info.Consumers = consumers;
                if (info.Batteries > 0)
                {
                    if (_lastBattery.TryGetValue(info.Id, out var last) && now > last.t)
                        info.BatteryRateW = (float)((info.StoredJ - last.stored) / (now - last.t));
                    _lastBattery[info.Id] = (now, info.StoredJ);
                }
                list.Add(info);
            });
            s.Power = list;
        }

        static void ReadDevices(Snapshot s)
        {
            var list = new List<DeviceInfo>();
            var count = 0;
            var types = s.DeviceTypes;
            Device.AllDevices.ForEach(d =>
            {
                if (d == null || d.IsBeingDestroyed) return;
                count++;
                var prefab = d.PrefabName ?? "";
                types.TryGetValue(prefab, out var n);
                types[prefab] = n + 1;
                var dmg = d.DamageState != null ? Mathf.Clamp01(d.DamageState.TotalRatio) : 0f;
                var broken = d.IsBroken;
                var error = d.Error == 1;
                if (!broken && !error && dmg < Settings.DeviceDamagedRatio) return;
                list.Add(new DeviceInfo
                {
                    Id = d.ReferenceId,
                    Prefab = d.PrefabName ?? "",
                    Name = SafeName(d),
                    Labeled = IsLabeled(d),
                    Pos = V(d.Position),
                    Error = error,
                    Broken = broken,
                    Damage = dmg,
                    On = d.OnOff,
                    Powered = d.Powered,
                });
            });
            s.Devices = list;
            s.DeviceCount = count;
        }

        /// <summary>True when the player named it with the Labeller (Thing.DisplayName then returns that name).</summary>
        static bool IsLabeled(Thing t)
        {
            try { return !string.IsNullOrEmpty(t.CustomName); }
            catch { return false; }
        }

        static string SafeName(Thing t)
        {
            try { return t.DisplayName ?? t.PrefabName ?? ""; }
            catch { return t.PrefabName ?? ""; }
        }

        static void ReadPlayer(Snapshot s)
        {
            var h = Human.LocalHuman;
            var p = new PlayerInfo();
            s.Player = p;
            if (h == null) return;
            p.Present = true;
            p.Dead = h.State == EntityState.Dead || h.State == EntityState.Decay;
            p.Unconscious = h.State == EntityState.Unconscious;
            p.Food = h.NutritionRatio;
            p.Water = h.HydrationRatio;
            p.Oxygen = h.OxygenationRatio;
            p.Health = h.DamageState != null ? 1f - Mathf.Clamp01(h.DamageState.TotalRatio) : 1f;
            p.Pos = V(h.Position);
            p.HelmetClosed = h.HasInternals && h.InternalsOn;
            var suit = h.Suit;
            if (suit != null)
            {
                p.HasSuit = true;
                if (suit.AirTank != null) p.SuitAirKPa = F(suit.AirTank.Pressure);
                if (suit.Battery != null) p.SuitBattery = suit.Battery.PowerRatio;
            }
            // The air around the player, not BreathingAtmosphere: with the helmet closed that is the
            // helmet's own air (Human.BreathingAtmosphere returns the helmet's InternalAtmosphere).
            var air = h.WorldAtmosphere;
            if (air != null)
            {
                p.AirKnown = true;
                p.AirPressureKPa = F(air.PressureGassesAndLiquids);
                p.AirTempK = air.Temperature.ToFloat();
                p.AirO2KPa = F(air.PartialPressureO2);
            }
        }

        /// <summary>
        /// Body needs, with the same formulas the game uses each life tick (one per game tick):
        /// Human.LifeNutrition, Human.LifeDehydrate, Human.TakeBreath, CalculateHygieneChange, CalculateMoodChange.
        /// </summary>
        static void ReadBody(Snapshot s)
        {
            var h = Human.LocalHuman;
            var b = s.Body;
            if (h == null || !s.Player.Present) return;
            var d = DifficultySetting.Current;
            var tickSec = Math.Max(0.05f, GameManager.GameTickSpeedSeconds);
            var ticksPer30Min = 1800f / tickSec;
            var brain = h.OrganBrain != null && h.OrganBrain.IsOnline ? 1f : (float)d.OfflineMetabolism;
            var sleep = h.IsSleeping ? 0.5f : 1f;
            b.Sleeping = h.IsSleeping;

            // Food: BaseNutritionStorage / (ticks per 30 min x 2) per tick = one full bar per hour at HungerRate 1.
            var moodHunger = h.Mood < 0.25f ? 1.1f : 1f;
            b.FoodBarsPerSec = 1f / (ticksPer30Min * 2f) * moodHunger * (float)d.HungerRate * brain * sleep / tickSec;

            // Water: 0.75 x 5 / ticks per 30 min, x (1 + max(0.1, °C / 100)), per tick; a bar is 5 units.
            var tempC = 20f;
            var suitAir = h.Suit?.InternalAtmosphere;
            if (s.Player.HelmetClosed && suitAir != null) tempC = suitAir.Temperature.ToFloat() - 273.15f;
            else if (h.WorldAtmosphere != null) tempC = h.WorldAtmosphere.Temperature.ToFloat() - 273.15f;
            b.ThirstTempC = tempC;
            var heat = Mathf.Max(0.1f, tempC / 100f);
            var waterUnitsPerTick = 0.75f * 5f / ticksPer30Min * (1f + heat) * (float)d.HydrationRate * brain * sleep;
            b.WaterBarsPerSec = waterUnitsPerTick / 5f / tickSec;

            // Air: the lungs take 0.0048 x BreathingRate mol per tick at a full breath.
            b.O2MolPerSec = 0.0048f * (float)d.BreathingRate / tickSec;
            b.BreathingFromTank = s.Player.HelmetClosed;
            var tank = h.Suit?.AirTank;
            b.SuitO2Mol = tank?.InternalAtmosphere != null ? tank.InternalAtmosphere.GasMixture.Oxygen.Quantity.ToFloat() : -1f;

            b.SanitationOn = d.Sanitation;
            b.Waste = h.SanitationRatio;
            b.Soiled = h.IsSoiled;
            b.Hygiene = h.Hygiene;
            b.HygienePerSec = h.CalculateHygieneChange() / tickSec;
            b.Mood = h.Mood;
            b.MoodPerSec = h.CalculateMoodChange() / tickSec;
            b.Known = true;
        }

        static SupplyInfo _supplies = new SupplyInfo();
        static double _suppliesAt = double.NegativeInfinity;
        public static float SuppliesRadius = 60f;

        /// <summary>
        /// Food, water and oxygen the player carries or has within SuppliesRadius. Scans every thing in the
        /// world, so it runs about every 30 s of game time and reuses the last count in between.
        /// </summary>
        static void ReadSupplies(Snapshot s)
        {
            var h = Human.LocalHuman;
            if (h == null) { s.Supplies = new SupplyInfo(); return; }
            if (s.SimTime - _suppliesAt < 30 && s.SimTime >= _suppliesAt) { s.Supplies = _supplies; return; }
            _suppliesAt = s.SimTime;

            var sup = new SupplyInfo { Scanned = true, RadiusM = SuppliesRadius };
            var me = h.Position;
            var r2 = SuppliesRadius * SuppliesRadius;
            var suitTank = h.Suit?.AirTank;
            var wasteTank = h.Suit?.WasteTank;
            OcclusionManager.AllThings.ForEach(t =>
            {
                try
                {
                    if (t == null || t.IsBeingDestroyed) return;
                    if (!(t is Item) && !(t is DynamicGasCanister)) return;
                    var root = t.RootParent ?? t;
                    var carried = root == h;
                    if (!carried && (root.Position - me).sqrMagnitude > r2) return;
                    switch (t)
                    {
                        case Food f:
                            if (f.Quantity <= 0 || f.NutritionValue <= 0) break;
                            sup.FoodBars += f.NutritionValue * f.Quantity / 50f; sup.FoodItems++;
                            Count(sup.FoodKinds, f, 1); if (carried) sup.CarriedFood++;
                            break;
                        case StackableFood sf:
                            if (sf.Quantity <= 0 || sf.NutritionValue <= 0) break;
                            sup.FoodBars += sf.NutritionValue * sf.Quantity / 50f; sup.FoodItems += sf.Quantity;
                            Count(sup.FoodKinds, sf, sf.Quantity); if (carried) sup.CarriedFood += sf.Quantity;
                            break;
                        case HydrationBase w:
                            if (w.Quantity <= 0) break;
                            sup.WaterBars += w.Quantity; sup.WaterItems++;
                            Count(sup.WaterKinds, w, 1); if (carried) sup.CarriedWater++;
                            break;
                        case GasCanister c:
                            // Small canisters don't count toward air: only the suit tank and the big portable
                            // tanks do. Their water is still listed as stored water.
                            if (c == suitTank || c == wasteTank || c.InternalAtmosphere == null) break;
                            sup.TankWaterL += c.InternalAtmosphere.GasMixture.Water.Quantity.ToFloat() / 55.5556f;
                            break;
                        case DynamicGasCanister tank:
                            // Portable gas / liquid tanks (the big ones you drag around and fill canisters from).
                            if (tank.InternalAtmosphere == null) break;
                            var to2 = BreathableO2(tank.InternalAtmosphere.GasMixture);
                            if (to2 > 0.5f) { sup.O2Mol += to2; sup.O2Tanks++; }
                            sup.TankWaterL += tank.InternalAtmosphere.GasMixture.Water.Quantity.ToFloat() / 55.5556f;
                            break;
                    }
                }
                catch { }
            });
            foreach (var kv in s.DeviceTypes)
            {
                if (kv.Key.IndexOf("Toilet", StringComparison.OrdinalIgnoreCase) >= 0) sup.Toilets += kv.Value;
                if (kv.Key.IndexOf("Shower", StringComparison.OrdinalIgnoreCase) >= 0) sup.Showers += kv.Value;
            }
            _supplies = sup;
            s.Supplies = sup;
        }

        static void Count(Dictionary<string, int> kinds, Thing t, int n)
        {
            var name = SafeName(t);
            kinds.TryGetValue(name, out var c);
            kinds[name] = c + n;
        }

        /// <summary>
        /// The oxygen in a tank, or 0 if it's mixed with fuel or toxic gas (a fuel tank is oxygen plus volatiles
        /// or hydrogen: not something to breathe). Oxygen with nitrogen and a little CO2, like air, still counts.
        /// </summary>
        static float BreathableO2(GasMixture g)
        {
            var o2 = g.Oxygen.Quantity.ToFloat();
            if (o2 <= 0) return 0;
            var bad = g.Methane.Quantity.ToFloat() + g.Hydrogen.Quantity.ToFloat() + g.Pollutant.Quantity.ToFloat()
                + g.NitrousOxide.Quantity.ToFloat() + g.Hydrazine.Quantity.ToFloat() + g.Ozone.Quantity.ToFloat()
                + g.LiquidMethane.Quantity.ToFloat() + g.LiquidHydrogen.Quantity.ToFloat() + g.LiquidHydrazine.Quantity.ToFloat();
            return bad > 0.05f * o2 ? 0 : o2;
        }

        static readonly (PlantStatusType type, string label)[] PlantProblems =
        {
            (PlantStatusType.Dehydrated, "dry"),
            (PlantStatusType.LowTemperature, "cold"),
            (PlantStatusType.HighTemperature, "hot"),
            (PlantStatusType.Suffocated, "suffocating"),
            (PlantStatusType.LowPressure, "low pressure"),
            (PlantStatusType.HighPressure, "high pressure"),
            (PlantStatusType.UnDesiredGas, "bad gas"),
            (PlantStatusType.LowWaterTemperature, "water cold"),
            (PlantStatusType.HighWaterTemperature, "water hot"),
        };

        static void ReadPlants(Snapshot s)
        {
            List<Plant> plants;
            lock (Plant.AllPlants) plants = new List<Plant>(Plant.AllPlants);
            foreach (var pl in plants)
            {
                if (pl == null || !pl.IsPlanted || pl.IsBeingDestroyed) continue;
                var info = new PlantInfo
                {
                    Id = pl.ReferenceId,
                    Name = SafeName(pl),
                    Pos = V(pl.Position),
                    Stage = pl.Stage,
                    Maturity = (float)pl.MaturityRatio,
                    Mature = pl.IsMature,
                    Dead = pl.IsDead,
                    EfficiencyPercent = pl.GrowthEfficiencyPercent,
                };
                var status = pl.PlantStatus;
                if (status != null && !info.Dead)
                    foreach (var (type, label) in PlantProblems)
                        if (status.GetCurrentState(type)) info.Problems.Add(label);
                s.Plants.Add(info);
            }
        }

        /// <summary>The airlock's room the last time both doors were shut: (room id, volume L). An open door merges it with the base or the outside.</summary>
        static readonly Dictionary<long, (long room, float volume)> _airlockRoom = new Dictionary<long, (long, float)>();
        /// <summary>While pressurizing: when the pressure last rose, and to what.</summary>
        static readonly Dictionary<long, (double t, float p)> _airlockProgress = new Dictionary<long, (double, float)>();

        /// <summary>
        /// Airlock consoles with their vents. Read only: never calls IsOperable (it fires an event) or anything
        /// that moves gas. Vent pipes come from DeviceOutput.ConnectedPipeNetwork, the room from the cell the vent faces.
        /// </summary>
        static void ReadAirlocks(Snapshot s)
        {
            var boards = new List<(Computer c, AirlockControlBase b)>();
            Device.AllDevices.ForEach(d =>
            {
                if (d is Computer c && !c.IsBeingDestroyed && c.CurrentMotherboard is AirlockControlBase b && b.MasterMotherboard == null)
                    boards.Add((c, b));
            });
            foreach (var (c, b) in boards)
            {
                var a = new AirlockInfo
                {
                    Id = c.ReferenceId,
                    Name = SafeName(c),
                    Labeled = IsLabeled(c),
                    Pos = V(c.Position),
                    State = b.GetStateString() ?? "",
                    PressureKPa = F(b.AirPressure),
                    TargetKPa = 101.325f,
                };
                IPoweredVent filler = null;
                if (b is AdvancedAirlockControl adv)
                {
                    a.Advanced = true;
                    var outside = adv.AirlockControlState == AdvancedAirlockState.PressurizingExternal;
                    a.TargetKPa = F(outside ? adv.PressureExternal : adv.PressureInternal);
                    filler = outside ? adv.ExteriorPoweredVent : adv.InteriorPoweredVent;
                }
                try { a.Sensors = b.GasSensors.Count; } catch { }
                var ext = b.ExteriorAirlock;
                var inn = b.InteriorAirlock;
                if (ext != null) { a.Doors++; if (ext.IsOpen) a.DoorOpen = true; }
                if (inn != null) { a.Doors++; if (inn.IsOpen) a.DoorOpen = true; }

                List<IPoweredVent> vents;
                try { vents = new List<IPoweredVent>(b.PoweredVents); } catch { vents = new List<IPoweredVent>(); }
                Room room = null;
                foreach (var pv in vents)
                {
                    if (!(pv is Device d) || d == null || d.IsBeingDestroyed) continue;
                    var v = new AirlockVent
                    {
                        Id = d.ReferenceId,
                        Name = SafeName(d),
                        Pos = V(d.Position),
                        On = d.OnOff,
                        Powered = d.Powered,
                        Outward = pv.VentDirection == VentDirection.Outward,
                        Fills = !a.Advanced || pv == filler,
                    };
                    if (pv is global::Objects.Electrical.IFlowIndicator fi) v.Flow = fi.FlowIndicatorStatus.ToString();
                    var net = (d as DeviceOutput)?.ConnectedPipeNetwork;
                    var atmos = net?.Atmosphere;
                    if (atmos != null)
                    {
                        v.PipeId = net.ReferenceId;
                        v.PipeKPa = F(atmos.PressureGasses);
                        v.PipeVolumeL = atmos.Volume.ToFloat();
                        v.PipeTempK = atmos.Temperature.ToFloat();
                    }
                    if (room == null && v.Fills) room = AtmosphericsManager.Find(d.WorldGrid)?.Room;
                    a.Vents.Add(v);
                }

                if (room != null && room.IsValid())
                {
                    a.AirTempK = room.Temperature.ToFloat();
                    if (!a.DoorOpen) _airlockRoom[a.Id] = (room.RoomId, room.Volume.ToFloat());
                }
                if (_airlockRoom.TryGetValue(a.Id, out var known)) { a.RoomId = known.room; a.VolumeL = known.volume; }

                // Is it getting anywhere? Restart the clock each time the pressure rises by 1 kPa.
                if (a.Pressurizing)
                {
                    if (!_airlockProgress.TryGetValue(a.Id, out var mark) || a.PressureKPa > mark.p + 1f || s.SimTime < mark.t)
                        _airlockProgress[a.Id] = mark = (s.SimTime, a.PressureKPa);
                    a.StuckSeconds = (float)(s.SimTime - mark.t);
                }
                else _airlockProgress.Remove(a.Id);
                s.Airlocks.Add(a);
            }
        }

        static void ReadWeather(Snapshot s)
        {
            var w = s.Weather;
            w.State = WeatherManager.WeatherState.ToString();
            w.Name = CurrentEventName();
            w.WorldHasStorms = WorldHasDamagingWeather();
            w.Scheduled = WeatherManager.IsWeatherEventScheduled;
            w.Running = WeatherManager.IsWeatherEventRunning;
            if (w.Scheduled) w.SecondsUntil = WeatherManager.GetSecondsWhenNextWeatherEventIsActive();
            w.LengthSeconds = WeatherManager.WeatherEventLength;
        }

        /// <summary>
        /// True when the current world has a weather event that actually damages exposed things.
        /// WeatherManager.WorldHasWeather is not enough: the Moon has a SolarStorm event, but its
        /// DamageMultiplier is 0, so panels left outside are never harmed. We only want to push
        /// storm-proofing on worlds whose weather can damage (Mars/Europa/Vulcan/Venus).
        /// </summary>
        static bool WorldHasDamagingWeather()
        {
            var ws = WorldSetting.Current;
            var events = ws?.WeatherEvents;
            if (events == null) return false;
            foreach (var e in events)
                if (e?.WeatherDamageMultiplier != null && e.WeatherDamageMultiplier.Value > 0f) return true;
            return false;
        }

        /// <summary>
        /// The specific name of the current/scheduled weather event (e.g. "SolarStorm"), or "" if none.
        /// WeatherManager.WeatherState collapses every storm to a generic "Storm", so we read the name
        /// off CurrentWeatherEvent: its localized Name if set, otherwise its raw Id.
        /// </summary>
        static string CurrentEventName()
        {
            var ev = WeatherManager.CurrentWeatherEvent;
            if (ev == null) return "";
            string name = ev.Name;                                   // implicit → localized display string
            return string.IsNullOrWhiteSpace(name) ? (ev.Id ?? "") : name;
        }
    }
}
