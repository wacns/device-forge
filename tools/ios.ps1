# Makes an iPhone build (.ipa) from this Windows PC, with a GitHub Mac doing the compiling. See docs/IOS.md.
#   .\tools\ios.ps1 -Wait                Unity export + zip, upload, start the Mac build, wait, download the .ipa
#   .\tools\ios.ps1                      the same, but stop once the Mac build has started
#   .\tools\ios.ps1 -SkipExport -Wait    reuse Build\iOS\DeviceForgeXcode.zip (retry the upload and the Mac build)
#   .\tools\ios.ps1 -NoSetup             export from the committed scene (no DeviceForge > Setup Project first)
#   .\tools\ios.ps1 -RunId 123456789     only download the .ipa of an earlier Mac build
#   .\tools\ios.ps1 -FromRelease v0.0.1  only download the .ipa of a published release ('latest' for the newest)
# The .ipa lands in Build\iOS\. It is ad-hoc signed: your sideloading tool re-signs it with your Apple ID.
# Exit codes: 0 ok, 1 failed, 2 timed out.
param(
    [switch]$SkipExport,
    [switch]$NoSetup,
    [switch]$Wait,
    [switch]$NoCcache,
    [string]$RunId = '',
    [string]$FromRelease = '',
    [string]$Repo = 'wacns/device-forge',
    [string]$Tag = 'ios-export',
    [int]$TimeoutSec = 3600,
    [int]$MacTimeoutMin = 75
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$logs = Join-Path $root 'Logs'
$iosDir = Join-Path $root 'Build\iOS'
$zip = Join-Path $iosDir 'DeviceForgeXcode.zip'
$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
$artifact = 'DeviceForge-unsigned-ipa'
New-Item -ItemType Directory -Force $logs, $iosDir | Out-Null

# Runs gh and stops the script if it fails (PowerShell does not stop on a failing native command by itself).
function Invoke-Gh {
    & gh @args
    if ($LASTEXITCODE -ne 0) { throw "gh $($args[0]) $($args[1]) failed (exit $LASTEXITCODE)" }
}
# Runs gh and returns its output, or $null when it fails, without stopping the script.
function Test-Gh {
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $out = & gh @args 2>$null } finally { $ErrorActionPreference = $saved }
    if ($LASTEXITCODE -ne 0) { return $null }
    return $out
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Write-Host 'gh (GitHub CLI) is not installed: winget install GitHub.cli, then gh auth login'; exit 1 }
if ($null -eq (Test-Gh auth status)) { Write-Host 'gh is not signed in: run gh auth login'; exit 1 }

function Save-Ipa([string]$From) {
    $target = Join-Path $iosDir "DeviceForge-$version-unsigned.ipa"
    Copy-Item $From $target -Force
    Write-Host ("ipa: {0} ({1:N1} MB)" -f $target, ((Get-Item $target).Length / 1MB))
    Write-Host 'Install it with your sideloading tool (docs/IOS.md).'
}

function Get-RunIpa([string]$Id) {
    $download = Join-Path $iosDir 'ipa'
    if (Test-Path $download) { Remove-Item -Recurse -Force $download }
    Invoke-Gh run download $Id --repo $Repo --name $artifact --dir $download
    $ipa = Get-ChildItem $download -Filter *.ipa | Select-Object -First 1
    if (-not $ipa) { Write-Host "run $Id has no .ipa in its $artifact artifact"; exit 1 }
    Save-Ipa $ipa.FullName
}

# ---- download-only modes
if ($FromRelease) {
    $releaseTag = $FromRelease
    if ($releaseTag -eq 'latest') {
        # Releases are pre-releases, which gh's own "latest" skips: take the newest published v* release.
        $list = Invoke-Gh release list --repo $Repo --limit 30 --json 'tagName,isDraft,publishedAt' | ConvertFrom-Json
        $releaseTag = ($list | Where-Object { -not $_.isDraft -and $_.tagName -like 'v*' } | Sort-Object publishedAt -Descending | Select-Object -First 1).tagName
        if (-not $releaseTag) { Write-Host "no published release on $Repo yet"; exit 1 }
    }
    Invoke-Gh release download $releaseTag --repo $Repo --pattern '*-ios-unsigned.ipa' --dir $iosDir --clobber
    Get-ChildItem $iosDir -Filter '*-ios-unsigned.ipa' | Where-Object { $_.Name -like "*$($releaseTag.TrimStart('v'))*" } | ForEach-Object {
        Write-Host ("ipa: {0} ({1:N1} MB)" -f $_.FullName, ($_.Length / 1MB))
    }
    exit 0
}
if ($RunId) { Get-RunIpa $RunId; exit 0 }

