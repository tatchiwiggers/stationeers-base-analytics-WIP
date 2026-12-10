<#
  Developer helper: build the mod and copy it into this PC's Stationeers mods folder.
  Needs the game closed (the DLL is locked while it runs).
    powershell -ExecutionPolicy Bypass -File .\scripts\deploy.ps1
#>
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (Get-Process -Name "rocketstation" -ErrorAction SilentlyContinue) {
  Write-Host "Stationeers is running. Close the game first." -ForegroundColor Red; exit 1
}

dotnet build (Join-Path $root "src\BaseAnalytics\BaseAnalytics.csproj") -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$docs = [Environment]::GetFolderPath("MyDocuments")
$target = Join-Path $docs "My Games\Stationeers\mods\BaseAnalytics"
New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item -Path (Join-Path $root "mod\About") -Destination $target -Recurse -Force
Copy-Item -Path (Join-Path $root "src\BaseAnalytics\bin\Release\netstandard2.1\BaseAnalytics.dll") -Destination $target -Force
Write-Host "Deployed to $target" -ForegroundColor Green
