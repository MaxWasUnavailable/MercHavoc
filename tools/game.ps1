# Serialises in-game testing: one owner at a time deploys the plugins, runs the game and stops it.
# The lock lives in the repository's common git directory, so it is shared by all worktrees.
#
#   pwsh tools/game.ps1 start -Owner T-003 [-TimeoutMinutes 30]   # wait for the lock, deploy, launch, wait for BepInEx
#   pwsh tools/game.ps1 stop  -Owner T-003                         # stop the game, release the lock
#   pwsh tools/game.ps1 status
#   pwsh tools/game.ps1 send -Line "dump-state"                   # run a debug channel command and print its result
param(
    [Parameter(Mandatory)][ValidateSet('start', 'stop', 'status', 'send')][string]$Command,
    [string]$Owner,
    [string]$Line,
    [int]$TimeoutMinutes = 30,
    [int]$StaleMinutes = 45
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$lock = Join-Path (git -C $root rev-parse --path-format=absolute --git-common-dir) 'merchavoc-game.lock'
$ownerFile = Join-Path $lock 'owner'

function Get-GameDir {
    $userProps = Join-Path $root 'Directory.Build.user.props'
    if (-not (Test-Path $userProps)) { throw 'Directory.Build.user.props with MECHHAVOC_DIR is missing.' }
    $dir = ([xml](Get-Content $userProps)).Project.PropertyGroup.MECHHAVOC_DIR | Where-Object { $_ } | Select-Object -First 1
    if (-not $dir) { throw 'MECHHAVOC_DIR is not set in Directory.Build.user.props.' }
    $dir
}

# Runs a check of the lock together with the change it decides on; the mutex keeps every other process out meanwhile.
function Invoke-Exclusive([scriptblock]$Action) {
    $mutex = [System.Threading.Mutex]::new($false, 'merchavoc-game-lock')
    try {
        # An abandoned mutex (its holder was killed) is acquired all the same.
        try { $mutex.WaitOne() | Out-Null } catch [System.Threading.AbandonedMutexException] { }
        try { & $Action } finally { $mutex.ReleaseMutex() }
    }
    finally { $mutex.Dispose() }
}

function Get-LockOwner { if (Test-Path $ownerFile) { (Get-Content $ownerFile -Raw).Trim() } }

function Get-Game { Get-Process MechHavoc -ErrorAction SilentlyContinue }

# A lock is stale once it is older than StaleMinutes and its owner's game is no longer running. Its age is the owner
# file's write time, renewed before the game is launched and before it is stopped. (A lock directory recreated soon
# after removal inherits the old one's creation time: NTFS tunnelling.)
function Test-LockStale {
    if (-not (Test-Path $lock) -or (Get-Game)) { return $false }
    $taken = if (Test-Path $ownerFile) { (Get-Item $ownerFile).LastWriteTime } else { (Get-Item $lock).LastWriteTime }
    ((Get-Date) - $taken).TotalMinutes -gt $StaleMinutes
}

function Stop-Game {
    Get-Game | Stop-Process -Force
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Game) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
}

# Takes the lock if it is free or stale. A game still running (shutting down, or played outside this tool) keeps the
# install busy.
function Request-Lock {
    Invoke-Exclusive {
        if (Get-Game) { return $false }
        if (Test-LockStale) {
            Write-Warning "Removing stale lock held by '$(Get-LockOwner)'."
            Remove-Item $lock -Recurse -Force
        }
        if (Test-Path $lock) { return $false }
        New-Item -ItemType Directory -Path $lock | Out-Null
        Set-Content $ownerFile $Owner
        $true
    }
}

function Enter-Lock {
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    while (-not (Request-Lock)) {
        if ((Get-Date) -gt $deadline) {
            $holder = Invoke-Exclusive { Get-LockOwner }
            if (-not $holder -and (Get-Game)) { throw 'Timed out: the game is running outside this tool (likely being played); not touching it.' }
            throw "Timed out waiting for the game lock held by '$holder'."
        }
        Start-Sleep -Seconds 5
    }
}

# Renews the age of the owner's lock. False if the owner doesn't hold the lock.
function Update-Lock {
    Invoke-Exclusive {
        if ((Get-LockOwner) -ne $Owner) { return $false }
        Set-Content $ownerFile $Owner
        $true
    }
}

# Stops the game and releases the lock. Touches neither and returns false if the owner doesn't hold the lock.
function Exit-Lock {
    if (-not (Update-Lock)) { return $false }
    Stop-Game
    Invoke-Exclusive { if ((Get-LockOwner) -eq $Owner) { Remove-Item $lock -Recurse -Force } }
    $true
}

switch ($Command) {
    'status' {
        $state = Invoke-Exclusive { if (Test-Path $lock) { "locked by '$(Get-LockOwner)'" } else { 'free' } }
        $game = if (Get-Game) { 'running' } else { 'not running' }
        "Lock: $state. Game: $game."
    }
    'start' {
        if (-not $Owner) { throw '-Owner is required.' }
        Enter-Lock
        try {
            $gameDir = Get-GameDir
            # Plugins deployed from another checkout would otherwise load alongside this one's.
            Get-ChildItem (Join-Path $gameDir 'BepInEx\plugins') -Directory -Filter 'MaxWasUnavailable.*' | Remove-Item -Recurse -Force
            dotnet build (Join-Path $root 'MercHavoc.sln') -p:DeployToGame=true --nologo -v:q
            if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

            if (-not (Update-Lock)) { throw "The lock is no longer held by '$Owner'." }
            # Removed first so the ready marker can only come from this session's log.
            $log = Join-Path $gameDir 'BepInEx\LogOutput.log'
            if (Test-Path $log) { Remove-Item $log }
            Start-Process -FilePath (Join-Path $gameDir 'MechHavoc.exe') -WorkingDirectory $gameDir
            $deadline = (Get-Date).AddMinutes(3)
            while ($true) {
                if ((Test-Path $log) -and
                    (Select-String -Path $log -Pattern 'Chainloader startup complete' -Quiet)) { break }
                if ((Get-Date) -gt $deadline) { throw 'BepInEx did not finish loading within 3 minutes.' }
                Start-Sleep -Seconds 2
            }
            "Game running for '$Owner'. BepInEx log: $log"
        }
        catch {
            Exit-Lock | Out-Null
            throw
        }
    }
    'send' {
        if (-not $Line) { throw '-Line is required.' }
        if (-not (Get-Game)) { throw 'The game is not running.' }
        # The channel files are UTF-8; the console's code page would garble non-ASCII text (the objective lists' multiplication sign) for the caller.
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        $channel = Join-Path (Get-GameDir) 'BepInEx\config\MercHavoc'
        $responses = Join-Path $channel 'responses.txt'
        $before = if (Test-Path $responses) { (Get-Content $responses).Count } else { 0 }
        Add-Content (Join-Path $channel 'commands.txt') $Line
        $deadline = (Get-Date).AddSeconds(15)
        while ($true) {
            $lines = if (Test-Path $responses) { @(Get-Content $responses) } else { @() }
            $new = $lines | Select-Object -Skip $before
            if ($new | Where-Object { $_ -match '^(OK|ERROR): ' }) { $new; break }
            if ((Get-Date) -gt $deadline) { throw 'No response within 15 seconds; is the command channel enabled?' }
            Start-Sleep -Milliseconds 250
        }
    }
    'stop' {
        if (-not $Owner) { throw '-Owner is required.' }
        if (-not (Exit-Lock)) { throw "The lock is not held by '$Owner'." }
        "Game stopped; lock released."
    }
}
