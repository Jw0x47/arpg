param(
    [Parameter(Mandatory = $true)]
    [string]$ZipUrl,

    [Parameter(Mandatory = $true)]
    [string]$ExpectedSha256,

    [string]$Commit = "",

    [string]$InstallDir = "C:\Users\jorb\Games\Ashenfall",

    [string]$LaunchArgs = "-screen-fullscreen 0 -screen-width 1600 -screen-height 900",

    [switch]$Launch
)

$ErrorActionPreference = "Stop"

Write-Host "Stopping any running Ashenfall process..."
$procs = Get-Process -Name "Ashenfall" -ErrorAction SilentlyContinue
if ($procs) {
    $procs | Stop-Process -Force -ErrorAction SilentlyContinue
    $procs | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
}

$tempZip = Join-Path $env:TEMP "Ashenfall-Win64.zip"
Write-Host "Downloading $ZipUrl -> $tempZip"
Invoke-WebRequest -Uri $ZipUrl -OutFile $tempZip -UseBasicParsing

$actualHash = (Get-FileHash -Path $tempZip -Algorithm SHA256).Hash.ToLowerInvariant()
$expectedHash = $ExpectedSha256.Trim().ToLowerInvariant()
if ($actualHash -ne $expectedHash) {
    Remove-Item -Path $tempZip -Force -ErrorAction SilentlyContinue
    throw "SHA-256 mismatch: expected $expectedHash, got $actualHash"
}
Write-Host "SHA-256 verified: $actualHash"

if (-not (Test-Path -Path $InstallDir)) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

Write-Host "Extracting in-place to $InstallDir..."
Expand-Archive -Path $tempZip -DestinationPath $InstallDir -Force
Remove-Item -Path $tempZip -Force -ErrorAction SilentlyContinue

$exePath = Join-Path $InstallDir "Ashenfall.exe"
$unityDll = Join-Path $InstallDir "UnityPlayer.dll"
$gameDll = Join-Path $InstallDir "Ashenfall_Data\Managed\Ashenfall.Game.dll"
foreach ($required in @($exePath, $unityDll, $gameDll)) {
    if (-not (Test-Path -Path $required)) {
        throw "Missing expected file after extract: $required"
    }
}

$versionInfo = [ordered]@{
    commit = $Commit
    sha256 = $actualHash
    installedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    installDir = $InstallDir
}
$versionPath = Join-Path $InstallDir "version.json"
$versionInfo | ConvertTo-Json -Depth 4 | Set-Content -Path $versionPath -Encoding UTF8

$shell = New-Object -ComObject WScript.Shell
$shortcutPaths = @(
    (Join-Path ([Environment]::GetFolderPath("Desktop")) "Ashenfall.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "Ashenfall.lnk")
)
foreach ($lnkPath in $shortcutPaths) {
    $shortcut = $shell.CreateShortcut($lnkPath)
    $shortcut.TargetPath = $exePath
    $shortcut.Arguments = $LaunchArgs
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.IconLocation = "$exePath,0"
    $shortcut.Save()
    Write-Host "Shortcut updated: $lnkPath"
}

$taskbarLnk = Join-Path $env:APPDATA "Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Ashenfall.lnk"
if (Test-Path -Path $taskbarLnk) {
    $shortcut = $shell.CreateShortcut($taskbarLnk)
    $shortcut.TargetPath = $exePath
    $shortcut.Arguments = $LaunchArgs
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.IconLocation = "$exePath,0"
    $shortcut.Save()
    Write-Host "Pinned taskbar shortcut synced: $taskbarLnk"
}

Write-Host "Installed files:"
Get-Item $exePath, $unityDll, $gameDll | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize

if ($Launch) {
    Write-Host "Launching $exePath interactively..."
    (New-Object -ComObject Shell.Application).ShellExecute($exePath, $LaunchArgs, $InstallDir, "open", 1)
    Start-Sleep -Seconds 2
} else {
    Write-Host "Install complete. Pass -Launch to start $exePath interactively."
}
