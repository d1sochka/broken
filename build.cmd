@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
set "NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

if not exist "%CSC%" (
    echo [ERROR] csc.exe not found at %CSC%
    exit /b 1
)

if not exist "dist" mkdir "dist"

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ ^
    /win32icon:src\app.ico ^
    /win32manifest:src\app.manifest ^
    /resource:src\tray_inactive.ico,tray_inactive.ico ^
    /resource:src\tray_active.ico,tray_active.ico ^
    /out:dist\Broken.exe ^
    /r:"%WPF%\PresentationFramework.dll" ^
    /r:"%WPF%\PresentationCore.dll" ^
    /r:"%WPF%\WindowsBase.dll" ^
    /r:"%NET%\System.Xaml.dll" ^
    /r:"%NET%\System.Drawing.dll" ^
    /r:"%NET%\System.Windows.Forms.dll" ^
    /r:"%NET%\System.IO.Compression.dll" ^
    /r:"%NET%\System.IO.Compression.FileSystem.dll" ^
    /r:"%NET%\System.Net.Http.dll" ^
    src\AssemblyInfo.cs ^
    src\Program.cs ^
    src\Settings.cs ^
    src\Autostart.cs ^
    src\TrayController.cs ^
    src\ProcessJob.cs ^
    src\SelfUpdater.cs ^
    src\SpeedTester.cs ^
    src\ServiceManager.cs ^
    src\ServiceIcons.cs ^
    src\LogoControl.cs ^
    src\OrbButton.cs ^
    src\SpeedOrbButton.cs ^
    src\SpeedGraph.cs ^
    src\MainWindow.cs

if errorlevel 1 (
    echo [ERROR] Build failed!
    exit /b 1
)

echo [OK] Built dist\Broken.exe
