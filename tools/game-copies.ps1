# Makes the copies of the game install that tools/game.ps1 runs tests in: .game/1 to .game/<Count> of the main checkout,
# without plugins, logs and the debug channel's files, and muted (DevTools' [Session] Muted). Run it again after a game
# update, with no copy's game running.
#
#   pwsh tools/game-copies.ps1 [-Count 3]
param([int]$Count = 3)

$ErrorActionPreference = 'Stop'
$root = Split-Path (git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir)
$source = ([xml](Get-Content (Join-Path $root 'Directory.Build.user.props'))).Project.PropertyGroup.MECHHAVOC_DIR | Where-Object { $_ } | Select-Object -First 1
if (-not $source) { throw 'MECHHAVOC_DIR is not set in Directory.Build.user.props.' }

foreach ($n in 1..$Count) {
    $copy = Join-Path $root ".game\$n"
    robocopy $source $copy /E /MT:16 /R:2 /W:1 /NFL /NDL /NJH /NJS /XD "$source\BepInEx\plugins" "$source\BepInEx\-plugins" "$source\BepInEx\cache" "$source\BepInEx\config\MercHavoc" /XF 'LogOutput.log*' | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying to $copy failed (robocopy $LASTEXITCODE)." }
    New-Item -ItemType Directory -Force (Join-Path $copy 'BepInEx\plugins') | Out-Null

    $config = Join-Path $copy 'BepInEx\config\MaxWasUnavailable.MercHavoc.DevTools.cfg'
    $settings = if (Test-Path $config) { @(Get-Content $config | Where-Object { $_ -notmatch '^Muted = ' }) } else { @('[Session]') }
    Set-Content $config ($settings | ForEach-Object { $_; if ($_ -eq '[Session]') { 'Muted = true' } })
    $copy
}
exit 0
