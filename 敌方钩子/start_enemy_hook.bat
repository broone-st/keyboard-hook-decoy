@echo off
set "GUI=%~dp0KeyboardHookMonitor.exe"
if not exist "%GUI%" (
    echo KeyboardHookMonitor.exe not found.
    pause
    exit /b 1
)
start "" "%GUI%"
