@echo off
rem Allows the Quest to reach BLACK GATE on this PC: inbound UDP 47631. Asks for administrator rights once.
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)
netsh advfirewall firewall delete rule name="BLACK GATE Quest link" >nul 2>&1
netsh advfirewall firewall add rule name="BLACK GATE Quest link" dir=in action=allow protocol=UDP localport=47631 profile=any
echo.
echo This PC's addresses (type one into pc-address.txt on the Quest if it does not link by itself):
ipconfig | findstr /R /C:"IPv4"
echo.
pause
