@echo off
setlocal
set "relayPage=file:///%~dp0index.html"
set "relayPage=%relayPage:\=/%"
if exist "%ProgramFiles%\Google\Chrome\Application\chrome.exe" (
  start "" "%ProgramFiles%\Google\Chrome\Application\chrome.exe" --start-maximized --app="%relayPage%"
  exit /b
)
if exist "%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe" (
  start "" "%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe" --start-maximized --app="%relayPage%"
  exit /b
)
start "" "%~dp0index.html"
