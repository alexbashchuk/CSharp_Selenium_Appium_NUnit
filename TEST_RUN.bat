@echo off
setlocal enabledelayedexpansion

REM Directory where this .bat file lives
set "SCRIPT_DIR=%~dp0"

REM Log file (timestamped, safe for Windows filenames)
set "LOG_FILE=%SCRIPT_DIR%run-tests-%DATE:~10,4%%DATE:~4,2%%DATE:~7,2%_%TIME:~0,2%%TIME:~3,2%%TIME:~6,2%.log"
set "LOG_FILE=%LOG_FILE: =0%"

echo Writing log to:
echo %LOG_FILE%
echo.

echo ========================================= >> "%LOG_FILE%"
echo START TIME: %DATE% %TIME% >> "%LOG_FILE%"
echo ========================================= >> "%LOG_FILE%"

call :run "dotnet clean -c Debug"
if errorlevel 1 goto :fail

call :run "dotnet restore"
if errorlevel 1 goto :fail

call :run "dotnet build -c Debug"
if errorlevel 1 goto :fail

call :run "dotnet test -c Debug --no-build --verbosity normal --settings nunit.runsettings"
if errorlevel 1 goto :fail

REM --------------------------------------------------
REM Ensure no test runners remain (release log handles)
REM --------------------------------------------------
taskkill /f /im testhost.exe >nul 2>&1
taskkill /f /im vstest.console.exe >nul 2>&1

echo ========================================= >> "%LOG_FILE%"
echo ALL STEPS COMPLETED SUCCESSFULLY >> "%LOG_FILE%"
echo END TIME: %DATE% %TIME% >> "%LOG_FILE%"
echo ========================================= >> "%LOG_FILE%"

echo.
echo SUCCESS. Log saved to:
echo %LOG_FILE%
exit /b 0


:fail
REM --------------------------------------------------
REM Ensure no test runners remain (release log handles)
REM --------------------------------------------------
taskkill /f /im testhost.exe >nul 2>&1
taskkill /f /im vstest.console.exe >nul 2>&1

echo ========================================= >> "%LOG_FILE%"
echo ERROR: COMMAND FAILED >> "%LOG_FILE%"
echo END TIME: %DATE% %TIME% >> "%LOG_FILE%"
echo ========================================= >> "%LOG_FILE%"

echo.
echo FAILED. See log:
echo %LOG_FILE%
exit /b 1


:run
echo.
echo =========================================
echo RUNNING: %~1
echo =========================================

echo ========================================= >> "%LOG_FILE%"
echo RUNNING: %~1 >> "%LOG_FILE%"
echo ========================================= >> "%LOG_FILE%"

REM Redirect BOTH stdout and stderr
cmd /c %~1 >> "%LOG_FILE%" 2>&1

exit /b %ERRORLEVEL%