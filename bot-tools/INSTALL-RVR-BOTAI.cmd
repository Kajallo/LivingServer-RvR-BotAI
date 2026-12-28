@echo off
setlocal EnableExtensions
set "HERE=%~dp0"
set "ROOT=%HERE%.."
set "RT=%ROOT%\playable-v0.37c-classic\runtime\server"
set "SRC=C:\LS-src-123"
set "LOG=%HERE%install.log"
rem started by AUTO-SERVER (BOTAI_AUTO=1, or the file auto\senza-pause exists): no pause at the end
if exist "%HERE%auto\senza-pause" set "BOTAI_AUTO=1"
echo === RVR BOT AI INSTALL - %date% %time% === > "%LOG%"
echo RVR Bot AI: patching the bots' code. The log is in %LOG%
echo.

for %%P in (CoreServer.exe) do (
  tasklist /FI "IMAGENAME eq %%P" 2>nul | find /I "%%P" >nul && (
    echo ERROR: %%P is running. Stop the server. >> "%LOG%"
    echo ERROR: %%P is running. Stop the server and run again.
    goto :fail
  )
)

dotnet --version >> "%LOG%" 2>&1
if errorlevel 1 (
  echo ERROR: dotnet not found. Install the .NET 10 SDK. >> "%LOG%"
  echo ERROR: dotnet not found. Install the .NET 10 SDK.
  goto :fail
)
for /f "tokens=1 delims=." %%V in ('dotnet --version') do set "DV=%%V"
if %DV% LSS 10 (
  echo ERROR: .NET SDK 10 or newer needed, found %DV%. >> "%LOG%"
  echo ERROR: .NET SDK 10 or newer needed, found %DV%.
  goto :fail
)

rem The sources are extracted again every time: the patch goes on a clean 1.2.3 (this folder is ours only)
if exist "%SRC%" rmdir /s /q "%SRC%" >> "%LOG%" 2>&1
if exist "%SRC%" (
  echo ERROR: cannot delete %SRC%. Close any window open on that folder and run again. >> "%LOG%"
  echo ERROR: cannot delete %SRC%. Close any window open on that folder and run again.
  goto :fail
)
rem The clean 1.2.3 server and launcher sources (GPL-3.0) come with this patch: bot-tools\source-1.2.3. The full 1.2.3 zip
rem downloaded by an old version of this script (bot-tools\cache\ls123.zip) is used only when one of them is missing
set "ZIP=%HERE%source-1.2.3\living-server-1.2.3-server-source.zip"
set "ZIP2=%HERE%source-1.2.3\living-server-1.2.3-launcher-source.zip"
set "OLDZIP="
if not exist "%ZIP%" if exist "%HERE%cache\ls123.zip" set "OLDZIP=1"
if not exist "%ZIP2%" if exist "%HERE%cache\ls123.zip" set "OLDZIP=1"
if defined OLDZIP set "ZIP=%HERE%cache\ls123.zip"
if defined OLDZIP set "ZIP2="
if not exist "%ZIP%" (
  echo ERROR: the 1.2.3 sources are missing. Copy the whole bot-tools folder again. >> "%LOG%"
  echo ERROR: the 1.2.3 sources are missing. Copy the whole bot-tools folder again.
  goto :fail
)
echo Extracting clean sources...
call :extract "%ZIP%"
if errorlevel 1 (
  echo ERROR extracting the sources. >> "%LOG%"
  echo ERROR extracting the sources. See the log.
  goto :fail
)
rem without the launcher sources only the launcher is left as it is
if defined ZIP2 if exist "%ZIP2%" call :extract "%ZIP2%"
goto :havesrc

:extract
echo Sources: %~1 >> "%LOG%"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.IO.Compression.FileSystem; $z=[IO.Compression.ZipFile]::OpenRead('%~1'); try { foreach ($e in $z.Entries) { $i=$e.FullName.IndexOf('/'); if ($i -lt 0) { continue }; $rel=$e.FullName.Substring($i+1); if (-not ($rel.StartsWith('source/') -or $rel.StartsWith('tools/claude-version/') -or $rel -in 'CREDITS.md','LICENSE','THIRD_PARTY.md')) { continue }; $out=Join-Path '%SRC%' $rel; if ($e.FullName.EndsWith('/')) { New-Item -ItemType Directory -Force -Path $out | Out-Null; continue }; New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null; [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $out, $true) } } finally { $z.Dispose() }" >> "%LOG%" 2>&1
exit /b %errorlevel%

