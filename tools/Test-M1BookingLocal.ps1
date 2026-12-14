param([ValidateSet('M1', 'M2', 'PAY01', 'G04', 'M4', 'M6', 'M61A', 'M61', 'M7')] [string]$Suite = 'M1', [switch]$KeepArtifacts)

$ErrorActionPreference = 'Stop'
$filter = switch ($Suite) {
    'M1' { 'FullyQualifiedName~.BookingSqlLifecycleTests.' }
    'M2' { 'FullyQualifiedName~.M2IntakeSqlTests.' }
    'PAY01' { 'FullyQualifiedName~.InternalPaymentSqlTests.' }
    'G04' { 'FullyQualifiedName~.BookingSqlLifecycleTests.|FullyQualifiedName~.M2IntakeSqlTests.|FullyQualifiedName~.InternalPaymentSqlTests.' }
    'M6' { 'FullyQualifiedName~.GroomingSqlTests.|FullyQualifiedName~.ConsumerBookingSqlTests.|FullyQualifiedName~.VnPaySimulationSqlTests.' }
    'M61' { 'FullyQualifiedName~.ReviewSubmissionSqlTests.|FullyQualifiedName~.SupportChatSqlTests.|FullyQualifiedName~.GroomingSqlTests.|FullyQualifiedName~.BookingSqlLifecycleTests.|FullyQualifiedName~.M2IntakeSqlTests.|FullyQualifiedName~.InternalPaymentSqlTests.|FullyQualifiedName~.ConsumerBookingSqlTests.|FullyQualifiedName~.VnPaySimulationSqlTests.' }
    'M7' { 'FullyQualifiedName~.BusinessManagementSqlTests.|FullyQualifiedName~.ReviewSubmissionSqlTests.|FullyQualifiedName~.SupportChatSqlTests.|FullyQualifiedName~.GroomingSqlTests.|FullyQualifiedName~.BookingSqlLifecycleTests.|FullyQualifiedName~.M2IntakeSqlTests.|FullyQualifiedName~.InternalPaymentSqlTests.|FullyQualifiedName~.ConsumerBookingSqlTests.|FullyQualifiedName~.VnPaySimulationSqlTests.|FullyQualifiedName~.DashboardSqlTests.' }
    'M61A' { 'FullyQualifiedName~.ReviewSubmissionSqlTests.|FullyQualifiedName~.GroomingSqlTests.|FullyQualifiedName~.BookingSqlLifecycleTests.' }
    'M4' { 'FullyQualifiedName~.ConsumerBookingSqlTests.|FullyQualifiedName~.BookingSqlLifecycleTests.|FullyQualifiedName~.M2IntakeSqlTests.|FullyQualifiedName~.InternalPaymentSqlTests.' }
}
$configuration = if ($Suite -in @('M4', 'M61A', 'M61', 'M7')) { 'Release' } else { 'Debug' }

$localDb = Get-Command SqlLocalDB.exe -ErrorAction SilentlyContinue
if (-not $localDb) {
    throw 'SQL Server Express LocalDB is required. Install it through Visual Studio Installer.'
}

$versions = & $localDb.Source versions
if ($LASTEXITCODE -ne 0) { throw 'Unable to list installed SQL Server LocalDB versions.' }
$version = $versions | ForEach-Object {
    if ($_ -match '\((\d+\.\d+)\.[^)]*\)') { [version]$Matches[1] }
} | Sort-Object -Descending | Select-Object -First 1
if (-not $version) { throw 'No installed SQL Server LocalDB version was found.' }

$project = Join-Path $PSScriptRoot '../tests/PetHotel.Tests.Integration/PetHotel.Tests.Integration.csproj'
$instance = 'PetHotelQa_' + [guid]::NewGuid().ToString('N')
$artifactRoot = Join-Path ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../artifacts/localdb-qa'))) $instance
$resultsRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../artifacts/localdb-qa-results'))
$reportName = "$instance.trx"
$reportPath = Join-Path $resultsRoot $reportName
Write-Host "QA build outputs: $artifactRoot"

$variable = 'PETHOTEL_BOOKING_LOCALDB_INSTANCE'
$previous = [Environment]::GetEnvironmentVariable($variable, 'Process')
$owned = $false

try {
    & dotnet build $project -c $configuration --artifacts-path $artifactRoot -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Integration project build failed.' }
    & $localDb.Source create $instance $version.ToString()
    $createExit = $LASTEXITCODE
    $instances = & $localDb.Source info
    if ($createExit -ne 0 -or $LASTEXITCODE -ne 0 -or $instances -notcontains $instance) {
        throw "Unable to create private LocalDB instance $instance."
    }
    $owned = $true

    & $localDb.Source start $instance
    $startExit = $LASTEXITCODE
    $instanceInfo = & $localDb.Source info $instance
    if ($startExit -ne 0 -or $LASTEXITCODE -ne 0 -or -not ($instanceInfo -match 'LOCALDB#')) {
        throw "Unable to start private LocalDB instance $instance."
    }
    [Environment]::SetEnvironmentVariable($variable, $instance, 'Process')

    $logOptions = @('--results-directory', $resultsRoot, '--logger', 'console;verbosity=normal', '--logger', "trx;LogFileName=$reportName")
    & dotnet test $project -c $configuration --artifacts-path $artifactRoot --no-build --filter $filter @logOptions
    $testExit = $LASTEXITCODE
    if (Test-Path -LiteralPath $reportPath -PathType Leaf) {
        Write-Host "QA test report: $reportPath"
    }
    if ($testExit -ne 0) { throw "$Suite SQL tests failed (exit code $testExit)." }
}
finally {
    [Environment]::SetEnvironmentVariable($variable, $previous, 'Process')
    if ($owned) {
        & $localDb.Source stop $instance
        & $localDb.Source delete $instance
        $deleteExit = $LASTEXITCODE
        $instances = & $localDb.Source info
        if ($deleteExit -ne 0 -or $LASTEXITCODE -ne 0 -or $instances -contains $instance) {
            Write-Warning "Could not confirm cleanup for LocalDB instance $instance."
        }
    }
    if (-not $KeepArtifacts -and (Test-Path -LiteralPath $artifactRoot)) {
        try { Remove-Item -LiteralPath $artifactRoot -Recurse -Force -ErrorAction Stop }
        catch { Write-Warning "Could not clean QA build output: $artifactRoot" }
    }
}
