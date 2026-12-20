@echo off
setlocal
cd /d "%~dp0.."
if not exist dist mkdir dist
if exist "%ProgramFiles(x86)%\NSIS\makensis.exe" (
 "%ProgramFiles(x86)%\NSIS\makensis.exe" Tools\Setup.nsi
) else (
 makensis Tools\Setup.nsi
)
exit /b %errorlevel%
