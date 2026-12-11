[CmdletBinding()]
param([string]$Python = $env:NOTEBUDDY_BUILD_PYTHON)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Python)) { $Python = 'python' }
if (Test-Path -LiteralPath $Python -PathType Leaf) {
    $Python = (Resolve-Path -LiteralPath $Python).ProviderPath
}

$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../unity')).ProviderPath
$artifacts = Join-Path $project 'Artifacts'
$venv = Join-Path $artifacts 'service-venv'
$venvPython = Join-Path $venv 'Scripts/python.exe'
$stage = Join-Path $artifacts '.service-stage'
$previous = Join-Path $artifacts '.service-previous'
$bundle = Join-Path $artifacts 'Service'

function Assert-BuildDirectory([string]$Path, [string]$Parent) {
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Path)) -ne $Parent) {
        throw "Unexpected build directory: $Path"
    }
    if (Test-Path -LiteralPath $Path) {
        $item = Get-Item -LiteralPath $Path -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Expected a regular build directory: $Path"
        }
    }
}

function Remove-BuildDirectory([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return }
    Assert-BuildDirectory $Path $artifacts
    if (Get-ChildItem -LiteralPath $Path -Recurse -Force -Attributes ReparsePoint | Select-Object -First 1) {
        throw "Cannot clean a build directory containing linked files or directories: $Path"
    }
    Remove-Item -LiteralPath $Path -Recurse -Force
}

Assert-BuildDirectory $artifacts $project
[void][IO.Directory]::CreateDirectory($artifacts)
$lockPath = Join-Path $artifacts '.service-build.lock'
$buildLock = [IO.File]::Open($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    foreach ($path in @($venv, $stage, $previous, $bundle)) { Assert-BuildDirectory $path $artifacts }
    # If an earlier process stopped between the two renames, restore the last complete bundle.
    if ((Test-Path -LiteralPath $previous) -and !(Test-Path -LiteralPath $bundle)) {
        [IO.Directory]::Move($previous, $bundle)
    }
    Remove-BuildDirectory $stage
    Remove-BuildDirectory $previous

    # Keep the cache only when it uses the selected Python installation and version.
    $identity = 'import hashlib,os,sys; print(hashlib.sha256(os.fsencode(os.path.normcase(sys._base_executable)) + sys.version.encode()).hexdigest())'
    $selected = & $Python -c $identity
    if ($LASTEXITCODE -ne 0 -or !$selected) { throw "Could not run the selected Python: $Python" }
    $cached = $null
    if (Test-Path -LiteralPath $venvPython -PathType Leaf) {
        $cached = & $venvPython -c $identity
        if ($LASTEXITCODE -ne 0) { $cached = $null }
    }
    if ($cached -ne $selected) {
        Remove-BuildDirectory $venv
        & $Python -m venv $venv
        if ($LASTEXITCODE -ne 0) { throw 'Could not create the service build environment.' }
    }
    & $venvPython -m pip install --disable-pip-version-check -r (Join-Path $project 'service/requirements-build.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Could not install service build dependencies.' }

    & $venvPython -X utf8 (Join-Path $project 'service/build.py') --output $stage
    if ($LASTEXITCODE -ne 0) { throw 'Could not package BuddyService.' }
    & $venvPython -X utf8 (Join-Path $project 'Tools/Verify-Bundle.py') --service (Join-Path $stage 'BuddyService.exe')
    if ($LASTEXITCODE -ne 0) { throw 'The staged BuddyService failed its offline verification.' }

    # Swap whole directories so that removed runtime files cannot enter the next player.
    if (Test-Path -LiteralPath $bundle) { [IO.Directory]::Move($bundle, $previous) }
    try {
        [IO.Directory]::Move($stage, $bundle)
    } catch {
        if ((Test-Path -LiteralPath $previous) -and !(Test-Path -LiteralPath $bundle)) {
            [IO.Directory]::Move($previous, $bundle)
        }
        throw
    }
    Remove-BuildDirectory $previous
    Write-Output "Verified service bundle: $bundle"
} finally {
    $buildLock.Dispose()
}
