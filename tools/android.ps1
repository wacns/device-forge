# Builds the Android APK (unless -SkipBuild), installs it on the attached device or emulator, runs the scripted
# smoke session (screenshots of every screen, modal and set piece) and pulls the results into Logs\android.
#   .\tools\android.ps1                      setup + build + install + smoke
#   .\tools\android.ps1 -SkipBuild           reuse Build\Android\DeviceForge.apk
#   .\tools\android.ps1 -Only Bench          limit the shots to one screen (or 'extras')
#   .\tools\android.ps1 -Serial emulator-5554   pick a device when several are attached
# With no device attached it only builds and says so (exit 0; -RequireDevice makes that exit 3).
# Exit codes: 0 pass, 1 build failed or smoke failed, 2 timed out, 3 no device (with -RequireDevice), 4 install/launch failed.
param(
    [switch]$SkipBuild,
    [switch]$RequireDevice,
    [string]$Serial = '',
    [string]$Only = '',
    [string]$Out = 'android',
    [int]$TimeoutSec = 420
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$apk = Join-Path $root 'Build\Android\DeviceForge.apk'
$pkg = 'com.wacns.deviceforge'
$logs = Join-Path $root 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null

if (-not $SkipBuild) {
    if (Test-Path "$root\Client.Unity\Temp\UnityLockfile") {
        try { [IO.File]::Open("$root\Client.Unity\Temp\UnityLockfile", 'Open', 'ReadWrite', 'None').Close() }
        catch { Write-Host 'Unity already has this project open (Temp\UnityLockfile is locked); close it first.'; exit 1 }
    }
    $buildArgs = @('-batchmode', '-quit', '-projectPath', "`"$root\Client.Unity`"", '-buildTarget', 'Android',
        '-executeMethod', 'DeviceForge.EditorTools.ProjectBuild.SetupAndBuildAndroid', '-logFile', "`"$logs\build_android.log`"")
    # Gradle's JVMs open their NIO wake-up pipe as an AF_UNIX socket in %TEMP%. Where AF_UNIX connects are refused
    # (sandboxed shells; seen here as "Unable to establish loopback connection") pointing that folder at a path that
    # does not exist makes the JDK fall back to a TCP loopback pipe, which always works. Harmless elsewhere.
    # Unity drops JAVA_TOOL_OPTIONS from the Gradle environment, so the option goes in through the java launcher's own variables.
    $noUds = '-Djdk.net.unixdomain.tmpdir=C:\__no_unixdomain__'
    if (-not $env:JDK_JAVA_OPTIONS) { $env:JDK_JAVA_OPTIONS = $noUds }
    if (-not $env:_JAVA_OPTIONS) { $env:_JAVA_OPTIONS = $noUds }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $b = Start-Process -FilePath $unity -ArgumentList $buildArgs -Wait -PassThru
    if ($b.ExitCode -ne 0 -or -not (Test-Path $apk)) {
        Write-Host "ANDROID BUILD FAILED ($($b.ExitCode)) after $([int]$sw.Elapsed.TotalSeconds) s"
        Select-String -Path "$logs\build_android.log" -Pattern 'error CS|Exception|\[DeviceForge\]|Shader error|FAILURE|What went wrong|BuildFailedException|Error building' |
            Select-Object -First 25 | ForEach-Object { Write-Host "   $($_.Line)" }
        exit 1
    }
    Write-Host ("build ok in {0} s: {1} ({2:N1} MB)" -f [int]$sw.Elapsed.TotalSeconds, $apk, ((Get-Item $apk).Length / 1MB))
}
if (-not (Test-Path $apk)) { Write-Host "no APK at $apk (run without -SkipBuild)"; exit 1 }

# adb: PATH, then the user SDK, then the SDK bundled with Unity
$adb = (Get-Command adb -ErrorAction SilentlyContinue).Source
foreach ($c in @("$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe",
                 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe')) {
    if (-not $adb -and (Test-Path $c)) { $adb = $c }
}
if (-not $adb) { Write-Host 'adb not found'; exit 1 }

# start the adb server detached: if it were started by the first adb call it would inherit (and hold open) our stdout
# (WaitForExit, not -Wait: -Wait would also wait for the daemon it leaves running)
$srv = Start-Process -FilePath $adb -ArgumentList 'start-server' -WindowStyle Hidden -PassThru
[void]$srv.WaitForExit(30000)
$devices = @(& $adb devices | Select-Object -Skip 1 | Where-Object { $_ -match '^(\S+)\s+device$' } | ForEach-Object { ($_ -split '\s+')[0] })
if ($Serial) { $devices = @($devices | Where-Object { $_ -eq $Serial }) }
if ($devices.Count -eq 0) {
    Write-Host 'NO DEVICE: no Android device or emulator is attached (adb devices is empty); built only, smoke not run.'
    if ($RequireDevice) { exit 3 } else { exit 0 }
}
$dev = $devices[0]
Write-Host "device: $dev ($((& $adb -s $dev shell getprop ro.product.model).Trim()), Android $((& $adb -s $dev shell getprop ro.build.version.release).Trim()))"
function Adb { & $adb -s $dev @args }

Adb install -r -g "$apk" | Out-Host
if ($LASTEXITCODE -ne 0) { Write-Host 'INSTALL FAILED'; exit 4 }

$activity = (Adb shell cmd package resolve-activity --brief $pkg | Select-Object -Last 1).Trim()
if ($activity -notmatch '/') { Write-Host "could not resolve the launcher activity of $pkg ($activity)"; exit 4 }

# a cold start, so the activity reads this launch's intent extras
Adb shell am force-stop $pkg | Out-Null
Adb logcat -c | Out-Null
$remote = "/sdcard/Android/data/$pkg/files/smoke"
Adb shell rm -rf $remote | Out-Null
$launch = @('shell', 'am', 'start', '-W', '-n', $activity, '-e', 'smoke', '1')
if ($Only) { $launch += @('-e', 'only', $Only) }
Adb @launch | Out-Host
if ($LASTEXITCODE -ne 0) { Write-Host 'LAUNCH FAILED'; exit 4 }

$dir = Join-Path $logs $Out
if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
New-Item -ItemType Directory -Force $dir | Out-Null

$deadline = (Get-Date).AddSeconds($TimeoutSec)
$done = $false
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 5
    $ls = Adb shell ls "$remote/smoke_result.json" 2>$null
    if ($ls -match 'smoke_result.json') { $done = $true; break }
    $alive = Adb shell pidof $pkg
    if (-not $alive) { Write-Host 'the app is no longer running and wrote no result (crashed?)'; break }
}
Start-Sleep -Seconds 2
Adb logcat -d -s Unity:V AndroidRuntime:E DEBUG:V > "$dir\logcat.txt"
Adb pull "$remote/." "$dir" | Out-Null
Get-ChildItem $dir -Filter *.png | ForEach-Object { Write-Host "   $($_.FullName)" }
if (-not $done) {
    Write-Host "SMOKE TIMED OUT or CRASHED after $TimeoutSec s; see $dir\logcat.txt"
    Select-String -Path "$dir\logcat.txt" -Pattern 'Exception|FATAL|signal 11|SIGSEGV' | Select-Object -First 10 | ForEach-Object { Write-Host "   LOG: $($_.Line)" }
    Adb shell am force-stop $pkg | Out-Null
    exit 2
}
$result = Get-Content "$dir\smoke_result.json" -Raw
Write-Host $result
Select-String -Path "$dir\logcat.txt" -Pattern 'Exception|Error' | Select-Object -First 10 | ForEach-Object { Write-Host "   LOG: $($_.Line)" }
if ($result -match '"passed":\s*true') { Write-Host 'SMOKE PASSED'; exit 0 }
Write-Host 'SMOKE FAILED'; exit 1
