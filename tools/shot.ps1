# Builds the Windows player (unless -SkipBuild) and runs a scripted session that saves screenshots.
#   .\tools\shot.ps1                    setup + build + smoke run into Logs\smoke
#   .\tools\shot.ps1 -SkipBuild         reuse the existing build
#   .\tools\shot.ps1 -Args '-only','Home'   one part only: a screen name, lesson, extras, cards or ending
#   .\tools\shot.ps1 -Width 1600 -Height 720 -Dpi 280      simulate a device (docs/LAYOUT.md §1.2)
#   .\tools\shot.ps1 -Profiles          build once, then run phone, tablet and desktop into Logs\<Out>_phone|_tablet|_desktop
#   .\tools\shot.ps1 -Profiles -Presets phone,phone-min,laptop   any of the LAYOUT §1.2 presets
#   .\tools\shot.ps1 -SkipBuild -Touch lesson,hostile    plays tools\touch\<name>.txt with a virtual finger (Client/TouchDriver.cs)
#                                       from a real first launch, at phone size (or -Presets ...), into Logs\touch_<name>_<preset>
#                                       All of them, several at a time: tools\touch\all.ps1
#   A touch script may begin with: #save <name> (an old save from Tests\DeviceForge.Core.Tests\Data is there at the start),
#   #time <seconds> (instead of -TimeoutSec).
param(
    [switch]$SkipBuild,
    [switch]$Show,               # the game in a normal window; without it the players run on a desktop nobody sees
    [switch]$BuildOnly,
    [Alias('Args')][string[]]$PlayerArgs = @(),   # -Args: extra player arguments ($Args itself is an automatic variable and never binds)
    [int]$Width = 1600,
    [int]$Height = 900,
    [int]$Dpi = 0,
    [string]$Out = 'smoke',
    [int]$TimeoutSec = 420,
    [switch]$Profiles,
    [string[]]$Presets = @('phone', 'tablet', 'desktop'),
    [string[]]$Touch = @(),  # scripts in tools\touch, without .txt
    [switch]$KeepPrefs       # leave this computer's settings alone (tools\touch\all.ps1 looks after them for all its players)
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'hidden.ps1')
function Start-Player($list) { if ($Show) { Start-Process -FilePath $exe -ArgumentList $list -PassThru } else { Start-Hidden $exe $list } }
# Under pwsh -File, -Args '-only','Home' arrives
# as one string "-only,Home": split on spaces, and split "-flag,value" once at its first comma.
$extraArgs = @()
foreach ($a in @($PlayerArgs)) {
    foreach ($part in ($a -split '\s+' | Where-Object { $_ })) {
        if ($part -match '^(-[A-Za-z]+),(.+)$') { $extraArgs += $Matches[1]; $extraArgs += $Matches[2] } else { $extraArgs += $part }
    }
}
$Presets = @($Presets | ForEach-Object { $_ -split ',' } | Where-Object { $_ })   # -File passes 'a,b' as one string
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$exe = Join-Path $root 'Build\Windows\DeviceForge.exe'
$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null

