@echo off
rem Doble clic: compila Nitido y lo instala en tu usuario
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Install
if errorlevel 1 pause
