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
echo Build succeeded: %CD%\RelicRun.exe
popd
exit /b 0

:failed
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
echo Build failed with exit code %PUMA_EXIT_CODE%. See the errors above. 1>&2
echo Check which Puma compiler is being used with: where puma 1>&2
echo See README.md for instructions on using the compiler built from this repository. 1>&2
popd
exit /b %PUMA_EXIT_CODE%
