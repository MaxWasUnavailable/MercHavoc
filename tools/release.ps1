# Cuts a MercHavoc release on a clean main: runs the tests, stamps the version into Directory.Build.props,
# CHANGELOG.md and the in-game release notes, builds the player package (tools/package.ps1) and commits and tags the release.
# Nothing is pushed. The package holds the player-facing plugins (not DevTools) in the BepInEx layout.
#
#   pwsh tools/release.ps1 -Version 0.2.0            # release: artifacts/MercHavoc-0.2.0.zip, commit "Release 0.2.0", tag v0.2.0
#   pwsh tools/release.ps1 -Version 0.2.0 -DryRun    # show every step and build the package; no file changes, commit or tag
#   pwsh tools/release.ps1 -Version 0.2.0 -SkipProfile   # release without a passing profile report of the commit
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [switch]$DryRun,
    [switch]$SkipProfile
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$tag = "v$Version"
$date = Get-Date -Format 'yyyy-MM-dd'
$propsPath = Join-Path $root 'Directory.Build.props'
$changelogPath = Join-Path $root 'CHANGELOG.md'
$notesPath = Join-Path $root 'MercHavoc.Plugin\Content\release-notes.json'
$artifacts = Join-Path $root 'artifacts'
$zip = Join-Path $artifacts "MercHavoc-$Version.zip"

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

if ($DryRun) { Write-Host "Dry run of release ${Version}: the repository is left as it is." -ForegroundColor Yellow }

Write-Step 'Check the repository'
$branch = Invoke-Git rev-parse --abbrev-ref HEAD
$dirty = Invoke-Git status --porcelain
$refusals = @()
if ($branch -ne 'main') { $refusals += "on '$branch', not main" }
if ($dirty) { $refusals += 'the working tree has uncommitted changes' }
$commit = Invoke-Git rev-parse HEAD
$profilePath = Join-Path $artifacts "profile\$commit.json"
$profileReport = if (Test-Path $profilePath) { Get-Content $profilePath -Raw | ConvertFrom-Json }
$profileRefusal = if (-not $profileReport) { "no profile report of $commit (just profile)" }
elseif ($profileReport.Dirty) { "the profile report of $commit was made with uncommitted changes" }
elseif (-not $profileReport.Passed) { "the profile report of $commit failed" }
if ($profileRefusal -and $SkipProfile) { Write-Warning "Releasing without a passing profile report: $profileRefusal." }
elseif ($profileRefusal) { $refusals += $profileRefusal }
if ($refusals) {
    if (-not $DryRun) { throw "Refusing to release: $($refusals -join '; ')." }
    Write-Warning "A release would refuse: $($refusals -join '; ')."
}
$released = @(Get-ReleasedVersions)
$previous = $released | Select-Object -Last 1
if ([version]$Version -in $released) { throw "Tag $tag already exists." }
if ($previous -and [version]$Version -le $previous) { throw "$Version is not newer than the latest release, $previous." }
"    branch $branch, previous release $(if ($previous) { $previous } else { 'none' }), profile report $(if ($profileRefusal) { 'missing or failed' } else { 'passed' })"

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

    Write-Step "Package MercHavoc $Version"
    & (Join-Path $PSScriptRoot 'package.ps1') -Version $Version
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
