#requires -Version 5.1

[CmdletBinding()]
param(
    [switch]$RunApp
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $projectRoot "ForgeCore.Nexus.sln"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK was not found. Run Setup-ForgeCore-Nexus-Development.ps1 first."
}

Push-Location $projectRoot
try {
    Write-Host "Restoring ForgeCore Nexus..." -ForegroundColor Cyan
    & dotnet restore $solution
    if ($LASTEXITCODE -ne 0) { throw "Restore failed with exit code $LASTEXITCODE." }

    Write-Host "Building ForgeCore Nexus..." -ForegroundColor Cyan
    & dotnet build $solution --configuration Debug --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }

    Write-Host "Testing ForgeCore Nexus..." -ForegroundColor Cyan
    & dotnet test $solution --configuration Debug --no-build
    if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }

    Write-Host "ForgeCore Nexus build and tests passed." -ForegroundColor Green

    if ($RunApp) {
        Write-Host "Launching ForgeCore Nexus..." -ForegroundColor Cyan
        & dotnet run --project "src/ForgeCore.Nexus.App/ForgeCore.Nexus.App.csproj" --no-build
        if ($LASTEXITCODE -ne 0) { throw "Application exited with code $LASTEXITCODE." }
    }
}
finally {
    Pop-Location
}
