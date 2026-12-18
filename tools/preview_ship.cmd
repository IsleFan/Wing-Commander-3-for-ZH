@echo off
setlocal
pushd "%~dp0..\build\p3\Kilrathi_Saga" || exit /b 1
if not exist "WC3W.EXE" exit /b 1
if not exist "wc3en.dll" exit /b 1
if not exist "Master_FMVs_Upscaled\sc_001a.mp4" exit /b 1
findstr /x /c:"UAC_AWARE=0" wc3w_en.ini >nul || exit /b 1
set "resume="
if /i "%~1"=="continue" (
    for /f "tokens=1,2 delims=:" %%D in ('powershell.exe -NoProfile -NonInteractive -File "%~dp0latest_ship_save.ps1" -WithDisc ^| findstr /r /x "[1-4]:[0-9] [1-4]:[0-9][0-9]"') do set "resume=-c%%D -w%%E"
    if not defined resume (
        echo No usable manual save found. Use preview_ship.cmd to start normally.
        popd
        exit /b 1
    )
)
start "" ".\WC3W.EXE" %resume% /movies_path=Master_FMVs_Upscaled\
popd
