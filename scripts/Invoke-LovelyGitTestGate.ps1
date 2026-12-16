param(
    [ValidateRange(1, 3600)] [int] $TimeoutSeconds = 90,
    [switch] $Coverage,
    [switch] $PrewarmPerformanceTemplates,
    [Parameter(ValueFromRemainingArguments)] [string[]] $AdditionalArguments
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $PSScriptRoot 'ProcessSafety.psm1') -Force

$solution = Join-Path $repoRoot 'LovelyGit.slnx'
$testOutput = Join-Path $repoRoot 'LovelyGit.Tests\bin\Debug\net10.0'
$testAssembly = Join-Path $testOutput 'LovelyGit.Tests.dll'
$localReport = $null
$useDotNetTest = $Coverage -or $AdditionalArguments.Count -gt 0
$arguments = @('test', $solution)
if ($Coverage) {
    $arguments += @(
        '--settings', (Join-Path $repoRoot 'coverlet.runsettings'),
        '--collect:XPlat Code Coverage',
        '--results-directory', (Join-Path $repoRoot 'artifacts\coverage\backend')
    )
}
if ($AdditionalArguments) {
    $arguments += $AdditionalArguments
}

# A filtered run can finish before unrelated Git seeds are ready. Build
# fixtures on demand there unless the caller selected the benchmark suite.
$filtered = $AdditionalArguments -match '^--filter($|=)'
$env:LOVELYGIT_PREWARM_PERFORMANCE_TEMPLATES = if ($PrewarmPerformanceTemplates -or !$filtered) { '1' } else { '0' }
$gateTimer = [Diagnostics.Stopwatch]::StartNew()
if ($useDotNetTest) {
    $exitCode = Invoke-KillOnCloseProcess `
        -FilePath 'dotnet' `
        -ArgumentList $arguments `
        -WorkingDirectory $repoRoot `
        -TimeoutSeconds $TimeoutSeconds
} else {
    $exitCode = Invoke-KillOnCloseProcess `
        -FilePath 'dotnet' `
        -ArgumentList @('build', $solution, '--verbosity', 'quiet') `
        -WorkingDirectory $repoRoot `
        -TimeoutSeconds $TimeoutSeconds
    if ($exitCode -eq 0) {
        $results = Join-Path $repoRoot 'artifacts/tests'
        $file = "backend-$([Guid]::NewGuid().ToString('N')).trx"
        $localReport = Join-Path $results $file
        $remainingSeconds = [Math]::Max(
            1,
            [Math]::Floor($TimeoutSeconds - $gateTimer.Elapsed.TotalSeconds))
        $exitCode = Invoke-KillOnCloseProcess `
            -FilePath 'dotnet' `
            -ArgumentList @(
                'vstest',
                $testAssembly,
                "/TestAdapterPath:$testOutput",
                "/ResultsDirectory:$results",
                "/Logger:trx;LogFileName=$file",
                '/Logger:console;verbosity=minimal') `
            -WorkingDirectory $repoRoot `
            -TimeoutSeconds $remainingSeconds
    }
}

$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
foreach ($directory in Get-ChildItem -LiteralPath $tempRoot -Directory `
        -Filter 'lovelygit-template-process-*') {
    $resolved = [IO.Path]::GetFullPath($directory.FullName)
    if (-not $resolved.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) {
        continue
    }
    try {
        $owner = Get-Content (Join-Path $resolved '.owner') -Raw -ErrorAction SilentlyContinue
        $ownerParts = @($owner -split '\|')
        $ownerActive = $false
        if (-not [string]::IsNullOrWhiteSpace($owner)) {
            if ($ownerParts.Count -ne 2) {
                $ownerActive = $true
            } else {
                try {
                    $ownerProcess = Get-Process -Id ([int]$ownerParts[0]) `
                        -ErrorAction SilentlyContinue
                    $ownerActive = $null -ne $ownerProcess -and `
                        $ownerProcess.StartTime.ToUniversalTime().Ticks -eq [long]$ownerParts[1]
                } catch {
                    $ownerActive = $true
                }
            }
        }
        if ($ownerActive) {
            continue
        }
        try {
            [IO.Directory]::Delete($resolved, $true)
        } catch [UnauthorizedAccessException] {
            foreach ($file in [IO.Directory]::EnumerateFiles(
                    $resolved, '*', [IO.SearchOption]::AllDirectories)) {
                [IO.File]::SetAttributes($file, [IO.FileAttributes]::Normal)
            }
            [IO.Directory]::Delete($resolved, $true)
        }
    } catch [IO.IOException] {
        Write-Warning "Could not reclaim test template root $resolved."
    } catch [UnauthorizedAccessException] {
        Write-Warning "Could not reclaim test template root $resolved."
    }
}
if ($localReport) {
    & (Join-Path $PSScriptRoot 'Show-LovelyGitTestReport.ps1') -Report $localReport
}
if ($exitCode -ne 0) {
    throw "The LovelyGit backend test gate failed with exit code $exitCode."
}
