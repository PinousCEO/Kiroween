@echo off
setlocal
set "mode=-gate-rogue"
if not "%~2"=="" goto :usage
if "%~1"=="" goto :launch
if /I not "%~1"=="pc" goto :usage
set "mode=-gate-rogue-preview"

:launch
set "player=%~dp0Builds\Windows\BlackGate.exe"
if not exist "%player%" (
  echo Windows player missing from Builds\Windows. See README.md.
  exit /b 1
)
start "" /D "%~dp0" "%player%" %mode% -screen-fullscreen 1
exit /b %errorlevel%

:usage
echo Usage: "%~nx0" [pc]
exit /b 2
