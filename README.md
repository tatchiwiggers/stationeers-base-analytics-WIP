# Base Analytics

**A friendly mentor for new Stationeers players.** Base Analytics watches your base while you play. It tells you what's going wrong, why, what to fix first, what to build next and how to build it, without playing the game for you and without spoiling the fun of figuring things out.

> Stationeers mod · Windows · single player · by **tatchiwiggers**
> Current version: **1.3.0**

---

## Contents

- [Why this mod exists](#why-this-mod-exists)
- [The no-spoilers promise](#the-no-spoilers-promise)
- [What you get](#what-you-get)
- [Requirements](#requirements)
- [Installation](#installation)
- [Your first five minutes](#your-first-five-minutes)
- [Interactive blueprints](#interactive-blueprints)
- [Guide to every screen](#guide-to-every-screen)
  - [In-game panel (F8) and pop-ups](#in-game-panel-f8-and-pop-ups)
  - [Dashboard: Overview](#dashboard-overview)
  - [Dashboard: Power](#dashboard-power)
  - [Dashboard: Life support](#dashboard-life-support)
  - [Dashboard: Diagnostics](#dashboard-diagnostics)
  - [Dashboard: How-to](#dashboard-how-to)
- [Which one is it? Names, directions and the 📍 marker](#which-one-is-it-names-directions-and-the--marker)
- [Every alert explained](#every-alert-explained)
- [Settings](#settings)
- [Troubleshooting](#troubleshooting)
- [FAQ](#faq)
- [Privacy and safety](#privacy-and-safety)
- [Uninstalling](#uninstalling)
- [For developers](#for-developers)
- [Credits](#credits)
- [License](#license)

---

## Why this mod exists

Stationeers is one of the most rewarding survival games out there, and one of the hardest to learn. Your air is a real gas mixture. Your pipes can burst, freeze or fill with liquid. A cable can burn out because a battery was charging. A dust storm on Mars can wreck your solar panels while you sleep.

For a new player, that depth often turns into a wall:

- Something stops working and you don't know **what** or **why**.
- You know something is wrong, but not **what to fix first**.
- You want to grow, but you don't know **what to build next**, or **which pipe, valve or cable** the job needs.
- You spend an hour on the wiki instead of playing, get frustrated, and close the game.

That last one is the real problem. Many players never get past their first few bases. They don't lack skill; they just get stuck too often without feedback and lose motivation.

**Base Analytics exists to keep you playing.** It's the experienced friend sitting next to you who glances at your base and says:

> "Your CO2 is climbing in room 2, and your filtration unit can't keep up. Also, your batteries will be empty in about 50 minutes, because nothing recharges them at night. Here's how a storm-proof solar setup works, if you want it."

It explains. It points. **You** still decide, build and learn.

## The no-spoilers promise

Getting help shouldn't take away the joy of discovery. Base Analytics follows these rules:

1. **It never plays for you.** It doesn't build, fix, open valves or change anything. It only reads your base and explains what it sees.
2. **It never cheats.** No free items, no unlocked recipes, no changed difficulty. Your save plays exactly the same with or without the mod.
3. **It only knows what the game knows.** Names, recipes and descriptions come from your own game's data files, the same information the in-game Stationpedia shows. The mod just puts it where you need it, when you need it.
4. **It answers when you ask.** Recipes and build guides only appear when you click "How to build" or search for something. Nothing gets pushed at you.
5. **It explains why, not just what.** Every alert says what's happening and why it matters, so next time you'll spot it yourself.

The goal is for you to need the mod less and less as you play.

## What you get

| Feature | What it gives you |
|---|---|
| **In-game panel (F8)** | Base health score, power at a glance with a plain-English verdict, your top things to fix, and what to build next. |
| **Pop-up alerts** | A small corner notice when something new goes wrong (low oxygen, a leak, a burst pipe, a storm coming...). |
| **Web dashboard** | A full page in your browser at `http://localhost:8780`, ideal on a second screen, with five tabs: |
| · Overview | Health score, all alerts, airlocks, battery & solar, **🛠 Fix now** and **🏗 Build next** suggestions, your vitals, an event log. |
| · Power | Charts and a diagnosis of every power network: what generates, what consumes, how long batteries last, whether cables are at risk. |
| · Life support | Rooms (pressure, oxygen, CO2, temperature), pipe networks, plants, and devices that need attention. |
| · Diagnostics | One click runs a full checkup and lists every check, including what **passed**, so you know what's fine too. |
| · How-to | Search any item ("advanced furnace", "invar", "pressure regulator") and see how to get it. Plus explainers on pipes, valves, cables and smelting, and step-by-step build guides. |
| **"Which one? Where?"** | Every problem names the exact battery, turbine or machine (using the names you give them with the Labeller) and says where it is from you: "14 m north-east of you, 3 m below you". Click **📍** on the dashboard and a marker appears on your game screen pointing at it. |

## Requirements

- **Stationeers** on Windows (Steam).
- **BepInEx 5.4.23.6** (the mod loader) and **StationeersLaunchPad 1.3.0** (the mod manager). The installer below sets both up for you.
- A web browser for the dashboard (any modern one: Edge, Chrome, Firefox). It's optional: the in-game panel works without it.
- Made for **single player**.

## Installation

### Option A: the installer (recommended)

1. Download the latest `BaseAnalytics-v<version>.zip` from this repository's **Releases** page and unzip it anywhere, for example your Desktop.
2. **Close Stationeers.**
3. In the unzipped folder, right-click an empty space → **Open in Terminal** (or open PowerShell there) and run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```

   The installer:
   - finds your Stationeers folder through Steam,
   - installs BepInEx and StationeersLaunchPad if they're missing,
   - copies the mod to `Documents\My Games\Stationeers\mods\BaseAnalytics`.

   Useful options:

   | Option | What it does |
   |---|---|
   | `-GameDir "D:\SteamLibrary\steamapps\common\Stationeers"` | Use this game folder if yours isn't found automatically. |
   | `-DryRun` | Only show what would be done; change nothing. |
   | `-Uninstall` | Remove the mod (BepInEx and StationeersLaunchPad stay). |

4. Start Stationeers. The first start after installing BepInEx takes a little longer.
5. In the StationeersLaunchPad window that appears at startup, make sure **Base Analytics** is enabled, then continue into the game.

### Option B: manual install

1. Install [BepInEx 5.4.23.6 (win_x64)](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6): unzip it into your Stationeers folder, next to `rocketstation.exe`.
2. Install the [StationeersLaunchPad client v1.3.0](https://github.com/StationeersLaunchPad/StationeersLaunchPad/releases/tag/v1.3.0): unzip it into `Stationeers\BepInEx\plugins\`.
3. Create the folder `Documents\My Games\Stationeers\mods\BaseAnalytics\` and put in it:
   - `BaseAnalytics.dll`
   - the `About` folder (with `About.xml` inside)
4. Start the game and enable **Base Analytics** in StationeersLaunchPad.

> **Tip:** if your Documents folder is in OneDrive, the mods folder is `OneDrive\Documents\My Games\Stationeers\mods\`. The installer handles this for you.

### Updating

Close the game and run the installer from the new zip (or replace the two files by hand). Your settings are kept.

## Your first five minutes

1. **Load a save** (or start a new one). The mod starts reading your base a few seconds after the world loads.
2. Press **F8**. A panel opens with your base health score and the most important things to fix. Press F8 again to close it.
3. Open **http://localhost:8780** in your browser. The dashboard fills in by itself and refreshes every 2 seconds.
4. Look at **🛠 Fix now** on the Overview tab. Start with item 1: the list is sorted by urgency.
5. When a suggestion has a **How to build ▸** or **Explain ▸** button, click it. You'll get the parts you need (with their real in-game names), where to make each one, the steps, and the mistakes to avoid.
6. Once things are stable, open the **Diagnostics** tab and press **▶ Run diagnostics** for a full checkup.

## Interactive blueprints

Alongside the mod there are two **interactive web pages** in [`blueprints/`](blueprints/) to help you
plan a base — both run in any browser and work offline:

- **Live dashboard + blueprint** (`index.html`) — an interactive, top-down view of *your* base that reads
  the mod's live data (grade, power, air, alerts, "fix now"), with clearly-marked demo data when the mod
  isn't running.
- **Beginner blueprint — any planet** (`beginner.html`) — pick your world (Moon, Mars, Europa, Vulcan,
  Mimas, Venus) and **opt in** to a suggested starter-base layout, build order, and per-room notes
  tailored to that planet. It stays hidden until you click **Reveal**, so it never spoils the game.

```bash
cd blueprints
python serve.py 8071     # loopback only; Python 3 standard library, no packages
```

Then open <http://localhost:8071/> and <http://localhost:8071/beginner.html>. See
[`blueprints/README.md`](blueprints/README.md) for details.

## Guide to every screen

### In-game panel (F8) and pop-ups

The panel is split into four tabs — **Overview, Power, Life support, Diagnostics** — laid out as cards. Press **F8** to open or close it; **F9** steps to the next tab and **F7** steps back. While it's open the cursor is freed, so you can also click the tabs with the mouse.

The **Overview** tab shows:

- **Score and grade:** your base health from 0 to 100 (A ≥ 90, B ≥ 75, C ≥ 60, D ≥ 40, F below). Every active problem lowers it; critical problems lower it most.
- **Power:** watts used vs generated, battery level, and a one-line verdict (see [Power](#dashboard-power) for what each verdict means).
- **Air, pipes, you, weather:** a card each.
- **Fix now:** your top five actions, numbered by urgency, each with a short reason and **where** it is ("where: 12 m south-west of you").
- **Build next:** your top three suggestions for growing the base.
- The dashboard address, as a reminder.

The **Power**, **Life support** and **Diagnostics** tabs mirror the matching [web dashboard](#guide-to-every-screen) tabs in a compact, in-game form.

**Pop-ups** appear in the corner when a new problem starts. They disappear after a few seconds and never block your controls. You can turn them off or change how long they stay in [Settings](#settings).

The panel doesn't react to F8 while you're typing (chat, labels, computers), so it never gets in your way.

### Dashboard: Overview

- **Base health:** the score ring and a score per category (Atmosphere, Pipes, Power, Devices, Weather, Player, Plants).
- **Alerts:** everything currently wrong, most serious first. Red = critical (act now), orange = warning (act soon), grey = info. Red and orange alerts say they need fixing, and the solution stays hidden behind a **🔧 Fix me** button, so you can work it out yourself first. The in-game pop-ups don't give the answer away either.
- **🚪 Airlocks:** each airlock console with its state, its pressure, and how far the air in its vents' supply pipe can fill it. If it's pressurizing but the pressure stops rising for 10 seconds, it shows **Not pressurizing** and a red alert. A problem row has a **🔧 Fix me** button that names the most likely cause first (no power on the vent, vent off, no pipe, not enough air).
- **🔋 Battery & solar:** your stored power summed across every battery network, shown as a charge % with a bar, plus whether it's charging (▲) or draining (▼) and the time until full or empty — so a quiet generator never catches you in the dark. Beside it, what your solar and wind are making right now, with panel and turbine counts (and how many panels are storm-proof). If you have no batteries, solar or wind yet, it nudges you to build a battery bank first.
- **🛠 Fix now:** problems grouped into actions and ranked. For example, several rooms with high CO2 become one action: "Scrub CO2 in room #2, #5…". Click **🔧 Fix me** under an action to see what's going on and what usually fixes it.
- **🏗 Build next:** what would make your base safer or more self-sufficient, based on what it has and what it lacks. The order is shelter first, then power, a greenhouse, water and oxygen. Anything that runs out within 5 days jumps to the top. Filtration only comes up once CO2 actually builds up.
- **🧭 How long you can last:** how many days your air, food and water will last, plus toilet, hygiene and mood. Air counts your suit tank and any big portable oxygen tank near you (not small canisters or fuel tanks), and is measured while your helmet is closed. Food and water count what you carry and what's within 60 m. A Stationeers day is short (20 minutes on most worlds), so each value also says how long that is in real play.
- **You:** food, water, health and suit status.
- **World:** save name, planet, day, counts of rooms, pipes, devices and plants, and the mod version.
- **Event log:** when each alert started and cleared.

### Dashboard: Power

The **Power diagnosis** gives each network a status:

| Status | Meaning |
|---|---|
| **OK** | Generators cover what the devices use. |
| **Charging** | Generators cover use and the extra goes into batteries. |
| **On batteries** | Devices are running from stored power. Normal at night with solar panels; a problem if it never stops. |
| **Deficit** | Generation is lower than use, **and nothing will refill the batteries**. They're draining day and night; the verdict says roughly when they'll be empty. |
| **Shortage** | Not enough power right now. Devices are switching off. |
| **Idle** | Nothing on this network uses power. |

Each network is named after what's on it (its batteries, else its generators, else its biggest users), for example **"Main bank, 2× Station Battery"**, with the game's network number underneath. The card lists:

- **Batteries:** each one by name, with its charge and where it is. The emptiest battery is the one to look at first.
- **Generators** and **Biggest users:** by name, with watts and a 📍 button.
- **Fed by / Feeds:** the networks connected to this one through batteries, transformers or APCs, by name.

If some batteries or generators still have their default names, a tip reminds you that naming them with the Labeller makes everything easier to tell apart.

> **Why does my battery's "demand" look huge in the game?** A charging battery asks the network for all the room it has left, which can be hundreds of kilowatts. Base Analytics counts charging separately, so a battery that's just filling up isn't reported as a shortage.

### Dashboard: Life support

- **Breathable rooms chart:** average oxygen, temperature, pressure and health score over time.
- **Rooms table:** every room with pressure, O2, CO2, temperature and gas warnings. A room counts as **breathable** when it has at least 50 kPa of pressure and 5 kPa of oxygen. Breathable rooms get the strict air checks; airlocks and vacuum rooms don't spam you.
- **Pipe networks:** pressure, temperature, how close the pipes are to bursting, burst/damaged pieces and liquid in gas pipes.
- **Plants:** each plant's state and, if it's struggling, why (dry, cold, hot, suffocating, bad gas, wrong pressure…).
- **Devices needing attention:** devices with an error light, broken, damaged, or without power.

Every row in these tables has a **Where** column and a 📍 button.

### Dashboard: Diagnostics

Press **▶ Run diagnostics** for a full checkup. Each check shows **✓ pass**, **i info**, **! warning** or **✗ problem**, with a sentence of detail:

| Group | Checks |
|---|---|
| Power | Generation covers use · batteries last through the night · cables can carry the load · solar panels survive storms · battery charge |
| Life support | A breathable room exists · air is safe to breathe · room temperature · something removes CO2 · pressure and leaks · fires |
| Pipes | No burst pipes · pressure within pipe limits · no liquid in gas pipes · no damaged pipes |
| Devices | Devices working · nothing broken or damaged |
| You | Food, water and health · suit air and battery · plants healthy / food supply |

Checks with an **Explain ▸** or **How to build ▸** button link to the matching explainer or guide.

### Dashboard: How-to

**Search** ("How do I build…?"): type an item and press Search. Each result shows:

- what it is, in the game's own words,
- **how to get it:** which kit builds it, which machine makes the kit, the ingredients, and whether the machine needs an upgrade first,
- for alloys (Invar, Electrum, Steel…), the **temperature and pressure window** the furnace needs,
- for machines, **what they can make**,
- other shapes of the same part (corner, T junction…) in one line instead of a cluttered list,
- related explainers.

**What's the difference?** explainers, with in-game names, the game's own descriptions and how to get each part:

| Explainer | Covers |
|---|---|
| Pipes | Regular vs insulated vs liquid pipes, radiators and pipe heaters, burst limits, why liquid and ice damage gas pipes. |
| Valves, regulators and pumps | Valve, digital valve, one-way valve, pressure regulator vs back pressure regulator, volume and turbo pumps, condensation/expansion/purge valves, and a "which one do I need?" cheat sheet. |
| Cables | Normal vs heavy cable limits, why one normal piece weakens a whole heavy line, fuses and transformers. |
| Smelting | Arc furnace vs furnace vs advanced furnace, and what goes wrong at the wrong temperature. |

**Build guides**, step by step:

| Guide | What it covers |
|---|---|
| Solar power that survives storms | Heavy (storm-resistant) panels, how to unlock them, the alloys they need, and how to wire panels to a battery. |
| Battery storage | How much you need to get through the night. |
| Filtration | Removing CO2 and pollutants, and checking why an existing unit isn't keeping up. |
| Greenhouse | Steady food that also turns CO2 into oxygen. |
| Heating / Cooling | Keeping breathable rooms comfortable. |
| Power check / Power deficit | Finding why a device has no power, and closing a generation gap. |
| Gas sensor | Letting logic react before things go wrong. |

## Which one is it? Names, directions and the 📍 marker

"Batteries empty in 20 min" isn't much help when you have six batteries spread over two floors. So Base Analytics always tells you **which one** and **where**.

**1. Name your things with the Labeller (recommended).**
The Labeller is the hand tool that gives any device a custom name. Point it at a battery, turbine, solar panel or machine, type a name ("Main bank", "North turbines", "Kitchen furnace") and confirm. From then on that name shows up everywhere in the mod: alerts, Fix now, the power cards, the F8 panel and the pop-ups. Things you haven't named show their normal game name ("Station Battery"), and the dashboard shows a tip while some batteries or generators are still unnamed.

Good names say *what* and *where*: "Battery A - basement", "Solar east 1", "Wind ridge". You'll recognise them at a glance.

**2. Every problem says where it is, from where you stand.**
Directions are worked out live from your character's position, so they stay right as you walk around:

- "14 m north-east of you, 3 m below you"
- "right next to you"
- "6 m above you"

North is the game's own north (the +Z direction of the build grid), the same for every save. If the mod can't find your character, you get world coordinates instead: "at 120, 4, -38".

Power alerts also list the batteries by name and charge, emptiest first, e.g. *"Batteries: Station Battery 6%, Main bank 11%."*

**3. Click 📍 to see it in the game.**
On the dashboard, every alert, Fix now item, battery, generator, room, pipe network and device with a position has a 📍 button. Click it and switch to the game:

- if the thing is on screen, a **▼ marker** with its name and distance floats over it;
- if it's behind you or off to the side, an **arrow** at the edge of your screen points the way.

The marker disappears when you get within about 2.5 m, after 3 minutes, or when you click 📍 on something else. It's only a visual hint drawn by the mod: it doesn't change anything in your world.

## Every alert explained

| Alert | What it means | What usually fixes it |
|---|---|---|
| **Fire** | Something is burning in a room. | Get out, vent the room or remove the oxygen. |
| **Low pressure / low O2** (breathable room) | Not enough air or oxygen to breathe safely (below 20 kPa, or O2 below 16 kPa). 20–30 kPa of O2, with nitrogen filling the rest, is the usual setup. More O2 isn't toxic, but it makes any fuel leak a fire risk. | Find the leak, top up oxygen. |
| **High pressure** | Above 607.95 kPa, the game's safe maximum for rooms. | Vent gas out; check regulators. |
| **Leak** | Pressure dropped quickly (10 kPa within 10 s). | Look for an open door, airlock or broken wall or window. |
| **High CO2** | Shown as a share of the room's air (for example 5.3%). It warns above 2 kPa of CO2, which is about 2.6% in a room at 77 kPa. Aim for about 1–2 kPa: safe for you and still enough for plants, which slowly pull it down. The alert gives the target % for that room. | Filtration (with a CO2 filter), or plants. |
| **Pollutant / N2O / Volatiles** | Any more than a trace in a breathable room (pollutant 0.1 kPa, N2O and volatiles 0.5 kPa). They harm you and your plants; volatiles plus oxygen are a fire risk. | Keep them out completely: filter them out and find where they come from. |
| **Cold / Hot** | A breathable room is outside 5–40 °C. | Heater, cooler or air conditioner. |
| **Burst pipe** | A pipe piece broke and is leaking. | Replace it; find out why (pressure? liquid? ice?). |
| **Pipe under strain** | Pressure difference above 80% of what the pipe holds. | Lower pressure or temperature before it bursts. |
| **Liquid in a gas pipe** | Gas condensed into liquid. Above 2% the game damages the pipe. | Insulate, or drain with a condensation valve. |
| **Damaged pipes** | Pipes losing health. | Repair or replace. |
| **Airlock isn't pressurizing / no power / not enough air** | To pressurize, an airlock's vents push gas from their supply pipe into it, so they need power and air in that pipe. Red when it's pressurizing but the pressure hasn't risen for 10 seconds. Orange before you cycle when its vent has no power or the pipe can't fill it. | Power the vent (check the cable and that the network makes power). Connect a tank or your base air to the supply pipe, or raise its pressure with a regulator. |
| **Not enough power** | Devices need more than the network can give. | More generation, fewer devices. |
| **Power deficit** | Generation is lower than use and nothing recharges the batteries. | Add generation (e.g. solar) or cut use. |
| **Cables near their limit** | Power flowing on a network is close to its weakest cable's limit; above it, a cable piece burns out. Battery charging counts. | Replace normal cable pieces with heavy cable, or split the load with a transformer. |
| **Batteries low / empty soon** | Batteries are draining and will run out. | Same as deficit; turn things off meanwhile. |
| **Device error / broken / damaged** | A device's error light is on (often: no power), or it's broken or damaged. | Check power, settings and inputs; repair. |
| **Storm coming / running** | Weather event scheduled or in progress. | Get inside; protect solar panels. |
| **Food / water / health low** | You need to eat, drink or heal. | Do it before it becomes critical. |
| **Suit air / battery low** | Your suit is running out. | Refill or recharge, or go inside. |
| **Plant dead / struggling** | A plant died, or something is wrong around it (and what). | Water, light, temperature, CO2, pressure. |

To avoid false alarms, a problem has to last **6 seconds** (30 for plants) before it alerts.

## Settings

Settings live in the BepInEx config file, created the first time the game runs with the mod:

```
<Stationeers folder>\BepInEx\config\tatchiwiggers.baseanalytics.cfg
```

Open it with Notepad **while the game is closed**, change a value and save. Every setting has a description in the file.

| Section | Setting | Default | What it does |
|---|---|---|---|
| Panel | `Hotkey` | `F8` | Opens and closes the in-game panel. |
| Panel | `Toasts` | `true` | Pop-up alerts in the corner. |
| Panel | `ToastInfoAlerts` | `false` | Also pop up low-importance alerts. |
| Panel | `ToastSeconds` | `7` | How long pop-ups stay. |
| Dashboard | `Enabled` | `true` | Serve the web dashboard. |
| Dashboard | `Port` | `8780` | Dashboard address `http://localhost:<port>/`. |
| Collector | `EveryTicks` | `4` | Read the base every N game ticks (1 tick = 0.5 s, so 4 = every 2 s). |
| Alerts | `HoldSeconds` / `PlantHoldSeconds` | `6` / `30` | How long a problem must last before it alerts. |
| Rooms | `PressureLowKPa` / `PressureHighKPa` | `20` / `607.95` | Room pressure limits. |
| Rooms | `O2LowKPa` | `16` | Minimum oxygen partial pressure. |
| Rooms | `CO2HighKPa` | `2` | Maximum CO2. |
| Rooms | `PollutantHighKPa` / `N2OHighKPa` / `VolatilesHighKPa` | `0.1` / `0.5` / `0.5` | Toxic and flammable gas limits. These gases should be kept out completely, so only traces are allowed. Saved values still at the old defaults (`0.5` / `5` / `5`) are updated automatically. |
| Rooms | `TempLowC` / `TempHighC` | `5` / `40` | Comfort range in °C. |
| Rooms | `LeakDropKPa` / `LeakWindowSeconds` | `10` / `10` | What counts as a leak. |
| Pipes | `DamagedRatio` | `0.5` | Pipe damage share that alerts. |
| Pipes | `LiquidInGasRatio` | `0.02` | Liquid share in a gas pipe that alerts (the game damages pipes above 0.02). |
| Power | `BatteryLowRatio` | `0.2` | Battery charge that counts as low. |
| Power | `EmptySoonMinutes` | `10` | Warn when batteries will be empty this soon. |
| Power | `CableWarnRatio` | `0.8` | Warn when a network carries this share of its weakest cable's limit. |
| Devices | `DamagedRatio` | `0.5` | Device damage share that alerts. |
| Devices | `ErrorAlerts` | `true` | Alert on device error lights. |
| Player | `FoodLow` / `WaterLow` / `HealthLow` | `0.2` / `0.2` / `0.5` | Your vitals thresholds (0–1). |
| Player | `SuitAirLowKPa` / `SuitBatteryLow` | `500` / `0.2` | Suit thresholds. |
| Weather | `StormAlerts` | `true` | Storm warnings. |

To go back to the defaults, delete the file; it's recreated on the next start.

## Troubleshooting

Start with the log: almost every problem shows up there.

> **Where's the log?** `%USERPROFILE%\AppData\LocalLow\Rocketwerkz\rocketstation\Player.log`
> Paste that path into the File Explorer address bar and open the file. Search it for `BaseAnalytics`. (BepInEx's own `LogOutput.log` doesn't contain the mod's messages; the game's Player.log does.)

A healthy start looks like this:

```
[BaseAnalytics] v1.3.0 loaded
[BaseAnalytics] dashboard at http://localhost:8780/
[BaseAnalytics] catalog: ... items from game data
[BaseAnalytics] facts: ... kits, ... solar panels (... storm-proof), ... windows (...), cable limits ...
```

The `facts:` line appears after you load a world.

Messages that point to a problem:

| Log message | What it means | What to do |
|---|---|---|
| `failed to start` | The mod couldn't start at all. | Check that BepInEx and StationeersLaunchPad match the versions in [Requirements](#requirements); reinstall the mod. Include the full message in a bug report. |
| `dashboard could not start on port 8780` | Something else uses that port, or Windows blocked it. | Change `Port` in [Settings](#settings) (e.g. `8781`). |
| `could not read game data` | The help content can't read the game's data files. | Verify the game files in Steam. Search and guides show code names until this works. |
| `... failed:` (from the collector) | One part of the base couldn't be read this time. | Usually harmless and temporary. If it repeats constantly, please report it with the message. |

### The dashboard says "This site can't be reached" / ERR_CONNECTION_REFUSED

- **Is the game running?** The dashboard lives inside the game. It only works while Stationeers is open, from the main menu on.
- **Is the mod enabled?** Check the StationeersLaunchPad list at startup.
- **Right address?** `http://localhost:8780/`, with `http`, not `https`.
- **Another program on port 8780?** The log will say the dashboard couldn't start. Change `Port` in [Settings](#settings) and use the new address.
- **Turned off?** Check `Dashboard → Enabled = true` in the config.

### The dashboard says "No world loaded"

That's normal on the main menu. Load a save; the page fills in by itself within a few seconds.

### The dashboard says "Can't reach the game"

The game was closed or crashed, or the mod stopped. Start the game again; the page reconnects on its own (no need to refresh).

### F8 does nothing

- You need to be **in a world**, not on the main menu.
- F8 is ignored while you're typing in a text field.
- Another mod may use F8: change `Hotkey` in the config (e.g. `F9`).
- Check the log for `BaseAnalytics` errors.

### Base Analytics isn't in the StationeersLaunchPad list

- The folder must be `Documents\My Games\Stationeers\mods\BaseAnalytics\` (or the OneDrive equivalent), containing `BaseAnalytics.dll` and `About\About.xml`. A common mistake is an extra folder level (`mods\BaseAnalytics\BaseAnalytics\…`).
- BepInEx must be in the game folder (there should be a `winhttp.dll` next to `rocketstation.exe`) and StationeersLaunchPad in `BepInEx\plugins\`. Re-running the installer fixes both.

### The game doesn't start, or starts without any mods

- Make sure you installed the **win_x64** build of BepInEx **5.4.23.6**, not BepInEx 6.
- Verify the game files in Steam, then re-run the installer.
- To start the game with no mods at all, temporarily rename `winhttp.dll` in the game folder.

### Names show up as code names (like `StructurePipeStraight`)

The game data is still loading (it takes a few seconds after startup) or couldn't be read. Wait a moment and reopen the guide. If it persists, look for `could not read game data` in the log.

### "Shown once a world is loaded" in an explainer

Some kits are only known after a world has loaded, because that's when the game links kits to the structures they build. Load a save and reopen the explainer.

### The power numbers look different from the game's

- The game counts a **charging battery** as huge demand; Base Analytics counts charging separately, so its "used" is what your devices really use.
- "Generators feeding this network" counts the network and everything feeding it through batteries and transformers; "all your generators together" counts every network. Both are right; they measure different things.
- Solar makes nothing at night and less during storms, so numbers change with the day.

### I clicked 📍 but I don't see a marker in the game

- Look around: if the thing is behind you, the marker is an **arrow at the edge of your screen**, not the ▼ over the object.
- You must be **in a world**. The marker is drawn by the in-game panel, so it doesn't show on the main menu.
- The marker lasts **3 minutes** and disappears when you're within about 2.5 m. Click 📍 again to bring it back.
- The "Marker placed in game" note on the dashboard confirms the game received it. If you get "Can't reach the game" instead, see [above](#the-dashboard-says-cant-reach-the-game).

### Two batteries (or turbines) have the same name

Unnamed devices all show their game name, like "Station Battery". Give each one its own name with the **Labeller** (see [Which one is it?](#which-one-is-it-names-directions-and-the--marker)). Until then, use the distance and direction, or the 📍 button, to tell them apart.

### The direction seems wrong

Directions are compass directions on the game's grid (north = +Z), not "left/right of where you're looking". They're measured from your character, not the camera, and the dashboard refreshes every 2 seconds, so right after you move it may be a step behind.

### "How long you can last" looks too high or too low

- **Days are short.** A Stationeers day is 20 minutes of play on most worlds, so 70 days is about 23 hours. The value in brackets is the real play time.
- **The game pauses when its window isn't focused**, so time spent looking at the dashboard doesn't count.
- **Air says "about"** until your helmet has been closed for about 30 seconds of play. Then it switches from an estimate to what your suit really uses. A big portable oxygen tank (790 L holds about 2,500 mol) adds a lot: that's about 9 full suit canisters.
- **Food or water off by one?** The detail line lists what was counted and whether it's on you or nearby. The bottle in your suit counts too.
- Only things on you or within 60 m are counted, and the count updates every 30 seconds.

### I get too many (or too few) alerts

Every threshold is configurable. For example, raise `HoldSeconds` to ignore short blips, or keep `ToastInfoAlerts = false` so only important problems pop up. See [Settings](#settings).

### Can I see the dashboard on my phone or another PC?

Not by default, on purpose: the dashboard only answers this PC (see [Privacy and safety](#privacy-and-safety)). Use a second monitor, or a browser window next to the game.

### Reporting a bug

Open an issue on this repository with:

1. what you did and what you expected,
2. your mod version (on the dashboard's World card as "Mod v…", or in `About.xml`),
3. the `BaseAnalytics` lines from `Player.log`,
4. a screenshot if it's visual.

## FAQ

**Does it work in multiplayer?**
It's designed and tested for single player.

**Will it change or break my save?**
No. It only reads. Nothing is written to your save, and you can remove it anytime.

**Does it slow the game down?**
It reads your base every 2 seconds, off the main game thread, and the dashboard is a lightweight page. You shouldn't notice it.

**Will it spoil the game?**
Only if you ask it to. See [the no-spoilers promise](#the-no-spoilers-promise). Everything it shows is available in-game; it just saves you digging.

**Is the advice always right?**
The rules are based on the game's own code and data (pipe limits, cable limits, storm behaviour, recipes), and the numbers come from your live base. Still, Stationeers is deep and bases get creative: treat the mod as a knowledgeable friend, not an oracle. If something looks wrong, please report it.

**Which planets does it support?**
All of them. Planet-specific advice, like Mars dust storms damaging solar panels, follows the game's own weather and storm rules.

## Privacy and safety

- The dashboard runs **only on your PC** (`localhost`). It refuses connections from other machines.
- The mod **never connects to the internet**: no telemetry, no accounts, no tracking.
- It only reads data. It doesn't change your game or your files, apart from its own settings file.
- Game information comes from your own Stationeers install at runtime; this repository contains no game files.

## Uninstalling

- **Installer:** `powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall`
- **By hand:** delete `Documents\My Games\Stationeers\mods\BaseAnalytics\`.

This leaves BepInEx and StationeersLaunchPad in place for your other mods. To turn every mod off, delete `winhttp.dll` from the game folder; to remove them completely, also delete the `BepInEx` folder.

## For developers

Contributions and forks are welcome. Here's how it's put together.

### Build

Requirements: **.NET 8 SDK** and Stationeers installed (the build references the game's own assemblies from your install; none are committed).

```powershell
./scripts/fetch-libs.ps1                       # downloads BepInEx + StationeersLaunchPad into ./libs (not committed)
dotnet build src/BaseAnalytics -c Release      # game elsewhere? add -p:StationeersDir="D:\...\Stationeers"
dotnet test tests/BaseAnalytics.Tests          # unit tests (no game needed)
./scripts/deploy.ps1                           # build and copy to your mods folder (close the game first)
```

`scripts/package.ps1` (Windows) or `scripts/package.sh` (Linux/WSL) builds a release zip (mod + installer + instructions) in `dist/`.

### Project layout

| Path | What's there |
|---|---|
| `src/BaseAnalytics.Core/` | All rules and logic, with **no game dependencies**: alerts, health score, power diagnosis, Fix now / Build next, diagnostics, guides, explainers, search, the game-data catalog, JSON. Fully unit-tested. |
| `src/BaseAnalytics/` | The game side: plugin entry point, the collector that reads the base, in-game panel, local web server, runtime facts read from game prefabs, and the dashboard page (`web/index.html`). |
| `tests/BaseAnalytics.Tests/` | xUnit tests. Tests that need game data use your local install and pass trivially when it isn't present. |
| `mod/About/About.xml` | Mod metadata for StationeersLaunchPad. |
| `scripts/` | Installer, deploy, packaging and library download scripts. |
| `docs/DEV_NOTES.md` | Detailed developer notes: game API map, threading, verified game mechanics (pipe and cable limits, storms, batteries), design decisions. |

### How it works

1. A Harmony postfix on the game's power tick takes a **snapshot** of the base every few ticks (rooms, pipes, power networks, devices, player, plants, weather).
2. The core turns the snapshot into **alerts** (each must persist before it fires), a **health score**, a **power diagnosis**, and ranked **Fix now / Build next** suggestions.
3. The in-game panel and the dashboard show the latest result. The dashboard polls a small JSON API on localhost:

| Endpoint | Returns |
|---|---|
| `/api/state` | Latest snapshot, alerts, score, suggestions, power diagnosis. |
| `/api/history` | Recent history for the charts. |
| `/api/diagnostics` | Full checklist (computed on request). |
| `/api/guides` | Build guides with parts, steps and tips. |
| `/api/topics` | Explainers. |
| `/api/search?q=` | Item search. |
| `/api/facts` | Facts read from the game's prefabs (storm-proof panels, cable limits…). |
| `/api/locate?x=&y=&z=&label=` | Shows the 📍 marker in game at that world position (`?clear=1` removes it). Only draws on screen; changes nothing in the world. |

4. Help content (names, descriptions, recipes) is read at runtime from the player's own `StreamingAssets` folder, and kit mappings and limits from the loaded prefabs. No game data is ever copied into the repository.

### Ground rules

- Never commit game files or decompiled game code (`.gitignore` blocks DLLs, `libs/` and `decomp/`).
- Keep logic in `BaseAnalytics.Core` and covered by tests; keep the game side thin.
- Base every rule on something verifiable in the game's code or data, and note it in `docs/DEV_NOTES.md`.
- Keep the voice friendly and explain *why*. The audience is new players.

## Credits

- **Author:** tatchiwiggers
- Built on [BepInEx](https://github.com/BepInEx/BepInEx), [Harmony](https://github.com/pardeike/Harmony) and [StationeersLaunchPad](https://github.com/StationeersLaunchPad/StationeersLaunchPad).
- [Stationeers](https://store.steampowered.com/app/544550/Stationeers/) is made by RocketWerkz. This is an unofficial fan mod, not affiliated with or endorsed by RocketWerkz.

## License

Base Analytics is released under the [MIT License](LICENSE). Copyright © 2026 tatchiwiggers.

You're free to use, share, change and build on it, including in your own mods, as long as you keep the copyright notice and license text. The license covers this mod's own code and text only. Stationeers, its game files and its data belong to RocketWerkz and aren't part of this repository.

*Have fun out there, and don't forget to check your CO2.*
