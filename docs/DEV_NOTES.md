# Base Analytics: developer notes and handoff

This file is the full context for continuing work on this mod on another machine.
Read it before writing code.

## Goal

A **single-player** Stationeers mod that reports everything happening in the player's base:
- atmosphere (pressure, temperature, gases), fires, pipes
- power, device errors and damage
- weather, player vitals, plants, storage

Alerts appear **both in game** (panel + toasts) and in a **local web dashboard**.
The intended release channel is the **Steam Workshop** (not uploaded yet).

**Purpose:** help new players learn Stationeers without getting stuck and losing motivation, and without
spoiling the game. The mod only reads and explains: it never changes the game, and recipes and guides only
appear when the player asks. Help content comes from the player's own game data at runtime. The README is
the player-facing description; keep its voice (friendly, explains *why*).

The owner accepted all of these feature ideas, in this order. The version numbers are the original plan:
the learner features (power diagnosis, Fix now / Build next, guides, explainers, search, diagnostics) shipped
first as 1.0.1–1.1.0 (see `CHANGELOG.md`), so the items below from "v1.1" on are still to do.

| Release | Features |
|---|---|
| v1 | data collection, alerts with root-cause hints, in-game panel (hotkey) + toasts, web dashboard, base health score |
| v1.1 | countdowns/forecasts (battery empty, O2 depletion, pipe burst ETA, day/night power forecast), black box recorder / timeline replay |
| v1.2 | IC10-readable values, phone notifications (ntfy / Discord webhook), CSV export |
| v2 | live base map heatmap, pipe network diagram, greenhouse analytics, resource economy, daily report, streaks/milestones, storm warnings polish |

Status: **v1.2.0** (see `CHANGELOG.md`). On top of v1: power diagnosis, Fix now / Build next, build guides,
explainers, item search, on-demand diagnostics, cable-overload alert, dashboard tabs, and (1.2.0) "which one /
where": Labeller names, networks named by their members, per-battery lists, directions from the player, and the
📍 in-game marker.
v0.1.0 to v1.0.3 were confirmed working in game; v1.0.4 to v1.2.0 still need an in-game check.
Development now happens on the gaming PC itself
(Windows, .NET 8 SDK), so builds are tested in game directly.

### Code layout

