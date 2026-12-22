# Runs in-game tests in copies of the game, one owner per copy: deploys the plugins into it, runs it and stops it.
# The copies are the folders of .game/ in the main checkout (tools/game-copies.ps1 makes them). The locks live in the
# repository's common git directory. Copies and locks are shared by all worktrees. With -Install, or without copies, the
# game install itself is used. Copies run with DevTools' [Steam] Offline on. A copy runs on a hidden Windows desktop, out of the way of the one in use, unless -Visible.
#
#   pwsh tools/game.ps1 start -Owner T-003 [-TimeoutMinutes 30]   # wait for a free copy, deploy, launch, wait for BepInEx
#   pwsh tools/game.ps1 stop  -Owner T-003                         # stop the owner's game, release its copy
#   pwsh tools/game.ps1 path  -Owner T-003                         # the folder of the owner's copy
#   pwsh tools/game.ps1 status
#   pwsh tools/game.ps1 send  -Owner T-003 -Line "dump-state"      # run a debug channel command and print its result (-ResponseSeconds 15)
#   pwsh tools/game.ps1 send  -Owner T-003 -Line "merc tab hub; wait 2; screenshot hub"   # several in turn, 'wait' in seconds; an ERROR ends it
param(
    [Parameter(Mandatory)][ValidateSet('start', 'stop', 'path', 'status', 'send')][string]$Command,
    [string]$Owner,
    [string]$Line,
    [int]$TimeoutMinutes = 30,
    [int]$ResponseSeconds = 15,
    [int]$StaleMinutes = 45,
    [switch]$Install,
    [switch]$Visible
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$gitDir = git -C $root rev-parse --path-format=absolute --git-common-dir
$copiesDir = Join-Path (Split-Path $gitDir) '.game'

function Get-InstallDir {
    $userProps = Join-Path $root 'Directory.Build.user.props'
    if (-not (Test-Path $userProps)) { throw 'Directory.Build.user.props with MECHHAVOC_DIR is missing.' }
    $dir = ([xml](Get-Content $userProps)).Project.PropertyGroup.MECHHAVOC_DIR | Where-Object { $_ } | Select-Object -First 1
    if (-not $dir) { throw 'MECHHAVOC_DIR is not set in Directory.Build.user.props.' }
    $dir
}

function New-Slot([string]$Name, [string]$Dir) {
    $lock = Join-Path $gitDir "merchavoc-game-$Name.lock"
    [pscustomobject]@{ Name = $Name; Dir = $Dir; Lock = $lock; OwnerFile = (Join-Path $lock 'owner') }
}

function Get-Copies {
    Get-ChildItem $copiesDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path (Join-Path $_.FullName 'MechHavoc.exe') } | Sort-Object Name | ForEach-Object { New-Slot $_.Name $_.FullName }
}

$installSlot = New-Slot 'install' (Get-InstallDir)
$copies = @(Get-Copies)
$allSlots = $copies + @($installSlot)
$slots = if ($Install -or $copies.Count -eq 0) { @($installSlot) } else { $copies }

# Runs a debug channel command in the slot's game and returns its response lines.
function Send-Command($Slot, [string]$Text) {
    $channel = Join-Path $Slot.Dir 'BepInEx\config\MercHavoc'
    $responses = Join-Path $channel 'responses.txt'
    $before = if (Test-Path $responses) { @(Get-Content $responses).Count } else { 0 }
    Add-Content (Join-Path $channel 'commands.txt') $Text
    $deadline = (Get-Date).AddSeconds($ResponseSeconds)
    $header = "^\[[^\]]+\] > $([regex]::Escape($Text.Trim()))$"
    while ($true) {
        $new = @(if (Test-Path $responses) { Get-Content $responses | Select-Object -Skip $before })
        # The response to an earlier command that timed out can come before this one's.
        $start = 0
        while ($start -lt $new.Count -and $new[$start] -notmatch $header) { $start++ }
        $entry = $new | Select-Object -Skip $start
        if ($entry | Where-Object { $_ -match '^(OK|ERROR): ' }) { return $entry }
        if ((Get-Date) -gt $deadline) { throw "No response to '$Text' within $ResponseSeconds seconds; is the command channel enabled?" }
        Start-Sleep -Milliseconds 250
    }
}

