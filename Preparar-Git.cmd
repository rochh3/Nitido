@echo off
rem Doble clic: crea el repositorio git de Nitido (y opcionalmente lo sube a GitHub)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Preparar-Git.ps1"
pause
