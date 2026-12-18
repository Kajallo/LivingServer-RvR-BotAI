@echo off
setlocal EnableExtensions
rem RvR Bot AI - population setup: gank guilds, zerg guilds, RvR share. Run with the SERVER STOPPED.
set "HERE=%~dp0"
tasklist /FI "IMAGENAME eq CoreServer.exe" 2>nul | find /I "CoreServer.exe" >nul && (
  echo The server is running. Stop it, then run RVR-SETUP again.
  pause
  exit /b 1
)
echo === RvR population setup ===
echo Press Enter to keep the value in brackets.
echo.
set "GANK=10"
set /p "GANK=Gank guilds per realm (fixed 8-man 1.65 setups) [10]: "
set "ZERG=3"
set /p "ZERG=Zerg guilds per realm [3]: "
set "ZSIZE=50"
set /p "ZSIZE=Bots per zerg guild [50]: "
set "RVR=55"
set /p "RVR=RvR share of the other level 50 bots, percent (gank guilds and stealthers always go RvR) [55]: "
echo.
echo Gank guilds %GANK% per realm, zerg guilds %ZERG% x %ZSIZE% bots, RvR %RVR%%%.
echo.
python "%HERE%db_guild_types.py" --gank %GANK% --zerg %ZERG% --zerg-size %ZSIZE% --apply || goto :fail
python "%HERE%db_bot_goals.py" --rvr %RVR% --apply || goto :fail
echo.
echo Done. Start the server: the new setup takes effect now.
pause
exit /b 0
:fail
echo Something went wrong: read the messages above.
pause
exit /b 1
