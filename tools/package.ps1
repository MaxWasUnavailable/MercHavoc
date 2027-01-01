# Builds the player package: cleans the Release outputs, builds Release into a fresh staging folder and zips the
# player-facing plugins (not DevTools) in the BepInEx layout, with a README.txt for whoever receives the zip.
# Works on any checkout and changes no tracked file. tools/release.ps1 packages through this script.
#
#   pwsh tools/package.ps1                  # artifacts/MercHavoc-<Version in Directory.Build.props>.zip
#   pwsh tools/package.ps1 -Version 0.2.0   # artifacts/MercHavoc-0.2.0.zip
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $Version) {
    $found = [regex]::Match([IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props')), '<Version>(\d+\.\d+\.\d+)</Version>')
    if (-not $found.Success) { throw 'Directory.Build.props has no <Version>.' }
    $Version = $found.Groups[1].Value
}
$artifacts = Join-Path $root 'artifacts'
$stage = Join-Path $artifacts "MercHavoc-$Version"
$zip = Join-Path $artifacts "MercHavoc-$Version.zip"
# The game mode's project builds the library plugins it references; DevTools isn't among them.
$projects = @('MercHavoc.Plugin\MercHavoc.Plugin.csproj', 'MercHavoc.ModMenu\MercHavoc.ModMenu.csproj', 'MercHavoc.Fixes\MercHavoc.Fixes.csproj') | ForEach-Object { Join-Path $root $_ }
# Player-facing plugin folders; DevTools is a developer plugin and never ships.
$packagedPlugins = @('MaxWasUnavailable.MercHavoc.Common', 'MaxWasUnavailable.MercHavoc.Allies', 'MaxWasUnavailable.MercHavoc.Damage', 'MaxWasUnavailable.MercHavoc.ModMenu', 'MaxWasUnavailable.MercHavoc.Fixes', 'MaxWasUnavailable.MercHavoc')

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }

function Invoke-Checked([string]$Failure, [scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw $Failure }
}

# The supported game and BepInEx builds, as README.md states them under "Compatibility", without the Markdown code marks.
function Get-Compatibility {
    $section = [regex]::Match([IO.File]::ReadAllText((Join-Path $root 'README.md')), '(?ms)^## Compatibility[ \t]*\r?\n\s*(?<text>.+?)\s*(?=^## |\z)')
    if (-not $section.Success) { throw 'README.md has no "## Compatibility" section.' }
    $section.Groups['text'].Value.Trim().Replace('`', '')
}

# The recipient's README.txt: tools/package-readme.txt with its placeholders filled, in CRLF for Windows editors.
function Get-PackageReadme {
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'package-readme.txt'))
    $text = $text.Replace('{{Version}}', $Version).Replace('{{Compatibility}}', (Get-Compatibility))
    $text -replace '\r?\n', "`r`n"
}

# The game mode's content folders, each of JSON files and optionally a _format.md for content authors; comms also has Markdown content, base pictures.
$contentFolders = @('traits', 'item-variants', 'variants', 'factions', 'contracts', 'comms', 'maps', 'base', 'pilots', 'encounters')

# Patterns of paths that name the machine a package was built on: its checkout, user folders, a folder with the user's
# name, its network shares.
function Get-MachinePatterns {
    $patterns = @([regex]::Escape($root), '[a-z]:[\\/]+users[\\/]', '/(?:home|users)/[a-z0-9._-]+/')
    if ([Environment]::UserName) { $patterns += "[\\/]$([regex]::Escape([Environment]::UserName))[\\/]" }
    if ([Environment]::MachineName) { $patterns += "\\\\$([regex]::Escape([Environment]::MachineName))\\" }
    $patterns
}

# Throws when the bytes hold text that names the machine, as UTF-8 or as UTF-16 at either alignment.
function Assert-NoMachineText([string]$Name, [byte[]]$Bytes) {
    $texts = @([Text.Encoding]::Latin1.GetString($Bytes), [Text.Encoding]::Unicode.GetString($Bytes))
    if ($Bytes.Length -gt 1) { $texts += [Text.Encoding]::Unicode.GetString($Bytes, 1, $Bytes.Length - 1) }
    foreach ($pattern in Get-MachinePatterns) {
        foreach ($text in $texts) {
            if ([regex]::IsMatch($text, $pattern, 'IgnoreCase, CultureInvariant')) { throw "$Name names the machine it was built on (pattern $pattern)." }
        }
    }
}

