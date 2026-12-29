@echo off
setlocal
cd /d "%~dp0"
if not exist "dist\Orion4D_Portable\Orion4D_Upscaler_Pro.exe" (
  call "%~dp0Installer_Python.bat"
  if errorlevel 1 exit /b 1
)
start "" /D "%~dp0dist\Orion4D_Portable" "%~dp0dist\Orion4D_Portable\Orion4D_Upscaler_Pro.exe"
