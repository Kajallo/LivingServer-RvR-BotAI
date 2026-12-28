@echo off
rem Writes the Herald page (runtime\herald\herald.html) from the world database and the server log, and opens it.
rem Run it again to refresh the page. It never writes to the world.
setlocal
set "GAME=%~dp0..\playable-v0.37c-classic"
python "%~dp0herald_build.py" "%GAME%"
if errorlevel 1 (
  echo The Herald could not be written. Start the server at least once, then try again.
  pause
  exit /b 1
)
start "" "%GAME%\runtime\herald\herald.html"
