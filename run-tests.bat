@echo off
rem Runs the EditMode tests of this Unity project. Close the Unity Editor first.
rem   Double-click        -> all EditMode tests
rem   run-tests.bat F01   -> only tests marked [Category("F01")]
rem   run-tests.bat -Coverage -> also write a coverage report for Buckwheat.Core
rem The work is done by tools\run-tests.ps1. Results: TestResults\editmode-results.xml
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\run-tests.ps1" %*
set "CODE=%ERRORLEVEL%"
echo.
pause
exit /b %CODE%
