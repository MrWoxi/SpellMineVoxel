#requires -Version 7.0
# Run from a closed working copy on Windows with an activated Unity Editor.
[CmdletBinding()]
param([string] $EditorPath = $env:UNITY_EDITOR_PATH)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$lock = Join-Path $project 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    # A stale file can survive a shutdown. Never delete or override an active lock.
    try { [IO.File]::Open($lock, 'Open', 'Read', 'None').Dispose() }
    catch { throw "Unity has a lock on $project. Close this project or use a separate checkout." }
}

$versionFile = Join-Path $project 'ProjectSettings/ProjectVersion.txt'
$version = (Get-Content -LiteralPath $versionFile -Raw | ConvertFrom-StringData -Delimiter ':').m_EditorVersion
if (-not $version) { throw "Missing m_EditorVersion in $versionFile" }
if (-not $EditorPath) {
    $EditorPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) {
    throw "Unity $version not found. Set UNITY_EDITOR_PATH to its Unity.exe."
}
$editor = Get-Item -LiteralPath $EditorPath
if ($editor.VersionInfo.ProductVersion.Split('_')[0] -ne $version) {
    throw "Expected Unity $version, found $($editor.VersionInfo.ProductVersion) at $EditorPath."
}

# Separate runs prevent old XML or HTML files from masking a failed invocation.
$runId = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$outDir = (New-Item -ItemType Directory -Path (Join-Path $project "TestResults/$runId")).FullName
$testXml = Join-Path $outDir 'EditMode.xml'
$coverageDir = Join-Path $outDir 'Coverage'
$logFile = Join-Path $outDir 'Editor.log'
Write-Host "Unity $version | EditMode | SpellMine | $outDir"

# Unity Test Framework exits after the run. Adding -quit can stop it too early.
$start = [System.Diagnostics.ProcessStartInfo]::new($editor.FullName)
$start.UseShellExecute = $false
$start.WorkingDirectory = $project
$start.WindowStyle = 'Hidden'
$arguments = @(
    '-batchmode', '-nographics', '-projectPath', $project, '-logFile', $logFile,
    '-runTests', '-testPlatform', 'EditMode', '-testCategory', 'SpellMine', '-testResults', $testXml,
    '-enableCodeCoverage', '-coverageResultsPath', $coverageDir,
    '-coverageOptions', 'assemblyFilters:+Assembly-CSharp;generateHtmlReport;generateAdditionalReports'
)
foreach ($arg in $arguments) { $start.ArgumentList.Add($arg) }
$process = [System.Diagnostics.Process]::Start($start)
try {
    $process.WaitForExit()
    $exitCode = $process.ExitCode
} finally {
    $process.Dispose()
}

if (-not (Test-Path -LiteralPath $testXml -PathType Leaf)) {
    throw "No EditMode.xml produced (Unity exit code $exitCode). See $logFile."
}
[xml]$result = Get-Content -LiteralPath $testXml -Raw
$cases = $result.SelectNodes('/test-run//test-case')
$passed = $result.SelectNodes('/test-run//test-case[@result="Passed"]').Count
$summary = @("### Unity $version — SpellMine EditMode", "", "Passed: $passed / $($cases.Count). Unity exit code: $exitCode.")
$issues = @()
if ($exitCode -ne 0 -or $cases.Count -eq 0 -or $passed -ne $cases.Count -or $result.'test-run'.result -ne 'Passed') {
    $issues += 'Unity failed, no tests were discovered, or some tests did not pass.'
}

$files = Get-ChildItem -LiteralPath $outDir -File -Recurse
$html = $files | Where-Object { $_.Name -in 'index.htm','index.html' -and $_.Length -gt 0 } | Select-Object -First 1
$cobertura = $files | Where-Object Name -eq 'Cobertura.xml' | Select-Object -First 1
if ($html -and $cobertura) {
    [xml]$coverage = Get-Content -LiteralPath $cobertura.FullName -Raw
    $total = [long]$coverage.coverage.'lines-valid'
    $covered = [long]$coverage.coverage.'lines-covered'
    if ($total -gt 0 -and $covered -gt 0 -and $covered -le $total) {
        $summary += "Assembly-CSharp line coverage: $covered / $total ($([math]::Round(100.0 * $covered / $total, 2))%)."
        $summary += "HTML: $([IO.Path]::GetRelativePath($outDir, $html.FullName))"
    } else {
        $issues += 'No valid covered lines found in Cobertura.xml.'
    }
} else {
    $issues += 'Missing coverage HTML or Cobertura.xml. Check com.unity.testtools.codecoverage and Editor.log.'
}
$summary += $issues
$summary | Set-Content -LiteralPath (Join-Path $outDir 'Summary.md') -Encoding utf8
if ($env:GITHUB_STEP_SUMMARY) { $summary | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8 }
$summary | Write-Output
if ($issues.Count) { throw "EditMode validation failed. See $logFile." }
