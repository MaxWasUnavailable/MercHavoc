# Profiles MercHavoc before a release: plays a fixed set of contracts in a copy of the game (tools/game.ps1) and measures
# each at rest and in a fight with the DevTools 'profile' command, which times the frame callbacks of the mod and the game
# and the mod's Harmony patch methods. Writes artifacts/profile/<commit>.json and .md with the frame times, the mod's
# share and the pass mark; exits with 1 if a window misses the bounds or the run could not be completed.
# Each contract is played by an outfit of its own with a full squad of four, deleted afterwards. tools/release.ps1 refuses without a passing report
# of the commit.
#
#   pwsh tools/profile.ps1 [-Owner profile] [-TimeoutMinutes 30] [-Seconds 8]
param(
    [string]$Owner = 'profile',
    [int]$TimeoutMinutes = 30,
    [int]$Seconds = 8
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$game = Join-Path $PSScriptRoot 'game.ps1'
$commit = git -C $root rev-parse HEAD
$dirty = [bool](git -C $root status --porcelain --untracked-files=no)
$outDir = Join-Path $root 'artifacts\profile'
$outfitPrefix = "Profile-$($commit.Substring(0, 7))"

# The contracts: Small Town, the map whose scene searches cost most, as made and turned, against humans; a HIVE defence; a hand-made map;
# a HIVE map turned; a frontline contract, which has the most units. Target is the faction's name on the board; Difficulty is the template's highest.
$contracts = @(
    @{ Label = 'town'; Template = 'town-doors'; Difficulty = 4; Turned = $false; Target = 'Dune Raiders|Free Systems Coalition' }
    @{ Label = 'town-turned'; Template = 'town-doors'; Difficulty = 4; Turned = $true; Target = 'Dune Raiders|Free Systems Coalition' }
    @{ Label = 'depots'; Template = 'road-depot-defence'; Difficulty = 8; Turned = $false; Target = 'HIVE Industrial' }
    @{ Label = 'weighbridge'; Template = 'fuel-stop'; Difficulty = 8; Turned = $false; Target = 'Dune Raiders' }
    @{ Label = 'frozen-turned'; Template = 'burn-the-stores'; Difficulty = 8; Turned = $true; Target = 'HIVE Industrial' }
    @{ Label = 'front'; Template = 'compound-push'; Difficulty = 8; Turned = $false; Target = 'HIVE Industrial' }
)

function Write-Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }

# Runs a debug channel command in the owner's game; returns its result, or throws on an ERROR result. A scene load holds
# the channel up for seconds.
function Send([string]$Line, [switch]$Quiet) {
    $response = (& $game send -Owner $Owner -Line $Line -ResponseSeconds 60) -join "`n"
    $result = [regex]::Match($response, '(?ms)^(OK|ERROR): .*?(?=^\[\d{4}-|\z)').Value.TrimEnd()
    if ($result.StartsWith('ERROR: ') -and -not $Quiet) { throw "'$Line' failed: $result" }
    $result
}

function Wait-Until([string]$What, [int]$TimeoutSeconds, [scriptblock]$Done) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while (-not $(try { & $Done } catch { $false })) {
        if ((Get-Date) -gt $deadline) { throw "Timed out after $TimeoutSeconds s waiting for $What." }
        Start-Sleep -Seconds 1
    }
}

# Posts the template on the board's first contract until it is of the difficulty and against a target asked for, turned
# as asked; returns its line.
function Post($Contract) {
    for ($try = 0; $try -lt 120; $try++) {
        $line = Send "merc contract template 0 $($Contract.Template)"
        if ($line -match "vs ($($Contract.Target)) \|" -and $line -match "\| difficulty $($Contract.Difficulty) \|") {
            if (($line -match ' turned \(') -ne $Contract.Turned) { $line = Send 'merc contract turn 0' }
            return $line
        }
    }
    throw "No $($Contract.Template) of difficulty $($Contract.Difficulty) against $($Contract.Target) in 120 posts."
}

function Measure-Window([string]$Label) {
    Send "profile $Seconds $Label" | Out-Null
    $file = Join-Path $channel "profile\$Label.json"
    Wait-Until "the $Label window" ($Seconds + 30) { (Send 'profile status') -match 'idle' -and (Test-Path $file) }
    Get-Content $file -Raw | ConvertFrom-Json
}

function Remove-Outfits {
    Send 'merc title' -Quiet | Out-Null
    Start-Sleep -Seconds 5
    foreach ($slot in ((Send 'merc slots' -Quiet) -split "`n" | ForEach-Object { ($_ -replace '^OK: ', '').Split(' | ')[0].Trim() } | Where-Object { $_.StartsWith($outfitPrefix) })) {
        Send "merc delete $slot" -Quiet | Out-Null
    }
}

