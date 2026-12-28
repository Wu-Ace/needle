@echo off
setlocal
if "%~1"=="" (
 echo Drag the Windows game exe onto this file.
 pause
 exit /b 2
)
node "%~dp0qa.cjs" "%~1"
set "result=%errorlevel%"
pause
exit /b %result%
