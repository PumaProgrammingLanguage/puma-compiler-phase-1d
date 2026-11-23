@echo off
puma -emit-c "%~dp0AlphaCounter.puma"
if errorlevel 1 exit /b %errorlevel%
copy /y "%~dp0AlphaCounter.cpp" "%~dp0AlphaCounter.h" >nul
if errorlevel 1 exit /b %errorlevel%
puma "%~dp0TypeMethods.puma" -o "%~dp0TypeMethods.exe" -I "%~dp0."
