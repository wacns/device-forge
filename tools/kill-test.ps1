# Kills the real player at many points and checks what the next normal start brings back (saves and exact resume).
#   .\tools\kill-test.ps1                    needs Build\Windows\DeviceForge.exe; results in Logs\kill
#   .\tools\kill-test.ps1 -Saves 30          how many kills in the middle of saving
# The game runs its normal start path (not the smoke run) with its files in Logs\kill\data, never in the player's folder.
#   .\tools\kill-test.ps1 -NoLesson          leaves out the kills in every step of the lesson (about 4 minutes)
param([int]$Saves = 20, [switch]$NoLesson)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'hidden.ps1')
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'Build\Windows\DeviceForge.exe'
$out = Join-Path $root 'Logs\kill'
$data = Join-Path $out 'data'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $data | Out-Null
$script:failed = 0; $script:p = $null; $script:n = 0

function Wait-State {
    $file = Join-Path $data 'state.txt'
    $until = (Get-Date).AddSeconds(180)   # a stretch of the lesson takes a while
    while (-not (Test-Path $file)) {
        if ($script:p.HasExited) { throw "the player exited ($($script:p.ExitCode))" }
        if ((Get-Date) -gt $until) { throw 'the player did not answer in 180 s' }
        Start-Sleep -Milliseconds 100
    }
    Start-Sleep -Milliseconds 50
    $h = @{}
    foreach ($l in Get-Content $file) { $k, $v = $l -split '=', 2; $h[$k] = $v }
    Remove-Item $file
    return $h
}
function Start-Game {
    $script:n++
    Remove-Item (Join-Path $data 'state.txt'), (Join-Path $data 'cmd.txt') -ErrorAction Ignore
    $script:p = Start-Hidden $exe @('-killtest', "`"$data`"", '-logFile', "`"$out\player$($script:n).log`"",
        '-screen-width', '1600', '-screen-height', '720', '-screen-fullscreen', '0', '-dpi', '280', '-safe', '56,0,56,28')
    $null = $script:p.Handle
    return Wait-State
}
function Send([string[]]$cmd, [switch]$NoWait) {
    $tmp = Join-Path $data 'cmd.tmp'
    Set-Content $tmp $cmd
    Move-Item -Force $tmp (Join-Path $data 'cmd.txt')
    if (-not $NoWait) { return Wait-State }
}
function Stop-Hard { Stop-Process -Id $script:p.Id -Force; $script:p.WaitForExit() }
function Check([bool]$ok, [string]$what) { if ($ok) { Write-Host "PASS $what" } else { Write-Host "FAIL $what"; $script:failed++ } }
function Show($s) { return ($s.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join '; ' }

try {
    $s = Start-Game
    Check ($s.modal -eq 'False' -and $s.screen -eq 'Bench' -and $s.tutorial -eq 'True' -and $s.line -eq '') "first start: the bench with the lesson, no form (screen $($s.screen), step $($s.step))"

    # 0. killed in every step of the lesson: the next start must be in the same step, with nothing in the way
    if (-not $NoLesson) {
        $steps = 'pick_body', 'build_it', 'go_research', 'pick_research', 'power_on', 'name_company', 'set_price', 'order_stock', 'launch',
            'press_play', 'read_review', 'go_restock', 'restock', 'go_deal', 'answer_deal', 'next_phone', 'improve_it', 'build_next'
        foreach ($st in $steps) {
            $a = Send "lesson $st", 'suspend'
            $fails = @($a.lesson -split ' \| ' | Where-Object { $_ -like 'FAIL*' })
            if ($a.step -ne $st) {
                # the lesson left it out (no deal, or the battery was not ready): go on from where it is
                Write-Host "note: step $st was not reached (at '$($a.step)') $($fails -join '; ')"
                if ($a.tutorial -ne 'True') { break }
                continue
            }
            Stop-Hard
            $b = Start-Game
            Check ($b.step -eq $st -and $b.week -eq $a.week -and $b.cash -eq $a.cash -and $fails.Count -eq 0) "killed in lesson step $st -> $($b.step), week $($b.week) $($fails -join '; ')"
        }
        $a = Send 'lesson done'
        Check ($a.lesson -notlike '*FAIL*') "the lesson goes on to its end after all those kills: $($a.lesson)"
    }
    $s = Send 'new', 'suspend'

    # go on with a company that has a phone on sale, when a smoke run left one
    $played = Get-ChildItem (Join-Path $root 'Logs') -Directory -Filter '*_phone' | ForEach-Object { Join-Path $_.FullName 'saves\smoke_late.json' } |
        Where-Object { Test-Path $_ } | Sort-Object { (Get-Item $_).LastWriteTime } | Select-Object -Last 1
    $hasPhone = [bool]$played
    if ($hasPhone) {
        Stop-Hard
        Copy-Item $played (Join-Path $data 'saves\auto_latest.json') -Force
        $s = Start-Game
        Check ($s.modal -eq 'False' -and [int]$s.week -gt 20) "a played company loads: week $($s.week)"
    } else { Write-Host 'note: no save from a phone smoke run; testing with a new company only' }

    # 1. leave the app at different places; the phone kills it; the next start must be the same place, paused
    $points = @(
        @{ Name = 'Home, clock running'; Cmd = @('screen 0', 'play 3', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait', 'wait') },
        @{ Name = 'Bench, parts tab';    Cmd = @('screen 1', 'design') },
        @{ Name = 'Bench, shell tab, edited'; Cmd = @('screen 1', 'design', 'edit', 'tab 1') },
        @{ Name = 'Bench, specs tab';    Cmd = @('screen 1', 'design', 'tab 2') },
        @{ Name = 'Bench, designs tab, edited'; Cmd = @('screen 1', 'design', 'edit', 'tab 4') },
        @{ Name = 'Research';            Cmd = @('screen 2') },
        @{ Name = 'Market';              Cmd = @('screen 3') },
        @{ Name = 'Products';            Cmd = @('screen 4') },
        @{ Name = 'Products, price changed'; Cmd = @('screen 4', 'product', 'price') },
        @{ Name = 'Finance';             Cmd = @('screen 7') },
        @{ Name = 'Bench with the menu sheet open'; Cmd = @('screen 1', 'design', 'tab 2', 'menu') }
    )
    if (-not $hasPhone) { $points = @($points | Where-Object { $_.Name -notlike '*price*' }) }
    $i = 0
    foreach ($pt in $points) {
        $i++
        $a = Send ($pt.Cmd + 'suspend')
        Stop-Hard
        $b = Start-Game
        $same = $true
        foreach ($k in 'screen', 'design', 'product', 'tab', 'thickness', 'week', 'cash') { if ($a[$k] -ne $b[$k]) { $same = $false } }
        if ($i -eq 1) { Check ([int]$a.week -gt [int]$s.week) "the clock ran: week $($s.week) to $($a.week)" }
        Check ($same -and $b.speed -eq '0' -and $b.modal -eq 'False' -and $b.fallback -eq 'False') "kill $($i): $($pt.Name) -> $($b.screen), design $($b.design), tab $($b.tab), week $($b.week), line '$($b.line)'"
        if (-not $same) { Write-Host "     before: $(Show $a)"; Write-Host "     after:  $(Show $b)" }
        if ($i -eq 3) { $null = Send 'shot resume_bench'; $t = Send 'touch'; Check ($b.line -ne '' -and $t.line -eq '') 'the first touch clears the line' }
        if ($pt.Name -like '*price*') { $null = Send 'shot resume_price'; Check ($b.line -like 'You had just set the price of*') 'the line names the price change' }
    }

    # 2. broken files
    Stop-Hard
    $save = Join-Path $data 'saves\auto_latest.json'; $resume = Join-Path $data 'resume.json'
    Set-Content $resume '{"Version":1,"Seed":4'
    $b = Start-Game
    Check ($b.screen -eq 'Home' -and $b.modal -eq 'False' -and $b.line -eq '') 'broken resume.json: Home, same game, no line'
    $null = Send 'screen 1', 'suspend'
    Stop-Hard
    $text = Get-Content $save -Raw
    [IO.File]::WriteAllText($save, $text.Substring(0, [int]($text.Length / 2)))
    $b = Start-Game
    Check ($b.fallback -eq 'True' -and $b.modal -eq 'False' -and $b.toast -like '*Restored your last good save*') "save cut in half: week $($b.week), toast '$($b.toast)'"
    $null = Send 'shot restored', 'suspend'
    Stop-Hard
    Copy-Item $save "$save.bak" -Force
    Remove-Item $save
    $b = Start-Game
    Check ($b.fallback -eq 'True' -and $b.modal -eq 'False') "save missing (killed between delete and move): week $($b.week)"
    $null = Send 'suspend'

    # 3. killed in the middle of saving: never less than the last complete save, never a new company
    $worst = 0; $used = 0; $bad = 0
    $rnd = [Random]::new(7)
    for ($k = 0; $k -lt $Saves; $k++) {
        Remove-Item (Join-Path $data 'progress.txt') -ErrorAction Ignore
        Send 'saveloop' -NoWait
        while (-not (Test-Path (Join-Path $data 'progress.txt'))) { Start-Sleep -Milliseconds 20 }
        Start-Sleep -Milliseconds $rnd.Next(100, 900)
        Stop-Hard
        $txt = Get-Content (Join-Path $data 'progress.txt') -Raw -ErrorAction Ignore
        $b = Start-Game
        if ($b.fallback -eq 'True') { $used++ }
        if ($b.modal -eq 'True' -or -not $b.cash -or $b.tutorial -eq 'True') { $bad++; continue }
        if ($txt) { $lost = [double]$txt - [double]$b.cash; if ($lost -gt $worst) { $worst = $lost } }
    }
    Check ($bad -eq 0 -and $worst -le 1) "$Saves kills in the middle of saving: $bad lost the game, at most $worst saves behind, a copy was needed $used times"
    Stop-Hard
}
catch { Write-Host "FAIL $_"; $script:failed++ }
finally { if ($script:p -and -not $script:p.HasExited) { Stop-Hard } }
$errs = Select-String -Path "$out\player*.log" -Pattern 'Exception:|NullReference' -ErrorAction Ignore
Check ($null -eq $errs) 'no exceptions in the player logs'
$errs | Select-Object -First 5 | ForEach-Object { Write-Host "     $($_.Line)" }
if ($script:failed) { Write-Host "$($script:failed) FAILED"; exit 1 }
Write-Host 'ALL KILL TESTS PASSED'