# docs/LAYOUT.md §1.2: window px, flags (canvas in u is what the layout service should report)
$presetTable = @{
    'phone'        = @{ W = 1600; H = 720;  Flags = @('-dpi', '280', '-safe', '56,0,56,28') }          # 914 x 411 u, Compact
    'phone-min'    = @{ W = 1280; H = 720;  Flags = @('-dpi', '320', '-safe', '0,0,0,0') }            # 640 x 360 u, Compact (floor)
    'phone-notch'  = @{ W = 2400; H = 1080; Flags = @('-dpi', '400', '-safe', '120,0,0,40') }         # 960 x 432 u, notch left
    'phone-notch-r'= @{ W = 2400; H = 1080; Flags = @('-dpi', '400', '-safe', '0,0,120,40') }         # landscape-right
    'iphone-pro'   = @{ W = 2556; H = 1179; Flags = @('-dpi', '460', '-safe', '177,0,177,63') }       # Dynamic Island
    'iphone-mini'  = @{ W = 2340; H = 1080; Flags = @('-dpi', '476', '-safe', '144,0,144,60') }       # the smallest safe area of the notch phones
    'iphone-se'    = @{ W = 1334; H = 750;  Flags = @('-dpi', '326', '-safe', '0,0,0,0') }            # no notch, 16:9
    'iphone'       = @{ W = 2532; H = 1170; Flags = @('-dpi', '460', '-safe', '141,0,141,63') }       # 881 x 407 u, insets on both sides
    'tablet'       = @{ W = 1440; H = 1080; Flags = @('-dpi', '190', '-safe', '0,0,0,24') }           # 1213 x 909 u, Regular
    'tablet-small' = @{ W = 1920; H = 1200; Flags = @('-dpi', '283', '-safe', '0,0,0,32') }           # 1085 x 678 u, Regular (Compact frames)
    'regular-min'  = @{ W = 1100; H = 700;  Flags = @('-dpi', '96', '-form', 'desktop', '-touch') }   # 1100 x 700 u, Regular, touch
    'laptop'       = @{ W = 1920; H = 1080; Flags = @('-dpi', '144', '-form', 'desktop') }            # 1280 x 720 u, Regular
    'desktop'      = @{ W = 1920; H = 1080; Flags = @('-dpi', '96') }                                 # 1920 x 1080 u, Wide
}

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
if ($BuildOnly) { exit 0 }

# A window taller or wider than the desktop's work area is shrunk by Windows mid-run. Scale such a preset down: the
# window, -dpi and -safe by the same factor, so the canvas in u (what the layout sees) is unchanged.
$maxW = 100000; $maxH = 100000
try {
    Add-Type -AssemblyName System.Windows.Forms
    $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    if ($wa.Width -gt 0) { $maxW = $wa.Width - 16; $maxH = $wa.Height - 40 }
} catch { }

function Fit-Preset([int]$w, [int]$h, [string[]]$flags) {
    $k = [Math]::Min(1.0, [Math]::Min($maxW / $w, $maxH / $h))
    if ($k -ge 0.999) { return @{ W = $w; H = $h; Flags = $flags; K = 1.0 } }
    $inv = [System.Globalization.CultureInfo]::InvariantCulture
    $out = @()
    for ($i = 0; $i -lt $flags.Count; $i++) {
        $f = $flags[$i]
        if (($f -eq '-dpi') -and ($i + 1 -lt $flags.Count)) { $out += $f; $out += ([double]::Parse($flags[$i + 1], $inv) * $k).ToString('0.##', $inv); $i++; continue }
        if (($f -eq '-safe') -and ($i + 1 -lt $flags.Count)) { $out += $f; $out += (($flags[$i + 1] -split ',') | ForEach-Object { ([double]::Parse($_, $inv) * $k).ToString('0.#', $inv) }) -join ','; $i++; continue }
        $out += $f
    }
    # a desktop preset without -dpi needs one now, or the smaller window would just be a smaller canvas
    if (-not ($flags -contains '-dpi')) { $out += @('-dpi', (96 * $k).ToString('0.##', $inv), '-form', 'desktop') }
    return @{ W = [int][Math]::Round($w * $k); H = [int][Math]::Round($h * $k); Flags = $out; K = $k }
}

