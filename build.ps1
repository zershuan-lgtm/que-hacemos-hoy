# Compila con el compilador que ya trae Windows. Uso: .\build.ps1   (con -Test corre las pruebas; con -Shots saca capturas)
param([switch]$Test, [string]$Shots)
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"
$refs = 'System.dll','System.Core.dll','System.Xml.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','Microsoft.CSharp.dll','System.Xaml.dll' | ForEach-Object { "/r:$fw\$_" }
$refs += 'WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','UIAutomationTypes.dll' | ForEach-Object { "/r:$wpf\$_" }
$common = @('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64') + $refs + (Get-ChildItem src\sonidos\*.wav | ForEach-Object { "/resource:src\sonidos\$($_.Name),$($_.Name)" })
New-Item -ItemType Directory -Force build, dist | Out-Null
# Compila en paralelo; cada programa sale en su propio archivo.
function Build($out, $main, $extra) {
    $list = "$PWD\build\$main.rsp"; [IO.File]::WriteAllLines($list, [string[]]((@($common) + "/out:$out" + "/main:QueHacemosHoy.$main" + @($extra) + 'src\*.cs' | Where-Object { $_ -ne '/nologo' }) | ForEach-Object { '"' + $_ + '"' }))
    $p = Start-Process "$fw\csc.exe" '/nologo','/noconfig',"`"@$list`"" -NoNewWindow -PassThru; $null = $p.Handle; [pscustomobject]@{ P = $p; Out = $out }
}
function Done($jobs) { $jobs | ForEach-Object { $_.P.WaitForExit() }; $jobs | ForEach-Object { if ($_.P.ExitCode) { throw "No compila: $($_.Out)" } } }
$shotsJob = Build 'build\shots.exe' 'Shots' @('/win32manifest:src\app.manifest', 'tests\Shots.cs', 'tests\Fake.cs')
if (-not (Test-Path src\icono.ico)) { Done @($shotsJob); & .\build\shots.exe build src\icono.ico | Out-Null }
$jobs = @($shotsJob, (Build 'dist\Que hacemos hoy.exe' 'App' @('/target:winexe', '/win32manifest:src\app.manifest', '/win32icon:src\icono.ico')))
if ($Test) { $jobs += Build 'build\tests.exe' 'Tests' @('tests\Tests.cs', 'tests\Fake.cs') }
Done $jobs
$shotsRun = $null
if ($Shots) { New-Item -ItemType Directory -Force $Shots | Out-Null; $shotsRun = Start-Process .\build\shots.exe "`"$((Resolve-Path $Shots).Path)`"" -NoNewWindow -PassThru; $null = $shotsRun.Handle }
if ($Test) { & .\build\tests.exe; if ($LASTEXITCODE) { throw 'Fallaron pruebas' } }
if ($shotsRun) { $shotsRun.WaitForExit(); if ($shotsRun.ExitCode) { throw 'Fallaron las capturas' } }
Get-Item 'dist\*.exe' | Select-Object Name, Length
