@echo off
setlocal
pushd "%~dp0.." || exit /b 1
set "base=%CD%"
set "out=build\p3"
if "%WC3_P12_ISOLATED%"=="1" set "out=build\p12"
python tools\prepare_ship.py || exit /b 1
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
set "vs="
for /f "tokens=*" %%i in ('"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath') do set "vs=%%i"
if not defined vs exit /b 1
call "%vs%\VC\Auxiliary\Build\vcvars32.bat" >nul || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Fo:%out%\check_ship_cursor.obj /Fe:%out%\check_ship_cursor.exe tools\check_ship_cursor.cpp || exit /b 1
%out%\check_ship_cursor.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Fo:%out%\check_movie_choices.obj /Fe:%out%\check_movie_choices.exe tools\check_movie_choices.cpp || exit /b 1
%out%\check_movie_choices.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /I%out%\src /Fo:%out%\check_terminal.obj /Fe:%out%\check_terminal.exe tools\check_terminal.cpp || exit /b 1
%out%\check_terminal.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /I%out%\src /Fo:%out%\check_loadout.obj /Fe:%out%\check_loadout.exe tools\check_loadout.cpp || exit /b 1
%out%\check_loadout.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /I%out%\src /Fo:%out%\check_briefing.obj /Fe:%out%\check_briefing.exe tools\check_briefing.cpp || exit /b 1
%out%\check_briefing.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /I%out%\src /Fo:%out%\check_flight.obj /Fe:%out%\check_flight.exe tools\check_flight.cpp || exit /b 1
%out%\check_flight.exe || exit /b 1
set "sdk=%base%\references\vlc-3.0.21\sdk"
set "CL=/D_SILENCE_EXPERIMENTAL_COROUTINE_DEPRECATION_WARNINGS"
pushd %out%\src || exit /b 1
rc /nologo /c1252 joystick_config.rc || exit /b 1
rc /nologo /c1252 version.rc || exit /b 1
cl /nologo /MP6 /std:c++17 /utf-8 /EHsc /O2 /MT /LD /permissive- /DWIN32 /DNDEBUG /DWC3WEN_EXPORTS /D_WINDOWS /D_USRDLL /DUNICODE /D_UNICODE /I"%sdk%\include" /I"%base%\references\libvlcpp" /I"%base%\src" *.cpp joystick_config.res version.res /link /LIBPATH:"%sdk%\lib" /DEF:exports.def /OUT:wc3en.dll /SUBSYSTEM:WINDOWS /SAFESEH:NO User32.lib Gdi32.lib Ole32.lib Shell32.lib Advapi32.lib WindowsApp.lib Winmm.lib Comdlg32.lib Uuid.lib || exit /b 1
popd
python tools\controller_ui.py || exit /b 1
python tools\check_movies.py --sync || exit /b 1
copy /y %out%\src\wc3en.dll "%out%\Kilrathi_Saga\wc3en.dll" >nul || exit /b 1
python tools\build_launcher.py || exit /b 1
popd
