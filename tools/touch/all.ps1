# Plays docs/TESTING.md by finger: many short players, several at the same time, then one summary.
#   .\tools\touch\all.ps1                        builds, then plays everything (Logs\touch_*, summary in Logs\touch_summary.txt)
#   .\tools\touch\all.ps1 -SkipBuild -AtOnce 4
#   .\tools\touch\all.ps1 -SkipBuild -Only lesson,kill      only these scripts, at their sizes
#   .\tools\touch\all.ps1 -SkipBuild -Quick                 the lesson at every size, one walk, one kill run
#   .\tools\touch\all.ps1 -List                             what would run
# Each player is a real first launch in its own folder with its own settings, so they do not disturb each other.
param([switch]$SkipBuild, [int]$AtOnce = 5, [string[]]$Only = @(), [switch]$Quick, [switch]$List)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$shot = Join-Path $root 'tools\shot.ps1'
$logs = Join-Path $root 'Logs'
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })

# script, sizes, line of docs/TESTING.md. The long years run at one size: they are about the game, not about the screen.
$plan = @(
    @('lesson',      'phone,phone-min,phone-notch,phone-notch-r,iphone,iphone-pro,iphone-mini,iphone-se,tablet', 1),
    @('choices',     'phone,phone-min,phone-notch,tablet', 1),
    @('choices2',    'phone,phone-min,phone-notch,tablet', 1),
    @('newcompany',  'phone,phone-min,tablet', 2),
    @('years2000',   'phone', 3), @('years2004', 'phone', 3), @('years2008', 'phone', 3), @('years2013', 'phone', 3),
    @('years2017',   'phone', 3), @('years2021', 'phone', 3), @('years2024', 'phone', 3),
    @('walk2000',    'phone,phone-min,phone-notch,tablet', 4),
    @('walk2016',    'phone,phone-min,phone-notch,tablet', 4),
    @('year',        'phone,tablet', 4),
    @('knobs',       'phone,phone-min,tablet', 4),
    @('weekpress',   'phone,tablet', 6),
    @('flaws',       'phone,tablet', 6),
    @('each_bench', 'phone,tablet', 4),
    @('each_parts', 'phone,phone-min,tablet', 4),
    @('each_home', 'phone', 4),
    @('each_menu', 'phone,tablet', 4),
    @('each_early', 'phone,tablet', 4),
    @('each_first', 'phone', 4),
    @('each_deals', 'phone,tablet', 4),
    @('each_clone', 'phone', 4),
    @('each_market', 'phone,tablet', 4),
    @('each_product', 'phone,tablet', 4),
    @('each_pieces', 'phone', 4),
    @('each_people', 'phone', 4),
    @('each_rest', 'phone,tablet', 4),
    @('each_invent', 'phone', 4),
    @('cards',       'phone,phone-min', 5),
    @('people',      'phone,phone-min,tablet', 5),
    @('hostile',     'phone,phone-min', 6), @('sloppy', 'phone,phone-min', 6), @('rush', 'phone', 6), @('monkey', 'phone,tablet', 6),
    @('pause',       'phone', 7), @('kill', 'phone', 7), @('killscreens', 'phone', 7),
    @('old011',      'phone', 7), @('old020', 'phone', 7), @('oldlesson', 'phone', 7)
)
$quickSet = 'lesson', 'walk2016', 'kill'
$jobs = foreach ($p in $plan) {
    if ($Only.Count -gt 0 -and $Only -notcontains $p[0]) { continue }
    if ($Quick -and $quickSet -notcontains $p[0]) { continue }
    foreach ($size in ($p[1] -split ',')) {
        if ($Quick -and $p[0] -ne 'lesson' -and $size -ne 'phone') { continue }
        @{ Script = $p[0]; Size = $size; Line = $p[2] }
    }
}
$jobs = @($jobs)
foreach ($j in $jobs) { if (-not (Test-Path (Join-Path $PSScriptRoot "$($j.Script).txt"))) { throw "no script $($j.Script).txt" } }
if ($List) { $jobs | ForEach-Object { "line {0}  {1,-12} {2}" -f $_.Line, $_.Script, $_.Size }; "$($jobs.Count) players"; exit 0 }
if ($jobs.Count -eq 0) { Write-Host 'nothing to play'; exit 1 }

