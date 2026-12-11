[CmdletBinding()]
param(
    [switch]$Publish,
    [string]$UnityEditor = $env:UNITY_EDITOR,
    [string]$InnoSetup = $env:INNO_SETUP,
    [string]$Python = $env:NOTEBUDDY_BUILD_PYTHON
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $root "unity"
$repository = "kdkrkwhr/notebook-pets"
$version = (Get-Content -LiteralPath (Join-Path $root "VERSION") -Raw).Trim()
if ($version -notmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or
    ($version.Split('.') | Where-Object { [int]$_ -gt 65535 })) {
    throw "VERSION must contain three integers from 0 to 65535 (major.minor.patch)."
}
$tag = "v$version"
$editorLine = Get-Content -LiteralPath "$project/ProjectSettings/ProjectVersion.txt" -First 1
if ($editorLine -notmatch '^m_EditorVersion:\s*([^\s]+)$') { throw "Cannot read the pinned Unity version." }
$pinned = $Matches[1]
if (!$UnityEditor) {
    $hubRoot = Join-Path $env:ProgramFiles "Unity/Hub/Editor"
    $candidates = @("$hubRoot/$pinned/Editor/Unity.exe", "$root/.local/editor-install/Editor/Unity.exe")
    $hubPrefs = Join-Path $env:APPDATA "UnityHub/secondaryInstallPath.json"
    if (Test-Path -LiteralPath $hubPrefs -PathType Leaf) {
        $hubPath = Get-Content -LiteralPath $hubPrefs -Raw | ConvertFrom-Json
        if ($hubPath -is [string] -and $hubPath) { $candidates += "$hubPath/$pinned/Editor/Unity.exe" }
    }
    $onPath = Get-Command Unity.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($onPath) { $candidates += $onPath.Source }
    $UnityEditor = $candidates | Where-Object {
        (Test-Path -LiteralPath $_ -PathType Leaf) -and
        ((Get-Item -LiteralPath $_).VersionInfo.ProductVersion -split '[_ ]')[0] -eq $pinned
    } | Select-Object -First 1
}
if (!$UnityEditor -or !(Test-Path -LiteralPath $UnityEditor -PathType Leaf) -or
    ((Get-Item -LiteralPath $UnityEditor).VersionInfo.ProductVersion -split '[_ ]')[0] -ne $pinned) {
    throw "Install Unity $pinned with Windows Build Support (Mono), or pass -UnityEditor with its Unity.exe."
}
if (!$InnoSetup) {
    $candidates = foreach ($series in 6, 7) {
        foreach ($folder in "$env:LOCALAPPDATA/Programs", "${env:ProgramFiles(x86)}", $env:ProgramFiles) {
            if ($folder) { Join-Path $folder "Inno Setup $series/ISCC.exe" }
        }
    }
    $onPath = Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($onPath) { $candidates += $onPath.Source }
    $InnoSetup = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (!$InnoSetup -or !(Test-Path -LiteralPath $InnoSetup -PathType Leaf)) {
    throw "Install Inno Setup: winget install JRSoftware.InnoSetup"
}
$artifacts = [IO.Directory]::CreateDirectory("$project/Artifacts").FullName
$dist = [IO.Directory]::CreateDirectory("$root/dist").FullName
$lock = [IO.File]::Open("$artifacts/release-windows.lock", 'OpenOrCreate', 'ReadWrite', 'None')
$originalPython = $env:NOTEBUDDY_BUILD_PYTHON
$staging = $null
Push-Location -LiteralPath $root
try {
    if ($Publish) {
        if (!(Get-Command gh -CommandType Application -ErrorAction SilentlyContinue)) {
            throw "Install GitHub CLI: winget install GitHub.cli"
        }
        & gh auth status --hostname github.com
        if ($LASTEXITCODE) { throw "Sign in with gh auth login first." }
        $dirty = & git status --porcelain
        if ($LASTEXITCODE -or $dirty) { throw "Commit the source before publishing a tagged build." }
        $revision = & git rev-parse HEAD
        if ($LASTEXITCODE) { throw "Cannot identify the release commit." }
        $remote = & gh api "repos/$repository/commits/$revision" --jq .sha
        if ($LASTEXITCODE -or $remote -ne $revision) { throw "Push the release commit to $repository first." }
        $refs = & git ls-remote "https://github.com/$repository.git" "refs/tags/$tag" "refs/tags/$tag^{}"
        if ($LASTEXITCODE) { throw "Could not check the remote release tag." }
        if ($refs) {
            $tagCommit = & gh api "repos/$repository/commits/$tag" --jq .sha
            if ($LASTEXITCODE -or $tagCommit -ne $revision) { throw "$tag already identifies a different revision." }
            $releases = & gh api --paginate "repos/$repository/releases?per_page=100" --jq '.[].tag_name'
            if ($LASTEXITCODE) { throw "Could not check the releases associated with the tag." }
            if ($releases -contains $tag) { throw "Release $tag already exists. Use a new VERSION for another release." }
        }
    }
    if ($Python) { $env:NOTEBUDDY_BUILD_PYTHON = $Python }
    $log = Join-Path $artifacts "unity-build.log"
    $arguments = @('-batchmode', '-nographics', '-quit', '-projectPath', ('"' + $project + '"'),
                   '-buildTarget', 'Win64', '-executeMethod', 'BuildPipelineWin64.Build', '-logFile', ('"' + $log + '"'))
    Write-Host "Building NoteBuddy Atelier $version with Unity $pinned..."
    $editor = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
    if ($editor.ExitCode) { throw "Unity exited with $($editor.ExitCode). See $log" }
    $player = "$project/Builds/Win64/NoteBuddy Atelier.exe"
    & "$artifacts/service-venv/Scripts/python.exe" -X utf8 "$project/Tools/Verify-Bundle.py" --player $player
    if ($LASTEXITCODE) { throw "The bundled Windows player or its service failed verification." }

    $staging = [IO.Directory]::CreateDirectory((Join-Path $dist ([Guid]::NewGuid().ToString('N')))).FullName
    $file = 'NoteBuddy-Atelier-Setup.exe'
    & $InnoSetup '/Q' "/DAppVersion=$version" "/O$staging" "$PSScriptRoot/installer/notebuddy-atelier.iss"
    if ($LASTEXITCODE) { throw "ISCC could not build the installer." }
    $sha = (Get-FileHash -LiteralPath "$staging/$file" -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$staging/$file.sha256", "$sha  $file" + [char]10, [Text.Encoding]::ASCII)
    $installer = Join-Path $dist $file
    $previous = Join-Path $staging 'previous.exe'
    if ([IO.File]::Exists($installer)) {
        [IO.File]::Replace("$staging/$file", $installer, $previous)
    } else {
        [IO.File]::Move("$staging/$file", $installer)
    }
    try {
        if ([IO.File]::Exists("$installer.sha256")) {
            [IO.File]::Replace("$staging/$file.sha256", "$installer.sha256", "$staging/previous.sha256")
        } else {
            [IO.File]::Move("$staging/$file.sha256", "$installer.sha256")
        }
    } catch {
        if ([IO.File]::Exists($previous)) {
            [IO.File]::Replace($previous, $installer, "$staging/$file")
        } else {
            [IO.File]::Move($installer, "$staging/$file")
        }
        throw
    }
    [IO.File]::Delete($previous)
    [IO.File]::Delete("$staging/previous.sha256")
    Write-Host "Installer: $dist/$file"
    Write-Host "SHA-256:   $sha"
    if ($Publish) {
        $releasedTree = & git status --porcelain
        if ($LASTEXITCODE -or $releasedTree -or (& git rev-parse HEAD) -ne $revision) {
            throw "The source changed during the build. Check the working tree before publishing."
        }
        & gh release create $tag "$dist/$file" "$dist/$file.sha256" --repo $repository --target $revision --latest --title "NoteBuddy Atelier $version" --notes "Windows x64 installer for NoteBuddy Atelier $version. Verify the installer with the accompanying SHA-256 file."
        if ($LASTEXITCODE) { throw "GitHub could not publish $tag. Inspect its release or draft before retrying." }
    }
}
finally {
    if ($staging -and (Test-Path -LiteralPath $staging)) {
        foreach ($name in 'NoteBuddy-Atelier-Setup.exe','NoteBuddy-Atelier-Setup.exe.sha256') {
            $temporary = Join-Path $staging $name
            if (Test-Path -LiteralPath $temporary -PathType Leaf) { Remove-Item -LiteralPath $temporary }
        }
        if (!(Get-ChildItem -LiteralPath $staging -Force)) { [IO.Directory]::Delete($staging) }
    }
    $env:NOTEBUDDY_BUILD_PYTHON = $originalPython
    Pop-Location
    $lock.Dispose()
}
