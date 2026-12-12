@echo off
title Smart Building TC2-301 - Local & LAN HTTP Server (Port 3001)
cd /d "%~dp0frontend"

echo [1/2] Building latest React frontend...
call npm.cmd run build
if errorlevel 1 (
    echo [ERROR] Frontend build failed!
    pause
    exit /b 1
)

echo.
echo [2/2] Starting HTTP Server on port 3001...
cd /d "%~dp0backend"
node server.js
pause
