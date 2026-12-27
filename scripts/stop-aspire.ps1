<#
.SYNOPSIS
    Stops the locally-running Aspire stack (AppHost + Dashboard + all 8 bounded-context
    .Api processes) so that the C# test suite can build without MSB file-lock errors.

.DESCRIPTION
    The xUnit / WebApplicationFactory tests don't need the Aspire stack, but the C# Dev
    Kit test runner builds the solution first. A running stack holds the
    bin\Debug\net11.0\*.exe / *.dll outputs open, so MSBuild can't overwrite them
    (MSB3027 / MSB3021 / MSB3026) and every test reports failed.

    Run this right before starting the C# test suite:

        pwsh ./scripts/stop-aspire.ps1
        # then run the tests in Dev Kit (or: dotnet test ...)

    It is idempotent: safe to run when nothing is up. Exit code 0 = no BEX
    processes remain (whether or not it had to stop any).

    NOTE: This only stops the BEX Aspire processes. It does not touch anything else
    you have running.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

# Exact process names (base name, no .exe) for this solution's Aspire stack.
$targetProcessNames = @(
    "BEX.AppHost",
    "Aspire.Dashboard",
    "Analytics.Api",
    "Compliance.Api",
    "OMS.Api",
    "Pricing.Api",
    "ReferenceData.Api",
    "Risk.Api",
    "Settlement.Api",
    "StrategyEngine.Api"
)

function Get-RunningMatches {
    # Returns the subset of $targetProcessNames that are currently running.
    $processes = Get-Process -Name $targetProcessNames -ErrorAction SilentlyContinue
    if ($processes) {
        return ($processes | Select-Object -ExpandProperty ProcessName -Unique)
    }
    return @()
}

$runningBefore = Get-RunningMatches

if ($runningBefore.Count -eq 0) {
    Write-Host "No BEX Aspire processes running. Nothing to stop." -ForegroundColor Green
    exit 0
}

Write-Host "Stopping BEX Aspire processes:" -ForegroundColor Cyan
$runningBefore | ForEach-Object { Write-Host "  - $_" }

# Stop by matching process name (covers all PIDs of that name).
Get-Process -Name $targetProcessNames -ErrorAction SilentlyContinue |
Stop-Process -ErrorAction SilentlyContinue -Confirm:$false

# Give the OS a moment to release the file handles on the bin\ outputs.
Start-Sleep -Seconds 2

$remaining = Get-RunningMatches

if ($remaining.Count -gt 0) {
    Write-Warning "Some processes are still running after the stop attempt: $($remaining -join ', ')"
    Write-Warning "If you just launched them, wait a moment and re-run; otherwise stop them manually."
    exit 1
}

Write-Host ""
Write-Host "All BEX Aspire processes stopped. bin\ outputs are unlocked." -ForegroundColor Green
Write-Host "You can now run the C# test suite." -ForegroundColor Green
exit 0