# Throws when the symbols name a source file by its path on the machine. They store paths in parts, so a search of the
# bytes doesn't find them.
function Assert-MappedSources([string]$Name, [byte[]]$Bytes) {
    $provider = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream([IO.MemoryStream]::new($Bytes))
    try {
        $reader = $provider.GetMetadataReader()
        foreach ($handle in $reader.Documents) {
            $source = $reader.GetString($reader.GetDocument($handle).Name)
            if ($source -notmatch '^/_(nuget)?/') { throw "$Name names a source file by its path on this machine: $source" }
        }
    } finally { $provider.Dispose() }
}

# Checks every packaged file, and the zip itself for its entry names, comments and extra fields.
function Test-MachineText {
    Assert-NoMachineText (Split-Path $zip -Leaf) ([IO.File]::ReadAllBytes($zip))
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($entry in $archive.Entries) {
            $content = [IO.MemoryStream]::new()
            $stream = $entry.Open()
            try { $stream.CopyTo($content) } finally { $stream.Dispose() }
            Assert-NoMachineText $entry.FullName $content.ToArray()
            if ($entry.Name.EndsWith('.pdb')) { Assert-MappedSources $entry.FullName $content.ToArray() }
        }
    } finally { $archive.Dispose() }
}

function Test-Package {
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $entries = @($archive.Entries | ForEach-Object FullName)
        $readmeEntry = $archive.GetEntry('README.txt')
        $readme = if ($readmeEntry) { [IO.StreamReader]::new($readmeEntry.Open()).ReadToEnd() }
    } finally { $archive.Dispose() }
    # Plugin files sit directly in their folder; only the game mode has subfolders, its content folders.
    # The one root file is the recipient's README.txt.
    $folders = $entries | ForEach-Object {
        if ($_ -eq 'README.txt') { return }
        if ($_ -match '^BepInEx/plugins/([^/]+)/[^/]+$') { $Matches[1] }
        elseif ($_ -match "^BepInEx/plugins/(MaxWasUnavailable\.MercHavoc)/(?:(?:$($contentFolders -join '|'))/(?:[^/]+\.json|_format\.md)|comms/[^/]+\.md|base/[^/]+\.png)$") { $Matches[1] }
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
    foreach ($folder in $contentFolders) {
        if (-not ($entries -match "^BepInEx/plugins/MaxWasUnavailable\.MercHavoc/$folder/[^/]+\.json$")) { throw "The package is missing the game mode's $folder." }
    }
    if (-not $readme) { throw 'The package is missing README.txt.' }
    if ($readme -match '\{\{') { throw 'README.txt has an unfilled placeholder.' }
    if (-not $readme.Contains((Get-Compatibility))) { throw 'README.txt does not state the compatibility from README.md.' }
    Test-MachineText
    $entries | ForEach-Object { "    $_" }
}

Write-Step 'Clean the Release outputs'
foreach ($project in $projects) {
    Invoke-Checked 'Cleaning the Release outputs failed.' { dotnet clean $project -c Release --nologo -v:q -p:DeployToGame=false }
}
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }

Write-Step "Build Release into artifacts/MercHavoc-$Version.zip"
foreach ($project in $projects) {
    Invoke-Checked 'The Release build failed.' {
        dotnet build $project -c Release --no-incremental --nologo -v:q -clp:NoSummary -p:DeployToGame=false -p:PackageDir=$stage -p:Version=$Version
    }
}
[IO.File]::WriteAllText((Join-Path $stage 'README.txt'), (Get-PackageReadme), [Text.UTF8Encoding]::new($false))
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
Remove-Item $stage -Recurse -Force

Write-Step 'Check the package'
Test-Package
Write-Host "Package: $zip" -ForegroundColor Green
