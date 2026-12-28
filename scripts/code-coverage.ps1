#Requires -Version 7
# code-coverage.ps1 — run the full C# MTP test suite with native MTP v2 code coverage
# and merge the per-project Cobertura reports into one global number for the src/ assemblies.
#
# Usage:
#   pwsh scripts/code-coverage.ps1              # Debug, full suite
#   pwsh scripts/code-coverage.ps1 -Configuration Release
#   pwsh scripts/code-coverage.ps1 -Projects Risk Settlement   # subset by test project name (prefix match)
#   pwsh scripts/code-coverage.ps1 -IncludeGenerated           # count generated/source-generator lines too
#
# Output:
#   artifacts/coverage/<Project>.cobertura.xml  raw per-project reports (gitignored)
#   console summary: global lines/branches covered across src/**, plus a per-context breakdown.
#                   Generated code (obj/**, *.generated.cs) is excluded from the summary by
#                   default — see Test-GeneratedSourcePath below for why.
#
# Requires: the test projects reference Microsoft.Testing.Extensions.CodeCoverage
# (MTP v2 native coverage — not the VSTest-only Coverlet.collector; the test projects are
# pure MTP executables and the VSTest bridge cannot load them).

[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [string[]]$Projects,

    # Re-admit generated/source-generator lines that are skipped by default.
    [switch]$IncludeGenerated
)

