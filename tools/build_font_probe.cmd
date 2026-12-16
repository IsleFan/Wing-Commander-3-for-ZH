@echo off
setlocal
pushd "%~dp0.." || exit /b 1
if not exist "build\font" mkdir "build\font"
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
set "vs="
for /f "tokens=*" %%i in ('"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath') do set "vs=%%i"
if not defined vs exit /b 1
call "%vs%\VC\Auxiliary\Build\vcvars32.bat" >nul || exit /b 1
cl /nologo /std:c++17 /utf-8 /W4 /EHsc /O2 /MT /Fo:build\font\font_probe.obj /Fe:build\font\font_probe.exe tools\font_probe.cpp
set "result=%errorlevel%"
popd
exit /b %result%
