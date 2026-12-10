# Base Analytics (Stationeers mod)

Live analytics for your Stationeers base: atmosphere, pipes, power, devices, weather, vitals and plants. Alerts appear in game and on a local web dashboard.

Status: early development (skeleton). Full context and the game API map are in [docs/DEV_NOTES.md](docs/DEV_NOTES.md).

## Build

Requirements: .NET 8 SDK and Stationeers installed.

```powershell
./scripts/fetch-libs.ps1                       # downloads BepInEx + StationeersLaunchPad into ./libs (not committed)
dotnet build src/BaseAnalytics -c Release      # if the game is elsewhere: -p:StationeersDir="D:\...\Stationeers"
```

## Install (for testing)

1. Install [BepInEx 5.4.23.6 win_x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) into the Stationeers folder, next to `rocketstation.exe`.
2. Install the [StationeersLaunchPad client v1.3.0](https://github.com/StationeersLaunchPad/StationeersLaunchPad/releases/tag/v1.3.0) into `BepInEx\plugins\`.
3. Copy `mod\About` and `BaseAnalytics.dll` to `Documents\my games\Stationeers\mods\BaseAnalytics\`.
