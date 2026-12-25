@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "DW_LANG=en"
if /I "%~1"=="ru" set "DW_LANG=ru"
powershell.exe -NoProfile -STA -File CallButton.ps1 -Mode Calibrate -Language %DW_LANG%
pause
