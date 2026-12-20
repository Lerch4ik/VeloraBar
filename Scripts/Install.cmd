@echo off
setlocal
cd /d "%~dp0"
if not exist "VeloraBar.exe" (echo Extract the complete archive first. & pause & exit /b 1)
start "" /wait "%~dp0VeloraBar.exe" -Install
exit /b %errorlevel%
