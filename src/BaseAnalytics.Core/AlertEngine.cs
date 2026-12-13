using System;
using System.Collections.Generic;
using System.Globalization;

namespace BaseAnalytics.Core
{
    /// <summary>
    /// Turns snapshots into alerts. Call Evaluate once per snapshot, always from the same thread.
    /// A condition must hold for its hold time before it is raised, and it clears as soon as it stops.
    /// </summary>
    public sealed class AlertEngine
    {
        const double KelvinOffset = 273.15;
        const int MaxLog = 200;
        const double LeakStickySeconds = 60;

        readonly Settings _s;
        readonly Dictionary<string, double> _pendingSince = new Dictionary<string, double>();
        readonly Dictionary<string, Alert> _active = new Dictionary<string, Alert>();
        readonly List<AlertEvent> _log = new List<AlertEvent>();
        readonly Dictionary<long, List<(double t, float p)>> _roomPressure = new Dictionary<long, List<(double, float)>>();
        readonly Dictionary<long, (double until, float drop, float seconds, Vec3 pos)> _leaks = new Dictionary<long, (double, float, float, Vec3)>();

        public AlertEngine(Settings settings) { _s = settings ?? new Settings(); }

        public IReadOnlyList<AlertEvent> Log => _log;

        struct Candidate
        {
            public string Key, Category, Title, Hint;
            public Severity Severity;
            public bool HasPos;
            public Vec3 Pos;
            public double Hold;
        }

        /// <summary>Returns the active alerts after this snapshot, plus the ones raised by it.</summary>
        public (List<Alert> active, List<Alert> raised) Evaluate(Snapshot snap)
        {
            // Alert text is English: format numbers the same way on every PC ("9.5", not "9,5").
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try { return EvaluateInvariant(snap); }
            finally { CultureInfo.CurrentCulture = culture; }
        }

        (List<Alert> active, List<Alert> raised) EvaluateInvariant(Snapshot snap)
        {
            var now = snap.SimTime;
            var candidates = new List<Candidate>();
            RoomRules(snap, now, candidates);
            PipeRules(snap, candidates);
            PowerRules(snap, candidates);
            DeviceRules(snap, candidates);
            WeatherRules(snap, candidates);
            PlayerRules(snap, candidates);
            PlantRules(snap, candidates);
            AirlockRules(snap, candidates);

            var raised = new List<Alert>();
            var seen = new HashSet<string>();
            foreach (var c in candidates)
            {
                if (!seen.Add(c.Key)) continue;
                if (_active.TryGetValue(c.Key, out var a))
                {
                    // Already active: refresh the text (numbers change), keep the raise time.
                    a.Severity = c.Severity; a.Title = c.Title; a.Hint = c.Hint; a.HasPos = c.HasPos; a.Pos = c.Pos;
                    continue;
                }
                if (!_pendingSince.TryGetValue(c.Key, out var since)) { since = now; _pendingSince[c.Key] = now; }
                if (now - since >= c.Hold)
                {
                    a = new Alert { Key = c.Key, Severity = c.Severity, Category = c.Category, Title = c.Title, Hint = c.Hint, HasPos = c.HasPos, Pos = c.Pos, RaisedAt = now };
                    _active[c.Key] = a;
                    _pendingSince.Remove(c.Key);
                    raised.Add(a.Clone());
                    AddLog(now, "raised", a);
                }
            }

            foreach (var key in new List<string>(_pendingSince.Keys))
                if (!seen.Contains(key)) _pendingSince.Remove(key);
            foreach (var key in new List<string>(_active.Keys))
            {
                if (seen.Contains(key)) continue;
                AddLog(now, "cleared", _active[key]);
                _active.Remove(key);
            }

            var active = new List<Alert>();
            foreach (var a in _active.Values) active.Add(a.Clone());
            active.Sort((x, y) => y.Severity != x.Severity ? y.Severity.CompareTo(x.Severity) : x.RaisedAt.CompareTo(y.RaisedAt));
            return (active, raised);
        }

        void AddLog(double t, string kind, Alert a)
        {
            _log.Add(new AlertEvent { Time = t, Kind = kind, Severity = a.Severity, Category = a.Category, Title = a.Title });
            if (_log.Count > MaxLog) _log.RemoveRange(0, _log.Count - MaxLog);
        }

