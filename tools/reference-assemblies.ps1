# Writes stripped copies of the game assemblies the build references (build/GameReferences.props): every type and member,
# without code. A build that gets the folder as MECHHAVOC_DIR compiles without the game installed.
# The output is derived from the game: keep it in the private repository the release workflow reads, never in this one.
#
#   pwsh tools/reference-assemblies.ps1 -OutDir <checkout of the reference repository> [-GameDir <path>]
param(
    [Parameter(Mandatory)][string]$OutDir,
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publicizerVersion = '0.4.3'
if (-not $GameDir) {
    $userProps = Join-Path $root 'Directory.Build.user.props'
    if (-not (Test-Path $userProps)) { throw 'Pass -GameDir or create Directory.Build.user.props with MECHHAVOC_DIR.' }
    $GameDir = ([xml](Get-Content $userProps)).Project.PropertyGroup.MECHHAVOC_DIR | Where-Object { $_ } | Select-Object -First 1
    if (-not $GameDir) { throw 'MECHHAVOC_DIR is not set in Directory.Build.user.props.' }
}
$OutDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
if ([IO.Path]::GetFullPath($OutDir) -eq [IO.Path]::GetFullPath($GameDir)) { throw 'OutDir is the game folder.' }

$managed = Join-Path $GameDir 'MechHavoc_Data\Managed'
$outManaged = Join-Path $OutDir 'MechHavoc_Data\Managed'
$references = ([xml](Get-Content (Join-Path $root 'build\GameReferences.props') -Raw)).Project.ItemGroup.Reference.Include
New-Item -ItemType Directory -Force $outManaged | Out-Null

# Installed from outside the repository, whose NuGet.Config maps BepInEx packages to a feed without the tool.
$tools = Join-Path $root 'artifacts\tools'
$publicizer = Join-Path $tools 'assembly-publicizer.exe'
if (-not (Test-Path $publicizer)) {
    Push-Location ([IO.Path]::GetTempPath())
    try { dotnet tool install BepInEx.AssemblyPublicizer.Cli --version $publicizerVersion --tool-path $tools } finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'Installing the assembly publicizer failed.' }
}

$env:DOTNET_ROLL_FORWARD = 'Major'
foreach ($name in $references) {
    & $publicizer (Join-Path $managed "$name.dll") --strip-only --overwrite --output (Join-Path $outManaged "$name.dll")
    if ($LASTEXITCODE -ne 0) { throw "Stripping $name failed." }
}
$build = (Select-String -Path (Join-Path $GameDir 'MechHavoc_Data\boot.config') -Pattern '^build-guid=(\w+)').Matches[0].Groups[1].Value
[IO.File]::WriteAllText((Join-Path $OutDir 'game-build.txt'), "$build`n")
Write-Host "$($references.Count) reference assemblies of game build $build in $outManaged" -ForegroundColor Green
