@echo off
setlocal
pushd "%~dp0"
puma -emit-c Vitality.puma
if errorlevel 1 goto :failed
puma -emit-c Adventurer.puma
if errorlevel 1 goto :failed
puma -emit-c Hero.puma
if errorlevel 1 goto :failed
puma -emit-c Guardian.puma
if errorlevel 1 goto :failed
puma -emit-c Expedition.puma
if errorlevel 1 goto :failed
puma -emit-c CombatMath.puma
if errorlevel 1 goto :failed
puma RelicRun.puma Vitality.cpp Adventurer.cpp Hero.cpp Guardian.cpp Expedition.cpp CombatMath.cpp -o RelicRun.exe
if errorlevel 1 goto :failed
popd
exit /b 0

:failed
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%
