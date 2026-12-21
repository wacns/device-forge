# Builds once, then runs the device presets at the same time (shot.ps1 -Profiles runs them one after another).
#   .\tools\shot-parallel.ps1 -Out r1
#   .\tools\shot-parallel.ps1 -SkipBuild -Out r2 -Presets phone,phone-min
param(
    [switch]$SkipBuild,
    [string]$Out = 'smoke',
    [int]$TimeoutSec = 600,
    [string[]]$Presets = @('phone', 'tablet', 'desktop')
)
$Presets = @($Presets | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$shot = Join-Path $PSScriptRoot 'shot.ps1'
$logs = Join-Path (Split-Path $PSScriptRoot -Parent) 'Logs'
if (-not $SkipBuild) {
    & pwsh -NoProfile -File $shot -BuildOnly
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$runs = foreach ($name in $Presets) {
    $log = Join-Path $logs "$($Out)_$name.console.txt"
    $p = Start-Process pwsh -PassThru -NoNewWindow -RedirectStandardOutput $log -ArgumentList @(
        '-NoProfile', '-File', "`"$shot`"", '-SkipBuild', '-Profiles', '-Presets', $name, '-Out', $Out, '-TimeoutSec', "$TimeoutSec")
    $null = $p.Handle
    @{ Name = $name; P = $p; Log = $log }
}
$worst = 0
foreach ($r in $runs) {
    $r.P.WaitForExit()
    Get-Content $r.Log
    if ($r.P.ExitCode -ne 0) { $worst = $r.P.ExitCode }
}
exit $worst
