# Downloads the mod loader libraries needed to compile (not committed) into ./libs
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$libs = Join-Path $root "libs"
New-Item -ItemType Directory -Force -Path $libs | Out-Null
$items = @(
  @{ Url = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"; Dir = "bepinex" },
  @{ Url = "https://github.com/StationeersLaunchPad/StationeersLaunchPad/releases/download/v1.3.0/StationeersLaunchPad-client-v1.3.0.zip"; Dir = "slp" }
)
foreach ($i in $items) {
  $zip = Join-Path $libs ($i.Dir + ".zip")
  Invoke-WebRequest -Uri $i.Url -OutFile $zip
  Expand-Archive -Path $zip -DestinationPath (Join-Path $libs $i.Dir) -Force
}
Write-Host "Libraries ready in $libs"