function Invoke-Run([string]$name, [int]$w, [int]$h, [string[]]$extra) {
    $dir = Join-Path $logs $name
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
    New-Item -ItemType Directory -Force $dir | Out-Null
    $playerArgs = @('-smoke', "`"$dir`"", '-logFile', "`"$dir\player.log`"", '-screen-width', "$w", '-screen-height', "$h", '-screen-fullscreen', '0') + $extra
    Write-Host "== $name  ($w x $h  $($extra -join ' '))"
    $p = Start-Player $playerArgs
    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        Write-Host "PLAYER TIMED OUT after $TimeoutSec s; killing it"
        Stop-Process -Id $p.Id -Force
        Select-String -Path "$dir\player.log" -Pattern 'Exception' -Context 0,6 | Select-Object -First 3 | ForEach-Object { Write-Host $_ }
        return 2
    }
    Write-Host "player exit=$($p.ExitCode)"
    $pngs = Get-ChildItem $dir -Filter *.png
    Write-Host "   $($pngs.Count) screenshots in $dir"
    Select-String -Path "$dir\player.log" -Pattern '\[DeviceForge\] layout' | Select-Object -First 2 | ForEach-Object { Write-Host "   $($_.Line)" }
    if (Test-Path "$dir\smoke_result.json") {
        $r = Get-Content "$dir\smoke_result.json" -Raw
        try {
            $j = $r | ConvertFrom-Json
            Write-Host "   passed: $($j.passed)  class: $($j.layout.class)  canvas: $($j.layout.canvas -join 'x')  scale: $($j.layout.scale)  layout: $(($j.layoutCounts.PSObject.Properties | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ' ')"
            if ($j.missingArt) { Write-Host "   MISSING PICTURES: $($j.missingArt -join ', ')" }
            if ($j.tooManyWords) { Write-Host "   over the word limit: $(($j.tooManyWords | Select-Object -First 12 | ForEach-Object { "$($_.shot) $($_.words)/$($_.limit)" }) -join ', ')" }
            $j.checks | Where-Object { $_ -like 'FAIL*' } | ForEach-Object { Write-Host "   $_" }
            $j.errors | Select-Object -First 5 | ForEach-Object { Write-Host "   ERROR: $_" }
        } catch { Write-Host $r }
    }
    Select-String -Path "$dir\player.log" -Pattern 'Exception|Error' | Select-Object -First 10 | ForEach-Object { Write-Host "   LOG: $($_.Line)" }
    return $p.ExitCode
}

function Expand-Save([string]$name, [string]$to) {
    $from = Join-Path $root "Tests\DeviceForge.Core.Tests\Data\$name.json.gz"
    if (-not (Test-Path $from)) { throw "no old save $from" }
    New-Item -ItemType Directory -Force (Split-Path $to -Parent) | Out-Null
    $in = [IO.File]::OpenRead($from)
    try {
        $gz = [IO.Compression.GZipStream]::new($in, [IO.Compression.CompressionMode]::Decompress)
        $file = [IO.File]::Create($to)
        try { $gz.CopyTo($file) } finally { $file.Dispose(); $gz.Dispose() }
    } finally { $in.Dispose() }
}

function Invoke-Touch([string]$script, [string]$preset) {
    $name = "touch_$($script)_$preset"
    $dir = Join-Path $logs $name
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
    New-Item -ItemType Directory -Force $dir | Out-Null
    if (-not $presetTable.ContainsKey($preset)) { Write-Host "unknown preset '$preset' (known: $($presetTable.Keys -join ', '))"; return 1 }
    $file = Join-Path $PSScriptRoot "touch\$script.txt"
    if (-not (Test-Path $file)) { Write-Host "no script $file"; return 1 }
    $limit = $TimeoutSec
    foreach ($l in Get-Content $file) {
        if ($l -match '^#save\s+(\S+)') { Expand-Save $Matches[1] (Join-Path $dir 'saves\auto_latest.json') }
        if ($l -match '^#time\s+(\d+)') { $limit = [int]$Matches[1] }
    }
    $pr = $presetTable[$preset]
    $fit = Fit-Preset $pr.W $pr.H $pr.Flags
    $code = 2
    $until = (Get-Date).AddSeconds($limit)
    # a script may kill the player on purpose (die, crash, lesson kill): it leaves resume.txt and is started again in the same folder
    for ($n = 1; $n -le 80; $n++) {
        $playerArgs = @('-touchrun', "`"$dir`"", '-touchscript', "`"$file`"", '-logFile', "`"$dir\player$(if ($n -gt 1) { $n }).log`"",
            '-screen-width', "$($fit.W)", '-screen-height', "$($fit.H)", '-screen-fullscreen', '0') + $fit.Flags + $extraArgs
        if ($n -eq 1) { Write-Host "== $name  ($($fit.W) x $($fit.H))" }
        $p = Start-Player $playerArgs
        $null = $p.Handle
        $left = [int][Math]::Max(5, ($until - (Get-Date)).TotalSeconds)
        if (-not $p.WaitForExit($left * 1000)) {
            Write-Host "PLAYER TIMED OUT after $limit s; killing it"
            Stop-Process -Id $p.Id -Force
            Add-Content (Join-Path $dir 'touch.log') "0 FAIL timed out after $limit s"
            $code = 2; break
        }
        $code = $p.ExitCode
        if (-not (Test-Path (Join-Path $dir 'resume.txt'))) { break }
    }
    if (Test-Path "$dir\touch.log") {
        # every start of the player counts, not only the last one
        $bad = @(Select-String -Path "$dir\touch.log" -Pattern ' (FAIL|ERROR) ' | Where-Object { $_.Line -notmatch ' FAIL run: ' })
        Select-String -Path "$dir\touch.log" -Pattern ' (FAIL|ERROR|WARNING) ' | ForEach-Object { Write-Host "   $($_.Line)" }
        $last = Get-Content "$dir\touch.log" -Tail 1
        Write-Host "   $last$(if ($n -gt 1) { ", $n starts" })"
        if ($bad.Count -gt 0 -and $code -eq 0) { $code = 1 }
        if ($last -notmatch ' (PASS|FAIL) run: ') { Write-Host "   the player ended before the script did"; if ($code -eq 0) { $code = 3 } }
    } else { Write-Host "   no touch.log: the player did not start"; if ($code -eq 0) { $code = 3 } }
    return $code
}

