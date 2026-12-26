@echo off
pushd "%~dp0"
puma -emit-c GameDamageable.puma
if errorlevel 1 goto :failed
puma -emit-c GameEnemy.puma
if errorlevel 1 goto :failed
puma GameDamageableExample.puma GameDamageable.cpp GameEnemy.cpp -o GameDamageableExample.exe
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%

:failed
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%
