# Cuts a MercHavoc release on a clean main: runs the tests, stamps the version into Directory.Build.props,
# CHANGELOG.md and the in-game release notes, builds the player package and commits and tags the release.
# Nothing is pushed. The package holds the player-facing plugins (not DevTools) in the BepInEx layout.
#
#   pwsh tools/release.ps1 -Version 0.2.0            # release: artifacts/MercHavoc-0.2.0.zip, commit "Release 0.2.0", tag v0.2.0
#   pwsh tools/release.ps1 -Version 0.2.0 -DryRun    # show every step and build the package; no file changes, commit or tag
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$tag = "v$Version"
$date = Get-Date -Format 'yyyy-MM-dd'
$propsPath = Join-Path $root 'Directory.Build.props'
$changelogPath = Join-Path $root 'CHANGELOG.md'
$notesPath = Join-Path $root 'MercHavoc.Plugin\Content\release-notes.json'
$artifacts = Join-Path $root 'artifacts'
$stage = Join-Path $artifacts "MercHavoc-$Version"
$zip = Join-Path $artifacts "MercHavoc-$Version.zip"
# Player-facing plugin folders; DevTools is a developer plugin and never ships.
$packagedPlugins = @('MaxWasUnavailable.MercHavoc.Common', 'MaxWasUnavailable.MercHavoc.Allies', 'MaxWasUnavailable.MercHavoc.Damage', 'MaxWasUnavailable.MercHavoc')

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }

function Invoke-Checked([string]$Failure, [scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw $Failure }
}

function Invoke-Git { git -C $root @args }

# Files keep their line endings and are written as UTF-8 without a BOM.
function Read-Text([string]$Path) { [IO.File]::ReadAllText($Path) }

function Get-Newline([string]$Text) { if ($Text.Contains("`r`n")) { "`r`n" } else { "`n" } }

# Writes a stamped file, or only shows its changed lines in a dry run.
function Save-Text([string]$Path, [string]$Text) {
    $relative = [IO.Path]::GetRelativePath($root, $Path)
    if ($Text -ceq (Read-Text $Path)) { "    $relative already up to date"; return }
    "    $(if ($DryRun) { 'would update' } else { 'update' }) ${relative}:"
    Compare-Object ((Read-Text $Path) -split '\r?\n') ($Text -split '\r?\n') -CaseSensitive |
        Where-Object { $_.InputObject.Trim() } |
        ForEach-Object { "      $(if ($_.SideIndicator -eq '=>') { '+' } else { '-' }) $($_.InputObject.Trim())" }
    if (-not $DryRun) { [IO.File]::WriteAllText($Path, $Text, [Text.UTF8Encoding]::new($false)) }
}

function Get-ReleasedVersions {
    Invoke-Git tag --list 'v*' | Where-Object { $_ -match '^v\d+\.\d+\.\d+$' } | ForEach-Object { [version]$_.Substring(1) } | Sort-Object
}

function Set-PropsVersion([string]$Text) {
    if ($Text -notmatch '<Version>[^<]*</Version>') { throw 'Directory.Build.props has no <Version>.' }
    $Text -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
}

# Turns "## [Unreleased]" into the release's section under a fresh empty one, and points the links at the tags.
function Set-ChangelogRelease([string]$Text, [System.Version]$Previous) {
    $nl = Get-Newline $Text
    $section = [regex]::Match($Text, '(?ms)^## \[Unreleased\][ \t]*\r?\n(.*?)(?=^## \[|^\[[^\]]+\]: |\z)')
    if (-not $section.Success) { throw 'CHANGELOG.md has no "## [Unreleased]" section.' }
    if ($section.Groups[1].Value -notmatch '(?m)^- ') { throw 'The Unreleased section of CHANGELOG.md has no entries.' }
    $Text = $Text.Remove($section.Index, $section.Length).Insert($section.Index, "## [Unreleased]$nl$nl## [$Version] - $date$nl$($section.Groups[1].Value)")

    $link = [regex]::Match($Text, '(?m)^\[Unreleased\]: (https://github\.com/[^/\s]+/[^/\s]+)/\S*')
    if (-not $link.Success) { Write-Warning 'CHANGELOG.md has no GitHub [Unreleased] link; leaving the links as they are.'; return $Text }
    $repo = $link.Groups[1].Value
    $release = if ($Previous) { "$repo/compare/v$Previous...$tag" } else { "$repo/releases/tag/$tag" }
    $Text.Remove($link.Index, $link.Length).Insert($link.Index, "[Unreleased]: $repo/compare/$tag...HEAD$nl[$Version]: $release")
}

# Gives the newest release notes entry, which must still be unreleased, this version and today's date.
function Set-ReleaseNotesRelease([string]$Text) {
    $entry = [regex]::Match($Text, '(?s)"releases"\s*:\s*\[\s*\{.*?"version"\s*:\s*"(?<version>[^"]*)".*?"date"\s*:\s*"(?<date>[^"]*)"')
    if (-not $entry.Success) { throw 'release-notes.json has no release entry with a version and a date.' }
    if ($entry.Groups['date'].Value -ne 'unreleased') {
        throw "The newest release-notes.json entry ($($entry.Groups['version'].Value)) is dated $($entry.Groups['date'].Value); add an unreleased entry with this release's player notes first."
    }
    foreach ($group in @($entry.Groups['date'], $entry.Groups['version'])) {
        $value = if ($group.Name -eq 'date') { $date } else { $Version }
        $Text = $Text.Remove($group.Index, $group.Length).Insert($group.Index, $value)
    }
    $Text
}

