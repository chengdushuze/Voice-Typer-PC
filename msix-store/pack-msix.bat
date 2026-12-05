@echo off
setlocal
set MAKEAPPX=
for /f "delims=" %%i in ('dir /b /s "C:\Program Files (x86)\Windows Kits\10\bin\makeappx.exe" 2^>nul') do (
    set MAKEAPPX=%%i
    goto :found
)
:found
if "%MAKEAPPX%"=="" (
    echo Windows SDK makeappx.exe not found.
    echo Install "Windows 10/11 SDK" OR use "MSIX Packaging Tool" from Microsoft Store.
    exit /b 1
)

copy /y ..\VoiceTyper.exe VoiceTyper.exe >nul
"%MAKEAPPX%" pack /d . /p ..\VoiceTyper.msix /o
if %errorlevel% neq 0 exit /b %errorlevel%
echo Created ..\VoiceTyper.msix for Microsoft Partner Center upload!
