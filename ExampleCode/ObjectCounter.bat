@echo off
pushd "%~dp0"
puma ObjectCounter.puma -c -o ObjectCounter.obj
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%

