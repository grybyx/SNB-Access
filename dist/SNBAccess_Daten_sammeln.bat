@echo off
rem SNBAccess: packs logs and settings into a ZIP on the desktop (date and time in the name).
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
 "$ts = Get-Date -Format 'yyyy-MM-dd_HH-mm';" ^
 "$desk = [Environment]::GetFolderPath('Desktop');" ^
 "$tmp = Join-Path $env:TEMP ('SNBAccess_Daten_' + $ts);" ^
 "New-Item -ItemType Directory -Force $tmp | Out-Null;" ^
 "if (Test-Path 'SNBAccess') { Copy-Item 'SNBAccess\*.log','SNBAccess\*.ini','SNBAccess\*.txt' $tmp -ErrorAction SilentlyContinue; if (Test-Path 'SNBAccess\Protokolle') { Copy-Item 'SNBAccess\Protokolle' $tmp -Recurse -ErrorAction SilentlyContinue } };" ^
 "$la = Join-Path $env:LOCALAPPDATA 'SNBAccess';" ^
 "if (Test-Path $la) { New-Item -ItemType Directory -Force (Join-Path $tmp 'LocalAppData') | Out-Null; Copy-Item (Join-Path $la '*') (Join-Path $tmp 'LocalAppData') -Recurse -ErrorAction SilentlyContinue };" ^
 "$sa = Join-Path $env:LOCALAPPDATA 'Grybyx\SceneAI\SceneAI.log'; if (Test-Path $sa) { Copy-Item $sa $tmp -ErrorAction SilentlyContinue };" ^
 "if (Test-Path 'BepInEx\LogOutput.log') { Copy-Item 'BepInEx\LogOutput.log' $tmp };" ^
 "if (Test-Path 'snb_Data\output_log.txt') { Copy-Item 'snb_Data\output_log.txt' $tmp };" ^
 "Get-ChildItem -Path $env:TEMP -Filter 'Crash*' -Directory -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt (Get-Date).AddDays(-3) } | ForEach-Object { Copy-Item $_.FullName (Join-Path $tmp $_.Name) -Recurse -ErrorAction SilentlyContinue };" ^
 "$zip = Join-Path $desk ('SNBAccess_Daten_' + $ts + '.zip');" ^
 "if (Test-Path $zip) { Remove-Item $zip };" ^
 "Compress-Archive -Path (Join-Path $tmp '*') -DestinationPath $zip;" ^
 "Remove-Item $tmp -Recurse -Force;" ^
 "$last = Get-Item 'SNBAccess\SNBAccess.log' -ErrorAction SilentlyContinue;" ^
 "Write-Host ('Fertig: ' + $zip);" ^
 "if ($last) { Write-Host ('Letztes Mod-Protokoll vom ' + $last.LastWriteTime.ToString('dd.MM.yyyy HH:mm')) }"
pause