- `src/BaseAnalytics.Core/`: game-independent logic. No game references.
  - Model and analysis: `Snapshot`, `Settings`, `AlertEngine`, `HealthScore`, `History`/`Analyzer`, `PowerDiagnosis` (also network names: `NetName`, `ShortName`, `BatteryList`, `NetPos`), `NextSteps` (Fix now / Build next), `Diagnostics` (checklist), `Where` (directions in words, relative to the player).
  - Help content: `Catalog` (names, descriptions, recipes from the game's data files), `GameFacts` (facts read from prefabs), `Guides` (build guides), `Topics` (explainers), `Lookup` (item search).
  - JSON: `Json` (writer), `StateJson`, `GuideJson`.
- `src/BaseAnalytics/`: the mod. `Collector` (reads the game), `GameKnowledge` (loads the catalog at startup, reads prefab facts once in a world), `Overlay` (OnGUI panel + toasts + 📍 marker), `Marker` (thread-safe marker state set by `/api/locate`), `WebServer` (HttpListener), `Plugin` (entry point + config), `web/index.html` (embedded dashboard).
  Core sources are compiled into the mod DLL, so the mod ships as one file.
- `tests/BaseAnalytics.Tests/`: xUnit tests for Core (`dotnet test tests/BaseAnalytics.Tests`).
- `scripts/deploy.ps1`: build and copy into this PC's mods folder (game must be closed).

## Rules for this repo

- Never commit or upload game files. That means `Assembly-CSharp.dll`, any game DLL, and decompiled game code (they are copyrighted).
  `.gitignore` blocks `*.dll`, `decomp/`, `libs/`.
- The repo is private.
- Single player only. The mod reads simulation state, which only exists on the host.

## Environment

- Game: Stationeers 0.2.6429.27802, Unity 2022.3.62f3 (Mono).
- Managed DLLs: `<Steam>\steamapps\common\Stationeers\rocketstation_Data\Managed\`.
- Mod loader: **StationeersLaunchPad (SLP) v1.3.0** on **BepInEx 5.4.23.6** (win_x64).
  - Install BepInEx next to `rocketstation.exe`.
  - Put the SLP client zip contents in `BepInEx\plugins\`.
  - Mods go in `Documents\My Games\Stationeers\mods\<ModFolder>\`, with `About\About.xml` and the DLL.
  - SLP loads any `*.dll` in a mod folder.
  - StationeersMods is discontinued; do not use it.
- Build: .NET 8 SDK, `dotnet build src/BaseAnalytics -c Release`.
  - Reference paths are in `Directory.Build.props`.
  - Override with `-p:StationeersDir=...` or a git-ignored `Directory.Build.user.props`.
  - `scripts/fetch-libs.ps1` downloads BepInEx + SLP into `libs/` (git-ignored) for compiling.
- Decompiling, for reference only, local, never commit: `dotnet tool install -g ilspycmd --version 9.1.0.7988`, then
  `ilspycmd -p -o decomp/Assembly-CSharp -r <Managed> <Managed>/Assembly-CSharp.dll`.

## SLP entry point (verified by reading SLP 1.3.0 source)

- The entry point is any `MonoBehaviour` with an instance method named `OnLoaded` that takes **at least one** injectable parameter.
  Injectable parameters: `List<GameObject>` prefabs, `BepInEx.Configuration.ConfigFile`, `List<Assembly>`, `ModData`.
- **Only one class in the mod may have `OnLoaded(...)`**: every match becomes an entry point.
- The config file is `BepInEx/config/<ModID>.cfg`, and it shows in SLP's config UI.
- Entry points run at the splash screen, before any world loads.
- About.xml root `ModMetadata` holds: Name, ModID, Author, Version, Description (Steam BBCode), ChangeLog, Tags, DependsOn, OrderBefore/After.
  `WorkshopHandle` is added automatically after upload. `Preview.png` and `thumb.png` (< 1 MB) go next to `About.xml`.

## Game API map (from the decompiled code, not yet tested in game)

Units: pressure is `PressurekPa`, temperature is `TemperatureKelvin`, volume is litres, moles are `MoleQuantity`.
Use `.ToFloat()` / `.ToDouble()` to get plain numbers.
Constants: `Chemistry.OneAtmosphere` = 101.325, `Chemistry.ArmstrongLimit` = 6.3 kPa,
`Chemistry.Limits.PressureMinimumSafe` = 20 kPa, `PressureMaximumSafe` = 607.95 kPa.

### Threading (important)

- `GameManager.GameTick` runs on a **thread-pool thread** every 0.5 s (`GameManager.GameTickSpeedMs = 500`, counter `GameTickCount`).
- Main-thread reads of cachable atmospheres return values cached once per tick, so they may be up to one tick old.
- Collections change on the worker thread, so:
  - use the pools' `.ForEach()`, which locks
  - copy plain lists (`new List<Room>(Room.AllRooms)`) inside try/catch
  - `lock (net.StructureList)`
- Planned approach:
  - Harmony postfix on `ElectricityManager.ElectricityTick()` (static; runs every tick right after the power solve; returns early on clients).
    Build an immutable snapshot every N ticks.
  - The UI on the main thread reads the latest snapshot. Do Unity calls only on the main thread.
- Off the main thread, `Thing.OnOff` and `Thing.Error` return cached values; on the main thread they read the Animator.

### Atmosphere

`Assets.Scripts.Atmospherics.Atmosphere`
- `Mode`: World cell / Network (pipe) / Thing (tank, device) / Global (outside).
- Pressure: `PressureGassesAndLiquids`, `PressureGasses`.
- Temperature, `TotalMoles`, `Volume`, `TotalVolumeLiquids`.
- `PartialPressure(Chemistry.GasType)`, plus shortcuts `PartialPressureO2`, `...CarbonDioxide`, `...Pollutant`, `...NitrousOxide`, `...HumanToxins`, and others.
- `Inflamed` (fire), `Sparked`, `Condensation`, `IsAboveArmstrong()`.
- Links: `Room`, `Thing`, `AtmosphericsNetwork`, `WorldGrid`, `WorldPosition`.
- `GasMixture` is a struct (reading it gives a copy). Gas fields are of type `Mole` (`.Quantity`, `.Temperature`); liquids have separate `Liquid*` fields.

Enumerate with `AtmosphericsManager.AllAtmospheres.ForEach(...)`.
- `AtmosphericsManager.Find(WorldGrid)` looks up one cell.
- `AtmosphericsController.World.SampleGlobalAtmosphere(WorldGrid)` is read-only.
- **Never** call `CloneGlobalAtmosphere`: it creates atmospheres.

### Rooms

`Assets.Scripts.GridSystem.Room`
- `static List<Room> AllRooms`; also `RoomController.World.Rooms` and `RoomController.World.GetRoom(...)`.
- Members: `RoomId`, `Grids` (2 m cells; `Grid3` = world metres × 10), `RoomType`, `Pressure`, `Temperature`, `Volume`, `GasMixture`, `PartialPressure(GasType)`, `IsValid()`.
- Rooms have **no names**; use `RoomId` and a position.

### Pipes

`PipeNetwork : AtmosphericsNetwork`
- `static AllPipeNetworks` (`ConcurrentDensePool`).
- Members: `Atmosphere`, `NetworkContentType` (Gas/Liquid/All), `HasNetworkFault`, `StructureList` (lock it), `DeviceList`, `DisplayName`.

`Pipe`
- `MaxPressure`, `Stressed`, `IsBurst` / `DamageRecord`.
- `PipeBurst` flags: Pressure 1, Liquid 2, Solid 4.
- `DamageState.TotalRatioClamped`.

Pipe limits:
- gas pipe 60795 kPa, liquid pipe 6079.5 kPa, gas duct 1215.9 kPa.
- Stressed at 0.8 × max (`Thing.StressedRatio`).

**Burst rule:** use |network pressure − outside cell pressure|, not absolute pressure. Above `MaxPressure` the weakest pipe takes damage; the damage per tick is `clamp(log2(d/max), 0.2, 10)`.
Other damage causes:
- liquid in a gas network when `TotalVolumeLiquids / Volume > 0.02`
- frozen contents when `CheckForFreezing` returns > 0.05 × Volume moles

Fire registry: `AtmosphericFire.AllAtmosphericFires`.

### Power

`CableNetwork`
- `static AllCableNetworks` (`ConcurrentDensePool`).
- Load fields (W per tick): `PotentialLoad` (supply + stored), `RequiredLoad`, `CurrentLoad`, `ShortfallLoad`, `EstimatedRemainingLoad`.
- Lists: `BatteryList`, `DeviceList`, `PowerDeviceList`, `CableList`, `FuseList`.
- Burn-out (verified in `PowerTick`): each tick, `actual = min(Potential, Required)`; every fuse with `PowerBreak < actual` and every cable with `MaxVoltage < actual` may break. `Required` includes battery charging. `Cable.MaxVoltage` is per prefab (game text: normal 5 kW, heavy 100 kW); `Cable.CableType` is normal/heavy/superHeavy.

`Battery : ElectricalInputOutput`
- Station batteries are the same class with a different capacity.
- Members: `PowerStored`, `PowerMaximum`, `PowerRatio`, `IsEmpty`, `IsCharged`.
- There is no rate field: rate = Δ`PowerStored` / 0.5 s.

Generators:
- `SolarPanel.GenerationRate` (W), `MaxPowerGenerated` = 500, `GenerationEfficiency`.
- For any device: `device.GetGeneratedPower(device.PowerCableNetwork)` and `GetUsedPower(...)`.
- Other generator classes: `SolidFuelGenerator`, `GasFuelGenerator`, `TurbineGenerator`, `RadioscopicThermalGenerator`, `WindTurbineGenerator`.

### Pipe limits (verified in `Pipe`, `AtmosphericsNetwork`, `Chemistry.Limits`)

- Max pressure is a *difference* to the surrounding atmosphere: gas pipes 60 795 kPa, liquid pipes 6 079.5 kPa, ducts 1 215.9 kPa. Insulated and regular pipes share the same limits.
- `Stressed` above 80 % (`Thing.StressedRatio`); above 100 % the weakest member takes damage, then bursts.
- Gas pipes are damaged when liquid fills > 2 % of the volume (`PipeBurst.Liquid`); frozen gas also damages (`PipeBurst.Solid`).
- Heat exchange: `Pipe.ConvectionFactor = ThermodynamicsScale * 0.1`, `RadiationFactor = ThermodynamicsScale * 0.005`; insulation is a lower per-prefab `ThermodynamicsScale` (read at runtime).

### Devices

`Thing → Structure → SmallGrid → Device`
- Enumerate with `Device.AllDevices` (DensePool) or `OcclusionManager.AllThings`.
- `Thing` members: `OnOff`, `Powered`, `Error` (1 = error), `Mode`, `HasOnOffState`, `HasPowerState`, `DamageState.TotalRatio`, `IsBroken`, `PrefabName`, `PrefabHash`, `DisplayName`, `CustomName`, `Position`, `ReferenceId`, `IsBeingDestroyed`.
- `Device` adds `PowerCableNetwork` and `DataCableNetwork`.
- Names: `Thing.DisplayName` returns `CustomName` (set with the Labeller) when it's set, else the localized name. `Collector.IsLabeled` checks `CustomName` so the dashboard can tip the player to name things.
- Directions: `Grid3.Face` has North = `Vector3.forward` (+Z), East = +X, South = −Z, West = −X. `Where.Direction` uses the same convention. Directions are computed when the JSON or F8 panel is drawn (not baked into alert text), so they follow the player.
- Marker: `Overlay.DrawMarker` projects the target with `Camera.main.WorldToScreenPoint` (z < 0 means behind the camera: draw an edge arrow). `Marker` is lock-protected because `/api/locate` runs on the HttpListener thread and OnGUI on the main thread.

### Time and sun

`OrbitalSimulation` (global namespace):
- `TimeOfDay` (0..1), `GetDayLengthSeconds()` (default 1200).
- `SolarIrradiance`, `SolarIntensity` (about 0 at night), `WorldSunVector` (`.y > 0` means the sun is up).
- `IsEclipse`, `EclipseRatio`.

Other clocks:
- `WorldManager.DaysPast` (uint).
- `GameManager.GameTime` = `Time.time` (not total time played).

### Weather

`Weather.WeatherManager` (static members):
- `WeatherState` (None, StormScheduled, Storm, Rain*, Snow*), `IsWeatherEventScheduled`, `IsWeatherEventRunning`.
- `GetSecondsWhenNextWeatherEventIsActive()`, `WeatherStartTime`, `WeatherEventLength`.
- `CurrentWeatherEvent` (`Id`, `SolarRatio`, `WindStrength`, `WeatherDamageMultiplier`), `GetSolarRatioAt(height)`.

### Player

`Human.LocalHuman` (null in the menu).

Vitals (0..1 ratios):
- `NutritionRatio`, `HydrationRatio`, `OxygenationRatio`, `Mood`, `Hygiene`.
- State: `State.Unconscious` / `State.Dead`.
- Health = `1 - DamageState.TotalRatio`, matching the HUD.
- `BreathingAtmosphere`: there is no live body temperature, so the HUD shows the breathing atmosphere's temperature.

Suit:
- `Human.Suit` (`ISuit`): `AirTank.Pressure`, `Battery.PowerRatio`, `InternalAtmosphere`, `LowFilter`, `EmptyFilter`.
- `InternalsOn`.

### Survival needs (v1.3, verified in game on Mars)

- **Air around you:** use `WorldAtmosphere`. `BreathingAtmosphere` is the helmet's air when internals are on.
- **Food:** `LifeNutrition` removes 50 / (TicksPer30Min × 2) × HungerRate per tick, so a full bar lasts 1 h at rate 1. ×1.1 if Mood < 0.25, ×0.5 asleep.
- **Water:** `LifeDehydrate` removes 0.75 × 5 / T30 × (1 + max(0.1, °C/100)) × HydrationRate per tick. The temperature is the suit interior with the helmet closed, else the world. Storage 5 = one bar. Drinks: `HydrationBase.Quantity` is litres, 1 L = one bar.
- **Food items:** `Food` NutritionValue × Quantity; `StackableFood` (global namespace) NutritionValue × int Quantity.
- **Oxygen:** the lungs formula (0.0048 × 2 mol per tick) underestimates. The suit tank actually drains about 0.031–0.04 mol/s (it leaks more while moving), so the mod measures the tank's slope over 30 s+.
- **Portable tanks:** `DynamicGasCanister` (not an Item), found via `OcclusionManager.AllThings`. The Mars start has a 790 L oxygen tank with 2,500 mol, plus a fuel tank (O2 + volatiles) that must not count. Small `GasCanister`s are left out on purpose.
- **Sanitation:** `SanitationRatio`; the toilet is usable from 0.25, at 1 the player wets themself (`IsSoiled`). `DifficultySetting.Current.Sanitation` can switch it off.
- **Hygiene / mood:** `CalculateHygieneChange()` and `CalculateMoodChange()` are public, per tick.
- **The game pauses when unfocused**, so sim time stops while the user looks at the dashboard.

### Plants

`Plant`
- `static AllPlants`.
- Members: `IsPlanted`, `Stage`, `GrowthStates[i].Length`, `MatureIndex`, `MaturityRatio`, `IsMature`, `IsDead`, `IsSeeding`, `GrowthEfficiencyPercent`, `ParentTray`.
- `PlantStatus.GetCurrentState(PlantStatusType.X)`, where X is one of: Dehydrated, Darkness, Low/HighTemperature, Suffocated, Low/HighPressure, UnDesiredGas, Low/HighWaterTemperature.
- Efficiencies: `BreathingEfficiency`, `TemperatureEfficiency`, `HydrationEfficiency`, `PressureEfficiency`, `LightEfficiency`.
- Requirements: `lifeRequirements.GrowTemperatureC.Min()/Max()` and `GrowPressure`.
- Time to mature needs the private `_stageTime` (read it via reflection).

### Storage

- Lockers and vending machines: use `Slots[i].Occupant`.
  - `Ore.Quantity` is an int.
  - `Ingot.Quantity` is a **float**.
- `Silo` keeps a private `Queue<StoredThings> _storedItems` of save data; read it via reflection.

### Save and world

- Save name: `XmlSaveLoad.Instance.CurrentStationName` (null if unsaved).
- Planet: `WorldManager.CurrentWorldName`.
- Lifecycle:
  - `GameManager.GameState` (None/Joining/Waiting/Running/Loading/Paused); `OnGameStateChange` fires on every change.
  - `WorldManager.OnPaused (Action<bool>)`, `IsGamePaused`.
  - `GameManager.LeaveGame()`: after it, the state goes to None.
- Pause sets `Time.timeScale = 0`, so use unscaled time in the UI.

### UI and input

- `OnGUI` works (the simplest option).
- The game also uses uGUI + TextMeshPro: canvas `InventoryManager.Instance.GameCanvas`, font `InventoryManager.Instance.DefualtFont` (the game's spelling).
- Dear ImGui is available too: subclass `ImGuiWindow`, open it with `ImGuiWindowManager.Open`.
- The game has **no toast API**. `AlertPanel` is a blocking modal, so draw our own toasts.
- Console output: `ConsoleWindow.Print(msg)`.
- Hotkeys:
  - Use a BepInEx `ConfigEntry<KeyboardShortcut>`.
  - Skip when `KeyManager.InputState` has `Typing`.
  - `KeyManager.SetInputState` / `RemoveInputState` blocks game input while the panel is focused.

### IC10 (for v1.2)

- `LogicType` is a fixed enum (0..358), so new **names** are impossible.
- IC10 does accept a raw number or a `define` for the logic type, e.g. `define O2Minutes 4000` then `l r0 d0 O2Minutes`.
- To support that, Harmony-postfix `Device.CanLogicRead` / `GetLogicValue` so a chosen device answers custom IDs ≥ 1000.
  The simplest host is `LogicMemory`.

## v1 design

1. **Collector**: postfix on `ElectricityManager.ElectricityTick`. Every 4 ticks (2 s) it builds a `Snapshot` (plain C# classes, no Unity types) and swaps it in atomically.
2. **Alert engine**: rules with ConfigFile thresholds.
   - Each condition must hold for N seconds before it fires (hysteresis).
   - Alerts are de-duplicated per object.
   - Each alert carries a root-cause hint.
3. **Rules** (defaults come from game limits where one exists):
   - Rooms: pressure < 20 or > 607.95 kPa; O2 partial pressure low; temperature outside the comfort range; fire (`Inflamed`); toxins present.
   - Pipes: stressed (≥ 0.8 × max differential), damaged or burst, liquid in a gas network.
   - Power: shortfall > 0; battery < 20 % and falling.
   - Devices: `Error` = 1, or damage > 50 %.
   - Storm scheduled (with countdown).
   - Player: food, water, suit air or suit battery low.
   - Plants: dead, or stressed with the reason.
4. **Health score**: 0–100, weighted by alert severity.
5. **In-game panel**: an F8 toggle (configurable) showing an overview plus alerts, and corner toasts; built with OnGUI.
6. **Web dashboard**:
   - Served by `HttpListener` on `http://localhost:8780/`, **localhost only**.
   - Routes: `/api/state`, `/api/history`, `/api/guides`, `/api/topics`, `/api/search?q=`, `/api/diagnostics`, `/api/facts`; the page is embedded HTML/JS that polls every 2 s.
   - Tabs: Overview, Power, Life support, Diagnostics (checklist on demand), How-to (search, explainers, build guides).
   - Help content (guides, topics, search) uses the player's own game data at runtime: names and descriptions from the `Things` section of `Language\english.xml`, recipes from `Data\*.xml`, kit mapping and limits from prefabs in-world. No game data is copied into the repo.
7. **Tests**: rules and forecasts live in a Unity-free core library, tested with xUnit on fake snapshots.

## Testing

The development PC has no GPU and cannot run the game, so in-game testing happens on the owner's gaming PC.
1. Install BepInEx 5.4.23.6 (win_x64) into the game folder.
2. Install SLP v1.3.0 (client) into `BepInEx\plugins\`.
3. Copy the `mod/` output to `Documents\My Games\Stationeers\mods\BaseAnalytics\`.
4. Check `%USERPROFILE%\AppData\LocalLow\Rocketwerkz\rocketstation\Player.log` for `[BaseAnalytics]` lines.
   SLP and the mod log there; `BepInEx\LogOutput.log` only shows BepInEx's own chainloader lines.
5. In game: F8 opens the panel. Dashboard: http://localhost:8780/.

## Open items

- Confirm the Workshop upload flow. SLP's docs say `WorkshopHandle` is written after upload; verify how.
- Check whether the StationeersMonitor mod on Nexus (stationeers/mods/1) overlaps with this one.
- Fix the build warning MSB3277, a reference version conflict, probably from netstandard; consider targeting net472.
- Gas thresholds (v1.3, aligned with the Stationeers wiki's base-air guidance): O2 ≥ 16 kPa (20–30 kPa with N2 is usual; extra O2 isn't toxic but adds fire risk), CO2 target 1–2 kPa (warn above 2), pollutant 0.1, N2O 0.5, volatiles 0.5 kPa ("keep out completely"). Comfort 5–40 °C. Habitat = pressure ≥ 50 kPa and O2 ≥ 5 kPa.
  - `Plugin.BindConfig` has `Moved()`: a saved config value still equal to an old default is moved to the new default. Use it whenever a default changes.
  - CO2 is shown as % of the room's air (alerts, Fix now, rooms table), but the limit stays a partial pressure, so the alert gives the target % for that room's pressure.
- Build next order (agreed with the user and Twitch viewers): shelter 95 → solar 90 → greenhouse 80 → water 78 → oxygen 76 → batteries 70/60 → filtration 45 (only when CO2 > 2 kPa or pollutants). Any supply under `NextSteps.UrgentDays` (5 game days) jumps to 91–93.
- Airlocks (v1.3, from the decompiled code, not yet tested in game): consoles are `Computer`s whose `CurrentMotherboard` is an `AirlockControlBase` (skip boards with a `MasterMotherboard`).
  - Pressurize = vents Outward until the gas sensors' average (`AirPressure`) reaches 99% of one atmosphere (Advanced: `PressureInternal`/`PressureExternal`, only that side's vent).
  - `ActiveVent.PumpGasToWorld` moves min(PressurePerTick, everything in the pipe above InternalPressure) per tick, so an almost-empty pipe stalls it; the flow light then reads `OutwardsVeryLimited`.
  - Stuck = pressurizing with no 1 kPa rise for 10 s (`AirlockInfo.StuckSeconds`, tracked in `Collector`), or a filling vent without power, no pipe, `OutwardsVeryLimited`, or too little air. Causes are named in that order.
  - `AirlockCheck` counts the supply as kPa in the airlock (P·V/T of each distinct pipe ÷ airlock volume) plus what's in the airlock now. That stays the same for a recycling airlock, whatever its state. The airlock's volume is remembered from the last time both doors were shut.
  - Never call `IsOperable` (it fires `OnAirlockOperable`) or `GetWorkingAtmosphere` (it clones atmospheres).
- Alerts: red/orange show "Needs fixing" and keep the hint behind the dashboard's "Fix me" button (`openFixes` survives re-render). Toasts and the F8 Fix now lines hide it too unless the web dashboard is off. Fix now items carry `Suggestion.Key` (the alert kind) so the open state survives changing numbers in the title.
- Air estimate before measuring: lungs rate × `Survival.SuitUseFactor` (1.6).
- Known small issue: an airlock or a one-cell pocket can share a room's air, so the same CO2 warning shows twice (rooms #1 and #2 in Mars2_3). Consider merging rooms with identical air.
- Idea: remember the measured suit O2 rate across reloads.
- "Habitat" rule decides which rooms get O2/toxin/comfort alerts; check it against real bases (greenhouses, airlocks).