# ---- what counts as generated code -----------------------------------------
# The collector instruments every assembly the run loads and reports lines at their
# SOURCE path, which includes source-generator output compiled out of obj/.
# AddOpenApi() makes Microsoft.AspNetCore.OpenApi emit OpenApiXmlCommentSupport
# .generated.cs (~244 lines) into each of the eight Api projects: 1 952 line records
# in a full-suite report — 16 of them executed. That is machine-emitted XML-comment
# plumbing nobody wrote and no test drives, so it only ever drags the Api numbers
# down (in one run it pulled the suite from 52.65% to 42.33%). It is therefore
# dropped from the merged numbers; the raw Cobertura reports stay untouched.
function Test-GeneratedSourcePath([string]$path) {
    $p = $path -replace '\\', '/'
    return $p -match '\.generated\.cs$' -or $p -match '\.g\.cs$' -or $p -match '/(obj|gen)/'
}

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
Push-Location $repo
try {
    # ---- discover test projects -------------------------------------------------
    $testProjects = Get-ChildItem "tests\*\*.csproj" | ForEach-Object { $_.FullName }
    if ($Projects) {
        $testProjects = $testProjects | Where-Object { $p = $_ -replace '.*\\', '' -replace '\.csproj$', '' ;
            ($Projects | Where-Object { $p -like "*$_*" }) -ne $null }
    }
    if (-not $testProjects) { throw "No test projects matched (projects: $($Projects -join ', '))" }

    $outDir = Join-Path $repo "artifacts/coverage"
    if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
    New-Item -ItemType Directory -Path $outDir | Out-Null

    # ---- run each project with coverage, capture its Cobertura file ------------
    # Merge state: key = "file|line" -> @{ Hit=[bool]; BTot=[int]; BCov=[int] }
    # Branch data in these reports arrives as per-line condition-coverage="NN% (X/Y)"
    # attributes on lines with branch="True" — the MTP Cobertura writer emits no
    # <branch> child elements, so BTot/BCov are merged from that attribute.
    $lines = @{}
    $failCount = 0
    $skippedGenerated = 0

    foreach ($cs in $testProjects) {
        $name = (Split-Path $cs -Parent) | Split-Path -Leaf
        $artifact = Join-Path $outDir "$name.cobertura.xml"
        $outFile = Join-Path $outDir "$name.results.txt"
        $errFile = Join-Path $outDir "$name.error.txt"

        Write-Host "`n== $name ($Configuration) ==" -ForegroundColor Cyan
        $proc = Start-Process -FilePath "dotnet" -ArgumentList @(
            "test", $cs, "-c", $Configuration, "--no-logo",
            "--coverage", "--coverage-output-format", "cobertura",
            "--coverage-output", $artifact) `
            -NoNewWindow -PassThru -RedirectStandardOutput $outFile `
            -RedirectStandardError $errFile
        $proc.WaitForExit() | Out-Null
        $exit = $proc.ExitCode
        $resultText = if (Test-Path $outFile) { Get-Content $outFile -Raw } else { "" }

        if ($exit -ne 0 -or -not (Test-Path $artifact)) {
            Write-Warning "$name test run failed (exit $exit, no report) — its coverage was not merged."
            $failCount++
            if ($resultText) { Write-Host $resultText }
            continue
        }

        # ---- merge this project's report into the global map -------------------
        [xml]$x = Get-Content $artifact
        foreach ($line in $x.GetElementsByTagName("line")) {
            $cls = $line.ParentNode.ParentNode          # line -> lines -> class
            $file = $cls.GetAttribute("filename")
            if (-not $file) { continue }
            if (-not $IncludeGenerated -and (Test-GeneratedSourcePath $file)) {
                $skippedGenerated++
                continue
            }
            $key = "$file|$($line.number)"
            $hit = [int]$line.hits -gt 0
            if (-not $lines.ContainsKey($key)) {
                $lines[$key] = @{ Hit = $false; BTot = 0; BCov = 0 }
            }
            $entry = $lines[$key]
            $entry.Hit = $entry.Hit -or $hit
            if ($line.GetAttribute("branch") -eq "True") {
                # condition-coverage="NN% (X/Y)": Y is a source property (identical in
                # every report); X is how many conditions this report's tests covered.
                # Merging takes best-per-line (a lower bound on true global coverage).
                $m = [regex]::Match($line.GetAttribute("condition-coverage"), '\((\d+)/(\d+)\)')
                if ($m.Success) {
                    $entry.BTot = [math]::Max($entry.BTot, [int]$m.Groups[2].Value)
                    $entry.BCov = [math]::Max($entry.BCov, [int]$m.Groups[1].Value)
                }
            }
        }
        Write-Host "   ok — merged report ($($x.GetElementsByTagName('line').Count) line records)."
    }

    # ---- compute the global numbers over src/** --------------------------------
    $srcLines = $lines.Keys | Where-Object { $_ -like "*\src\*" -or $_ -like "*/src/*" }
    $tot = @($srcLines).Count
    $covered = @($srcLines | Where-Object { $lines[$_].Hit }).Count
    $bTot = 0; $bHit = 0
    foreach ($k in $srcLines) {
        $bTot += $lines[$k].BTot
        $bHit += $lines[$k].BCov
    }

    Write-Host ""
    Write-Host "================ CODE COVERAGE (src/**) ================" -ForegroundColor Green
    if ($skippedGenerated) {
        Write-Host ("  (skipped {0} generated/source-generator line records — obj/** and *.generated.cs," -f $skippedGenerated)
        Write-Host "   e.g. each Api project's OpenApiXmlCommentSupport.generated.cs; pass -IncludeGenerated to keep them)"
    }
    if ($tot -eq 0) {
        Write-Host "No src/ lines found in coverage reports (nothing merged?)." -ForegroundColor Yellow
    }
    else {
        $linePercentage = [math]::Round(100.0 * $covered / $tot, 2)
        $branchPercentage = if ($bTot) { [math]::Round(100.0 * $bHit / $bTot, 2) } else { 0 }
        Write-Host ("  Lines  : {0}/{1}  ({2}%)" -f $covered, $tot, $linePercentage)
        Write-Host ("  Branches: {0}/{1}  ({2}%)" -f $bHit, $bTot, $branchPercentage)

        # per-context breakdown: the two path segments after \src\
        Write-Host "`n  Per-context (lines covered / total):" -ForegroundColor Green
        $byCtx = [ordered]@{}
        foreach ($k in $srcLines) {
            $m = [regex]::Match($k, '[/\\]src[/\\]([^/\\|]+[/\\][^/\\|]+)')
            $ctx = if ($m.Success) { $m.Groups[1].Value } else { "(other)" }
            if (-not $byCtx.Contains($ctx)) { $byCtx[$ctx] = @{ Cov = 0; Tot = 0 } }
            $byCtx[$ctx].Tot++
            if ($lines[$k].Hit) { $byCtx[$ctx].Cov++ }
        }
        $byCtx.GetEnumerator() | Sort-Object { - $_.Value.Cov / [math]::Max(1, $_.Value.Tot) } | ForEach-Object {
            $pct = [math]::Round(100.0 * $_.Value.Cov / [math]::Max(1, $_.Value.Tot), 1)
            Write-Host ("    {0,-42} {1,4}/{2,-4} {3,5}%" -f $_.Key, $_.Value.Cov, $_.Value.Tot, $pct)
        }
    }

    if ($failCount) {
        Write-Host "`n$failCount project(s) failed; merged numbers reflect the successful subset only." -ForegroundColor Yellow
    }
    Write-Host "`nRaw reports: $outDir"
}
finally {
    Pop-Location
}