New-Item -ItemType Directory -Force $logs | Out-Null
if (-not $SkipBuild) {
    & pwsh -NoProfile -File $shot -BuildOnly
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

# this computer's own settings of the game: aside while the players run, back afterwards
$key = 'HKCU:\Software\DeviceForge\Solderline'
$before = @{}
if (Test-Path $key) { $k = Get-Item $key; $k.GetValueNames() | Where-Object { $_ -match '^df[._]' } | ForEach-Object { $before[$_] = @{ V = $k.GetValue($_); T = $k.GetValueKind($_) } } }
$clear = { if (Test-Path $key) { (Get-Item $key).GetValueNames() | Where-Object { $_ -match '^df[._]' } | ForEach-Object { Remove-ItemProperty $key -Name $_ } } }
$started = Get-Date
$runs = @()
try {
    & $clear
    foreach ($j in $jobs) {
        while (@($runs | Where-Object { -not $_.P.HasExited }).Count -ge $AtOnce) { Start-Sleep -Milliseconds 500 }
        $name = "touch_$($j.Script)_$($j.Size)"
        $con = Join-Path $logs "$name.console.txt"
        $p = Start-Process pwsh -PassThru -NoNewWindow -RedirectStandardOutput $con -ArgumentList @(
            '-NoProfile', '-File', "`"$shot`"", '-SkipBuild', '-KeepPrefs', '-Touch', $j.Script, '-Presets', $j.Size)
        $null = $p.Handle
        $runs += @{ P = $p; Name = $name; Con = $con; Job = $j }
        Write-Host "started $name"
        Start-Sleep -Milliseconds 700   # not all of them load their pictures in the same moment
    }
    foreach ($r in $runs) { $r.P.WaitForExit() }
} finally {
    & $clear
    if (Test-Path $key) { foreach ($n in $before.Keys) { New-ItemProperty $key -Name $n -Value $before[$n].V -PropertyType $before[$n].T -Force | Out-Null } }
}

$out = @("Touch test, $($runs.Count) players in $([int]((Get-Date) - $started).TotalMinutes) minutes", '')
$bad = 0
foreach ($line in ($runs | ForEach-Object { $_.Job.Line } | Sort-Object -Unique)) {
    $out += "docs/TESTING.md line ${line}:"
    foreach ($r in ($runs | Where-Object { $_.Job.Line -eq $line })) {
        $ok = $r.P.ExitCode -eq 0
        if (-not $ok) { $bad++ }
        $out += "  {0} {1}" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $r.Name
        if (-not $ok) { $out += @(Get-Content $r.Con | Where-Object { $_ -match ' (FAIL|ERROR) |TIMED OUT|did not start|ended before' } | Select-Object -First 12 | ForEach-Object { "       $($_.Trim())" }) }
    }
}
# line 8 (never the same step twice, never 20 s in which no touch changes anything) is watched in every run
$dead = @($runs | ForEach-Object { $f = Join-Path $logs "$($_.Name)\touch.log"; if (Test-Path $f) { Select-String -Path $f -Pattern 'touches changed nothing|lesson is at .* again|opened four times' } })
$out += "docs/TESTING.md line 8:", "  $(if ($dead.Count) { "FAIL $($dead.Count) times" } else { 'PASS' }) touches that change nothing, steps that come back (watched in every run)"
$out += '', 'What no finger touched:'
$cover = & python (Join-Path $PSScriptRoot 'coverage.py') $logs
if ($LASTEXITCODE -ne 0) { $bad++ }
$out += $cover
$out += '', $(if ($bad) { "FAIL: $bad" } else { 'PASS' })
$out | Set-Content (Join-Path $logs 'touch_summary.txt') -Encoding utf8
$out | ForEach-Object { Write-Host $_ }
exit $(if ($bad) { 1 } else { 0 })
