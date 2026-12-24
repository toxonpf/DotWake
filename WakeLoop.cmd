@echo off
chcp 65001 >nul
cd /d "%~dp0"
.venv\Scripts\python.exe wake_loop.py
if errorlevel 1 pause
