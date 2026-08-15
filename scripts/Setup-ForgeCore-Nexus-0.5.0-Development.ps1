#requires -Version 5.1

[CmdletBinding()]
param(
    [bool]$InstallVisualStudio = $true,
    [bool]$InstallGit = $true,
    [bool]$InstallDotNet = $true,
    [bool]$InstallAvaloniaTemplates = $true
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$projectRoot = Split-Path -Parent $PSScriptRoot
$releaseName = "ForgeCore-Nexus-0.5.0"
$debugRoot = if (Test-Path "D:\") {
    Join-Path "D:\DEBUGGING LOGS" $releaseName
} else {
    Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)) "$releaseName\Debugging-Logs"
}
$artifactDir = Join-Path $debugRoot "Setup"
New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$log = Join-Path $artifactDir "$releaseName-Setup-$stamp.log"
$report = Join-Path $artifactDir "$releaseName-Setup-Report-$stamp.txt"

Start-Transcript -Path $log -Force | Out-Null

function Test-Command {
    param([Parameter(Mandatory)][string]$Name)
    return [bool](Get-Command $Name -ErrorAction SilentlyContinue)
}

function Refresh-ProcessPath {
    $machinePath = [Environment]::GetEnvironmentVariable("Path", "Machine")
    $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
    $env:Path = "$machinePath;$userPath"
}

function Install-WinGetPackage {
    param(
        [Parameter(Mandatory)][string]$Id,
        [Parameter(Mandatory)][string]$Name,
        [string]$Override = ""
    )

    if (-not (Test-Command "winget")) {
        throw "WinGet is unavailable. Install or update Microsoft App Installer, then rerun this script."
    }

    $arguments = @(
        "install", "--id", $Id, "--exact",
        "--accept-package-agreements",
        "--accept-source-agreements"
    )

    if ($Override) {
        $arguments += @("--override", $Override)
    }

    Write-Host "Installing $Name..." -ForegroundColor Cyan
    & winget @arguments

    if ($LASTEXITCODE -ne 0) {
        throw "$Name installation returned exit code $LASTEXITCODE. Review $log."
    }
}

try {
    Write-Host "ForgeCore Nexus development setup" -ForegroundColor Cyan
    Write-Host "Project folder: $projectRoot"

    if ($InstallGit -and -not (Test-Command "git")) {
        Install-WinGetPackage -Id "Git.Git" -Name "Git"
        Refresh-ProcessPath
    }

    $hasDotNet8 = $false
    if (Test-Command "dotnet") {
        $hasDotNet8 = [bool]((& dotnet --list-sdks) | Where-Object { $_ -match "^8\." })
    }

    if ($InstallDotNet -and -not $hasDotNet8) {
        Install-WinGetPackage -Id "Microsoft.DotNet.SDK.8" -Name ".NET 8 SDK"
        Refresh-ProcessPath
    }

    if ($InstallVisualStudio) {
        $vsWhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
        $hasManagedDesktop = $false

        if (Test-Path $vsWhere) {
            $installation = & $vsWhere -latest -products * -requires Microsoft.VisualStudio.Workload.ManagedDesktop -property installationPath
            $hasManagedDesktop = -not [string]::IsNullOrWhiteSpace(($installation | Select-Object -First 1))
        }

        if (-not $hasManagedDesktop) {
            Install-WinGetPackage `
                -Id "Microsoft.VisualStudio.2022.Community" `
                -Name "Visual Studio 2022 Community with .NET desktop development" `
                -Override "--wait --passive --norestart --add Microsoft.VisualStudio.Workload.ManagedDesktop --includeRecommended"
        }
    }

    if ($InstallAvaloniaTemplates) {
        if (-not (Test-Command "dotnet")) {
            throw ".NET is not available in this PowerShell session. Restart PowerShell and rerun the script."
        }

        Write-Host "Installing or updating Avalonia templates..." -ForegroundColor Cyan
        & dotnet new install Avalonia.Templates --force
        if ($LASTEXITCODE -ne 0) {
            throw "Avalonia template installation returned exit code $LASTEXITCODE."
        }
    }

    $gitVersion = if (Test-Command "git") { & git --version } else { "Not detected" }
    $dotNetSdks = if (Test-Command "dotnet") { (& dotnet --list-sdks) -join [Environment]::NewLine } else { "Not detected" }
    $avaloniaTemplates = if (Test-Command "dotnet") {
        ((& dotnet new list avalonia 2>$null) | Out-String).Trim()
    } else {
        "Not detected"
    }

    @(
        "ForgeCore Nexus 0.5.0 development setup report"
        "Generated: $(Get-Date -Format o)"
        "Project folder: $projectRoot"
        ""
        "Git:"
        $gitVersion
        ""
        ".NET SDKs:"
        $dotNetSdks
        ""
        "Avalonia templates:"
        $avaloniaTemplates
    ) | Set-Content -Path $report -Encoding UTF8

    Write-Host ""
    Write-Host "ForgeCore Nexus development setup completed." -ForegroundColor Green
    Write-Host "Report: $report"
    Write-Host "Log: $log"
    Write-Host ""
    Write-Host "Next: run Verify-ForgeCore-Nexus-0.5.0-Development.ps1"
}
catch {
    Write-Host ""
    Write-Host "SETUP FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Log: $log" -ForegroundColor Yellow
    exit 1
}
finally {
    try { Stop-Transcript | Out-Null } catch {}
}
