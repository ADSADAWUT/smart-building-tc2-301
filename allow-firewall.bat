@echo off
title Allow Firewall Ports (3001 & 5173) - Smart Building TC2-301

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [!] Please right-click allow-firewall.bat and choose "Run as administrator"
    pause
    exit /b 1
)

echo Opening TCP ports 3001 and 5173 in Windows Firewall...
netsh advfirewall firewall delete rule name="Smart Building TC2-301 HTTP" >nul 2>&1
netsh advfirewall firewall add rule name="Smart Building TC2-301 HTTP" dir=in action=allow protocol=TCP localport=3001,5173

echo.
echo [SUCCESS] Ports 3001 and 5173 are now open in Windows Firewall!
pause
