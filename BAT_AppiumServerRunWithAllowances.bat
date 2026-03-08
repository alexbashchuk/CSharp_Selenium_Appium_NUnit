@echo off
setlocal

set APPIUM_CMD=C:\Users\bostc\AppData\Roaming\npm\appium.cmd
set PORT=4723

echo Starting Appium on http://127.0.0.1:%PORT%/
echo Enabling: *:chromedriver_autodownload
echo.

"%APPIUM_CMD%" --port %PORT% --allow-insecure *:chromedriver_autodownload

echo.
echo Appium process exited. Check errors above.
pause