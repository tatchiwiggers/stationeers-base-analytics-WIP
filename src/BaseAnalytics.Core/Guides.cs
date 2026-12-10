using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BaseAnalytics.Core
{
    public sealed class GuidePart
    {
        public string Prefab = "";
        public string Qty = "1";
        /// <summary>What the part is for in this build.</summary>
        public string Role = "";
    }

    /// <summary>
    /// A step-by-step build for new players. Text may reference items as {PrefabName}; they are
    /// replaced by the in-game name. Every prefab here must exist in the game's data (see tests).
    /// </summary>
    public sealed class Guide
    {
        public string Id = "";
        public string Title = "";
        public string Goal = "";
        public List<GuidePart> Parts = new List<GuidePart>();
        public List<string> Steps = new List<string>();
        public List<string> Tips = new List<string>();
    }

    public static class Guides
    {
        static GuidePart P(string prefab, string qty, string role) => new GuidePart { Prefab = prefab, Qty = qty, Role = role };

        /// <summary>The solar guide changes with what the game allows (storm-proof panels, glass that passes sunlight).</summary>
        public static Guide Solar(GameFacts f)
        {
            var g = new Guide
            {
                Id = "solar",
                Title = "Solar power that survives storms",
                Goal = "Free power every day that refills your batteries. On Mars, dust storms (every 3-12 days, 2-10 minutes long) cut solar output to 30% and damage panels left in the open.",
            };
            g.Parts.Add(P("ItemKitSolarPanelBasicReinforced", "4+", "Storm-proof panels (Solar Panel Heavy). Best choice on Mars."));
            g.Parts.Add(P("ItemKitSolarPanelBasic", "4+", "Cheaper panels if you can't make the heavy ones yet. Storms will scratch them."));
            g.Parts.Add(P("ElectronicPrinterMod", "1", "Upgrades your Electronics Printer so it can print the heavy panel kits."));
            g.Parts.Add(P("ItemInvarIngot", "10 per kit", "Alloy for the heavy kit. Smelted in a Furnace at high pressure (see 'how to make')."));
            g.Parts.Add(P("ItemElectrumIngot", "2 per kit", "Alloy for the heavy kit, also smelted in a Furnace."));
            g.Parts.Add(P("ItemCableCoil", "1 stack", "Connects the panels to each other and to your battery."));
            g.Parts.Add(P("ItemKitBattery", "1+", "Stores daytime power for the night (see the battery guide)."));
            g.Parts.Add(P("ItemDuctTape", "a few", "Repairs storm damage on regular panels."));

            g.Steps.Add("Pick a flat spot outside with a clear view of the sky. Anything above or beside a panel that blocks the sun's direction lowers its output.");
            g.Steps.Add("For storm-proof panels: weld the {ElectronicPrinterMod} onto your Electronics Printer (welding torch or arc welder). That unlocks {ItemKitSolarPanelBasicReinforced}. It also needs {ItemInvarIngot} and {ItemElectrumIngot}. Both are alloys smelted in a Furnace, but only inside a temperature and pressure window (shown in the parts list). Invar needs very high pressure, so it's the hard part.");
            g.Steps.Add("Place the panel kits in a row with gaps between them, and run {ItemCableCoil} from panel to panel.");
            g.Steps.Add("Run the cable to the INPUT side of a Station Battery. Connect the battery's OUTPUT side to your base's cables. Generation then charges the battery, and the base draws from it.");
            g.Steps.Add("Check the result on this dashboard: the power card shows solar watts during the day, and the 'deficit' warning should go away.");

            var sunWindows = f?.SunWindows.Select(w => w.Prefab).ToList() ?? new List<string>();
            if (f != null && f.Loaded && sunWindows.Count > 0)
            {
                g.Tips.Add("Glass room option (checked against your game's data): these windows let sunlight reach panels: " +
                           string.Join(", ", sunWindows.Take(4).Select(p => "{" + p + "}")) +
                           ". A panel inside a SEALED and PRESSURISED room (more than 1 kPa above the outside air) takes no storm damage, so regular panels under that glass are safe.");
            }
            else if (f != null && f.Loaded)
            {
                g.Tips.Add("Glass room option: checked against your game's data, window glass blocks the sun's rays for solar panels, so panels inside a greenhouse make no power. Use the heavy (storm-proof) panels outside instead.");
            }
            else
            {
                g.Tips.Add("Glass room option: the mod hasn't checked yet whether glass lets sunlight through. Load a world and look again.");
            }
            g.Tips.Add("A storm only lasts a few minutes. Regular panels lose a little health per storm; one piece of duct tape repairs them.");
            g.Tips.Add("Later: a {StructureDaylightSensor} plus logic can turn the panels to face the sun for more power.");
            return g;
        }

        public static readonly Guide Battery = new Guide
        {
            Id = "battery",
            Title = "Battery storage that lasts the night",
            Goal = "Store enough power to run the base until the sun (or your generators) come back.",
            Parts =
            {
                P("ItemKitBattery", "1-2", "Station Battery, 3.6 MJ (1 kWh) each."),
                P("ItemKitBatteryLarge", "optional", "Station Battery (Large), much more storage per block."),
                P("ItemCableCoilHeavy", "1 stack", "Heavy cable: batteries can push more than normal cable's 5 kW limit."),
                P("ItemAreaPowerControl", "1 per area", "Splits off a sub-network and keeps its power steady."),
            },
            Steps =
            {
                "A Station Battery has two connections: an INPUT (charging) side and an OUTPUT side. Look at the ports when placing it.",
                "Connect your generators (solar, Stirling, etc.) to the INPUT side.",
                "Connect your base to the OUTPUT side with {ItemCableCoilHeavy}. Normal cable burns out above 5 kW.",
                "Add more batteries side by side on the same two networks until the 'battery storage' suggestion on this dashboard goes away.",
                "Optional: put an {StructureAreaPowerControl} in front of each area (fabrication, life support), so a problem in one area doesn't take down the rest.",
            },
            Tips =
            {
                "Rule of thumb: storage (J) ÷ base use (W) = seconds of backup. A Mars night is about 10 minutes by default.",
                "This dashboard shows charging and draining rates for each network, so you can see whether a new battery is actually filling up.",
            },
        };

        public static readonly Guide Filtration = new Guide
        {
            Id = "filtration",
            Title = "CO2 scrubber for a room (Filtration unit)",
            Goal = "Pull room air through a filter that removes CO2, return the clean air, and store or reuse the CO2.",
            Parts =
            {
                P("ItemKitAtmospherics", "1", "Builds the Filtration unit (choose it when placing the kit)."),
                P("ItemGasFilterCarbonDioxide", "2", "One for each filter slot. They wear out: keep spares."),
                P("ItemActiveVent", "2", "One pulls room air INTO the pipes (Inward), one pushes clean air back OUT (Outward)."),
                P("ItemKitPipe", "1 stack", "Gas pipes between the vents, the unit and the tank."),
                P("ItemKitTank", "1", "Collects the filtered CO2 (or pipe it to your greenhouse)."),
                P("ItemCableCoil", "some", "Power for the unit and both vents."),
            },
            Steps =
            {
                "Place the {ItemKitAtmospherics} as a Filtration unit near the room. It has three pipe connections: INPUT, FILTERED output (the gas the filters catch), and UNFILTERED outlet (everything else).",
                "Put an {StructureActiveVent} on a wall inside the room and set it to INWARD. It pulls room air into its pipe. Pipe it to the Filtration INPUT.",
                "Pipe the UNFILTERED outlet to a second {StructureActiveVent} in the room, set to OUTWARD. That returns the cleaned air.",
                "Pipe the FILTERED output to a {StructureTankSmall}: that's where the CO2 goes.",
                "Insert two {ItemGasFilterCarbonDioxide} filters, connect power to the unit and both vents, and turn everything on.",
                "Watch the room's CO2 drop on this dashboard. It should fall below 2 kPa.",
            },
            Tips =
            {
                "Your plants need CO2: pipe the filtered CO2 into the greenhouse instead of a tank, and the scrubber feeds them.",
                "If the tank fills up, the unit stops filtering. Empty it or add a bigger one.",
                "Filters run out over time. When CO2 starts rising again, check the filters first.",
            },
        };

        public static readonly Guide FiltrationCheck = new Guide
        {
            Id = "filtration-check",
            Title = "Why isn't my Filtration unit removing CO2?",
            Goal = "Find the reason your scrubber isn't keeping up, step by step.",
            Parts =
            {
                P("ItemGasFilterCarbonDioxide", "2", "Spare CO2 filters, in case the old ones are used up."),
            },
            Steps =
            {
                "Is it on and powered? Look at the unit's lights. No power means checking its cable and your power network (see the power card on this dashboard).",
                "Does it hold the right filters? Open the slots: they must be {ItemGasFilterCarbonDioxide}, and not empty or used up.",
                "Is air reaching it? The vent pulling room air in must be set to INWARD, be powered, and be piped to the INPUT.",
                "Can the CO2 go somewhere? If the FILTERED output pipe or tank is full, the unit stops. Check the tank's pressure.",
                "Is the clean air coming back? The UNFILTERED outlet should go to a vent set to OUTWARD in the room.",
                "Is the room just too big or busy? Add a second unit, or plants, which breathe in CO2.",
            },
            Tips = { "This dashboard lists devices with error lights: a Filtration unit or vent showing up there is usually the cause." },
        };

        public static readonly Guide Greenhouse = new Guide
        {
            Id = "greenhouse",
            Title = "A first greenhouse",
            Goal = "Grow food and turn CO2 into oxygen.",
            Parts =
            {
                P("ItemHydroponicTray", "2-4", "Hydroponics trays: one plant each."),
                P("ItemKitGrowLight", "1 per tray area", "Grow Light: light for the plants (it only reaches nearby cells)."),
                P("ItemKitPipeLiquid", "1 stack", "Liquid pipes: the trays need water piped to them."),
                P("ItemCableCoil", "some", "Power for the grow lights."),
            },
            Steps =
            {
                "Build the trays inside a sealed, breathable room. Plants need air pressure, the right temperature, and CO2.",
                "Run {ItemKitPipeLiquid} from a water supply to the trays. Every tray needs water.",
                "Place a {StructureGrowLight} right next to the trays and power it.",
                "Plant seeds in the trays. This dashboard's Plants table shows growth and anything that's wrong (dry, cold, suffocating...).",
            },
            Tips =
            {
                "Plants breathe CO2 and give back oxygen, so a greenhouse and a CO2 scrubber work well together.",
                "Too hot, too cold, or no CO2 slows growth. The plant alerts here tell you which one.",
            },
        };

        public static readonly Guide Heating = new Guide
        {
            Id = "heating",
            Title = "Heat a cold room",
            Goal = "Keep a breathable room comfortable (about 20 °C).",
            Parts =
            {
                P("ItemWallHeater", "1-2", "Wall Heater: adds heat to the room while powered."),
                P("ItemCableCoil", "some", "Power."),
                P("ItemKitSensor", "optional", "Gas sensor, to switch the heater with logic."),
            },
            Steps =
            {
                "Mount the {StructureWallHeater} on a wall inside the room and connect power.",
                "Turn it on. It only works when the room has pressure above 6.3 kPa.",
                "Watch the room temperature here. When it's warm enough, switch it off (or automate it with a sensor and logic).",
            },
            Tips = { "Leaving it on overheats the room, so automate it once you're comfortable with logic." },
        };

        public static readonly Guide Cooling = new Guide
        {
            Id = "cooling",
            Title = "Cool a hot room",
            Goal = "Move heat out of the room so it stays comfortable.",
            Parts =
            {
                P("ItemWallCooler", "1", "Wall Cooler: moves room heat into its pipe network."),
                P("ItemKitPipe", "1 stack", "Pipes from the cooler to the outside."),
                P("ItemKitPipeRadiator", "2-4", "Radiators outside, to dump the heat."),
                P("ItemCableCoil", "some", "Power (about 1 kW while running)."),
            },
            Steps =
            {
                "Mount the {StructureWallCooler} on a wall in the room and power it.",
                "Connect pipes to it and run them OUTSIDE, ending in a few {ItemKitPipeRadiator} radiators.",
                "Fill that pipe network with some gas. The cooler pushes heat into the gas, and the radiators release it outside.",
                "If it flashes an error: no pipe, no gas in the pipe, or room pressure too low.",
            },
            Tips = { "The hotter its pipes get, the worse it works, so more radiators means better cooling." },
        };

        public static readonly Guide PowerCheck = new Guide
        {
            Id = "power-check",
            Title = "A device has no power",
            Goal = "Find out why a machine shows an error and has no power.",
            Parts = { P("ItemCableCoil", "some", "To fill any gap in the cable.") },
            Steps =
            {
                "Follow the cable from the device back towards your power source. A missing or broken piece breaks the whole line.",
                "If it's behind an {StructureAreaPowerControl}, check the APC is on and its battery isn't empty.",
                "Check the network itself: the power cards on this dashboard show whether that network has supply or is in shortage.",
                "Make sure the device is switched on, and that its power port, not its data port, is the one connected.",
            },
            Tips = { "Devices on the far side of an APC sit on their own sub-network, so look for their card under 'Fed by'." },
        };

        public static readonly Guide PowerDeficit = new Guide
        {
            Id = "power-deficit",
            Title = "Close a power deficit",
            Goal = "Your base uses more than it makes, and the batteries drain even in daytime.",
            Parts =
            {
                P("ItemKitSolarPanelBasicReinforced", "4+", "Storm-proof solar panels: the usual fix (see the solar guide)."),
                P("ItemKitBattery", "optional", "More storage buys time while you build."),
            },
            Steps =
            {
                "Find the biggest users: the power cards on this dashboard list them for each network. Turn off what you don't need right now, such as fabricators left on idle.",
                "Add generation that keeps going: solar panels (with batteries for the night) are the simplest. See the solar guide.",
                "Fuel generators and Stirling engines only work while they're fed fuel or heat. If their output is dropping, they're running out.",
                "Check the result: the deficit warning disappears once generation is higher than use.",
            },
            Tips = { "Wind turbines make very little on thin-air planets like Mars, so check their output on the power card." },
        };

        public static readonly Guide GasSensor = new Guide
        {
            Id = "gas-sensor",
            Title = "Gas sensor for your main room",
            Goal = "Measure the room's air so logic and IC10 chips can react on their own.",
            Parts =
            {
                P("ItemKitSensor", "1", "Choose the Gas Sensor when placing the kit."),
                P("ItemCableCoil", "some", "Cable for power and data."),
            },
            Steps =
            {
                "Place the {StructureGasSensor} inside the room and connect it to cable.",
                "Read it with a Console, or later with an IC10 chip, to switch heaters, vents or filters automatically.",
            },
            Tips = { "Start simple: one sensor plus one IC10 chip that turns a heater on below 15 °C is a great first logic project." },
        };

        public static Guide[] All(GameFacts f) => new[]
        {
            Solar(f), Battery, Filtration, FiltrationCheck, Greenhouse, Heating, Cooling, PowerCheck, PowerDeficit, GasSensor,
        };

        public static Guide ById(string id, GameFacts f) => All(f).FirstOrDefault(g => g.Id == id);

        static readonly Regex Token = new Regex(@"\{([A-Za-z0-9_]+)\}");

        /// <summary>Every prefab a guide mentions, in parts or in text.</summary>
        public static IEnumerable<string> Prefabs(Guide g) =>
            g.Parts.Select(p => p.Prefab)
                .Concat(g.Steps.Concat(g.Tips).SelectMany(t => Token.Matches(t).Cast<Match>().Select(m => m.Groups[1].Value)))
                .Distinct();

        /// <summary>Prefab names referenced as {PrefabName} in a piece of text.</summary>
        public static IEnumerable<string> Tokens(string text) => Token.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value);

        public static string Fill(string text, Catalog c) => Token.Replace(text, m => c.NameOf(m.Groups[1].Value));
    }
}
