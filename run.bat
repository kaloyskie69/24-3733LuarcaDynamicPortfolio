@echo off
setlocal
title Luarca Dynamic Portfolio - Launcher

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0run.ps1" %*
if errorlevel 1 (
    echo.
    echo [ERROR] Could not start the website. Review the message above.
    pause
    exit /b 1
)
