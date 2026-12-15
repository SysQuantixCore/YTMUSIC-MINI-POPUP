@echo off
title Compiler - YT Music Mini (.NET 8.0)
color 0A

echo ========================================================
echo   BUILDING YT MUSIC MINI PLAYER (.NET 8.0 - WIN11)
echo ========================================================
echo.

dotnet --version >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] .NET 8.0 SDK not found!
    echo Please install the .NET 8.0 SDK before continuing.
    pause
    exit /b 1
)

rem Usage: build.bat [x64|x86|both]  (no argument opens the menu)
if /i "%~1"=="x64"  goto SET_X64
if /i "%~1"=="x86"  goto SET_X86
if /i "%~1"=="x32"  goto SET_X86
if /i "%~1"=="both" goto SET_BOTH
if /i "%~1"=="all"  goto SET_BOTH
if not "%~1"=="" goto INVALID_ARG

:ASK_ARCH
echo Choose build target:
echo   [1] x64 - 64-bit (recommended)
echo   [2] x86 - 32-bit
echo   [3] Both (x64 and x86)
echo.
choice /c 123 /n /m "Enter 1, 2, or 3: "
if errorlevel 3 goto SET_BOTH
if errorlevel 2 goto SET_X86
goto SET_X64

:SET_X64
set "BUILD_X64=1"
set "BUILD_X86=0"
goto ARCH_DEFINED

:SET_X86
set "BUILD_X64=0"
set "BUILD_X86=1"
goto ARCH_DEFINED

:SET_BOTH
set "BUILD_X64=1"
set "BUILD_X86=1"
goto ARCH_DEFINED

:INVALID_ARG
echo [ERROR] Invalid argument: %~1
echo Usage: build.bat x64  /  build.bat x86  /  build.bat both
pause
exit /b 1

:ARCH_DEFINED
echo.
if "%BUILD_X64%"=="1" echo Selected x64 build: Release_App\x64
if "%BUILD_X86%"=="1" echo Selected x86 build: Release_App\x32
echo.

echo [1/3] Cleaning previous builds...
if exist "bin" rmdir /s /q "bin"
if exist "obj" rmdir /s /q "obj"
if "%BUILD_X64%"=="1" if exist "Release_App\x64" rmdir /s /q "Release_App\x64"
if "%BUILD_X86%"=="1" if exist "Release_App\x32" rmdir /s /q "Release_App\x32"
if exist "Release_App\YTMusicPopup.exe" del /q "Release_App\YTMusicPopup.exe"

echo [2/3] Restoring NuGet packages (WebView2)...
dotnet restore
if %errorlevel% neq 0 (
    echo [ERROR] Failed to restore packages.
    pause
    exit /b 1
)

echo [3/3] Publishing executables...
if "%BUILD_X64%"=="1" (
    call :PUBLISH win-x64 "Release_App\x64"
    if errorlevel 1 goto FAIL
)
if "%BUILD_X86%"=="1" (
    call :PUBLISH win-x86 "Release_App\x32"
    if errorlevel 1 goto FAIL
)

echo.
echo ========================================================
echo   SUCCESS!
if "%BUILD_X64%"=="1" echo   x64: Release_App\x64\YTMusicPopup.exe
if "%BUILD_X86%"=="1" echo   x32: Release_App\x32\YTMusicPopup.exe
echo ========================================================
echo.
pause
exit /b 0

:PUBLISH
dotnet publish -c Release -r %~1 -o "%~2" /p:DebugType=None /p:DebugSymbols=false --nologo
exit /b %errorlevel%

:FAIL
echo.
echo [ERROR] Build failed.
pause
exit /b 1