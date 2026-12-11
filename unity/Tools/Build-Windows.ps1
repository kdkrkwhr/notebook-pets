[CmdletBinding()]
param(
    [string]$UnityEditor = $env:UNITY_EDITOR,
    [string]$InnoSetup = $env:INNO_SETUP,
    [string]$Python = "python"
)
$ErrorActionPreference = "Stop"
$project = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$version = ((Get-Content (Join-Path $project "ProjectSettings/ProjectVersion.txt") -TotalCount 1) -split " ")[1]
if (!$UnityEditor) { $UnityEditor = "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" }
if (!$InnoSetup) {
    $InnoSetup = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (!(Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw "Set -UnityEditor to the path of Unity $version." }
if (!$InnoSetup -or !(Test-Path -LiteralPath $InnoSetup -PathType Leaf)) { throw "Install Inno Setup 6 or pass -InnoSetup." }
$artifacts = New-Item -ItemType Directory -Path (Join-Path $project "Artifacts") -Force
$venv = Join-Path $artifacts "service-venv"
$venvPython = Join-Path $venv "Scripts/python.exe"
if (!(Test-Path $venvPython)) {
    & $Python -m venv $venv
    if ($LASTEXITCODE) { throw "Could not create the build venv." }
}
& $venvPython -m pip install --disable-pip-version-check -r "$project/service/requirements-build.txt"
if ($LASTEXITCODE) { throw "Could not install the service build dependencies." }
$serviceSource = Join-Path $project "service/build.py"
$serviceDest = Join-Path $artifacts "Service"
$serviceLog = Join-Path $artifacts "service-build.log"
$packageArgs = @(('"' + $serviceSource + '"'), "--output", ('"' + $serviceDest + '"'))
$packager = Start-Process -FilePath $venvPython -ArgumentList $packageArgs -Wait -PassThru -WindowStyle Hidden -RedirectStandardError $serviceLog
if ($packager.ExitCode) { throw "Could not package the local buddy service. See $serviceLog" }
$log = Join-Path $artifacts "unity-build.log"
$arguments = @("-batchmode", "-nographics", "-quit", "-projectPath", ('"' + $project + '"'),
    "-buildTarget", "Win64", "-executeMethod", "NoteBuddy.Editor.WindowsPlayer.Build", "-logFile", ('"' + $log + '"'))
$editorProcess = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -PassThru -Wait -WindowStyle Hidden
if ($editorProcess.ExitCode -ne 0) { throw "Unity exited with $($editorProcess.ExitCode). See $log" }
foreach ($relative in @("NoteBuddy Atelier.exe", "UnityPlayer.dll", "NoteBuddy Atelier_Data/StreamingAssets/BuddyService.exe", "NoteBuddy Atelier_Data/globalgamemanagers")) {
    if (!(Test-Path -LiteralPath (Join-Path "$project/Builds/Windows" $relative) -PathType Leaf)) { throw "Build is missing $relative" }
}
& $venvPython -X utf8 "$PSScriptRoot/Verify-Bundle.py" --player "$project/Builds/Windows/NoteBuddy Atelier.exe"
if ($LASTEXITCODE) { throw "The Windows player failed its bundled service or notebook isolation check." }
# Retire only matching program files from pre-0.5 installations. Leave extra files in the old directory alone.
$dataRoot = (Resolve-Path "$project/Builds/Windows/NoteBuddy Atelier_Data").Path
$legacyFiles = foreach ($asset in Get-ChildItem -LiteralPath $dataRoot -Recurse -File) {
    $suffix = $asset.FullName.Substring($dataRoot.Length)
    'Type: files; Name: "{app}\NoteBuddy_Data' + $suffix + '"'
}
$legacyFiles | Set-Content -LiteralPath (Join-Path $artifacts "legacy-player-files.iss") -Encoding UTF8
& $InnoSetup "/Q" "$PSScriptRoot/Atelier.iss"
if ($LASTEXITCODE) { throw "Could not compile the installer." }
Get-Item -LiteralPath "$artifacts/NoteBuddy-Atelier-Setup.exe"