        void Add(List<Candidate> list, string key, Severity sev, string cat, string title, string hint, Vec3? pos = null, double? hold = null)
        {
            list.Add(new Candidate
            {
                Key = key, Severity = sev, Category = cat, Title = title, Hint = hint,
                HasPos = pos.HasValue, Pos = pos ?? default, Hold = hold ?? _s.HoldSeconds,
            });
        }

        static float C(float kelvin) => (float)(kelvin - KelvinOffset);

        // ---------------------------------------------------------------- rooms

        void RoomRules(Snapshot snap, double now, List<Candidate> list)
        {
            var liveRooms = new HashSet<long>();
            foreach (var r in snap.Rooms)
            {
                liveRooms.Add(r.Id);
                var name = $"Room #{r.Id}";
                TrackLeak(r, now);

                if (r.Fire)
                    Add(list, $"room.fire.{r.Id}", Severity.Critical, "Atmosphere", $"Fire in {name}",
                        "Burning gas: fuel (volatiles/H2) plus oxygen above ignition. Vent the room or flood it with N2/CO2.", r.Pos, 0);

                if (r.PressureKPa > _s.RoomPressureHighKPa)
                    Add(list, $"room.highP.{r.Id}", Severity.Critical, "Atmosphere", $"{name} over-pressurised: {r.PressureKPa:0} kPa",
                        $"Above the game's safe {_s.RoomPressureHighKPa:0} kPa: walls and doors can fail. Check what is filling it (vent, pipe leak, heating).", r.Pos);

                if (_leaks.TryGetValue(r.Id, out var leak) && leak.until >= now)
                    Add(list, $"room.leak.{r.Id}", Severity.Critical, "Atmosphere", $"{name} losing pressure",
                        $"Dropped {leak.drop:0} kPa in {leak.seconds:0} s. A door or airlock is open, or the room is breached.", leak.pos, 0);

                if (!r.IsHabitat) continue;

                if (r.PressureKPa < _s.RoomPressureLowKPa)
                    Add(list, $"room.lowP.{r.Id}", Severity.Warning, "Atmosphere", $"{name} pressure low: {r.PressureKPa:0} kPa",
                        "Below the game's safe minimum. You will need a helmet here.", r.Pos);
                if (r.O2KPa < _s.RoomO2LowKPa)
                    Add(list, $"room.lowO2.{r.Id}", Severity.Warning, "Atmosphere", $"{name} oxygen low: {r.O2KPa:0.0} kPa",
                        FormattableString.Invariant($"You need at least {_s.RoomO2LowKPa:0} kPa of O2 to breathe without a helmet. 20–30 kPa of O2, with nitrogen filling the rest, is the usual setup. Add oxygen or check the O2 supply."), r.Pos);
                if (r.CO2KPa > _s.RoomCO2HighKPa)
                {
                    // Shown as a share of the room's air, like the game's tablet. The limit itself is a partial
                    // pressure (about 1–2 kPa is the target), so the target % depends on the room's pressure.
                    var p = Math.Max(r.PressureKPa, 1f);
                    Add(list, $"room.highCO2.{r.Id}", Severity.Warning, "Atmosphere", $"{name} CO2 high: {r.CO2KPa / p * 100f:0.0}%",
                        $"Aim for about {1f / p * 100f:0.#}–{2f / p * 100f:0.#}% at this room's pressure: safe for you and still enough for plants. Breathing and burning add CO2. Scrub it with a filtration unit or plants.", r.Pos);
                }
                if (r.PollutantKPa > _s.RoomPollutantHighKPa)
                    Add(list, $"room.pollutant.{r.Id}", Severity.Critical, "Atmosphere", $"{name} toxic pollutant: {r.PollutantKPa:0.00} kPa",
                        "Pollutant (X) harms you and your plants: keep it out completely. Filter it out and keep your helmet on.", r.Pos);
                if (r.N2OKPa > _s.RoomN2OHighKPa)
                    Add(list, $"room.n2o.{r.Id}", Severity.Warning, "Atmosphere", $"{name} N2O in the air: {r.N2OKPa:0.0} kPa",
                        "Nitrous oxide harms you and your plants, and can knock you unconscious: keep it out completely.", r.Pos);
                if (r.VolatilesKPa > _s.RoomVolatilesHighKPa && r.O2KPa > 5f)
                    Add(list, $"room.volatiles.{r.Id}", Severity.Critical, "Atmosphere", $"{name} fire risk: volatiles {r.VolatilesKPa:0.0} kPa with oxygen",
                        (r.O2KPa > 30f ? FormattableString.Invariant($"Fuel mixed with a lot of oxygen ({r.O2KPa:0} kPa): one spark ignites it. ") : "Fuel and oxygen mixed: one spark ignites it. ")
                        + "Keep volatiles out completely and vent them.", r.Pos);
                var tc = C(r.TempK);
                if (tc < _s.RoomTempLowC)
                    Add(list, $"room.cold.{r.Id}", Severity.Warning, "Atmosphere", $"{name} cold: {tc:0} °C",
                        "Below comfort range. Heat the air or insulate the room.", r.Pos);
                if (tc > _s.RoomTempHighC)
                    Add(list, $"room.hot.{r.Id}", Severity.Warning, "Atmosphere", $"{name} hot: {tc:0} °C",
                        "Above comfort range. Cool the air; check for fires or hot pipes.", r.Pos);
            }

            foreach (var id in new List<long>(_roomPressure.Keys))
                if (!liveRooms.Contains(id)) { _roomPressure.Remove(id); _leaks.Remove(id); }
        }

