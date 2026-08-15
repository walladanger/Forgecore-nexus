#requires -Version 5.1

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Test-Command {
    param([Parameter(Mandatory)][string]$Name)
    return [bool](Get-Command $Name -ErrorAction SilentlyContinue)
}

$checks = [System.Collections.Generic.List[object]]::new()

function Add-Check {
    param(
        [Parameter(Mandatory)][string]$Component,
        [Parameter(Mandatory)][bool]$Passed,
        [Parameter(Mandatory)][string]$Details
    )

    $checks.Add([pscustomobject]@{
        Component = $Component
        Status = if ($Passed) { "PASS" } else { "FAIL" }
        Details = $Details
    })
}

$hasGit = Test-Command "git"
Add-Check -Component "Git" -Passed $hasGit -Details $(if ($hasGit) { (& git --version) } else { "git command not found" })

$hasDotNet = Test-Command "dotnet"
$dotNet8 = $false
$sdkDetails = "dotnet command not found"
if ($hasDotNet) {
    $sdks = @(& dotnet --list-sdks)
    $dotNet8 = [bool]($sdks | Where-Object { $_ -match "^8\." })
    $sdkDetails = $sdks -join "; "
}
Add-Check -Component ".NET 8 SDK" -Passed $dotNet8 -Details $sdkDetails

$hasAvalonia = $false
$avaloniaDetails = "Cannot check without dotnet"
if ($hasDotNet) {
    $templateOutput = ((& dotnet new list avalonia 2>$null) | Out-String).Trim()
    $hasAvalonia = $templateOutput -match "avalonia"
    $avaloniaDetails = if ($hasAvalonia) { "Avalonia templates detected" } else { "Avalonia templates not detected" }
}
Add-Check -Component "Avalonia templates" -Passed $hasAvalonia -Details $avaloniaDetails

$vsWhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
$hasVisualStudio = $false
$visualStudioDetails = "Visual Studio installation locator not found"
if (Test-Path $vsWhere) {
    $installationPath = & $vsWhere -latest -products * -requires Microsoft.VisualStudio.Workload.ManagedDesktop -property installationPath
    $selectedPath = $installationPath | Select-Object -First 1
    $hasVisualStudio = -not [string]::IsNullOrWhiteSpace($selectedPath)
    $visualStudioDetails = if ($hasVisualStudio) { $selectedPath } else { ".NET desktop development workload not detected" }
}
Add-Check -Component "Visual Studio 2022" -Passed $hasVisualStudio -Details $visualStudioDetails

$checks | Format-Table -AutoSize

$failed = @($checks | Where-Object { $_.Status -eq "FAIL" })
if ($failed.Count -gt 0) {
    Write-Host ""
    Write-Host "$($failed.Count) prerequisite check(s) failed. Run Setup-ForgeCore-Nexus-0.5.0-Development.ps1 again." -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "All ForgeCore Nexus development prerequisites passed." -ForegroundColor Green
Write-Host "You are ready to run Build-Package-ForgeCore-Nexus-0.5.0.ps1. Visual Studio is optional."
