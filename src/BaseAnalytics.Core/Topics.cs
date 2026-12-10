using System.Collections.Generic;
using System.Linq;
using static System.FormattableString;

namespace BaseAnalytics.Core
{
    /// <summary>One thing in an explainer: a prefab, the kit that builds it (if any) and when to use it.</summary>
    public sealed class TopicRow
    {
        public string Prefab = "";
        public string Kit = "";
        public string Use = "";
    }

    public sealed class TopicSection
    {
        public string Heading = "";
        public List<TopicRow> Rows = new List<TopicRow>();
    }

    /// <summary>"What's the difference between..." explainers. Text uses {PrefabName} tokens like the guides.</summary>
    public sealed class Topic
    {
        public string Id = "";
        public string Title = "";
        public string Intro = "";
        public List<TopicSection> Sections = new List<TopicSection>();
        public List<string> Tips = new List<string>();
    }

    public static class Topics
    {
        static TopicRow R(string prefab, string kit, string use) => new TopicRow { Prefab = prefab, Kit = kit, Use = use };
        static TopicSection S(string heading, params TopicRow[] rows) => new TopicSection { Heading = heading, Rows = rows.ToList() };

        public static Topic Pipes(GameFacts f)
        {
            var t = new Topic
            {
                Id = "pipes",
                Title = "Pipes: regular, insulated and liquid",
                Intro = "Gases and liquids need their own pipe types. The other big choice is insulation: a regular pipe slowly takes on the temperature around it, an insulated one barely does.",
                Sections =
                {
                    S("Gas",
                        R("StructurePipeStraight", "ItemKitPipe", "The default gas pipe. Cheap. The gas inside drifts toward the temperature around the pipe: handy for cooling, bad for lines that must stay hot or cold."),
                        R("StructureInsulatedPipeStraight", "ItemKitInsulatedPipe", "Keeps the gas at its own temperature. Use it for hot furnace lines, cold lines, and pipes that run outside on Mars. You can upgrade a regular pipe in place with the kit and a wrench.")),
                    S("Liquid",
                        R("StructurePipeLiquidStraight", "ItemKitPipeLiquid", "Only for liquids (water, liquid gases). Bursts at a much lower pressure than gas pipes."),
                        R("StructureInsulatedPipeLiquidStraight", "ItemKitInsulatedLiquidPipe", "Liquid pipe that keeps its temperature. Use it where liquid could freeze or boil.")),
                    S("Changing temperature on purpose",
                        R("StructurePipeRadiator", "ItemKitPipeRadiator", "The opposite of insulation: speeds up heat exchange with the surroundings. Several on a pipe outside cool the gas faster."),
                        R("StructurePipeHeater", "ItemPipeHeater", "Adds heat to the pipe's contents. Needs power.")),
                },
                Tips =
                {
                    Invariant($"A pipe is damaged when the pressure difference between inside and outside goes above its limit: {GameFacts.GasPipeMaxKPa:N0} kPa for gas pipes, {GameFacts.LiquidPipeMaxKPa:N0} kPa for liquid pipes. The game marks pipes as stressed at {GameFacts.StressedRatio * 100:0}%, and so does this dashboard."),
                    Invariant($"Liquid in a gas pipe damages it once liquid fills more than {GameFacts.LiquidInGasPipeRatio * 100:0}% of the pipe. It happens when gas cools until part of it condenses (water vapour, or CO2 at high pressure). Insulate those lines, or drain the liquid into a liquid pipe with a {{StructureCondensationValve}}."),
                    "Gas that freezes inside a pipe damages it too. Uninsulated pipes outside on a cold night are the usual cause.",
                    "The long pipe pieces (Straight 3, 5 and 10) can't be upgraded with insulation later, so decide before you lay them.",
                },
            };
            if (!float.IsNaN(f.PipeHeatScale) && !float.IsNaN(f.InsulatedPipeHeatScale) && f.InsulatedPipeHeatScale > 0 && f.PipeHeatScale > f.InsulatedPipeHeatScale)
                t.Tips.Insert(0, Invariant($"In your game version a regular pipe exchanges heat about {f.PipeHeatScale / f.InsulatedPipeHeatScale:0} times faster than an insulated one."));
            else if (!float.IsNaN(f.InsulatedPipeHeatScale) && f.InsulatedPipeHeatScale <= 0)
                t.Tips.Insert(0, "In your game version insulated pipes exchange no heat at all with their surroundings.");
            return t;
        }