function Test-Package {
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try { $entries = @($archive.Entries | ForEach-Object FullName) } finally { $archive.Dispose() }
    # Plugin files sit directly in their folder; only the game mode has a subfolder, its variant content files.
    $folders = $entries | ForEach-Object {
        if ($_ -match '^BepInEx/plugins/([^/]+)/[^/]+$') { $Matches[1] }
        elseif ($_ -match '^BepInEx/plugins/(MaxWasUnavailable\.MercHavoc)/variants/[^/]+\.json$') { $Matches[1] }
        else { throw "Unexpected package entry: $_" }
    } | Sort-Object -Unique
    $missing = $packagedPlugins | Where-Object { $_ -notin $folders }
    $extra = $folders | Where-Object { $_ -notin $packagedPlugins }
    if ($missing) { throw "The package is missing plugin folder(s): $($missing -join ', ')" }
    if ($extra) { throw "The package holds unexpected plugin folder(s): $($extra -join ', ')" }
    foreach ($plugin in $packagedPlugins) {
        if ("BepInEx/plugins/$plugin/$plugin.dll" -notin $entries) { throw "The package is missing $plugin.dll." }
    }
    if ('BepInEx/plugins/MaxWasUnavailable.MercHavoc/release-notes.json' -notin $entries) { throw 'The package is missing the game mode content.' }
    if (-not ($entries -match '^BepInEx/plugins/MaxWasUnavailable\.MercHavoc/variants/[^/]+\.json$')) { throw 'The package is missing the unit variants.' }
    $entries | ForEach-Object { "    $_" }
}

if ($DryRun) { Write-Host "Dry run of release ${Version}: the repository is left as it is." -ForegroundColor Yellow }

Write-Step 'Check the repository'
$branch = Invoke-Git rev-parse --abbrev-ref HEAD
$dirty = Invoke-Git status --porcelain
$refusals = @()
if ($branch -ne 'main') { $refusals += "on '$branch', not main" }
if ($dirty) { $refusals += 'the working tree has uncommitted changes' }
if ($refusals) {
    if (-not $DryRun) { throw "Refusing to release: $($refusals -join '; ')." }
    Write-Warning "A release would refuse: $($refusals -join '; ')."
}
$released = @(Get-ReleasedVersions)
$previous = $released | Select-Object -Last 1
if ([version]$Version -in $released) { throw "Tag $tag already exists." }
if ($previous -and [version]$Version -le $previous) { throw "$Version is not newer than the latest release, $previous." }
"    branch $branch, previous release $(if ($previous) { $previous } else { 'none' })"

Write-Step 'Prepare the version stamps'
$props = Set-PropsVersion (Read-Text $propsPath)
$changelog = Set-ChangelogRelease (Read-Text $changelogPath) $previous
$notes = Set-ReleaseNotesRelease (Read-Text $notesPath)
"    version $Version, dated $date"

Write-Step 'Run the tests'
Invoke-Checked 'The tests failed.' { dotnet test (Join-Path $root 'MercHavoc.sln') -p:DeployToGame=false --nologo -v:q }

$stamped = @($propsPath, $changelogPath, $notesPath)
try {
    Write-Step "Set the version to $Version and date the changelog and release notes"
    Save-Text $propsPath $props
    Save-Text $changelogPath $changelog
    Save-Text $notesPath $notes

    Write-Step "Build Release into artifacts/MercHavoc-$Version.zip"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # The game mode project builds the library plugins it references; DevTools isn't among them.
    Invoke-Checked 'The Release build failed.' {
        dotnet build (Join-Path $root 'MercHavoc.Plugin\MercHavoc.Plugin.csproj') -c Release --no-incremental --nologo -v:q -clp:NoSummary `
            -p:DeployToGame=false -p:PackageDir=$stage -p:Version=$Version
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
    Remove-Item $stage -Recurse -Force

    Write-Step 'Check the package'
    Test-Package
}
catch {
    if (-not $DryRun) { Invoke-Git checkout -- @stamped }
    throw
}

Write-Step "Commit 'Release $Version' and tag $tag"
if ($DryRun) {
    "    would commit $(($stamped | ForEach-Object { [IO.Path]::GetRelativePath($root, $_) }) -join ', ')"
    "    would create the annotated tag $tag"
    Write-Host "Dry run done: package at $zip; no files changed, nothing committed or tagged." -ForegroundColor Yellow
}
else {
    Invoke-Checked 'Staging the release failed.' { Invoke-Git add -- @stamped }
    Invoke-Checked 'The release commit failed.' { Invoke-Git commit -q -m "Release $Version" }
    Invoke-Checked 'Tagging the release failed.' { Invoke-Git tag -a $tag -m "MercHavoc $Version" }
    Write-Host "Released $Version as ${tag}: $zip. Nothing was pushed." -ForegroundColor Green
}
