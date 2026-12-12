@echo off
chcp 65001 >nul
title Smart Building TC2-301 - Internet Public Link
cd /d "%~dp0"

if not exist "%~dp0tools\cloudflared.exe" (
    if not exist "%~dp0tools" mkdir "%~dp0tools"
    echo Downloading cloudflared.exe...
    curl.exe -L -o "%~dp0tools\cloudflared.exe" "https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe"
)

node "%~dp0backend\start-tunnel.js"
pause
