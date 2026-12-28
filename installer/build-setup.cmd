@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
set "NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

if not exist "..\dist\Broken.exe" (
    echo [ERROR] Build dist\Broken.exe first using build.cmd
    exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ ^
    /win32icon:..\src\app.ico ^
    /resource:..\dist\Broken.exe,Broken.exe ^
    /out:..\dist\Broken-Setup.exe ^
    /r:"%WPF%\PresentationFramework.dll" ^
    /r:"%WPF%\PresentationCore.dll" ^
    /r:"%WPF%\WindowsBase.dll" ^
    /r:"%NET%\System.Xaml.dll" ^
    /r:"%NET%\System.Windows.Forms.dll" ^
    SetupWindow.cs ^
    ..\src\LogoControl.cs

if errorlevel 1 (
    echo [ERROR] Installer build failed!
    exit /b 1
)

echo [OK] Built dist\Broken-Setup.exe
