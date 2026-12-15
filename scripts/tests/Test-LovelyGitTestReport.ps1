$ErrorActionPreference = 'Stop'
$reader = Join-Path (Split-Path -Parent $PSScriptRoot) 'Show-LovelyGitTestReport.ps1'
$report = Join-Path ([IO.Path]::GetTempPath()) "lovelygit-report-$([guid]::NewGuid()).trx"

function Assert-ReportOutcome {
    param([string] $ExpectedError, [string[]] $ExpectedLines)

    $output = [Collections.Generic.List[string]]::new()
    $failure = $null
    try {
        & $reader -Report $report 6>&1 | ForEach-Object { $output.Add($_.ToString()) }
    } catch {
        $failure = $_.Exception.Message
    }
    if ([string]$failure -ne $ExpectedError) {
        throw "Unexpected report result '$failure' for $ExpectedError"
    }
    foreach ($expected in $ExpectedLines) {
        if (-not $output.Contains($expected)) {
            throw "Missing report line '$expected' in $output"
        }
    }
}

function Write-FixtureReport {
    param([int] $Total, [int] $Passed, [int] $Failed, [string] $Outcome)
    @"
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
    <Results>
        <UnitTestResult testName="Example.α" outcome="$Outcome">
            <Output>
                <ErrorInfo><Message>Wrong value</Message><StackTrace>At line 8</StackTrace></ErrorInfo>
                <StdOut>Time 83 ms</StdOut>
            </Output>
        </UnitTestResult>
    </Results>
    <ResultSummary><Counters total="$Total" passed="$Passed" failed="$Failed" /></ResultSummary>
</TestRun>
"@ | Set-Content -LiteralPath $report -Encoding UTF8
}

try {
    $reject = 'The backend gate requires a non-empty run with every test passing.'
    Assert-ReportOutcome "VSTest did not produce the expected report at $report."
    Write-FixtureReport 1 1 0 Passed
    Assert-ReportOutcome '' @('Backend tests - 1 passed, 0 failed, 1 total', "Report saved to $report")
    Write-FixtureReport 1 0 1 Failed
    Assert-ReportOutcome $reject @('Example.α - Failed', 'Wrong value', 'At line 8', 'Time 83 ms')
    Write-FixtureReport 1 0 0 NotExecuted
    Assert-ReportOutcome $reject @('Example.α - NotExecuted')
    '<TestRun><ResultSummary><Counters total="0" passed="0" failed="0" /></ResultSummary></TestRun>' |
        Set-Content -LiteralPath $report -Encoding UTF8
    Assert-ReportOutcome $reject
    Write-Host 'PASS - missing, complete, failed, skipped and empty test reports'
} finally {
    if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report -Force }
}