:havesrc

echo Applying the patch...
python "%HERE%rvr_botai_patch.py" "%SRC%\source\server" --apply >> "%LOG%" 2>&1
if errorlevel 1 (
  echo ERROR: the patch does not apply. The server was NOT touched. >> "%LOG%"
  echo ERROR: the patch does not apply. The server was NOT touched. See the log.
  goto :fail
)

if not exist "%SRC%\source\server\CoreServer\config\serverconfig.xml" copy "%SRC%\source\server\CoreServer\config\serverconfig.example.xml" "%SRC%\source\server\CoreServer\config\serverconfig.xml" >> "%LOG%" 2>&1

echo Building (may take a few minutes)...
dotnet build "%SRC%\source\server\GameServer\GameServer.csproj" -c Release >> "%LOG%" 2>&1
if errorlevel 1 (
  echo BUILD ERROR. The server was NOT touched. >> "%LOG%"
  echo BUILD ERROR. The server was NOT touched. See the log.
  goto :fail
)
set "NEW=%SRC%\source\server\Release\lib\GameServer.dll"
if not exist "%NEW%" (
  echo ERROR: build not found: %NEW% >> "%LOG%"
  echo ERROR: build not found. The server was NOT touched.
  goto :fail
)

echo Backups and install...
rem the copies of the original 1.2.3 files are named *.originale-1.2.3 (kept for older installs of this patch)
certutil -hashfile "%RT%\GameServer.dll" SHA256 >> "%LOG%" 2>&1
if not exist "%RT%\GameServer.dll.originale-1.2.3" copy "%RT%\GameServer.dll" "%RT%\GameServer.dll.originale-1.2.3" >> "%LOG%" 2>&1
if not exist "%RT%\GameServer.pdb.originale-1.2.3" if exist "%RT%\GameServer.pdb" copy "%RT%\GameServer.pdb" "%RT%\GameServer.pdb.originale-1.2.3" >> "%LOG%" 2>&1
if exist "%RT%\lib\GameServer.dll" if not exist "%RT%\lib\GameServer.dll.originale-1.2.3" copy "%RT%\lib\GameServer.dll" "%RT%\lib\GameServer.dll.originale-1.2.3" >> "%LOG%" 2>&1
if exist "%RT%\win-x64\GameServer.dll" if not exist "%RT%\win-x64\GameServer.dll.originale-1.2.3" copy "%RT%\win-x64\GameServer.dll" "%RT%\win-x64\GameServer.dll.originale-1.2.3" >> "%LOG%" 2>&1

copy /Y "%NEW%" "%RT%\GameServer.dll" >> "%LOG%" 2>&1
if errorlevel 1 goto :fail
copy /Y "%SRC%\source\server\Release\lib\GameServer.pdb" "%RT%\GameServer.pdb" >> "%LOG%" 2>&1
if exist "%RT%\lib\GameServer.dll" copy /Y "%NEW%" "%RT%\lib\GameServer.dll" >> "%LOG%" 2>&1
if exist "%RT%\win-x64\GameServer.dll" copy /Y "%NEW%" "%RT%\win-x64\GameServer.dll" >> "%LOG%" 2>&1

