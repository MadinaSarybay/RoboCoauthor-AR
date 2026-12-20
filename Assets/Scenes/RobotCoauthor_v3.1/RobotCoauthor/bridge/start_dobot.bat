@echo off
chcp 65001 >nul
cd /d "%~dp0"
set /p PORT="COM-порт Dobot (например COM5): "
python bridge.py --driver dll --port %PORT%
pause