function Play($Contract, [int]$Index) {
    $name = "$outfitPrefix-$Index"
    Send "merc new scenario=scraping-by $name" | Out-Null
    Wait-Until "outfit $name" 60 { (Send 'merc contract list' -Quiet).StartsWith('OK: ') }
    Send 'merc base fit catapults four' | Out-Null
    Send 'merc units add variant badger-s1' | Out-Null
    Send 'merc units add variant scout-car-p1' | Out-Null
    $posted = Post $Contract
    Send 'merc contract accept 0' | Out-Null
    Send 'merc deploy 1 2 3 4' | Out-Null
    Send 'merc deploy confirm' | Out-Null
    Wait-Until "the mission of $($Contract.Label)" 120 { (Send 'merc contract places' -Quiet) -match "player's unit: \(" }
    Start-Sleep -Seconds 4
    $rest = Measure-Window "$($Contract.Label)-rest"

    Send 'invulnerable' | Out-Null
    Send 'ally player-warp enemy 25' | Out-Null
    Send 'merc squad order engage' | Out-Null
    Send "fire all $(($Seconds + 10) * 240)" | Out-Null
    Start-Sleep -Seconds 3
    $fight = Measure-Window "$($Contract.Label)-fight"
    $enemies = ((Send 'merc-mission enemies' -Quiet) -split "`n" | Select-Object -First 1) -replace '^OK: ' -replace ':$'

    Send 'merc-mission exit' | Out-Null
    Wait-Until 'the debrief' 90 { (Send 'merc debrief close' -Quiet).StartsWith('OK: ') }
    Send 'merc title' | Out-Null
    Start-Sleep -Seconds 5
    Send "merc delete $name" -Quiet | Out-Null
    [pscustomobject]@{ Contract = $Contract.Label; Posted = ($posted -replace '^OK: 0: ', '' -split ' \| ')[0..5] -join ' | '; Enemies = $enemies; Windows = @($rest, $fight) }
}

function Format-Window($Window) {
    $w = $Window.Window
    $f = $w.Frames
    $top = $w.Methods | Where-Object IsMod | Select-Object -First 1
    "| $($w.Label) | $(if ($Window.Passed) { 'pass' } else { '**fail**' }) | $('{0:0.00}' -f $f.MeanMs) | $('{0:0.00}' -f $f.MedianMs) | $('{0:0.00}' -f $f.P95Ms) | " +
    "$('{0:0.000}' -f $w.ModMsPerFrame) | $('{0:P1}' -f $w.ModShare) | $('{0:0.000}' -f $w.GameMsPerFrame) | $(if ($top) { "$($top.Method) $('{0:0.000}' -f $top.MsPerFrame)" }) |"
}

$started = Get-Date
$played = @()
$errors = @()
Write-Step "Start the game for '$Owner'"
& $game start -Owner $Owner -TimeoutMinutes $TimeoutMinutes
$channel = Join-Path (& $game path -Owner $Owner) 'BepInEx\config\MercHavoc'
try {
    Wait-Until 'the command channel' 120 { try { (Send 'profile status') -match 'idle' } catch { $false } }
    $index = 0
    foreach ($contract in $contracts) {
        $index++
        Write-Step "Play $($contract.Label) ($($contract.Template))"
        try {
            $played += Play $contract $index
            $played[-1].Windows | ForEach-Object { "    $($_.Window.Label): $(if ($_.Passed) { 'pass' } else { 'FAIL: ' + ($_.Failures -join '; ') })" }
        }
        catch {
            $errors += "$($contract.Label): $($_.Exception.Message)"
            Write-Warning $errors[-1]
            Remove-Outfits
        }
    }
}
finally {
    Remove-Outfits
    & $game stop -Owner $Owner | Out-Null
}

$windows = @($played | ForEach-Object { $_.Windows })
$passed = $errors.Count -eq 0 -and $played.Count -eq $contracts.Count -and -not ($windows | Where-Object { -not $_.Passed })
$minutes = ((Get-Date) - $started).TotalMinutes
$report = [ordered]@{
    Commit = $commit; Dirty = $dirty; Date = $started.ToString('s'); Minutes = [Math]::Round($minutes, 1); Seconds = $Seconds
    Passed = $passed; Errors = $errors; Contracts = $played
}
New-Item -ItemType Directory -Force $outDir | Out-Null
$json = Join-Path $outDir "$commit.json"
$report | ConvertTo-Json -Depth 8 | Set-Content $json -Encoding utf8NoBOM
$bounds = if ($windows) { $windows[0].Bounds } else { $null }
$md = @(
    "# Profile of $commit$(if ($dirty) { ' (uncommitted changes)' })"
    ''
    "$(if ($passed) { 'Passed' } else { 'Failed' }) on $($report.Date), $($report.Minutes) min, windows of $Seconds s. Bounds: mod share $('{0:P0}' -f $bounds.ModShare) of the mean frame, $($bounds.MethodMs) ms a frame for any mod method."
    ''
    '| Window | Result | Mean ms | Median | p95 | Mod ms | Mod share | Game ms | Slowest mod method (ms) |'
    '|---|---|---|---|---|---|---|---|---|'
) + ($windows | ForEach-Object { Format-Window $_ }) + @('') +
    ($played | ForEach-Object { "- $($_.Contract): $($_.Posted); $($_.Enemies)" }) +
    ($windows | Where-Object { -not $_.Passed } | ForEach-Object { "- $($_.Window.Label) over: $($_.Failures -join '; ')" }) +
    ($errors | ForEach-Object { "- error: $_" })
$md | Set-Content (Join-Path $outDir "$commit.md") -Encoding utf8NoBOM

Write-Host "Profile $(if ($passed) { 'passed' } else { 'FAILED' }) in $('{0:0.0}' -f $minutes) min: $json" -ForegroundColor $(if ($passed) { 'Green' } else { 'Red' })
if (-not $passed) { exit 1 }