# ---- 1. Unity export (batch mode) and zip
if (-not $SkipExport) {
    if (Test-Path "$root\Client.Unity\Temp\UnityLockfile") {
        try { [IO.File]::Open("$root\Client.Unity\Temp\UnityLockfile", 'Open', 'ReadWrite', 'None').Close() }
        catch { Write-Host 'Unity already has this project open (Temp\UnityLockfile is locked); close it first.'; exit 1 }
    }
    $method = if ($NoSetup) { 'DeviceForge.EditorTools.IosExport.ExportXcodeNoSetup' } else { 'DeviceForge.EditorTools.IosExport.ExportXcode' }
    $log = Join-Path $logs 'ios_export.log'
    $exportArgs = @('-batchmode', '-quit', '-projectPath', "`"$root\Client.Unity`"", '-buildTarget', 'iOS',
        '-executeMethod', $method, '-logFile', "`"$log`"")
    $started = Get-Date
    $sw = [Diagnostics.Stopwatch]::StartNew()
    Write-Host "unity: $method (log: $log)"
    $p = Start-Process -FilePath $unity -ArgumentList $exportArgs -PassThru
    $null = $p.Handle   # keeps ExitCode readable after the process ends
    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        Write-Host "EXPORT TIMED OUT after $TimeoutSec s; killing Unity"
        Stop-Process -Id $p.Id -Force
        exit 2
    }
    $fresh = (Test-Path $zip) -and ((Get-Item $zip).LastWriteTime -ge $started)
    if ($p.ExitCode -ne 0 -or -not $fresh) {
        Write-Host "iOS EXPORT FAILED (exit $($p.ExitCode)$(if (-not $fresh) { ', no new zip' })) after $([int]$sw.Elapsed.TotalSeconds) s"
        Select-String -Path $log -Pattern 'error CS|Exception|\[DeviceForge\]|Shader error|Error building|BuildFailedException' |
            Select-Object -First 25 | ForEach-Object { Write-Host "   $($_.Line)" }
        exit 1
    }
    Select-String -Path $log -Pattern '\[DeviceForge\]' | Select-Object -Last 3 | ForEach-Object { Write-Host "   $($_.Line.Trim())" }
    Write-Host ("export ok in {0} s" -f [int]$sw.Elapsed.TotalSeconds)
}
if (-not (Test-Path $zip)) { Write-Host "no $zip (run without -SkipExport)"; exit 1 }

# ---- 2. Upload the zip to the ios-export release (made on first use; its asset is replaced every time)
if ($null -eq (Test-Gh release view $Tag --repo $Repo --json tagName)) {
    Write-Host "creating the $Tag release on $Repo"
    Invoke-Gh release create $Tag --repo $Repo --prerelease --title 'iOS export (build input)' `
        --notes 'Holds the Xcode project exported by Unity on Windows, for the iOS unsigned IPA workflow. Not a game release.'
}
Write-Host ("uploading {0} ({1:N0} MB) to the {2} release" -f (Split-Path $zip -Leaf), ((Get-Item $zip).Length / 1MB), $Tag)
Invoke-Gh release upload $Tag $zip --repo $Repo --clobber

# ---- 3. Start the Mac build and find its run by the request id in its title
$request = 'ios-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + ([guid]::NewGuid().ToString('N').Substring(0, 6))
$ccache = if ($NoCcache) { 'false' } else { 'true' }
Invoke-Gh workflow run ios-unsigned.yml --repo $Repo -f "export_tag=$Tag" -f "ccache=$ccache" -f "request_id=$request"
$id = $null
for ($i = 0; $i -lt 40 -and -not $id; $i++) {
    Start-Sleep -Seconds 6
    $runs = Test-Gh run list --repo $Repo --workflow ios-unsigned.yml --limit 20 --json 'databaseId,displayTitle'
    if ($runs) { $id = ($runs | ConvertFrom-Json | Where-Object { $_.displayTitle -like "*$request*" } | Select-Object -First 1).databaseId }
}
if (-not $id) { Write-Host "the Mac build was requested ($request) but its run was not found; see https://github.com/$Repo/actions"; exit 1 }
Write-Host "Mac build: https://github.com/$Repo/actions/runs/$id"
if (-not $Wait) {
    Write-Host "Not waiting. When it has finished: .\tools\ios.ps1 -RunId $id"
    exit 0
}

# ---- 4. Wait for it, then download the .ipa
$deadline = (Get-Date).AddMinutes($MacTimeoutMin)
while ($true) {
    $state = Invoke-Gh run view $id --repo $Repo --json 'status,conclusion' | ConvertFrom-Json
    if ($state.status -eq 'completed') { break }
    if ((Get-Date) -gt $deadline) { Write-Host "the Mac build did not finish within $MacTimeoutMin minutes (it keeps running: .\tools\ios.ps1 -RunId $id later)"; exit 2 }
    Start-Sleep -Seconds 30
}
if ($state.conclusion -ne 'success') { Write-Host "MAC BUILD $($state.conclusion.ToUpper()): https://github.com/$Repo/actions/runs/$id"; exit 1 }
$jobs = Test-Gh run view $id --repo $Repo --json jobs
$fallback = if ($jobs) { @(($jobs | ConvertFrom-Json).jobs | ForEach-Object { $_.steps } | Where-Object { $_.name -eq 'Upload the failed ccache build log' -and $_.conclusion -eq 'success' }) } else { @() }
if ($fallback.Count -gt 0) { Write-Host 'WARNING: the cached build failed and the Mac built again without ccache (see the xcodebuild-ccache-log artifact)' }
Get-RunIpa $id
exit 0
