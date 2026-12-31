#!/bin/bash
# Build SNBAccess (BepInEx plugin + speech servers) with Roslyn (csc) from PowerShell 7.
# Paths can be overridden (defaults are folders next to this script, they are not part of the repository):
#   GAME_MANAGED  snb_Data/Managed of the game (Assembly-CSharp.dll and Unity DLLs)
#   BEPINEX_CORE  BepInEx/core of BepInEx 5.4.23.x (BepInEx.dll, 0Harmony.dll)
#   PWSH          PowerShell 7 executable
set -e
cd "$(dirname "$0")"
M=${GAME_MANAGED:-managed}
B=${BEPINEX_CORE:-bepinex/BepInEx/core}
PW=${PWSH:-pwsh}
CSC=scripts/csc.ps1
mkdir -p build
REFS=$(ls $M/*.dll | grep -v -E "Sony|XboxOne|DataPlatform|ConsoleUtils|Storage|TextSystems|UsersImport|Gamepad|Marketplace|UnityPluginLog" | tr '\n' ',')
REFS="$REFS$B/BepInEx.dll,$B/0Harmony.dll"
$PW -NoProfile -File $CSC -out build/SNBAccess.dll -kind dll -platform anycpu -srcDir src -refs "$REFS"
$PW -NoProfile -File $CSC -out build/SNBAccessSpeech.exe -kind exe -platform x86 -srcDir speech -refs "$M/mscorlib.dll,$M/System.dll" | grep -v CS0649 || true
$PW -NoProfile -File $CSC -out build/SNBAccessSpeech64.exe -kind exe -platform x64 -srcDir speech -refs "$M/mscorlib.dll,$M/System.dll" | grep -v CS0649 || true
# Helper for On Demand Scene Description (64-bit on 64-bit Windows, .NET Framework 4.5+), references: Mono 4.5 API
A=${API45:-/usr/lib/mono/4.5-api}
$PW -NoProfile -File $CSC -out build/SNBAccessScene.exe -kind exe -platform anycpu -srcDir scene -refs "$A/mscorlib.dll,$A/System.dll,$A/System.Core.dll,$A/System.Drawing.dll,$A/System.Web.Extensions.dll,$A/System.IO.Compression.dll,$A/System.IO.Compression.FileSystem.dll"
cp scene/catalog.json build/catalog.json
# The release also needs prism.dll (Windows x64, https://github.com/ethindp/prism/releases) next to SNBAccessSpeech64.exe.
