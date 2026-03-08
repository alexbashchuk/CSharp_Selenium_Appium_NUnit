# Set the path to the Android SDK emulator directory
$emulatorPath = "C:\Users\bostc\AppData\Local\Android\Sdk\emulator"
Set-Location -Path $emulatorPath

# Start the emulator with the specified AVD name with '&' - means in the background; allowing the script to finish

& .\emulator -avd Pixel_8