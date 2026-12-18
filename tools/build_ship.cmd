@echo off
setlocal
pushd "%~dp0.." || exit /b 1
set "base=%CD%"
python tools\prepare_ship.py || exit /b 1
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
set "vs="
for /f "tokens=*" %%i in ('"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath') do set "vs=%%i"
if not defined vs exit /b 1
call "%vs%\VC\Auxiliary\Build\vcvars32.bat" >nul || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Fo:build\p3\check_ship_cursor.obj /Fe:build\p3\check_ship_cursor.exe tools\check_ship_cursor.cpp || exit /b 1
build\p3\check_ship_cursor.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Fo:build\p3\check_movie_choices.obj /Fe:build\p3\check_movie_choices.exe tools\check_movie_choices.cpp || exit /b 1
build\p3\check_movie_choices.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /Ibuild\p3\src /Fo:build\p3\check_terminal.obj /Fe:build\p3\check_terminal.exe tools\check_terminal.cpp || exit /b 1
build\p3\check_terminal.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /Ibuild\p3\src /Fo:build\p3\check_loadout.obj /Fe:build\p3\check_loadout.exe tools\check_loadout.cpp || exit /b 1
build\p3\check_loadout.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /Ibuild\p3\src /Fo:build\p3\check_briefing.obj /Fe:build\p3\check_briefing.exe tools\check_briefing.cpp || exit /b 1
build\p3\check_briefing.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /EHsc /O2 /MT /Isrc /Ibuild\p3\src /Fo:build\p3\check_flight.obj /Fe:build\p3\check_flight.exe tools\check_flight.cpp || exit /b 1
build\p3\check_flight.exe || exit /b 1
set "sdk=%base%\references\vlc-3.0.21\sdk"
set "CL=/D_SILENCE_EXPERIMENTAL_COROUTINE_DEPRECATION_WARNINGS"
pushd build\p3\src || exit /b 1
rc /nologo /c1252 joystick_config.rc || exit /b 1
rc /nologo /c1252 version.rc || exit /b 1
cl /nologo /MP6 /std:c++17 /utf-8 /EHsc /O2 /MT /LD /permissive- /DWIN32 /DNDEBUG /DWC3WEN_EXPORTS /D_WINDOWS /D_USRDLL /DUNICODE /D_UNICODE /I"%sdk%\include" /I"%base%\references\libvlcpp" /I"%base%\src" *.cpp joystick_config.res version.res /link /LIBPATH:"%sdk%\lib" /DEF:exports.def /OUT:wc3en.dll /SUBSYSTEM:WINDOWS /SAFESEH:NO User32.lib Gdi32.lib Ole32.lib Shell32.lib Advapi32.lib WindowsApp.lib Winmm.lib Comdlg32.lib Uuid.lib || exit /b 1
popd
python tools\controller_ui.py || exit /b 1
python tools\check_movies.py --sync || exit /b 1
copy /y build\p3\src\wc3en.dll "build\p3\Kilrathi_Saga\wc3en.dll" >nul || exit /b 1
python tools\build_launcher.py || exit /b 1
popd
