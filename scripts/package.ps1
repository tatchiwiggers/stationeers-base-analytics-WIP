# Builds the mod and creates dist\BaseAnalytics-v<version>.zip, ready to install on any Windows PC.
# Windows version of package.sh. Usage:  powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$version = ([xml](Get-Content -Raw "mod\About\About.xml")).ModMetadata.Version
if (-not $version) { $version = [regex]::Match((Get-Content -Raw "mod\About\About.xml"), '<Version>([^<]+)</Version>').Groups[1].Value }

dotnet build src\BaseAnalytics\BaseAnalytics.csproj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$stage = Join-Path ([IO.Path]::GetTempPath()) ("ba-package-" + [guid]::NewGuid())
New-Item -ItemType Directory -Force "$stage\BaseAnalytics" | Out-Null
Copy-Item -Recurse "mod\About" "$stage\BaseAnalytics\"
Copy-Item "src\BaseAnalytics\bin\Release\netstandard2.1\BaseAnalytics.dll" "$stage\BaseAnalytics\"
Copy-Item "scripts\install.ps1" "$stage\"
Copy-Item "LICENSE" "$stage\LICENSE.txt"

$howTo = @"
Base Analytics v$version for Stationeers

1. Close Stationeers.
2. Unzip this file anywhere (for example Downloads).
3. In the unzipped folder, right-click empty space > "Open in Terminal" (or open PowerShell there) and run:
     powershell -ExecutionPolicy Bypass -File .\install.ps1
4. Start Stationeers from Steam and enable Base Analytics in the StationeersLaunchPad list.
5. Load a world, press F8, and open http://localhost:8780 in your browser.

The installer finds the game, installs BepInEx and StationeersLaunchPad if needed,
and copies the mod to Documents\My Games\Stationeers\mods\BaseAnalytics.
To remove the mod:  powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall

Full guide and troubleshooting: https://github.com/tatchiwiggers/stationeers-base-analytics
"@
[IO.File]::WriteAllText("$stage\HOW_TO_INSTALL.txt", ($howTo -replace "`r?`n", "`r`n"), (New-Object Text.UTF8Encoding $false))

New-Item -ItemType Directory -Force dist | Out-Null
$out = Join-Path $root "dist\BaseAnalytics-v$version.zip"
if (Test-Path $out) { Remove-Item $out -Confirm:$false }
# Write entries with forward slashes (Compress-Archive in Windows PowerShell 5.1 uses backslashes,
# which some unzip tools turn into odd file names).
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open($out, 'Create')
try {
    Get-ChildItem -Recurse -File $stage | ForEach-Object {
        $name = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $name) | Out-Null
    }
} finally { $zip.Dispose() }
Remove-Item -Recurse -Force $stage -Confirm:$false
Write-Host "Created $out"
