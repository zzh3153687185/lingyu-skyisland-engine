[CmdletBinding()]
param(
    [ValidateSet('Run', 'Capture', 'Restore', 'List')]
    [string]$Action = 'Run',
    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$Snapshot,
    [switch]$NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if ($repoRoot -match '[^\x00-\x7F]') {
    throw 'Use an ASCII-only clone or worktree path for MonoGame content building.'
}

$devRoot = Join-Path $repoRoot '.dev-preview'
$runDir = Join-Path $devRoot 'run'
$profileDir = Join-Path $runDir 'Profiles'
$snapshotRoot = Join-Path $devRoot 'snapshots'
$historyRoot = Join-Path $devRoot 'history'
$lockPath = Join-Path $devRoot 'game.pid'
$outputDir = Join-Path $repoRoot 'AuraEngine.DesktopGL/bin/Debug/net10.0'
$gameExe = Join-Path $outputDir 'AuraEngine.DesktopGL.exe'

function Assert-ChildPath([string]$Path, [string]$Parent) {
    $full = [IO.Path]::GetFullPath($Path)
    $parentFull = [IO.Path]::GetFullPath($Parent).TrimEnd('\') + '\'
    if (-not $full.StartsWith($parentFull, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to change a path outside $Parent : $full"
    }
    $cursor = $full
    while ($cursor.StartsWith($devRoot, [StringComparison]::OrdinalIgnoreCase)) {
        if ((Test-Path -LiteralPath $cursor) -and
            ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing to change a linked directory: $cursor"
        }
        if ($cursor -eq $devRoot) { break }
        $cursor = Split-Path -Parent $cursor
    }
}

function Assert-GameClosed {
    if (-not (Test-Path -LiteralPath $lockPath)) { return }
    $gamePid = (Get-Content -LiteralPath $lockPath -Raw).Trim()
    if ($gamePid -match '^\d+$' -and (Get-Process -Id ([int]$gamePid) -ErrorAction SilentlyContinue)) {
        throw 'The development game is still running. Close it before changing snapshots.'
    }
    Remove-Item -LiteralPath $lockPath
}

function Ensure-Profile {
    Assert-ChildPath $runDir $devRoot
    Assert-ChildPath $profileDir $runDir
    New-Item -ItemType Directory -Path $runDir, $snapshotRoot, $historyRoot -Force | Out-Null
    if (-not (Test-Path -LiteralPath $profileDir)) {
        New-Item -ItemType Directory -Path $profileDir | Out-Null
    }
}

function Sync-Tables {
    $tables = Join-Path $profileDir 'ConfigurationTables'
    Assert-ChildPath $tables $profileDir
    $bundled = Join-Path $outputDir 'Profiles/ConfigurationTables'
    if (-not (Test-Path -LiteralPath $bundled)) {
        throw 'Bundled configuration tables are missing. Build the project first.'
    }
    New-Item -ItemType Directory -Path $tables -Force | Out-Null
    foreach ($source in (Get-ChildItem -LiteralPath $bundled -File -Recurse)) {
        $relative = [IO.Path]::GetRelativePath($bundled, $source.FullName)
        $target = Join-Path $tables $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $source.FullName -Destination $target -Force
    }
}

function Restore-Snapshot([string]$Name) {
    Assert-GameClosed
    New-Item -ItemType Directory -Path $runDir, $historyRoot -Force | Out-Null
    $source = Join-Path $snapshotRoot $Name
    if (-not (Test-Path -LiteralPath $source -PathType Container)) {
        throw "Snapshot does not exist: $Name"
    }
    Assert-ChildPath $source $snapshotRoot
    Assert-ChildPath $profileDir $runDir
    $backup = Join-Path $historyRoot ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-before-' + $Name)
    $staged = Join-Path $runDir ('.restore-' + [guid]::NewGuid().ToString('N'))
    Assert-ChildPath $backup $historyRoot
    Assert-ChildPath $staged $runDir
    Copy-Item -LiteralPath $source -Destination $staged -Recurse
    $moved = $false
    try {
        if (Test-Path -LiteralPath $profileDir) {
            Move-Item -LiteralPath $profileDir -Destination $backup
            $moved = $true
        }
        Move-Item -LiteralPath $staged -Destination $profileDir
    }
    catch {
        if ($moved -and -not (Test-Path -LiteralPath $profileDir)) {
            Move-Item -LiteralPath $backup -Destination $profileDir
        }
        throw
    }
    Write-Host "Restored $Name. Previous development profile: $backup"
}

Assert-ChildPath $runDir $devRoot
Assert-ChildPath $snapshotRoot $devRoot
Assert-ChildPath $historyRoot $devRoot

switch ($Action) {
    'List' {
        if (Test-Path -LiteralPath $snapshotRoot) {
            Get-ChildItem -LiteralPath $snapshotRoot -Directory | Select-Object -ExpandProperty Name
        }
    }
    'Capture' {
        if (-not $Snapshot) { throw 'Capture requires -Snapshot name.' }
        Assert-GameClosed
        if (-not (Test-Path -LiteralPath $profileDir -PathType Container)) {
            throw 'Run the development game before capturing a profile.'
        }
        Assert-ChildPath $profileDir $runDir
        New-Item -ItemType Directory -Path $snapshotRoot -Force | Out-Null
        $target = Join-Path $snapshotRoot $Snapshot
        Assert-ChildPath $target $snapshotRoot
        if (Test-Path -LiteralPath $target) { throw "Snapshot already exists: $Snapshot" }
        Copy-Item -LiteralPath $profileDir -Destination $target -Recurse
        Write-Host "Captured development profile: $Snapshot"
    }
    'Restore' {
        if (-not $Snapshot) { throw 'Restore requires -Snapshot name.' }
        Restore-Snapshot $Snapshot
    }
    'Run' {
        Assert-GameClosed
        if (-not $NoBuild) {
            & (Join-Path $repoRoot 'scripts/verify-build.ps1') -Configuration Debug
            if ($LASTEXITCODE -ne 0) { throw 'Build failed; game was not started.' }
        }
        if (-not (Test-Path -LiteralPath $gameExe)) { throw 'Debug game executable is missing. Run without -NoBuild.' }
        Ensure-Profile
        if ($Snapshot) { Restore-Snapshot $Snapshot }
        Sync-Tables
        $contentLink = Join-Path $runDir 'Content'
        $builtContent = Join-Path $outputDir 'Content'
        if (-not (Test-Path -LiteralPath $builtContent)) { throw 'Built Content directory is missing.' }
        if (-not (Test-Path -LiteralPath $contentLink)) {
            New-Item -ItemType Junction -Path $contentLink -Target $builtContent | Out-Null
        }
        elseif ((Get-Item -LiteralPath $contentLink).Target -ne $builtContent) {
            throw 'Development Content link points to an unexpected target.'
        }
        $manifest = Get-Content -LiteralPath (Join-Path $repoRoot 'AuraEngine/.config/dotnet-tools.json') -Raw | ConvertFrom-Json
        $version = $manifest.tools.'dotnet-mgcb'.version
        $packageRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
        $compiler = Get-ChildItem -LiteralPath (Join-Path $packageRoot "dotnet-mgcb/$version/tools") -Filter mgfxc.dll -File -Recurse | Select-Object -First 1 -ExpandProperty FullName
        if (-not $compiler) { throw "Pinned mgfxc $version is missing. Run without -NoBuild." }
        $env:AURA_MGFXC_DLL = $compiler
        $logDir = Join-Path $devRoot 'logs'
        New-Item -ItemType Directory -Path $logDir -Force | Out-Null
        $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
        $stdout = Join-Path $logDir "$stamp.stdout.log"
        $stderr = Join-Path $logDir "$stamp.stderr.log"
        $process = Start-Process -FilePath $gameExe -WorkingDirectory $runDir -WindowStyle Normal -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        Set-Content -LiteralPath $lockPath -Value $process.Id
        Write-Host "Development game PID $($process.Id); profile: $profileDir; logs: $stdout, $stderr"
        try { $process.WaitForExit() }
        finally { Remove-Item -LiteralPath $lockPath -ErrorAction SilentlyContinue }
        if ($process.ExitCode -ne 0) { throw "Game exited with code $($process.ExitCode). See $stdout and $stderr." }
    }
}
