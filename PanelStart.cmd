@echo off
chcp 65001 >nul
cd /d "%~dp0"
.venv\Scripts\python.exe dotwake.py --background --panel
if errorlevel 1 pause