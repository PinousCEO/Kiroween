@echo off
setlocal
set "mode="
set "display="
if /I "%~1"=="pc" (
  set "mode=-Preview"
  shift
)
if "%~1"=="" goto :launch
if not "%~2"=="" goto :usage
for /L %%D in (1,1,99) do if "%~1"=="%%D" set "display=-DisplayNumber %%D"
if not defined display goto :usage

:launch
set "player=%~dp0Builds\Windows\BlackGate.exe"
if not exist "%player%" (
  echo Windows player missing from Builds\Windows. See README.md.
  exit /b 1
)
start "" powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0Tools\Start-QuestGame.ps1" %mode% %display%
exit /b %errorlevel%

:usage
echo Usage: "%~nx0" [pc] [Windows display number]
exit /b 2
