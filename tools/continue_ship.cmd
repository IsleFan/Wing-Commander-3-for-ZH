@echo off
setlocal
pushd "%~dp0" || exit /b 1
call preview_ship.cmd continue
if errorlevel 1 pause
popd
