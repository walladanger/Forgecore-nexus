[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$RunApp
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$version = '0.5.1'
$releaseName = "ForgeCore-Nexus-$version"
$projectRoot = Split-Path -Parent $PSScriptRoot
$releaseRoot = Split-Path -Parent $projectRoot
$artifactRoot = Join-Path $releaseRoot 'Artifacts'
$publishRoot = Join-Path $artifactRoot "$releaseName-Windows-x64"
$zipPath = Join-Path $artifactRoot "$releaseName-Windows-x64.zip"
$hashPath = "$zipPath.sha256"
$solution = Join-Path $projectRoot 'ForgeCore.Nexus.sln'
$appProject = Join-Path $projectRoot 'src\ForgeCore.Nexus.App\ForgeCore.Nexus.App.csproj'
$expectedExecutable = Join-Path $publishRoot "$releaseName.exe"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 8 SDK is required. Run Setup-ForgeCore-Nexus-0.5.1-Development.ps1 first.'
}

$installedSdks = & dotnet --list-sdks
if (-not ($installedSdks | Select-String -Pattern '^8\.')) {
    throw '.NET 8 SDK was not detected.'
}

New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null
if (Test-Path $publishRoot) {
    Remove-Item -LiteralPath $publishRoot -Recurse -Force
}
if (Test-Path $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
if (Test-Path $hashPath) {
    Remove-Item -LiteralPath $hashPath -Force
}

Push-Location $projectRoot
try {
    & dotnet restore $solution
    if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

    & dotnet build $solution --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed.' }

    if (-not $SkipTests) {
        & dotnet test $solution --configuration Release --no-build --logger 'trx' --results-directory (Join-Path $artifactRoot 'TestResults')
        if ($LASTEXITCODE -ne 0) { throw 'One or more tests failed.' }
    }

    & dotnet publish $appProject --configuration Release --runtime win-x64 --self-contained true --output $publishRoot -p:PublishSingleFile=false
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
}
finally {
    Pop-Location
}

if (-not (Test-Path $expectedExecutable)) {
    throw "Expected executable was not created: $expectedExecutable"
}

Copy-Item (Join-Path $projectRoot 'README.md') $publishRoot -Force
Copy-Item (Join-Path $projectRoot 'VERSION') $publishRoot -Force
Copy-Item (Join-Path $projectRoot 'docs') (Join-Path $publishRoot 'docs') -Recurse -Force
Compress-Archive -Path (Join-Path $publishRoot '*') -DestinationPath $zipPath -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath $hashPath -Value "$hash  $([System.IO.Path]::GetFileName($zipPath))" -Encoding ascii

Write-Host "Build complete: $expectedExecutable" -ForegroundColor Green
Write-Host "Package: $zipPath" -ForegroundColor Green
Write-Host "SHA-256: $hash" -ForegroundColor Green

if ($RunApp) {
    Start-Process -FilePath $expectedExecutable -WorkingDirectory $publishRoot
}
