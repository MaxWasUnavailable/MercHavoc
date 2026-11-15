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
    dotnet test

# Decompile the game into .decomp/ (keeps the previous output for diffing)
decompile:
    pwsh tools/decompile.ps1

# Deploy, launch the game and wait for BepInEx, holding the session lock
game-start owner="maintainer":
    pwsh tools/game.ps1 start -Owner {{owner}}

# Stop the game and release the session lock
game-stop owner="maintainer":
    pwsh tools/game.ps1 stop -Owner {{owner}}

# Show the session lock and whether the game is running
game-status:
    pwsh tools/game.ps1 status
