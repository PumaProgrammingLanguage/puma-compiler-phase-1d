@echo off
puma -emit-c ValueCounter.puma
if errorlevel 1 exit /b %errorlevel%
puma -emit-c ObjectCounter.puma
if errorlevel 1 exit /b %errorlevel%
puma TypeMethods.puma ValueCounter.cpp ObjectCounter.cpp -o TypeMethods.exe