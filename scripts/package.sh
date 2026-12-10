#!/bin/bash
# Builds the mod and creates dist/BaseAnalytics-v<version>.zip, ready to install on any Windows PC.
set -e
export PATH="$HOME/.dotnet:$PATH"; export DOTNET_ROOT="$HOME/.dotnet"; export DOTNET_CLI_TELEMETRY_OPTOUT=1
cd "$(dirname "$0")/.."
VERSION=$(grep -oP '(?<=<Version>)[^<]+' mod/About/About.xml)
dotnet build src/BaseAnalytics/BaseAnalytics.csproj -c Release -nologo -v q
STAGE=$(mktemp -d)
mkdir -p "$STAGE/BaseAnalytics"
cp -r mod/About "$STAGE/BaseAnalytics/"
cp src/BaseAnalytics/bin/Release/netstandard2.1/BaseAnalytics.dll "$STAGE/BaseAnalytics/"
cp scripts/install.ps1 "$STAGE/"
cp LICENSE "$STAGE/LICENSE.txt"
cat > "$STAGE/HOW_TO_INSTALL.txt" <<EOF
Base Analytics v$VERSION for Stationeers

1. Close Stationeers.
2. Unzip this file anywhere (for example Downloads).
3. In the unzipped folder, right-click empty space > "Open in Terminal" (or open PowerShell there) and run:
     powershell -ExecutionPolicy Bypass -File .\install.ps1
4. Start Stationeers from Steam.

The installer finds the game, installs BepInEx and StationeersLaunchPad if needed,
and copies the mod to Documents\My Games\Stationeers\mods\BaseAnalytics.
To remove the mod:  powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall
EOF
mkdir -p dist
rm -f "dist/BaseAnalytics-v$VERSION.zip"
OUT="$PWD/dist/BaseAnalytics-v$VERSION.zip"
(cd "$STAGE" && python3 -m zipfile -c "$OUT" BaseAnalytics install.ps1 HOW_TO_INSTALL.txt LICENSE.txt)
rm -rf "$STAGE"
python3 -m zipfile -l "$OUT"
