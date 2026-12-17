# Changelog

All notable changes to Base Analytics. Versions follow `mod/About/About.xml`.

## 1.3.1

**Docs accuracy pass — no gameplay changes.**

- README now documents the **tabbed F8 panel** (Overview, Power, Life support, Diagnostics) with **F9**/**F7** to step between tabs and a freed cursor for clicking, replacing the old single-panel description.
- Corrected the version shown in the README header and the example startup log to match the mod.

## 1.3.0

**How long can I last? Air, food and water in days, so you can relax.**

- **New Overview card, 🧭 How long you can last:** air, food, water, toilet, hygiene and mood, each with a plain answer such as "53 days (17.7 h of play)" and a colour (red under 1 day, yellow under 2).
  - **Air** counts your suit tank plus the big portable oxygen tanks near you. Small spare canisters aren't counted, and neither are tanks mixed with fuel or toxic gas. It's always shown in game days. Until your suit has been measured it shows an estimate ("about 62 days"). After 30 seconds with your helmet closed it switches to the rate your suit really uses, which is more than your lungs alone.
  - **Food and water** count your stomach and what you've drunk, plus every food item and water bottle or packet on you or within 60 m. The detail says how many are carried or nearby, and which kinds ("19× Cereal Bar"). Water stored in tanks is mentioned but not counted, because you can't drink it directly.
  - **Toilet:** how full you are and when you'll need one (you can go from 25%). It warns before an accident and says if you have no toilet yet. Hidden when sanitation is off in the world settings.
  - **Hygiene and mood:** current level, the trend, and what helps (a shower, taking the suit off in a breathable room).
  - Uses the game's own hunger, thirst and hygiene rates, including heat making you thirstier.
- **Build next follows how players think:** shelter first, then power (it runs everything else), a greenhouse (plants take a while to grow), water, then oxygen. New: "Plan a water supply" and "Plan a way to make oxygen", each saying how long your starting supplies last. They disappear once your base makes its own. Any supply that runs out within 5 days jumps above power. Filtration is suggested only when CO2 reaches the warning level, and with low priority.
- **Gas alerts follow the usual base setup:** CO2 about 1–2 kPa (safe for you, enough for plants), O2 at least 16 kPa (20–30 kPa with nitrogen is usual), and no pollutants, N2O or volatiles. These three now alert at a trace (0.1 / 0.5 / 0.5 kPa, was 0.5 / 5 / 5). Saved settings still at the old defaults update automatically. The alert texts explain the target ranges.
- **CO2 is shown as a percentage** of the room's air ("Room #2 CO2 high: 5.3%"), in alerts, Fix now and the rooms table. The alert gives the target range for that room's pressure.
- **Airlocks:** a new 🚪 Airlocks card on the Overview shows each airlock console, its pressure, and how far the air in its vents' supply pipe can fill it. When an airlock is pressurizing but its pressure stops rising for 10 seconds, a red alert says it isn't pressurizing ("stuck at 10 of 100 kPa"). The fix names the most likely cause first: the vent has no power, the vent is off, no pipe, or not enough air in the pipe. Warnings also come before you cycle: an unpowered airlock vent, or too little air ("enough for 82 of 100 kPa"). Works with the Airlock Control and Advanced Airlock boards.
- **Battery & solar:** a new 🔋 Battery & solar card on the Overview sums your stored power across every battery network, shows it as a charge % with a bar, and tells you whether it's charging (▲) or draining (▼) and the time until full or empty, so a quiet generator never catches you in the dark. Alongside it, what your solar and wind are making right now, with panel and turbine counts (and how many panels are storm-proof). `/api/state` power entries gain `solarPanels`, `stormProofPanels`, `wind` and `windTurbines`.
- **No spoilers:** red and orange alerts now say they need fixing, and the solution is behind a **🔧 Fix me** button on the dashboard. The same goes for each Fix now item (its reason and guide link). The in-game pop-ups and the F8 panel no longer give the answer away either.
- **Fixed:** a power network making nothing at night blamed "solar panels" even when there were none. It now says to check that your generators have fuel and are switched on.
- **F8 panel:** a new Needs line with the same values in short form.
- **Overview:** "Air around you" now shows the air outside your suit (it showed the air inside your helmet), and a Helmet open/closed line.
- `/api/state` gains `needs`, `body` and `supplies`.
- **Tabbed in-game panel:** the F8 dashboard is split into Overview, Power, Life support and Diagnostics tabs. F9 steps forward, F7 steps back, and while the panel is open the cursor is freed so the tabs are clickable (it registers as a game modal, like Stationpedia). Each tab is laid out as outlined cards with room to breathe, instead of one dense column.
- **Planet-aware solar advice:** "Build solar panels" only says *storm-proof* on worlds whose weather actually damages exposed panels (Mars dust, Europa snow, Vulcan ash/fire, Venus). On the Moon — whose SolarStorm does no damage — it just says regular panels are fine out in the open, and the solar diagnostic passes instead of warning. `/api/state` weather gains `worldHasStorms`.
- **Interactive base blueprints** (`blueprints/`): a self-served live dashboard plus a multi-planet beginner base guide (Moon, Mars, Europa, Vulcan, Mimas, Venus) with an opt-in reveal so it never spoils the game. Run `python blueprints/serve.py`.

## 1.2.0

**Which one, and where? Every problem points at the exact thing.**

- **Named by you:** batteries, generators, machines and devices show the name you gave them with the in-game **Labeller** ("Main bank", "North turbines"). Unnamed ones keep the game name.
- **Power networks are named after what's on them** ("Power network with Main bank, 2× Station Battery (#42)") instead of only a number, in alerts, Fix now, verdicts, diagnostics and the dashboard.
- **Battery alerts list each battery** by name and charge, emptiest first: "Batteries: Station Battery 6%, Main bank 11%."
- **Directions from where you stand:** alerts, Fix now items (dashboard and F8 panel), batteries, generators, rooms, pipe networks and devices say "14 m north-east of you, 3 m below you". They're worked out live, so they follow you as you move.
- **📍 Show in game:** a button on the dashboard puts a marker on your game screen over the thing, or an arrow at the screen edge when it's out of view. It clears when you get there or after 3 minutes. New endpoint: `/api/locate`.
- **Power tab:** per-battery list with charge and position, 📍 on every generator and user (top 12 shown, "and N more"), "Fed by / Feeds" by name, and a tip to use the Labeller while things are unnamed.
- **Life support tab:** a Where column with 📍 on rooms, pipe networks and devices.
- The mod now reports up to 40 generators and users per network (was fewer).

## 1.1.0

**Learn by asking: search, explainers and a full checkup.**

- **New dashboard tabs:** Overview, Power, Life support, Diagnostics and How-to, so the page is no longer one long scroll. The tab is kept in the address (e.g. `#howto`), so a refresh stays on it.
- **How-to search:** type any item ("advanced furnace", "invar", "pressure regulator") to see the game's description, the kit that builds it, the machine and ingredients for that kit, alloy temperature/pressure windows, and what a machine can make. Shapes of one structure (corner, T junction…) are folded into a single result.
- **"What's the difference?" explainers:** pipes (regular, insulated, liquid; burst limits; why liquid and ice damage gas pipes), valves/regulators/pumps (with a "which one do I need?" cheat sheet), cables/fuses/transformers, and smelting (arc furnace vs furnace vs advanced furnace).
- **Run diagnostics:** an on-demand checklist across power, cables, batteries, storm readiness, air, temperature, CO2 removal, leaks, fires, pipes, devices, vitals and plants. It shows what passed as well as what failed, with links to the matching explainer or guide.
- **New alert: cables near their limit.** Warns when the power flowing on a network approaches its weakest cable's burn-out limit (battery charging included), and says when a few normal cable pieces are weakening a heavy line. New setting `Power.CableWarnRatio` (default 0.8).
- Game descriptions now show real item names instead of internal ids.
- Item names come only from the game's item list, so tutorial text no longer appears as search results.
- Fixed the degree sign in the temperature settings' descriptions (it showed as "Â°C").

## 1.0.4

**Build guides for new players.**

- **"How to build ▸"** on Fix now and Build next suggestions opens a guide: parts with real in-game names, what each part does, where to make it (machine, tier, ingredients, furnace temperature/pressure window), steps and tips.
- Guides: storm-proof solar, battery storage, filtration (build, and why an existing unit isn't keeping up), greenhouse, heating, cooling, unpowered devices, power deficit, gas sensor.
- The solar guide covers Mars dust storms: heavy (storm-resistant) panels, how to unlock them, the alloys they need, and when a sealed glass room protects regular panels.
- Names and recipes are read at startup from the game's own data files; kit mappings and solar/window facts are read from prefabs once a world is loaded.
- Clearer power wording: "generators feeding this network" versus "all your generators together", with a generators/wind breakdown.

## 1.0.3

- **🛠 Fix now** and **🏗 Build next** boxes on the dashboard and in the F8 panel. Alerts are grouped into ranked actions ("Scrub CO2 in room #2, #5…"), and Build next suggests what the base lacks (solar, battery reserve, filtration, heating/cooling, gas sensor, greenhouse, and weak wind turbines worth replacing).

## 1.0.2

- New **Deficit** power status and alert: generation is below use and nothing will refill the batteries (no solar upstream), with an estimate of when they'll be empty. Replaces the misleading "on batteries at night" wording for bases without solar.

## 1.0.1

- **Power diagnosis** per network: status, generators, biggest consumers, batteries, and links between networks.
- Fixed a false "power shortage": the game counts a charging battery's free capacity as demand. Charging is now reported separately.

## 1.0.0

- First full release: base data collector (rooms, pipes, power, devices, weather, player, plants), alerts with root-cause hints, base health score, F8 panel with pop-up alerts, and the local web dashboard.
- One-step Windows installer (`install.ps1`) and packaging script.
