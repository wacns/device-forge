# Runs the automated checks that need this PC (a graphics card) and prints one summary.
# tools/release.py runs it with -NoSetup before every release; it ends with "ALL CHECKS PASSED" or "FAILED".
#   .\tools\verify.ps1              rules tests, Setup + Windows build, scripted smoke run
#   .\tools\verify.ps1 -NoSetup     build from the committed scene and assets (what a release does)
#   .\tools\verify.ps1 -SkipBuild   reuse Build\Windows\DeviceForge.exe
param(
    [switch]$SkipBuild,
    [switch]$NoSetup,
    [int]$BuildTimeoutSec = 2400,
    [int]$SmokeTimeoutSec = 600
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'hidden.ps1')
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$exe = Join-Path $root 'Build\Windows\DeviceForge.exe'
$logs = Join-Path $root 'Logs'
$failed = @()
New-Item -ItemType Directory -Force $logs | Out-Null

# 1. Rules tests (Core, pure C#)
Write-Host '== rules tests'
dotnet test (Join-Path $root 'Tests\DeviceForge.Core.Tests') --nologo
if ($LASTEXITCODE -ne 0) { $failed += 'rules tests' }

# 2. Windows build
$buildOk = $true
if (-not $SkipBuild) {
    if (Test-Path "$root\Client.Unity\Temp\UnityLockfile") {
        try { [IO.File]::Open("$root\Client.Unity\Temp\UnityLockfile", 'Open', 'ReadWrite', 'None').Close() }
        catch { Write-Host 'Unity already has this project open (Temp\UnityLockfile is locked); close it first.'; Write-Host 'FAILED'; exit 1 }
    }
    $method = if ($NoSetup) { 'DeviceForge.EditorTools.ReleaseBuild.ReleaseWindows' } else { 'DeviceForge.EditorTools.ProjectBuild.SetupAndBuildWindows' }
    Write-Host "== Windows build ($method)"
    $buildLog = Join-Path $logs 'build.log'
    $buildArgs = @('-batchmode', '-quit', '-projectPath', "`"$root\Client.Unity`"", '-buildTarget', 'StandaloneWindows64',
        '-executeMethod', $method, '-logFile', "`"$buildLog`"")
    $b = Start-Process -FilePath $unity -ArgumentList $buildArgs -PassThru
    $null = $b.Handle   # keeps ExitCode readable after the process ends
    if (-not $b.WaitForExit($BuildTimeoutSec * 1000)) {
        Stop-Process -Id $b.Id -Force
        $failed += "Windows build (timed out after $BuildTimeoutSec s)"
        $buildOk = $false
    }
    elseif ($b.ExitCode -ne 0 -or -not (Test-Path $exe)) {
        $failed += "Windows build (exit $($b.ExitCode))"
        $buildOk = $false
        Select-String -Path $buildLog -Pattern 'error CS|Exception|\[DeviceForge\]|Shader error' | Select-Object -First 25 | ForEach-Object { Write-Host "   $($_.Line)" }
    }
    else { Write-Host 'build ok' }
}

# 3. Scripted smoke run of the build (plays the opening and screenshots every screen)
if ($buildOk) {
    if (-not (Test-Path $exe)) { $failed += "no build at $exe" }
    else {
        Write-Host '== scripted smoke run'
        $dir = Join-Path $logs 'verify'
        if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
        New-Item -ItemType Directory -Force $dir | Out-Null
        $playerArgs = @('-smoke', "`"$dir`"", '-logFile', "`"$dir\player.log`"", '-screen-width', '1600', '-screen-height', '900', '-screen-fullscreen', '0')
        $p = Start-Hidden $exe $playerArgs
        $null = $p.Handle
        if (-not $p.WaitForExit($SmokeTimeoutSec * 1000)) {
            Stop-Process -Id $p.Id -Force
            $failed += "smoke run (timed out after $SmokeTimeoutSec s)"
        }
        $resultFile = Join-Path $dir 'smoke_result.json'
        if (Test-Path $resultFile) {
            $result = Get-Content $resultFile -Raw | ConvertFrom-Json
            $shots = @(Get-ChildItem $dir -Filter *.png).Count
            Write-Host ("Smoke: passed={0}, {1} screenshots in {2}" -f $result.passed, $shots, $dir)
            if (-not $result.passed) { $failed += 'smoke run (smoke_result.json says passed=false)' }
        }
        elseif ($failed -notcontains "smoke run (timed out after $SmokeTimeoutSec s)") { $failed += 'smoke run (no smoke_result.json)' }
        Select-String -Path "$dir\player.log" -Pattern 'Exception' -ErrorAction SilentlyContinue | Select-Object -First 5 | ForEach-Object { Write-Host "   LOG: $($_.Line)" }
    }
}

Write-Host ''
if ($failed.Count -eq 0) { Write-Host 'ALL CHECKS PASSED'; exit 0 }
Write-Host 'FAILED:'
$failed | ForEach-Object { Write-Host "  - $_" }
exit 1