echo Level 50 bot goals (95%% RvR) and keep doors (x2 damage)...
python "%HERE%db_bot_goals.py" --apply >> "%LOG%" 2>&1
python "%HERE%db_set_property.py" set_keep_door_toughness 200 >> "%LOG%" 2>&1
python "%HERE%db_set_property.py" of_teleport_interval 300 >> "%LOG%" 2>&1
rem no pause to size up the enemy (1.2.3 #662): bots decide at once
python "%HERE%db_set_property.py" bot_rvr_sight_size_up False >> "%LOG%" 2>&1
rem /level at the trainer goes to 50 (needs a 50 on the account), catacombs classes too
python "%HERE%db_set_property.py" slash_level_target 50 >> "%LOG%" 2>&1
python "%HERE%db_set_property.py" allow_cata_slash_level True >> "%LOG%" 2>&1
rem no new level 1 bots and no retirements (otherwise the cycle keeps retiring the level 50 veterans)
python "%HERE%db_set_property.py" population_newcomers False >> "%LOG%" 2>&1
python "%HERE%db_set_property.py" population_retire False >> "%LOG%" 2>&1
rem brings retired bots back into play (the second time it finds nothing)
python "%HERE%db_unretire_bots.py" "%ROOT%\playable-v0.37c-classic\runtime\data" --apply >> "%LOG%" 2>&1
rem names without digits or xX (only the bots that have them; the second time nothing changes)
python "%HERE%db_clean_bot_names.py" "%ROOT%\playable-v0.37c-classic\runtime\data" --apply >> "%LOG%" 2>&1
rem new bots start low: every bot to 50 (hired companions excluded)
python "%HERE%db_bots_to_50.py" --apply >> "%LOG%" 2>&1
python "%HERE%db_guild_rp.py" --apply >> "%LOG%" 2>&1
python "%HERE%db_bot_crafters.py" --apply >> "%LOG%" 2>&1
rem gank guilds back to their 1.65 eight (later members, stealthers and archers out)
python "%HERE%db_gank_trim.py" --apply >> "%LOG%" 2>&1

rem --- Launcher: the new look, the settings and the rankings of the Herald (a failure here does not block the rest) ---
call :herald
echo DONE: GameServer.dll replaced. Original 1.2.3 files saved as *.originale-1.2.3. >> "%LOG%"
echo.
echo DONE. GameServer.dll replaced. The original 1.2.3 is saved as GameServer.dll.originale-1.2.3.
echo You can start the server now.
if not defined BOTAI_AUTO pause
exit /b 0

:herald
if not exist "%SRC%\source\tools\DAoCLivingServer.Launcher\DAoCLivingServer.Launcher.csproj" (
  echo HERALD: launcher sources not included, launcher not touched. >> "%LOG%"
  echo Launcher skipped: its sources are missing. The bot patch is complete.
  exit /b 0
)
echo Launcher: patching and building...
python "%HERE%herald_rankings_patch.py" "%SRC%\source\tools" --apply >> "%LOG%" 2>&1
if errorlevel 1 (
  echo HERALD: the patch does not apply, launcher not touched. >> "%LOG%"
  exit /b 0
)
dotnet build "%SRC%\source\tools\DAoCLivingServer.Launcher\DAoCLivingServer.Launcher.csproj" -c Release >> "%LOG%" 2>&1
if errorlevel 1 (
  echo HERALD: launcher build failed, launcher not touched. >> "%LOG%"
  exit /b 0
)
set "LOUT=%SRC%\source\tools\DAoCLivingServer.Launcher\bin\Release\net10.0-windows"
set "LRT=%ROOT%\playable-v0.37c-classic\runtime"
if not exist "%LOUT%\DAoCLivingServer.dll" (
  echo HERALD: launcher build not found, launcher not touched. >> "%LOG%"
  exit /b 0
)
if not exist "%LRT%\DAoCLivingServer.dll.originale-1.2.3" copy "%LRT%\DAoCLivingServer.dll" "%LRT%\DAoCLivingServer.dll.originale-1.2.3" >> "%LOG%" 2>&1
copy /Y "%LOUT%\DAoCLivingServer.dll" "%LRT%\DAoCLivingServer.dll" >> "%LOG%" 2>&1
if errorlevel 1 (
  if not exist "%HERE%launcher-ready" mkdir "%HERE%launcher-ready"
  copy /Y "%LOUT%\DAoCLivingServer.dll" "%HERE%launcher-ready\DAoCLivingServer.dll" >> "%LOG%" 2>&1
  echo HERALD: launcher open, dll locked. New dll left in bot-tools\launcher-ready: close the launcher and run the install again. >> "%LOG%"
  exit /b 0
)
copy /Y "%LOUT%\DAoCLivingServer.pdb" "%LRT%\DAoCLivingServer.pdb" >> "%LOG%" 2>&1
echo HERALD: launcher updated with the rankings. >> "%LOG%"
exit /b 0

:fail
echo FAILED. See %LOG%
if not defined BOTAI_AUTO pause
exit /b 1
