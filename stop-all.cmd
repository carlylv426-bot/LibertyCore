@echo off
setlocal EnableExtensions
chcp 65001 >nul

set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
cd /d "%ROOT%" || exit /b 1

echo === LibertyCore: stopping the local stack ===

rem 1) Stop any LibertyCore.*.exe processes by image name
powershell -NoProfile -Command ^
  "Get-Process -Name 'LibertyCore*' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue"

rem 2) Sweep any stray dotnet.exe hosting LibertyCore projects
powershell -NoProfile -Command ^
  "try { Get-CimInstance Win32_Process -Filter \"Name = 'dotnet.exe'\" -ErrorAction Stop | Where-Object { $_.CommandLine -match 'LibertyCore\.(Host|PacketLogger|Launcher|GmTool)' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue } } catch {}"

rem 3) Close the cmd windows opened with LibertyCore * titles
powershell -NoProfile -Command ^
  "Get-Process cmd -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like 'LibertyCore*' } | Stop-Process -Force -ErrorAction SilentlyContinue"

echo Done.
exit /b 0
