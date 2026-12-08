# Runs the EditMode tests of this Unity project from the command line and prints a summary.
#
# Usage (from the repository root):
#   run-tests.bat                 double-click, or run all EditMode tests
#   run-tests.bat F01             only tests marked [Category("F01")]
#   run-tests.bat -Coverage       also measure line coverage of Buckwheat.Core (needs the Code Coverage package)
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-tests.ps1 [Category]
#                                 same, without the "press any key" at the end (used by Claude and the Git hook)
#
# Exit code: 0 = all tests passed, 1 = at least one test failed,
#            2 = tests could not run (Unity not found, project open in Unity, compile error).
#
# Unity path: the Unity Hub default for 6000.3.28f1. If Unity is installed somewhere else,
# set the environment variable UNITY_EXE to the full path of Unity.exe.

param([string]$Category = "", [switch]$Coverage)

$unityVersion = "6000.3.28f1"
$projectPath  = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$unityExe     = if ($env:UNITY_EXE) { $env:UNITY_EXE } else { "C:\Program Files\Unity\Hub\Editor\$unityVersion\Editor\Unity.exe" }
$outDir       = Join-Path $projectPath "TestResults"
$resultsFile  = Join-Path $outDir "editmode-results.xml"
$logFile      = Join-Path $outDir "editmode-log.txt"
$coverageDir  = Join-Path $outDir "coverage"

# 1. Checks before starting Unity
if (-not (Test-Path $unityExe)) {
    Write-Host "Unity $unityVersion not found at: $unityExe" -ForegroundColor Red
    Write-Host "Install it with Unity Hub, or set the environment variable UNITY_EXE to the path of Unity.exe."
    exit 2
}
if (-not (Test-Path (Join-Path $projectPath "ProjectSettings\ProjectVersion.txt"))) {
    Write-Host "No Unity project found in $projectPath" -ForegroundColor Red
    exit 2
}
$lockFile = Join-Path $projectPath "Temp\UnityLockfile"
if (Test-Path $lockFile) {
    try {
        $stream = [System.IO.File]::Open($lockFile, 'Open', 'ReadWrite', 'None')
        $stream.Close()
    } catch {
        Write-Host "The project is open in the Unity Editor. Unity cannot open it twice." -ForegroundColor Yellow
        Write-Host "Close Unity and run this again, or run the tests inside Unity: Window > General > Test Runner > EditMode > Run All."
        exit 2
    }
}

New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Remove-Item $resultsFile -ErrorAction SilentlyContinue

# 2. Run Unity without a window (-batchmode). -quit must not be used with -runTests.
$unityArgs = @(
    "-batchmode",
    "-projectPath", "`"$projectPath`"",
    "-runTests",
    "-testPlatform", "EditMode",
    "-testResults", "`"$resultsFile`"",
    "-logFile", "`"$logFile`""
)
if ($Category) { $unityArgs += @("-testCategory", "`"$Category`"") }
if ($Coverage) {
    # Code Coverage package (com.unity.testtools.codecoverage). Only Buckwheat.Core counts towards the 80% target.
    $unityArgs += @(
        "-debugCodeOptimization",
        "-enableCodeCoverage",
        "-coverageResultsPath", "`"$coverageDir`"",
        "-coverageOptions", "`"generateHtmlReport;assemblyFilters:+Buckwheat.Core;pathFilters:-**/Tests/**`""
    )
}

$what = if ($Category) { "EditMode tests in category $Category" } else { "all EditMode tests" }
Write-Host "Running $what. This takes 1-3 minutes, Unity runs in the background without a window..."
$process = Start-Process -FilePath $unityExe -ArgumentList $unityArgs -Wait -PassThru

# 3. No results file = Unity could not run the tests (almost always a compile error)
if (-not (Test-Path $resultsFile)) {
    Write-Host ""
    Write-Host "Unity did not write a results file (Unity exit code $($process.ExitCode))." -ForegroundColor Red
    Write-Host "This usually means the code does not compile. First errors from the log:"
    if (Test-Path $logFile) {
        Select-String -Path $logFile -Pattern "error CS" | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" }
    }
    Write-Host "Full log: $logFile"
    exit 2
}

# 4. Read the results (NUnit XML) and print a summary
[xml]$xml = Get-Content $resultsFile -Raw
$run = $xml.'test-run'
Write-Host ""
Write-Host ("Total {0}   Passed {1}   Failed {2}   Skipped {3}" -f $run.total, $run.passed, $run.failed, $run.skipped)

if ([int]$run.total -eq 0) {
    Write-Host "No tests found$(if ($Category) { " in category $Category" })." -ForegroundColor Yellow
    exit 0
}

$failedTests = $xml.SelectNodes("//test-case[@result='Failed']")
foreach ($test in $failedTests) {
    Write-Host "FAILED  $($test.fullname)" -ForegroundColor Red
    $message = $test.SelectSingleNode("failure/message")
    if ($message) { Write-Host "        $($message.InnerText.Trim())" }
}

if ($failedTests.Count -gt 0 -or [int]$run.failed -gt 0) {
    Write-Host ""
    Write-Host "Tests failed. Fix them before you push." -ForegroundColor Red
    Write-Host "Details: $resultsFile"
    exit 1
}

Write-Host "All tests passed." -ForegroundColor Green
if ($Coverage) {
    $report = Get-ChildItem -Path $coverageDir -Filter "index.html" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($report) {
        Write-Host "Coverage report: $($report.FullName)  (target: line coverage of Buckwheat.Core >= 80%)"
    } else {
        Write-Host "No coverage report found. Is the Code Coverage package installed?" -ForegroundColor Yellow
    }
}
exit 0
