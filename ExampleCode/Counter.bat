@echo off
pushd "%~dp0"
puma Counter.puma -c -o Counter.obj
set "PUMA_EXIT_CODE=%ERRORLEVEL%"
popd
exit /b %PUMA_EXIT_CODE%