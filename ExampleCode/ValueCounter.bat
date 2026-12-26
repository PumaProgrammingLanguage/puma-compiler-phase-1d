@echo off
pushd "%~dp0"
puma ValueCounter.puma -c -o ValueCounter.obj
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%

