# Compila con el compilador que ya trae Windows. Uso: .\build.ps1   (con -Test corre las pruebas; con -Shots saca capturas)
param([switch]$Test, [string]$Shots)
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"
$refs = 'System.dll','System.Core.dll','System.Xml.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','Microsoft.CSharp.dll','System.Xaml.dll' | ForEach-Object { "/r:$fw\$_" }
$refs += 'WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','UIAutomationTypes.dll' | ForEach-Object { "/r:$wpf\$_" }
$common = @('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64') + $refs + (Get-ChildItem src\sonidos\*.wav | ForEach-Object { "/resource:src\sonidos\$($_.Name),$($_.Name)" })
New-Item -ItemType Directory -Force build, dist | Out-Null
function Build($out, $main, $extra) { & "$fw\csc.exe" @common "/out:$out" "/main:QueHacemosHoy.$main" @extra 'src\*.cs'; if ($LASTEXITCODE) { throw "No compila: $out" } }
Build 'build\shots.exe' 'Shots' @('/win32manifest:src\app.manifest', 'tests\Shots.cs')
if (-not (Test-Path src\icono.ico)) { & .\build\shots.exe build src\icono.ico | Out-Null }
Build 'dist\Que hacemos hoy.exe' 'App' @('/target:winexe', '/win32manifest:src\app.manifest', '/win32icon:src\icono.ico')
if ($Test) { Build 'build\tests.exe' 'Tests' @('tests\Tests.cs'); & .\build\tests.exe; if ($LASTEXITCODE) { throw 'Fallaron pruebas' } }
if ($Shots) { New-Item -ItemType Directory -Force $Shots | Out-Null; & .\build\shots.exe (Resolve-Path $Shots).Path | Out-Null }
Get-Item 'dist\*.exe' | Select-Object Name, Length
