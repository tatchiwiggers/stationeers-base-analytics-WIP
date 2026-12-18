using System.Collections.Generic;

namespace BaseAnalytics.Core
{
    /// <summary>JSON for the web dashboard: /api/state and /api/history.</summary>
    public static class StateJson
    {
        const float K = 273.15f;

        public static string State(BaseState st, string modVersion)
        {
            var w = new JsonWriter();
            w.BeginObject();
            w.Prop("version", modVersion);
            w.Prop("seq", st.Sequence);
            w.Prop("score", st.Score);
            w.Prop("grade", st.Grade);
            w.Name("categories").BeginObject();
            foreach (var kv in st.CategoryScores) w.Prop(kv.Key, kv.Value);
            w.EndObject();

            var s = st.Snapshot;
            w.Name("world").BeginObject()
                .Prop("save", s.SaveName).Prop("planet", s.World).Prop("day", s.Day)
                .Prop("timeOfDay", s.TimeOfDay, 3).Prop("dayLength", s.DayLengthSeconds).Prop("sunUp", s.SunUp)
                .Prop("simTime", s.SimTime, 1).Prop("tick", s.Tick).Prop("devices", s.DeviceCount)
                .EndObject();

            w.Name("alerts").BeginArray();
            foreach (var a in st.Alerts) Alert(w, a, s);
            w.EndArray();

            Suggestions(w, "fixNow", st.FixNow, s);
            Suggestions(w, "buildNext", st.BuildNext, s);

            w.Name("deviceTypes").BeginObject();
            foreach (var kv in s.DeviceTypes) w.Prop(kv.Key, kv.Value);
            w.EndObject();

            w.Name("log").BeginArray();
            for (var i = st.Log.Count - 1; i >= 0 && i >= st.Log.Count - 60; i--)
            {
                var e = st.Log[i];
                w.BeginObject().Prop("t", e.Time, 1).Prop("kind", e.Kind).Prop("severity", SevName(e.Severity))
                    .Prop("category", e.Category).Prop("title", e.Title).EndObject();
            }
            w.EndArray();

            w.Name("rooms").BeginArray();
            foreach (var r in s.Rooms)
            {
                w.BeginObject().Prop("id", r.Id).Prop("habitat", r.IsHabitat).Prop("cells", r.Cells)
                    .Prop("pressure", r.PressureKPa, 1).Prop("tempC", r.TempK - K, 1)
                    .Prop("o2", r.O2KPa, 2).Prop("n2", r.N2KPa, 2).Prop("co2", r.CO2KPa, 2)
                    .Prop("volatiles", r.VolatilesKPa, 2).Prop("pollutant", r.PollutantKPa, 3).Prop("n2o", r.N2OKPa, 2)
                    .Prop("fire", r.Fire);
                Pos(w, r.Pos, s.Player);
                w.EndObject();
            }
            w.EndArray();

            w.Name("pipes").BeginArray();
            foreach (var n in s.Pipes)
            {
                w.BeginObject().Prop("id", n.Id).Prop("content", n.Content).Prop("pressure", n.PressureKPa, 1)
                    .Prop("tempC", n.TempK - K, 1).Prop("maxPressure", n.MaxPressureKPa, 0).Prop("pipes", n.PipeCount)
                    .Prop("stressed", n.Stressed).Prop("burst", n.Burst).Prop("damaged", n.Damaged)
                    .Prop("worstDamage", n.WorstDamage, 2).Prop("liquidRatio", n.LiquidRatio, 3);
                Pos(w, n.Pos, s.Player);
                w.EndObject();
            }
            w.EndArray();

            w.Name("airlocks").BeginArray();
            foreach (var a in s.Airlocks)
            {
                var r = AirlockCheck.Assess(a);
                var ok = r.Ok;
                w.BeginObject().Prop("id", a.Id).Prop("name", AirlockCheck.Name(a)).Prop("state", a.State).Prop("advanced", a.Advanced)
                    .Prop("pressure", a.PressureKPa, 1).Prop("need", r.NeedKPa, 1).Prop("doorOpen", a.DoorOpen)
                    .Prop("known", r.Known).Prop("supply", r.SupplyKPa, 1).Prop("reach", r.ReachKPa, 1)
                    .Prop("enough", r.Enough).Prop("stalled", r.Stalled).Prop("noPipe", r.NoPipe).Prop("ok", ok)
                    .Prop("noPower", r.NoPower.Count > 0).Prop("stuckSeconds", a.StuckSeconds, 0)
                    .Prop("fix", ok ? "" : AirlockCheck.FixHint(a, r));
                w.Name("vents").BeginArray();
                foreach (var v in a.Vents)
                    w.BeginObject().Prop("name", v.Name).Prop("fills", v.Fills).Prop("on", v.On).Prop("powered", v.Powered)
                        .Prop("flow", v.Flow).Prop("pipe", v.PipeId).Prop("pipePressure", v.PipeKPa, 1).EndObject();
                w.EndArray();
                Pos(w, a.Pos, s.Player);
                w.EndObject();
            }
            w.EndArray();

            var overall = PowerDiagnosis.Overall(s);
            w.Name("powerVerdict").BeginObject().Prop("status", PowerDiagnosis.StatusName(overall.Status)).Prop("text", overall.Text).EndObject();

            w.Name("power").BeginArray();
            foreach (var p in s.Power)
            {
                var minutes = p.BatteryRateW < -1f ? p.StoredJ / -p.BatteryRateW / 60f : float.NaN;
                var verdict = PowerDiagnosis.Diagnose(p, s);
                w.BeginObject().Prop("id", p.Id).Prop("supply", p.SupplyW, 0).Prop("demand", p.DemandW, 0)
                    .Prop("used", p.UsedW, 0).Prop("shortfall", p.ShortfallW, 0).Prop("charging", p.ChargingW, 0).Prop("generated", p.GeneratedW, 0)
                    .Prop("solar", p.SolarW, 0).Prop("batteries", p.Batteries).Prop("stored", p.StoredJ, 0)
                    .Prop("capacity", p.CapacityJ, 0).Prop("rate", p.BatteryRateW, 0).Prop("devices", p.Devices)
                    .Prop("minutesLeft", minutes, 1)
                    .Prop("status", PowerDiagnosis.StatusName(verdict.Status)).Prop("verdict", verdict.Text).Prop("name", PowerDiagnosis.NetName(p))
                    .Prop("cableLimit", p.CableLimitW, 0).Prop("load", p.LoadW, 0)
                    .Prop("solarPanels", p.SolarPanels).Prop("stormProofPanels", p.StormProofPanels)
                    .Prop("wind", p.WindW, 0).Prop("windTurbines", p.WindTurbines);
                PowerDevices(w, "generators", p.Generators, s);
                PowerDevices(w, "consumers", p.Consumers, s);
                w.Name("batteryUnits").BeginArray();
                foreach (var b in p.BatteryUnits)
                {
                    w.BeginObject().Prop("id", b.Id).Prop("name", b.Name).Prop("labeled", b.Labeled).Prop("ratio", b.Ratio, 3)
                        .Prop("stored", b.StoredJ, 0).Prop("capacity", b.CapacityJ, 0);
                    Pos(w, b.Pos, s.Player);
                    w.EndObject();
                }
                w.EndArray();
                Ids(w, "feeds", p.Feeds);
                Ids(w, "fedBy", p.FedBy);
                w.EndObject();
            }
            w.EndArray();

            w.Name("devices").BeginArray();
            foreach (var d in s.Devices)
            {
                w.BeginObject().Prop("id", d.Id).Prop("name", d.Name).Prop("prefab", d.Prefab).Prop("error", d.Error)
                    .Prop("broken", d.Broken).Prop("damage", d.Damage, 2).Prop("on", d.On).Prop("powered", d.Powered).Prop("labeled", d.Labeled);
                Pos(w, d.Pos, s.Player);
                w.EndObject();
            }
            w.EndArray();

            var pl = s.Player;
            w.Name("player").BeginObject().Prop("present", pl.Present).Prop("dead", pl.Dead).Prop("unconscious", pl.Unconscious)
                .Prop("food", pl.Food, 3).Prop("water", pl.Water, 3).Prop("oxygen", pl.Oxygen, 3).Prop("health", pl.Health, 3)
                .Prop("hasSuit", pl.HasSuit).Prop("suitAir", pl.SuitAirKPa, 0).Prop("suitBattery", pl.SuitBattery, 3)
                .Prop("helmetClosed", pl.HelmetClosed).Prop("airKnown", pl.AirKnown).Prop("airPressure", pl.AirPressureKPa, 1)
                .Prop("airTempC", pl.AirTempK - K, 1).Prop("airO2", pl.AirO2KPa, 2)
                .EndObject();

            w.Name("needs").BeginArray();
            foreach (var n in st.Needs)
                w.BeginObject().Prop("key", n.Key).Prop("label", n.Label).Prop("status", n.Status).Prop("value", n.Value)
                    .Prop("detail", n.Detail).Prop("seconds", n.Seconds ?? double.NaN, 0).EndObject();
            w.EndArray();

            var bd = s.Body; var sup = s.Supplies;
            w.Name("body").BeginObject().Prop("known", bd.Known).Prop("waste", bd.Waste, 3).Prop("hygiene", bd.Hygiene, 3)
                .Prop("mood", bd.Mood, 3).Prop("soiled", bd.Soiled).Prop("sanitationOn", bd.SanitationOn)
                .Prop("suitO2Mol", bd.SuitO2Mol, 2).Prop("o2MolPerSec", bd.O2MolPerSec, 5).Prop("breathingFromTank", bd.BreathingFromTank)
                .Prop("foodBarsPerSec", bd.FoodBarsPerSec, 7).Prop("waterBarsPerSec", bd.WaterBarsPerSec, 7).Prop("thirstTempC", bd.ThirstTempC, 1)
                .Prop("hygienePerSec", bd.HygienePerSec, 7).Prop("moodPerSec", bd.MoodPerSec, 7).EndObject();
            w.Name("supplies").BeginObject().Prop("scanned", sup.Scanned).Prop("radius", sup.RadiusM, 0)
                .Prop("foodBars", sup.FoodBars, 2).Prop("foodItems", sup.FoodItems).Prop("waterBars", sup.WaterBars, 2)
                .Prop("waterItems", sup.WaterItems).Prop("o2Mol", sup.O2Mol, 2)
                .Prop("toilets", sup.Toilets).Prop("showers", sup.Showers)
                .Prop("carriedFood", sup.CarriedFood).Prop("carriedWater", sup.CarriedWater)
                .Prop("o2Tanks", sup.O2Tanks).Prop("tankWaterL", sup.TankWaterL, 1);
            w.Name("foodKinds").BeginObject(); foreach (var kv in sup.FoodKinds) w.Prop(kv.Key, kv.Value); w.EndObject();
            w.Name("waterKinds").BeginObject(); foreach (var kv in sup.WaterKinds) w.Prop(kv.Key, kv.Value); w.EndObject();
            w.EndObject();

            w.Name("plants").BeginArray();
            foreach (var p in s.Plants)
            {
                w.BeginObject().Prop("id", p.Id).Prop("name", p.Name).Prop("stage", p.Stage).Prop("maturity", p.Maturity, 3)
                    .Prop("mature", p.Mature).Prop("dead", p.Dead).Prop("efficiency", p.EfficiencyPercent);
                w.Name("problems").BeginArray();
                foreach (var pr in p.Problems) w.Value(pr);
                w.EndArray();
                w.EndObject();
            }
            w.EndArray();

            var we = s.Weather;
            w.Name("weather").BeginObject().Prop("state", we.State).Prop("event", we.Name).Prop("display", we.Display).Prop("worldHasStorms", we.WorldHasStorms).Prop("scheduled", we.Scheduled).Prop("running", we.Running)
                .Prop("secondsUntil", we.SecondsUntil, 0).Prop("length", we.LengthSeconds, 0).EndObject();

            w.Name("readErrors").BeginArray();
            foreach (var e in s.ReadErrors) w.Value(e);
            w.EndArray();

            w.EndObject();
            return w.ToString();
        }