# Sets a key in a section of a BepInEx config file, adding the section or the key when missing.
function Set-ConfigValue([string]$Path, [string]$Section, [string]$Key, [string]$Value) {
    $lines = [System.Collections.Generic.List[string]]::new()
    if (Test-Path $Path) { Get-Content $Path | ForEach-Object { $lines.Add($_) } }
    $header = $lines.IndexOf("[$Section]")
    if ($header -lt 0) {
        if ($lines.Count -gt 0) { $lines.Add('') }
        $lines.Add("[$Section]")
        $header = $lines.Count - 1
    }
    $end = $header + 1
    while ($end -lt $lines.Count -and $lines[$end] -notmatch '^\[') { $end++ }
    $entry = $null
    for ($i = $header + 1; $i -lt $end; $i++) { if ($lines[$i] -match "^$([regex]::Escape($Key)) = ") { $entry = $i; break } }
    if ($null -ne $entry) { $lines[$entry] = "$Key = $Value" } else { $lines.Insert($header + 1, "$Key = $Value") }
    Set-Content $Path $lines
}

# Runs a check of the locks together with the change it decides on; the mutex keeps every other process out meanwhile.
function Invoke-Exclusive([scriptblock]$Action) {
    $mutex = [System.Threading.Mutex]::new($false, 'merchavoc-game-lock')
    try {
        # An abandoned mutex (its holder was killed) is acquired all the same.
        try { $mutex.WaitOne() | Out-Null } catch [System.Threading.AbandonedMutexException] { }
        try { & $Action } finally { $mutex.ReleaseMutex() }
    }
    finally { $mutex.Dispose() }
}

function Get-LockOwner($Slot) { if (Test-Path $Slot.OwnerFile) { (Get-Content $Slot.OwnerFile -Raw).Trim() } }

# The slot the owner holds, or nothing.
function Get-OwnSlot {
    if (-not $Owner) { throw '-Owner is required.' }
    $allSlots | Where-Object { (Get-LockOwner $_) -eq $Owner } | Select-Object -First 1
}

# The slot's own game process. Games of other folders, one being played included, don't count.
function Get-Game($Slot) {
    $exe = Join-Path $Slot.Dir 'MechHavoc.exe'
    Get-Process MechHavoc -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
}

# A lock is stale once it is older than StaleMinutes and its owner's game is no longer running. Its age is the owner
# file's write time, renewed before the game is launched and before it is stopped. (A lock directory recreated soon
# after removal inherits the old one's creation time: NTFS tunnelling.)
function Test-LockStale($Slot) {
    if (-not (Test-Path $Slot.Lock) -or (Get-Game $Slot)) { return $false }
    $taken = if (Test-Path $Slot.OwnerFile) { (Get-Item $Slot.OwnerFile).LastWriteTime } else { (Get-Item $Slot.Lock).LastWriteTime }
    ((Get-Date) - $taken).TotalMinutes -gt $StaleMinutes
}

function Stop-Game($Slot) {
    Get-Game $Slot | Stop-Process -Force
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Game $Slot) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
}

# Takes the first slot whose lock is free or stale. A game still running in it (shutting down, or started outside this
# tool) keeps a slot busy.
function Request-Slot {
    Invoke-Exclusive {
        foreach ($slot in $slots) {
            if (Get-Game $slot) { continue }
            if (Test-LockStale $slot) {
                Write-Warning "Removing stale lock held by '$(Get-LockOwner $slot)'."
                Remove-Item $slot.Lock -Recurse -Force
            }
            if (Test-Path $slot.Lock) { continue }
            New-Item -ItemType Directory -Path $slot.Lock | Out-Null
            Set-Content $slot.OwnerFile $Owner
            return $slot
        }
    }
}

function Enter-Slot {
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    while (-not ($slot = Request-Slot)) {
        if ((Get-Date) -gt $deadline) { throw "Timed out waiting for a free game; held by: $(($slots | ForEach-Object { Get-LockOwner $_ }) -join ', ')." }
        Start-Sleep -Seconds 5
    }
    $slot
}

# Renews the age of the owner's lock. False if the owner doesn't hold it.
function Update-Lock($Slot) {
    Invoke-Exclusive {
        if ((Get-LockOwner $Slot) -ne $Owner) { return $false }
        Set-Content $Slot.OwnerFile $Owner
        $true
    }
}

# Stops the slot's game and releases its lock. Touches neither and returns false if the owner doesn't hold the lock.
function Exit-Slot($Slot) {
    if (-not (Update-Lock $Slot)) { return $false }
    Stop-Game $Slot
    Invoke-Exclusive { if ((Get-LockOwner $Slot) -eq $Owner) { Remove-Item $Slot.Lock -Recurse -Force } }
    $true
}

