#!/bin/bash
# package.sh <version>: puts the release ZIP together in dist_out/ (run build.sh first).
#   BEPINEX_DIR  unpacked BepInEx_win_x86_5.4.23.2.zip (winhttp.dll, doorstop_config.ini, BepInEx/)
#   PRISM_DLL    prism.dll of Prism 0.18.3, Windows x64
set -e
cd "$(dirname "$0")"
V=${1:?version missing}
BP=${BEPINEX_DIR:-bepinex}
PD=${PRISM_DLL:-prism/prism.dll}
O=dist_out/SNBAccess_$V
rm -rf "$O" "$O.zip"
mkdir -p "$O/BepInEx/plugins/SNBAccess" "$O/SNBAccess/licenses"
cp "$BP/winhttp.dll" "$BP/doorstop_config.ini" "$O/"
cp -r "$BP/BepInEx/core" "$O/BepInEx/"
rm -f "$O/BepInEx/core/"*.xml
cp build/SNBAccess.dll "$O/BepInEx/plugins/SNBAccess/"
cp build/SNBAccessSpeech.exe build/SNBAccessSpeech64.exe build/SNBAccessScene.exe build/catalog.json "$PD" "$O/SNBAccess/"
cp dist/SNBAccessSpeech.exe.config "$O/SNBAccess/"
cp dist/SNBAccessSpeech.exe.config "$O/SNBAccess/SNBAccessSpeech64.exe.config"
cp dist/LICENSE.txt dist/THIRD_PARTY_NOTICES.txt "$O/SNBAccess/"
cp -r licenses/* "$O/SNBAccess/licenses/"
cp dist/SNBAccess_README.txt dist/SNBAccess_Daten_sammeln.bat "$O/"
(cd "$O" && zip -qr "../SNBAccess_$V.zip" .)
echo "OK $O.zip"