        public static string History(BaseState st)
        {
            var w = new JsonWriter();
            w.BeginObject();
            w.Name("points").BeginArray();
            foreach (var p in st.History)
            {
                w.BeginArray().Value(p.T, 1).Value(p.SupplyW, 0).Value(p.DemandW, 0).Value(p.GeneratedW, 0)
                    .Value(p.Battery, 4).Value(p.HabitatPressureKPa, 1).Value(p.HabitatO2KPa, 2).Value(p.HabitatTempC, 1)
                    .Value(p.Alerts).Value(p.Score).EndArray();
            }
            w.EndArray();
            w.Name("columns").BeginArray();
            foreach (var c in new[] { "t", "supply", "demand", "generated", "battery", "pressure", "o2", "tempC", "alerts", "score" }) w.Value(c);
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }

        static void Alert(JsonWriter w, Alert a, Snapshot s)
        {
            w.BeginObject().Prop("key", a.Key).Prop("severity", SevName(a.Severity)).Prop("category", a.Category)
                .Prop("title", a.Title).Prop("hint", a.Hint).Prop("raisedAt", a.RaisedAt, 1);
            if (a.HasPos) Pos(w, a.Pos, s.Player);
            w.EndObject();
        }

        static void PowerDevices(JsonWriter w, string name, List<PowerDeviceInfo> list, Snapshot s)
        {
            w.Name(name).BeginArray();
            foreach (var d in list)
            {
                w.BeginObject().Prop("id", d.Id).Prop("name", d.Name).Prop("w", d.W, 0).Prop("on", d.On);
                if (d.LinkedNetwork != 0) w.Prop("to", d.LinkedNetwork);
                w.Prop("labeled", d.Labeled);
                Pos(w, d.Pos, s.Player);
                w.EndObject();
            }
            w.EndArray();
        }

        static void Suggestions(JsonWriter w, string name, List<Suggestion> list, Snapshot s)
        {
            w.Name(name).BeginArray();
            foreach (var x in list)
            {
                w.BeginObject().Prop("key", x.Key ?? "").Prop("title", x.Title).Prop("why", x.Why).Prop("category", x.Category).Prop("priority", x.Priority).Prop("guideId", x.GuideId ?? "");
                if (x.HasPos) { Pos(w, x.Pos, s.Player); w.Prop("places", x.Places); }
                w.EndObject();
            }
            w.EndArray();
        }

        static void Ids(JsonWriter w, string name, List<long> ids)
        {
            w.Name(name).BeginArray();
            foreach (var id in ids) w.Value(id);
            w.EndArray();
        }

        /// <summary>Position plus "where" in words, relative to the player right now.</summary>
        static void Pos(JsonWriter w, Vec3 p, PlayerInfo pl)
        {
            w.Name("pos").BeginArray().Value(p.X, 1).Value(p.Y, 1).Value(p.Z, 1).EndArray();
            w.Prop("where", Where.Describe(p, pl));
        }

        public static string SevName(Severity s) => s == Severity.Critical ? "critical" : s == Severity.Warning ? "warning" : "info";
    }
}