        void TrackLeak(RoomInfo r, double now)
        {
            if (!_roomPressure.TryGetValue(r.Id, out var hist)) _roomPressure[r.Id] = hist = new List<(double, float)>();
            hist.Add((now, r.PressureKPa));
            // Keep a little more than the window.
            while (hist.Count > 2 && now - hist[0].t > _s.LeakWindowSeconds + 4) hist.RemoveAt(0);

            // Compare with the oldest reading inside the window.
            foreach (var (t, p) in hist)
            {
                if (now - t > _s.LeakWindowSeconds) continue;
                var drop = p - r.PressureKPa;
                // Only habitats (judged by the earlier reading) leak in a way worth shouting about.
                if (drop >= _s.LeakDropKPa && p >= 50f && now > t)
                    _leaks[r.Id] = (now + LeakStickySeconds, drop, (float)(now - t), r.Pos);
                break;
            }
        }

        // ---------------------------------------------------------------- pipes

        void PipeRules(Snapshot snap, List<Candidate> list)
        {
            foreach (var n in snap.Pipes)
            {
                var name = $"Pipe network #{n.Id}";
                if (n.Burst > 0)
                    Add(list, $"pipe.burst.{n.Id}", Severity.Critical, "Pipes", $"{name}: {n.Burst} burst pipe(s)",
                        "A pipe broke. Its contents are leaking; replace it and fix the cause (pressure, frozen or liquid contents).", n.Pos, 0);
                if (n.Stressed > 0)
                {
                    var pct = n.MaxPressureKPa > 0 ? n.PressureKPa / n.MaxPressureKPa * 100f : 0f;
                    Add(list, $"pipe.stressed.{n.Id}", Severity.Warning, "Pipes", $"{name} under strain ({n.Stressed} pipe(s))",
                        $"Pressure difference passed 80% of what the pipes hold ({n.PressureKPa:0} kPa, about {pct:0}% of {n.MaxPressureKPa:0}). Lower the pressure or the temperature, or it will start damaging pipes.", n.Pos);
                }
                if (n.Damaged > 0)
                    Add(list, $"pipe.damaged.{n.Id}", Severity.Warning, "Pipes", $"{name}: {n.Damaged} damaged pipe(s), worst {n.WorstDamage * 100:0}%",
                        "Damage builds up until the pipe bursts. Find the cause and replace damaged pipes.", n.Pos);
                if (n.Content == "Gas" && n.LiquidRatio > _s.PipeLiquidInGasRatio)
                    Add(list, $"pipe.liquid.{n.Id}", Severity.Warning, "Pipes", $"{name}: liquid in a gas pipe ({n.LiquidRatio * 100:0}%)",
                        "Something condensed: the gas is too cold or too compressed. Gas pipes take damage from liquid; warm it or use liquid pipes.", n.Pos);
            }
        }

        // ---------------------------------------------------------------- power

