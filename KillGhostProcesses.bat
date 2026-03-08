@echo off
setlocal enabledelayedexpansion

echo Searching for processes on port 5557...

:: 1. Loop through netstat output
:: tokens=5 picks the 5th item in the row (the PID)
for /f "tokens=5" %%a in ('netstat -aon ^| findstr :5557') do (
    echo Found PID: %%a
    
    :: 2. Kill the process by ID
    taskkill /F /PID %%a
)

echo.
echo Done. Port 5557 should be clear.
pause