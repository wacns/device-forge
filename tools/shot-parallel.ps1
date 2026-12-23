# Builds once, then runs the device presets at the same time (shot.ps1 -Profiles runs them one after another).
#   .\tools\shot-parallel.ps1 -Out r1
#   .\tools\shot-parallel.ps1 -SkipBuild -Out r2 -Presets phone,phone-min
#   .\tools\shot-parallel.ps1 -Out r3 -Parts eras,gallery       only these parts (SmokeRunner), one player for each part and preset
param(
    [switch]$SkipBuild,
    [string]$Out = 'smoke',
    [int]$TimeoutSec = 600,
    [string[]]$Presets = @('phone', 'tablet', 'desktop'),
    [string[]]$Parts = @(''),     # '' = the whole run; eras, gallery, lesson, cards, extras, ending, or a screen name
    [int]$AtOnce = 6
)
$Parts = @($Parts | ForEach-Object { $_ -split ',' })
$Presets = @($Presets | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$shot = Join-Path $PSScriptRoot 'shot.ps1'
$logs = Join-Path (Split-Path $PSScriptRoot -Parent) 'Logs'
if (-not $SkipBuild) {
    & pwsh -NoProfile -File $shot -BuildOnly
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$jobs = foreach ($part in $Parts) { foreach ($name in $Presets) { @{ Name = $name; Part = $part } } }
$runs = @(); $worst = 0
foreach ($j in $jobs) {
    while (@($runs | Where-Object { -not $_.P.HasExited }).Count -ge $AtOnce) { Start-Sleep -Milliseconds 500 }
    $o = if ($j.Part) { "$($Out)_$($j.Part)" } else { $Out }
    $log = Join-Path $logs "$($o)_$($j.Name).console.txt"
    $a = @('-NoProfile', '-File', "`"$shot`"", '-SkipBuild', '-Profiles', '-Presets', $j.Name, '-Out', $o, '-TimeoutSec', "$TimeoutSec")
    if ($j.Part) { $a += @('-Args', "-only,$($j.Part)") }
    $p = Start-Process pwsh -PassThru -NoNewWindow -RedirectStandardOutput $log -ArgumentList $a
    $null = $p.Handle
    $runs += @{ P = $p; Log = $log }
}
foreach ($r in $runs) {
    $r.P.WaitForExit()
    Get-Content $r.Log
    if ($r.P.ExitCode -ne 0) { $worst = $r.P.ExitCode }
}
exit $worst