        public static readonly Topic Valves = new Topic
        {
            Id = "valves",
            Title = "Valves, regulators and pumps",
            Intro = "Pipes connected together share one atmosphere. Valves, regulators and pumps sit between two pipe networks and decide what passes. Valves and regulators only let gas flow from higher to lower pressure; pumps can push it uphill.",
            Sections =
            {
                S("Open or closed",
                    R("StructureValve", "ItemPipeValve", "Open or shut by hand. Use it to isolate part of a line, e.g. to work on it or to keep a tank closed."),
                    R("StructureDigitalValve", "ItemPipeDigitalValve", "The same, but switched by logic (a switch, sensor or IC10 chip), so it can react on its own."),
                    R("StructurePipeOneWayValve", "", "Lets gas through in one direction only. Use it to stop gas flowing back, e.g. from a room into a supply line.")),
                S("Holding a pressure",
                    R("StructurePressureRegulator", "ItemKitRegulator", "Keeps the OUTPUT side at a set pressure. Use it to feed a line, a room or a device at a steady pressure from a full tank."),
                    R("StructureBackPressureRegulator", "ItemKitRegulator", "Keeps the INPUT side at a set pressure: it only lets gas out once the input goes above the setting. Use it as an overflow or relief so a line never goes over a pressure.")),
                S("Moving gas",
                    R("StructureVolumePump", "ItemPipeVolumePump", "Moves a set amount of gas per tick from input to output, even into higher pressure. Use it to fill tanks or empty a line. Needs power."),
                    R("StructureTurboVolumePump", "ItemKitTurboVolumePump", "Moves 10 times more than a volume pump and can run in either direction. For big tanks and fast transfers.")),
                S("Between gas and liquid",
                    R("StructureCondensationValve", "", "Drains liquid out of a gas pipe into a liquid pipe, one way. Fixes 'liquid in a gas pipe' damage."),
                    R("StructureExpansionValve", "", "Lets liquid out of a liquid pipe into a gas pipe, where it evaporates. Used in cooling loops."),
                    R("StructurePurgeValve", "", "Removes gas from a liquid pipe into a gas pipe, keeping the liquid side at a target pressure.")),
            },
            Tips =
            {
                "Which one do I need? Keep a line at a steady pressure: {StructurePressureRegulator}. Stop a line going over a pressure: {StructureBackPressureRegulator}. Stop backflow: {StructurePipeOneWayValve}. Push gas into a fuller tank: {StructureVolumePump}.",
                "Each of these splits the pipes into two separate networks. Check which side is input and which is output before you place it.",
                "Liquid lines have their own versions (liquid valve, liquid volume pump, liquid regulators). Don't mix them up with the gas ones.",
            },
        };

        public static Topic Cables(GameFacts f)
        {
            var normal = f.CableLimit("normal", 5000f);
            var heavy = f.CableLimit("heavy", 100000f);
            var t = new Topic
            {
                Id = "cables",
                Title = "Cables, fuses and transformers",
                Intro = Invariant($"Every cable piece has a power limit. If more power flows through a network than its weakest cable can carry, a cable piece burns out. Normal cable: {PowerDiagnosis.Watts(normal)}. Heavy cable: {PowerDiagnosis.Watts(heavy)}."),
                Sections =
                {
                    S("Cable",
                        R("ItemCableCoil", "", Invariant($"Normal cable, safe up to {PowerDiagnosis.Watts(normal)}. Fine for rooms, lights and small devices.")),
                        R("ItemCableCoilHeavy", "", Invariant($"Heavy cable, up to {PowerDiagnosis.Watts(heavy)}. Use it for the main line between generators, batteries and big machines."))),
                    S("Protection and splitting",
                        R("StructureCableFuse5k", "ItemCableFuse", "A fuse breaks before the cable burns, and is cheap to replace. Comes in 1, 5, 50 and 100 kW."),
                        R("StructureTransformerSmall", "ItemKitTransformerSmall", "Caps how much power flows into the network behind it (0 to 5000 W). Also stops logic data passing through."),
                        R("StructureTransformer", "ItemKitTransformer", "The large version, for heavy lines.")),
                },
                Tips =
                {
                    "The whole network is only as strong as its weakest piece: one normal cable in a heavy line makes it a normal line.",
                    "Battery charging counts. A battery bank charging from strong generators can pull more than a normal cable carries, even if your devices use little.",
                    "The Diagnostics tab shows each network's load against its weakest cable.",
                },
            };
            if (f.CableLimitW.TryGetValue("superHeavy", out var sh) && sh > 0)
                t.Sections[0].Rows.Add(R("ItemCableCoilSuperHeavy", "", Invariant($"Super-heavy cable, up to {PowerDiagnosis.Watts(sh)}. For very large power plants.")));
            return t;
        }

        public static readonly Topic Smelting = new Topic
        {
            Id = "smelting",
            Title = "Smelting: arc furnace, furnace, advanced furnace",
            Intro = "Ore becomes ingots in a furnace. Pure metals are easy; alloys (steel, invar, electrum and others) need the right temperature, pressure and ingredient ratio.",
            Sections =
            {
                S("Furnaces",
                    R("StructureArcFurnace", "ItemKitArcFurnace", "Start here. Uses power to smelt ore into pure ingots, one at a time. Can't make alloys. Releases some gases, so keep it out of your living space."),
                    R("StructureFurnace", "ItemKitFurnace", "Burns oxygen and methane to reach high temperature and pressure. Needed for alloys. A simple fuel mix is Oxite and Volatiles at 1:2, put straight in."),
                    R("StructureAdvancedFurnace", "ItemKitAdvancedFurnace", "Has built-in inlet and outlet pumps to control its own pressure, which makes the pressure-sensitive alloys much easier.")),
            },
            Tips =
            {
                "Smelting at too low a temperature gives reagents instead of an ingot. Recycle them and try again.",
                "Search an alloy in How-to (e.g. 'invar') to see the exact temperature and pressure window from your game's data.",
            },
        };

        public static Topic[] All(GameFacts f) => new[] { Pipes(f), Valves, Cables(f), Smelting };

        public static Topic ById(string id, GameFacts f) => All(f).FirstOrDefault(t => t.Id == id);

        public static IEnumerable<string> Prefabs(Topic t) =>
            t.Sections.SelectMany(s => s.Rows).SelectMany(r => new[] { r.Prefab, r.Kit })
                .Concat(t.Tips.SelectMany(Guides.Tokens))
                .Where(p => !string.IsNullOrEmpty(p)).Distinct();
    }
}
