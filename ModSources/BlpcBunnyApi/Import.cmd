@echo off
cd /d "%~dp0"
"%LOCALAPPDATA%\Programs\Python\Python312\python.exe" -I -B -X utf8 "Tools\runtime\inbox.py" "C:\Program Files (x86)\Steam\steamapps\common\tModLoader" "..\..\Mods"
if exist "import.log" type "import.log"
pause
