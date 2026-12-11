[CmdletBinding()]
param(
    [string]$UnityEditor = $env:UNITY_EDITOR,
    [string]$InnoSetup = $env:INNO_SETUP,
    [string]$Python = $env:NOTEBUDDY_BUILD_PYTHON
)
# Kept for callers of the earlier build command.
& "$PSScriptRoot/../../tools/release-windows.ps1" @PSBoundParameters
