@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-Puma.ps1"
set "PUMA_INSTALL_EXIT=%ERRORLEVEL%"
if not "%PUMA_INSTALL_EXIT%"=="0" echo Installation failed with exit code %PUMA_INSTALL_EXIT%.
pause
exit /b %PUMA_INSTALL_EXIT%
