@echo off
setlocal
set "quality=Upscaled"
if /i "%~1"=="Source" set "quality=Source"
pushd "%~dp0..\build\p2\Kilrathi_Saga" || exit /b 1
if not exist "WC3W.EXE" exit /b 1
if not exist "Master_FMVs_%quality%\sc_001a.mp4" exit /b 1
start "" ".\WC3W.EXE" /movies_path=Master_FMVs_%quality%\
popd
exit /b 0
