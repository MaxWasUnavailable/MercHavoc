# Decompiles the game's assemblies into .decomp/ (gitignored) for reference and update diffs.
# Usage: pwsh tools/decompile.ps1 [-GameDir <path>]   (defaults to MECHHAVOC_DIR from Directory.Build.user.props)
param(
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
if (-not $GameDir) {
    $userProps = Join-Path $root 'Directory.Build.user.props'
    if (-not (Test-Path $userProps)) { throw 'Pass -GameDir or create Directory.Build.user.props with MECHHAVOC_DIR.' }
    $GameDir = ([xml](Get-Content $userProps)).Project.PropertyGroup.MECHHAVOC_DIR | Where-Object { $_ } | Select-Object -First 1
    if (-not $GameDir) { throw 'MECHHAVOC_DIR is not set in Directory.Build.user.props.' }
}

$managed = Join-Path $GameDir 'MechHavoc_Data\Managed'
$out = Join-Path $root '.decomp'
$ilspy = Get-ChildItem "$env:USERPROFILE\.nuget\packages\ilspycmd.win-x64" -Recurse -Filter ilspycmd.exe | Select-Object -First 1
if (-not $ilspy) { throw 'ilspycmd not found in the NuGet cache.' }

if (Test-Path $out) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    Rename-Item $out ".decomp-$stamp"
    Write-Host "Previous decompile kept at .decomp-$stamp for diffing."
}

foreach ($asm in 'Assembly-CSharp', 'Assembly-CSharp-firstpass') {
    & $ilspy.FullName -p -o (Join-Path $out $asm) -r $managed (Join-Path $managed "$asm.dll")
}
Get-Content (Join-Path $GameDir 'MechHavoc_Data\boot.config') | Select-String 'build-guid' | Set-Content (Join-Path $out 'build-guid.txt')
