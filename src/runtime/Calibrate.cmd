@echo off
cd /d "%~dp0"
set "DW_LANG=en"
if /I "%~1"=="ru" set "DW_LANG=ru"
start "" powershell.exe -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "%~dp0CallButton.ps1" -Mode Calibrate -Language %DW_LANG%
