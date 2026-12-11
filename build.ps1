param([switch]$Installer,[string]$InnoCompiler="")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force dist | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework 4.8 x64 compiler not found.' }
$refs = @('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll')
$common = @('/nologo','/platform:x64','/optimize+','/codepage:65001') + $refs
& $csc @common /target:winexe /main:IshidaMonitor.Program /win32icon:assets/IshidaMapsMonitor.ico /out:dist/IshidaMapsMonitor.exe src/Monitor.cs src/MapsApi.cs
if ($LASTEXITCODE -ne 0) { throw 'Desktop compilation failed.' }
& $csc @common /target:exe /main:IshidaMonitor.MonitorTests /out:dist/MonitorTests.exe src/Monitor.cs src/MapsApi.cs tests/MonitorTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& .\dist\MonitorTests.exe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
Remove-Item dist/MonitorTests.exe
if ($Installer) {
    if (!$InnoCompiler) { $InnoCompiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
    if (!(Test-Path $InnoCompiler)) { throw 'Inno Setup 6.2.2 compiler not installed.' }
    & $InnoCompiler installer/setup.iss
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
}
