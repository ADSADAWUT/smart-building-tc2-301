@echo off
title Smart Building TC2-301 - Local Launcher
cd /d "%~dp0"

echo ==================================================
echo   Smart Building TC2-301 (Group 3) - Local Server
echo ==================================================
echo.

echo [1/2] Starting Backend (http://localhost:3001)...
start "TC2-301 Backend (Port 3001)" cmd /k "cd /d "%~dp0backend" && node server.js"

echo [2/2] Starting Frontend (http://localhost:5173)...
start "TC2-301 Frontend (Port 5173)" cmd /k "cd /d "%~dp0frontend" && npm.cmd run dev"

timeout /t 3 /nobreak >nul
start http://localhost:5173

echo.
echo Done! Opened http://localhost:5173 in your browser.
echo (Close the two server windows to stop the servers.)
