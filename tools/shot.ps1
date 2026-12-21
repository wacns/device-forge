# Builds the Windows player (unless -SkipBuild) and runs a scripted session that saves screenshots.
#   .\tools\shot.ps1                    setup + build + smoke run into Logs\smoke
#   .\tools\shot.ps1 -SkipBuild         reuse the existing build
#   .\tools\shot.ps1 -Args '-scene','bench'   extra player arguments
param(
    [switch]$SkipBuild,
    [string[]]$Args = @(),
    [int]$Width = 1600,
    [int]$Height = 900,
    [string]$Out = 'smoke',
    [int]$TimeoutSec = 240
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$exe = Join-Path $root 'Build\Windows\DeviceForge.exe'
$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null

if (-not $SkipBuild) {
    $buildArgs = @('-batchmode', '-quit', '-projectPath', "`"$root\Client.Unity`"", '-buildTarget', 'StandaloneWindows64',
        '-executeMethod', 'DeviceForge.EditorTools.ProjectBuild.SetupAndBuildWindows', '-logFile', "`"$logs\build.log`"")
    $b = Start-Process -FilePath $unity -ArgumentList $buildArgs -Wait -PassThru
    if ($b.ExitCode -ne 0) {
        Write-Host "BUILD FAILED ($($b.ExitCode))"
        Select-String -Path "$logs\build.log" -Pattern 'error CS|Exception|\[DeviceForge\]|Shader error' | Select-Object -First 25 | ForEach-Object { Write-Host "   $($_.Line)" }
        exit 1
    }
    Write-Host 'build ok'
}

$dir = Join-Path $logs $Out
if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
New-Item -ItemType Directory -Force $dir | Out-Null
$playerArgs = @('-smoke', "`"$dir`"", '-logFile', "`"$dir\player.log`"", '-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', '0') + $Args
$p = Start-Process -FilePath $exe -ArgumentList $playerArgs -PassThru
if (-not $p.WaitForExit($TimeoutSec * 1000)) {
    Write-Host "PLAYER TIMED OUT after $TimeoutSec s; killing it"
    Stop-Process -Id $p.Id -Force
    Select-String -Path "$dir\player.log" -Pattern 'Exception' -Context 0,6 | Select-Object -First 3 | ForEach-Object { Write-Host $_ }
    exit 2
}
Write-Host "player exit=$($p.ExitCode)"
Get-ChildItem $dir -Filter *.png | ForEach-Object { Write-Host "   $($_.FullName)" }
if (Test-Path "$dir\smoke_result.json") { Get-Content "$dir\smoke_result.json" }
Select-String -Path "$dir\player.log" -Pattern 'Exception|Error' | Select-Object -First 10 | ForEach-Object { Write-Host "   LOG: $($_.Line)" }
exit $p.ExitCode