if ($Touch.Count -gt 0) {
    # a test player keeps its settings in its own folder (LocalPrefs). Should a file still write to this computer's settings
    # (PlayerPrefs), they are put back afterwards
    $Touch = @($Touch | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
    if (-not $PSBoundParameters.ContainsKey('Presets')) { $Presets = @('phone') }
    $key = 'HKCU:\Software\DeviceForge\Solderline'
    $before = @{}
    if (-not $KeepPrefs -and (Test-Path $key)) { $k = Get-Item $key; $k.GetValueNames() | Where-Object { $_ -match '^df[._]' } | ForEach-Object { $before[$_] = @{ V = $k.GetValue($_); T = $k.GetValueKind($_) } } }
    $worst = 0
    try {
        foreach ($s in $Touch) {
            foreach ($preset in $Presets) {
                # a first launch has no settings yet
                if (-not $KeepPrefs -and (Test-Path $key)) { (Get-Item $key).GetValueNames() | Where-Object { $_ -match '^df[._]' } | ForEach-Object { Remove-ItemProperty $key -Name $_ } }
                $code = Invoke-Touch $s $preset
                if ($code -ne 0) { $worst = $code }
            }
        }
    } finally {
        if (-not $KeepPrefs -and (Test-Path $key)) {
            (Get-Item $key).GetValueNames() | Where-Object { $_ -match '^df[._]' } | ForEach-Object { Remove-ItemProperty $key -Name $_ }
            foreach ($n in $before.Keys) { New-ItemProperty $key -Name $n -Value $before[$n].V -PropertyType $before[$n].T -Force | Out-Null }
        }
    }
    exit $worst
}

if ($Profiles) {
    # all runs, even when one fails: every folder is needed to compare the size classes
    $worst = 0
    $summary = @()
    foreach ($name in $Presets) {
        if (-not $presetTable.ContainsKey($name)) { Write-Host "unknown preset '$name' (known: $($presetTable.Keys -join ', '))"; $worst = 1; continue }
        $pr = $presetTable[$name]
        $fit = Fit-Preset $pr.W $pr.H $pr.Flags
        if ($fit.K -lt 1) { Write-Host ("   ({0}: {1}x{2} does not fit the desktop; scaled by {3:0.###} to keep the same canvas in u)" -f $name, $pr.W, $pr.H, $fit.K) }
        $code = Invoke-Run "$($Out)_$name" $fit.W $fit.H ($fit.Flags + $extraArgs)
        $summary += "{0,-14} exit {1}" -f $name, $code
        if ($code -ne 0 -and $worst -eq 0) { $worst = $code }
    }
    Write-Host '== profiles'
    $summary | ForEach-Object { Write-Host "   $_" }
    exit $worst
}

$extra = @()
if ($Dpi -gt 0) { $extra += @('-dpi', "$Dpi") }
$code = Invoke-Run $Out $Width $Height ($extra + $extraArgs)
exit $code
