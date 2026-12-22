<#
Plays whole companies with bots, 2000 to 2026, and prints the balance report (gates of docs/DEPTH.md 11).
No Unity needed. Several processes play a part each; the games are the same whatever the number of parts.

  pwsh tools/balance.ps1 -Quick                  about a minute: 10 seeds, the sensible, all-Phone, Leaner and slow bots
  pwsh tools/balance.ps1                         40 seeds of every bot: for tuning
  pwsh tools/balance.ps1 -Seeds 1000 -Keep       the long run; add -Keep to go on after a stop with the parts that are there
  pwsh tools/balance.ps1 -Bots Sensible,Slow -Seeds 60 -From 7000     other bots, other seeds
  pwsh tools/balance.ps1 -Worth                  what every upgrade and talent is worth alone (seconds)

Quick numbers are noise for medians of money: tune on 40 seeds or more, and check on seeds you did not tune on.
Writes Logs/balance/report.txt; the games stay beside it as part-*.jsonl.
#>
param(
    [switch]$Quick, [switch]$Worth, [switch]$Keep,
    [int]$Seeds = 40, [string[]]$Bots = @(), [int]$From = 5000,
    [int]$Parts = [Math]::Max(1, [Math]::Floor([Environment]::ProcessorCount / 4)),
    [string]$Out = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$dir = if ($Out) { $Out } else { Join-Path $root "Logs/balance" }
New-Item -ItemType Directory -Force $dir | Out-Null
$dir = (Resolve-Path $dir).Path
$art = Join-Path $dir "build"
$clock = [Diagnostics.Stopwatch]::StartNew()
if ($Quick) { $Seeds = 10; if ($Bots.Count -eq 0) { $Bots = "Sensible", "AllPhone", "Leaner", "Slow" } }

$tests = Join-Path $root "Tests/DeviceForge.Core.Tests"
dotnet build $tests -c Release --artifacts-path $art -v quiet -nologo
if ($LASTEXITCODE -ne 0) { throw "The Core or the bots do not compile." }

function Invoke-Harness([string]$Test, [hashtable]$Set) {
    $start = [Diagnostics.ProcessStartInfo]::new("dotnet", "test `"$tests`" -c Release --artifacts-path `"$art`" --no-build --nologo --filter FullyQualifiedName~HarnessTests.$Test")
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    foreach ($k in $Set.Keys) { $start.Environment[$k] = [string]$Set[$k] }
    [Diagnostics.Process]::Start($start)
}
function Wait-Harness($Runs) {
    foreach ($p in $Runs) { $text = $p.StandardOutput.ReadToEnd(); $p.WaitForExit(); if ($p.ExitCode -ne 0) { throw "A part failed:`n$text" } }
}

$report = Join-Path $dir "report.txt"
if ($Worth) {
    $report = Join-Path $dir "worth.txt"
    Wait-Harness @(Invoke-Harness "WorthOfEveryStep" @{ WORTH_OUT = $report })
}
else {
    if (-not $Keep) { Get-ChildItem $dir -Filter "part-*.jsonl" | Remove-Item }
    $all = @{ LONG_SEEDS = $Seeds; LONG_BOTS = ($Bots -join ","); LONG_FROM = $From; LONG_DIR = $dir }
    $todo = 1..$Parts | Where-Object { -not (Test-Path (Join-Path $dir "part-$_-of-$Parts.jsonl")) }
    Wait-Harness @($todo | ForEach-Object { Invoke-Harness "LongGames" ($all + @{ LONG_PART = "$_/$Parts" }) })
    Wait-Harness @(Invoke-Harness "LongGames" ($all + @{ LONG_PART = "report"; LONG_OUT = $report }))
}
Get-Content $report
"{0} in {1:0} s" -f $report, $clock.Elapsed.TotalSeconds