# Starts the game on a desktop of its own, which is gone once the last game on it has ended.
function Start-Hidden([string]$Exe, [string]$Arguments, [string]$WorkingDirectory) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class HiddenDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb; public string reserved, desktop, title;
        public int x, y, xSize, ySize, xChars, yChars, fill, flags;
        public short show, cbReserved2;
        public IntPtr reserved2, input, output, error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation { public IntPtr process, thread; public int processId, threadId; }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(string exe, string command, IntPtr process, IntPtr thread, bool inherit, uint flags,
        IntPtr environment, string directory, ref StartupInfo startup, out ProcessInformation information);

    // The desktop's handle stays open until this process ends, by when the game has its window on it.
    public static void Start(string exe, string arguments, string directory)
    {
        const string Name = "MercHavocTests";
        if (CreateDesktop(Name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero) == IntPtr.Zero)
            throw new Win32Exception();
        var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)), desktop = Name };
        ProcessInformation information;
        if (!CreateProcess(null, "\"" + exe + "\" " + arguments, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, directory, ref startup, out information))
            throw new Win32Exception();
    }
}
'@
    [HiddenDesktop]::Start($Exe, $Arguments, $WorkingDirectory)
}

switch ($Command) {
    'status' {
        foreach ($slot in $allSlots) {
            $state = Invoke-Exclusive { if (Test-Path $slot.Lock) { "locked by '$(Get-LockOwner $slot)'" } else { 'free' } }
            $game = if (Get-Game $slot) { 'running' } else { 'not running' }
            "$($slot.Name): $state, game $game."
        }
    }
    'path' {
        $slot = Get-OwnSlot
        if (-not $slot) { throw "'$Owner' holds no game." }
        $slot.Dir
    }
    'start' {
        if ($held = Get-OwnSlot) { throw "'$Owner' already holds '$($held.Name)'." }
        $slot = Enter-Slot
        try {
            $plugins = Join-Path $slot.Dir 'BepInEx\plugins'
            # Plugins deployed from another checkout would otherwise load alongside this one's.
            Get-ChildItem $plugins -Directory -Filter 'MaxWasUnavailable.*' | Remove-Item -Recurse -Force
            dotnet build (Join-Path $root 'MercHavoc.sln') -p:DeployToGame=true "-p:ModDestination=$plugins" --nologo -v:q
            if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

            if (-not (Update-Lock $slot)) { throw "The lock is no longer held by '$Owner'." }
            # Removed first so the ready marker can only come from this session's log.
            $log = Join-Path $slot.Dir 'BepInEx\LogOutput.log'
            if (Test-Path $log) { Remove-Item $log }
            $exe = Join-Path $slot.Dir 'MechHavoc.exe'
            if ($slot.Name -eq 'install') { Start-Process $exe -WorkingDirectory $slot.Dir }
            else {
                # Without the app id Steam starts the install in the copy's place.
                Set-Content (Join-Path $slot.Dir 'steam_appid.txt') '3237920' -NoNewline
                # Offline keeps the copy from attaching to the running Steam client.
                Set-ConfigValue (Join-Path $slot.Dir 'BepInEx\config\MaxWasUnavailable.MercHavoc.DevTools.cfg') 'Steam' 'Offline' 'true'
                $arguments = "-logFile `"$(Join-Path $slot.Dir 'Player.log')`""
                if ($Visible) { Start-Process $exe $arguments -WorkingDirectory $slot.Dir }
                else { Start-Hidden $exe $arguments $slot.Dir }
            }
            $deadline = (Get-Date).AddMinutes(3)
            while ($true) {
                if ((Test-Path $log) -and
                    (Select-String -Path $log -Pattern 'Chainloader startup complete' -Quiet)) { break }
                if ((Get-Date) -gt $deadline) { throw 'BepInEx did not finish loading within 3 minutes.' }
                Start-Sleep -Seconds 2
            }
            "Game running for '$Owner' in: $($slot.Dir)"
            "BepInEx log: $log"
        }
        catch {
            Exit-Slot $slot | Out-Null
            throw
        }
    }
    'send' {
        if (-not $Line) { throw '-Line is required.' }
        $slot = Get-OwnSlot
        if (-not $slot -or -not (Get-Game $slot)) { throw "No game is running for '$Owner'." }
        # The channel files are UTF-8; the console's code page would garble non-ASCII text (the objective lists' multiplication sign) for the caller.
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        $steps = @($Line -split ';\s+' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        foreach ($step in $steps) {
            if ($step -match '^wait (\d+)$') { Start-Sleep -Seconds ([int]$Matches[1]); continue }
            $entry = Send-Command $slot $step
            $entry
            if ($steps.Count -gt 1 -and ($entry | Where-Object { $_ -match '^ERROR: ' })) { throw "Stopped at '$step'." }
        }
    }
    'stop' {
        $slot = Get-OwnSlot
        if (-not $slot -or -not (Exit-Slot $slot)) { throw "The lock is not held by '$Owner'." }
        'Game stopped; lock released.'
    }
}
