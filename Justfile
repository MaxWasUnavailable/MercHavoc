set windows-shell := ["pwsh", "-NoLogo", "-NoProfile", "-Command"]

# List the recipes
default:
    @just --list

# Build everything and deploy the plugins into the game
build:
    dotnet build

# Build without touching the game folder
build-only:
    dotnet build -p:DeployToGame=false

# Run the unit tests
test:
    dotnet test -p:DeployToGame=false

# Decompile the game into .decomp/ (keeps the previous output for diffing)
decompile:
    pwsh tools/decompile.ps1

# Deploy into a free copy of the game, launch it and wait for BepInEx, holding the copy's lock
game-start owner="maintainer":
    pwsh tools/game.ps1 start -Owner {{owner}}

# Stop the game and release its copy
game-stop owner="maintainer":
    pwsh tools/game.ps1 stop -Owner {{owner}}

# Run debug channel commands in the owner's game and print their results: one, or several as "merc tab hub; wait 2; screenshot hub"
cmd line owner="maintainer":
    pwsh tools/game.ps1 send -Owner {{owner}} -Line "{{line}}"

# Show the locks and which games are running
game-status:
    pwsh tools/game.ps1 status

# Profile a fixed set of contracts in a copy of the game: artifacts/profile/<commit>.md and .json, with the pass mark
profile owner="profile":
    pwsh tools/profile.ps1 -Owner {{owner}}

# Cut a release on a clean main: tests, version stamps, commit, tag and artifacts/MercHavoc-<version>.zip (-DryRun changes nothing)
release version *flags:
    pwsh tools/release.ps1 -Version {{version}} {{flags}}

# Build Release from clean and write artifacts/MercHavoc-<version>.zip (default: the version in Directory.Build.props); changes no tracked file
package version="":
    pwsh tools/package.ps1 {{ if version == "" { "" } else { "-Version " + version } }}
