param([Parameter(Mandatory)] [string] $Report)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Report -PathType Leaf)) {
    throw "VSTest did not produce the expected report at $Report."
}

$run = ([xml](Get-Content -LiteralPath $Report -Raw -Encoding UTF8)).TestRun
$counts = $run.ResultSummary.Counters
Write-Host "Backend tests - $($counts.passed) passed, $($counts.failed) failed, $($counts.total) total"
Write-Host "Report saved to $Report"
foreach ($test in $run.Results.UnitTestResult) {
    if ($test.outcome -eq 'Passed') { continue }
    Write-Host "$($test.testName) - $($test.outcome)"
    Write-Host $test.Output.ErrorInfo.Message
    Write-Host $test.Output.ErrorInfo.StackTrace
    if ($test.Output.StdOut) { Write-Host $test.Output.StdOut }
}

if (-not $counts -or [int]$counts.total -eq 0 -or $counts.total -ne $counts.passed) {
    throw 'The backend gate requires a non-empty run with every test passing.'
}