        void PowerRules(Snapshot snap, List<Candidate> list)
        {
            foreach (var p in snap.Power)
            {
                if (p.Devices == 0 && p.Batteries == 0) continue;
                var name = PowerDiagnosis.NetName(p);
                Vec3? at = PowerDiagnosis.NetPos(p, out var netPos) ? netPos : (Vec3?)null;
                var which = p.BatteryUnits.Count > 0 ? $" Batteries: {PowerDiagnosis.BatteryList(p)}." : "";
                if (p.DemandW > p.SupplyW + 1f)
                    Add(list, $"power.short.{p.Id}", Severity.Critical, "Power", $"{name}: not enough power ({p.DemandW:0} W needed, {p.SupplyW:0} W available)",
                        PowerHint(snap, p), at);

                if (p.CableLimitW > 0 && p.LoadW >= p.CableLimitW * _s.CableWarnRatio)
                    Add(list, $"power.cable.{p.Id}", p.LoadW >= p.CableLimitW * 0.95f ? Severity.Critical : Severity.Warning, "Power",
                        $"{name}: cables near their limit ({PowerDiagnosis.Watts(p.LoadW)} of {PowerDiagnosis.Watts(p.CableLimitW)})",
                        $"If the power flowing here goes above {PowerDiagnosis.Watts(p.CableLimitW)}, a piece of cable burns out. " +
                        (p.NormalCables > 0 && p.HeavyCables + p.SuperHeavyCables > 0
                            ? $"{p.NormalCables} normal cable piece(s) set the limit for the whole line: replace them with heavy cable."
                            : p.NormalCables > 0 ? "Use heavy cable for this line, or split the load with a transformer."
                            : "Split the load with a transformer.") +
                        " Battery charging counts too.", at);

                if (PowerDiagnosis.IsDeficit(p, snap))
                {
                    var gen = PowerDiagnosis.Upstream(p, snap).generated;
                    var left = FormatMinutes(p.StoredJ / -p.BatteryRateW / 60f);
                    Add(list, $"power.deficit.{p.Id}", Severity.Warning, "Power", $"{name}: power deficit, batteries empty in {left}",
                        $"Generators make {PowerDiagnosis.Watts(gen)} but devices use {PowerDiagnosis.Watts(p.DemandW)}, and no solar panels feed this network, so daytime won't refill the batteries. Add generation or turn devices off.{which}", at);
                }

                if (p.Batteries > 0 && p.CapacityJ > 0)
                {
                    var draining = p.BatteryRateW < -1f;
                    if (draining && p.StoredRatio < _s.BatteryLowRatio)
                        Add(list, $"power.batteryLow.{p.Id}", Severity.Warning, "Power", $"{name}: batteries at {p.StoredRatio * 100:0}% and draining",
                            PowerHint(snap, p) + which, at);
                    if (draining)
                    {
                        var minutes = p.StoredJ / -p.BatteryRateW / 60f;
                        if (minutes < _s.BatteryEmptySoonMinutes)
                            Add(list, $"power.emptySoon.{p.Id}", Severity.Critical, "Power", $"{name}: batteries empty in {FormatMinutes(minutes)}",
                                PowerHint(snap, p) + which, at);
                    }
                }
            }
        }

        static string PowerHint(Snapshot snap, PowerNetInfo p)
        {
            if (p.SolarPanels > 0 && p.SolarW < 1f && !snap.SunUp && p.GeneratedW < 1f) return "Night: solar panels are producing nothing. Add batteries or another generator.";
            if (p.GeneratedW < 1f) return "Nothing on this network is making power. Check that your generators have fuel and are switched on, or add another power source.";
            if (snap.Weather.Running && p.SolarW < p.GeneratedW + 1f) return "A storm is blocking the sun, so solar output is down.";
            if (p.GeneratedW < p.DemandW) return $"Generators make {p.GeneratedW:0} W but devices want {p.DemandW:0} W. Add generation or turn devices off.";
            return "Demand is higher than supply. Check for new or stuck high-power devices.";
        }

        public static string FormatMinutes(float minutes)
        {
            if (float.IsInfinity(minutes) || float.IsNaN(minutes)) return "-";
            if (minutes < 1) return $"{minutes * 60:0} s";
            if (minutes < 60) return $"{minutes:0} min";
            return $"{(int)(minutes / 60)} h {minutes % 60:00} min";
        }

        // ---------------------------------------------------------------- devices

        void DeviceRules(Snapshot snap, List<Candidate> list)
        {
            foreach (var d in snap.Devices)
            {
                var name = string.IsNullOrEmpty(d.Name) ? d.Prefab : d.Name;
                if (d.Broken)
                    Add(list, $"device.broken.{d.Id}", Severity.Critical, "Devices", $"{name} is broken",
                        "Fully damaged: it no longer works. Repair or replace it.", d.Pos);
                else if (d.Damage >= _s.DeviceDamagedRatio)
                    Add(list, $"device.damaged.{d.Id}", Severity.Warning, "Devices", $"{name} damaged {d.Damage * 100:0}%",
                        "Repair it before it breaks (welder or duct tape, depending on damage type).", d.Pos);
                if (d.Error && _s.DeviceErrorAlerts)
                    Add(list, $"device.error.{d.Id}", Severity.Warning, "Devices", $"{name} shows an error",
                        d.Powered ? "Its error light is on: usually blocked input/output, wrong settings or a missing part." : "Its error light is on and it has no power.", d.Pos);
            }
        }

