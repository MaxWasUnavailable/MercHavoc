# Runs the pathing bench (`pathing bench`) from a plan file in an owner's game copy and writes one report per run.
# Each plan line is "<scene> | <bench arguments> | <max seconds>"; lines starting with # are comments. Every run loads its
# scene afresh, takes the map's units out, runs until the bench is done or the time is up, and stops the bench.
# A follow run also leaves its trace as a .csv, which tools/pathing-bench/trace.py measures and draws.
# A fight run prints its squad's figures. The bench is asked every -PollSeconds whether it is done.
# With -KeepScene, a run on the scene the run before it used skips the reload (placed runs such as pin).
# The game must be running for the owner (tools/game.ps1 start).
#
#   pwsh tools/pathing-bench.ps1 -Owner T-001 -Plan tools/pathing-bench/hotspots.txt -OutDir .scratch/bench
param(
    [Parameter(Mandatory)][string]$Owner,
    [Parameter(Mandatory)][string]$Plan,
    [Parameter(Mandatory)][string]$OutDir,
    [int]$SceneSeconds = 25,
    [int]$PollSeconds = 20,
    [switch]$KeepScene
)

$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot 'game.ps1'
function Send([string]$Line, [int]$Seconds = 15) { (pwsh $game send -Owner $Owner -Line $Line -ResponseSeconds $Seconds) -join "`n" }

New-Item -ItemType Directory -Force $OutDir | Out-Null
$n = 0
$loaded = ''
foreach ($entry in Get-Content $Plan | Where-Object { $_.Trim() -and -not $_.TrimStart().StartsWith('#') }) {
    $scene, $bench, $seconds = $entry -split '\|' | ForEach-Object { $_.Trim() }
    $n++
    if (-not $KeepScene -or $scene -ne $loaded) {
        Send "goto $scene" | Out-Null
        Start-Sleep $SceneSeconds
        $loaded = $scene
    }
    Send 'pathing bench clear' | Out-Null
    $started = Send "pathing bench $bench"
    if ($started -match '(?m)^ERROR: ') { throw "Run $n ($entry): $started" }
    $start = Get-Date
    $report = ''
    while (((Get-Date) - $start).TotalSeconds -lt [int]$seconds) {
        Start-Sleep $PollSeconds
        $report = Send 'pathing bench report'
        if ($report -match 'done True') { break }
    }
    $report = Send 'pathing bench report'
    $trace = if ($bench -match '^follow') { Send 'pathing bench trace' }
    Send 'pathing bench stop' | Out-Null
    $name = '{0:00}-{1}-{2}' -f $n, $scene, ($bench -replace '[^A-Za-z0-9]+', '-')
    if ($trace) { Set-Content (Join-Path $OutDir "$name.csv") ($trace -replace '(?s)^.*?(?=player,)', '') }
    Set-Content (Join-Path $OutDir "$name.txt") "$entry`n$report"
    if ($bench -match '^fight') {
        '{0:00} {1} {2}: {3}' -f $n, $scene, $bench, [regex]::Match($report, '(?m)^squad: (.*)$').Groups[1].Value.Trim()
        continue
    }
    $strikes = ([regex]::Matches($report, 'strikes (\d+) \(') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $failed = ([regex]::Matches($report, 'failed (\d+) of') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $held = ([regex]::Matches($report, 'held (\d+) at') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $stopped = ([regex]::Matches($report, 'stopped-far (\d+)s') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $late = ([regex]::Matches($report, 'not in 20s (\d+)/') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    $contacts = [regex]::Matches($report, 'contacts (\d+) player (\d+), touches (\d+) player (\d+)')
    $sum = { param($group) ($contacts | ForEach-Object { [int]$_.Groups[$group].Value } | Measure-Object -Sum).Sum }
    $rejoins = [regex]::Matches($report, 'rejoined \[([\d ]*)\]') | ForEach-Object { $_.Groups[1].Value -split ' ' | Where-Object { $_ } | ForEach-Object { [int]$_ } }
    $rejoined = ($rejoins | Measure-Object -Sum -Maximum)
    $slowest = ([regex]::Matches($report, 'rejoined \[([\d ]*)\]') | ForEach-Object { ($_.Groups[1].Value -split ' ' | Where-Object { $_ } | ForEach-Object { [int]$_ } | Measure-Object -Sum).Sum } | Measure-Object -Maximum).Maximum
    $crossings = ([regex]::Matches($report, 'crossings (\d+),') | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
    "{0:00} {1} {2}: strikes {3}, failed legs {4}, held {13}, stopped far {5} s, late {6}, contacts {7} player {8}, touches {9} player {10}, rejoin s {11} (max {12}, slowest member {14}), crossings {15}" -f $n, $scene, $bench,
        $strikes, $failed, $stopped, $late, (& $sum 1), (& $sum 2), (& $sum 3), (& $sum 4), [int]$rejoined.Sum, [int]$rejoined.Maximum, [int]$held, [int]$slowest, [int]$crossings
}
