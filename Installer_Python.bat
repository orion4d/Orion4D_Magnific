@echo off
setlocal
cd /d "%~dp0"
title Orion4D Upscaler Pro V1 - Installation
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Installer-Python.ps1" %*
if errorlevel 1 (
 echo Installation interrompue. Consulte le message ci-dessus.
 pause
 exit /b 1
)
echo Double-clique sur Lancer_Orion.bat pour ouvrir Orion.
pause
