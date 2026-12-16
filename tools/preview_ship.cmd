@echo off
setlocal
pushd "%~dp0..\build\p3\Kilrathi_Saga" || exit /b 1
if not exist "WC3W.EXE" exit /b 1
if not exist "wc3en.dll" exit /b 1
if not exist "Master_FMVs_Upscaled\sc_001a.mp4" exit /b 1
findstr /x /c:"UAC_AWARE=0" wc3w_en.ini >nul || exit /b 1
start "" ".\WC3W.EXE" /movies_path=Master_FMVs_Upscaled\
popd
