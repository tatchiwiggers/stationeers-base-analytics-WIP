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
            Section(s, "plants", () => ReadPlants(s));
            Section(s, "weather", () => ReadWeather(s));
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
            var air = h.BreathingAtmosphere;
            if (air != null)
            {
                p.AirPressureKPa = F(air.PressureGassesAndLiquids);
                p.AirTempK = air.Temperature.ToFloat();
                p.AirO2KPa = F(air.PartialPressureO2);
            }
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

        static void ReadWeather(Snapshot s)
        {
            var w = s.Weather;
            w.State = WeatherManager.WeatherState.ToString();
            w.Scheduled = WeatherManager.IsWeatherEventScheduled;
            w.Running = WeatherManager.IsWeatherEventRunning;
            if (w.Scheduled) w.SecondsUntil = WeatherManager.GetSecondsWhenNextWeatherEventIsActive();
            w.LengthSeconds = WeatherManager.WeatherEventLength;
        }
    }
}