        // ---------------------------------------------------------------- airlocks

        void AirlockRules(Snapshot snap, List<Candidate> list)
        {
            foreach (var a in snap.Airlocks)
                foreach (var (key, sev, title, hint) in AirlockCheck.Alerts(a))
                    Add(list, $"airlock.{key}.{a.Id}", sev, "Atmosphere", title, hint, a.Pos);
        }

        // ---------------------------------------------------------------- weather

        void WeatherRules(Snapshot snap, List<Candidate> list)
        {
            if (!_s.StormAlerts) return;
            var w = snap.Weather;
            if (w.Running)
                Add(list, "weather.running", Severity.Warning, "Weather", $"{w.State} in progress",
                    "Stay inside. Storms block solar power and can damage exposed things.", null, 0);
            else if (w.Scheduled)
                Add(list, "weather.scheduled", Severity.Info, "Weather", $"{w.State.Replace("Scheduled", "")} coming in {FormatMinutes(w.SecondsUntil / 60f)}",
                    "Charge batteries, head inside and close up before it hits.", null, 0);
        }

        // ---------------------------------------------------------------- player

        void PlayerRules(Snapshot snap, List<Candidate> list)
        {
            var p = snap.Player;
            if (!p.Present || p.Dead) return;
            if (p.Food < _s.FoodLow)
                Add(list, "player.food", p.Food < _s.FoodLow / 2 ? Severity.Critical : Severity.Warning, "Player", $"Food low: {p.Food * 100:0}%", "Eat something soon.");
            if (p.Water < _s.WaterLow)
                Add(list, "player.water", p.Water < _s.WaterLow / 2 ? Severity.Critical : Severity.Warning, "Player", $"Water low: {p.Water * 100:0}%", "Drink: fill a water bottle or use a drinking fountain.");
            if (p.Health < _s.HealthLow)
                Add(list, "player.health", Severity.Critical, "Player", $"Health low: {p.Health * 100:0}%", "Get to safety and heal.", null, 0);
            if (p.HasSuit && p.SuitAirKPa >= 0 && p.SuitAirKPa < _s.SuitAirLowKPa)
                Add(list, "player.suitAir", Severity.Warning, "Player", $"Suit air tank low: {p.SuitAirKPa:0} kPa", "Refill or swap the suit's air tank.");
            if (p.HasSuit && p.SuitBattery >= 0 && p.SuitBattery < _s.SuitBatteryLow)
                Add(list, "player.suitBattery", Severity.Warning, "Player", $"Suit battery low: {p.SuitBattery * 100:0}%", "Charge or swap the suit battery.");
        }

        // ---------------------------------------------------------------- plants

        void PlantRules(Snapshot snap, List<Candidate> list)
        {
            foreach (var p in snap.Plants)
            {
                if (p.Dead)
                    Add(list, $"plant.dead.{p.Id}", Severity.Warning, "Plants", $"{p.Name} died", "Remove it and replant.", p.Pos, _s.PlantHoldSeconds);
                else if (p.Problems.Count > 0)
                    Add(list, $"plant.stress.{p.Id}", Severity.Info, "Plants", $"{p.Name} struggling: {string.Join(", ", p.Problems)}",
                        PlantHint(p.Problems), p.Pos, _s.PlantHoldSeconds);
            }
        }

        static string PlantHint(List<string> problems)
        {
            var first = problems[0];
            switch (first)
            {
                case "dry": return "Its tray needs water.";
                case "cold": return "Air too cold for this plant. Heat the greenhouse.";
                case "hot": return "Air too hot for this plant. Cool the greenhouse.";
                case "suffocating": return "It needs CO2 to breathe (and O2 at night). Check the greenhouse air.";
                case "low pressure": return "Air pressure too low for this plant.";
                case "high pressure": return "Air pressure too high for this plant.";
                case "bad gas": return "A harmful gas is in the air around it.";
                case "water cold": return "Its water is too cold.";
                case "water hot": return "Its water is too hot.";
                default: return "Check its light, water and air.";
            }
        }
    }
}
