@echo off
chcp 65001 >nul
cd /d "%~dp0"
DotWakeListener.exe
if errorlevel 1 pause
