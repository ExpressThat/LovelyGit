param(
    [Parameter(Mandatory)]
    [ValidateSet('Coverage', 'Performance')]
    [string] $Suite
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$gate = Join-Path $PSScriptRoot 'Invoke-LovelyGitTestGate.ps1'
& (Join-Path $PSScriptRoot 'Test-LovelyGitSessionHealth.ps1')
if ($LASTEXITCODE -gt 0) { throw 'Resolve the session health issues before testing.' }

# Keep the filters complementary. Coverlet probes change timing and allocation counts.
$coverage = $Suite -eq 'Coverage'
if ($coverage) {
    $filter = 'FullyQualifiedName!~PerformanceTests&Category!=Performance'
} else {
    $filter = 'FullyQualifiedName~PerformanceTests|Category=Performance'
}

$results = Join-Path $repoRoot 'artifacts/coverage/backend'
$file = "$Suite-$([guid]::NewGuid().ToString('N')).trx"
$arguments = @('--filter', $filter, '--logger', "trx;LogFileName=$file")
if (-not $coverage) {
    $arguments += @('--configuration', 'Release', '--results-directory', $results)
}

try {
    & $gate -Coverage:$coverage -PrewarmPerformanceTemplates:(!$coverage) `
        -TimeoutSeconds 300 -AdditionalArguments $arguments
} finally {
    $report = Join-Path $results $file
    if (Test-Path -LiteralPath $report) {
        $run = ([xml](Get-Content -LiteralPath $report -Raw)).TestRun
        $counts = $run.ResultSummary.Counters
        Write-Host "$Suite - $($counts.passed) passed, $($counts.failed) failed, $($counts.total) total"
        foreach ($test in $run.Results.UnitTestResult) {
            if ($test.outcome -ne 'Passed') {
                Write-Host "$($test.testName) - $($test.outcome)"
                Write-Host $test.Output.ErrorInfo.Message
                Write-Host $test.Output.ErrorInfo.StackTrace
                if (-not $coverage -and $test.Output.StdOut) {
                    Write-Host $test.Output.StdOut
                }
            }
        }
    }
}

if (-not $counts -or [int]$counts.total -eq 0 -or $counts.total -ne $counts.passed) {
    throw "The $Suite suite must execute and pass all selected tests."
}
