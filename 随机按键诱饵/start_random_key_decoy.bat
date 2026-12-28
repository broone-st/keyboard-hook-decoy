@echo off
set "EXE=%~dp0RandomKeyDecoy.exe"
if not exist "%EXE%" (
    echo RandomKeyDecoy.exe not found.
    pause
    exit /b 1
)
start "" "%EXE%"