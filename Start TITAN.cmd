@echo off
setlocal
cd /d "%~dp0"
if not exist "dist\v2\TitanSpatial.exe" exit /b 1
start "" /D "%~dp0dist\v2" "%~dp0dist\v2\TitanSpatial.exe" %*
