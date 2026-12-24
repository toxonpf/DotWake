@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoProfile -STA -File CallButton.ps1 -Mode Calibrate
pause
