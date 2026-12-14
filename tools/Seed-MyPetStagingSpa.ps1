# Offline synthetic Spa fixtures. Run only on the local SQL Server host.
[CmdletBinding()]
param([switch]$NoBuild, [switch]$ResetTestPasswords)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Windows SQL Server host required.' }
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$web = Join-Path $root 'src\PetHotel.Web'
$oldConnection = $env:ConnectionStrings__StagingSetupDb
$oldDotnet = $env:DOTNET_ENVIRONMENT
$oldAspnet = $env:ASPNETCORE_ENVIRONMENT
try {
    if (-not $NoBuild) {
        & dotnet build (Join-Path $root 'PetHotel.slnx') -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Build failed; no seed performed.' }
    }
    Write-Host 'Customer 2: customer2@mypet.example.test (preset test password).'
    $seedArgs = @('--seed-staging-spa')
    if ($ResetTestPasswords) {
        Write-Warning 'Shared test credentials are unsafe on the open internet. Restrict staging access before running this option.'
        $seedArgs += '--reset-test-passwords'
    }
    $env:ConnectionStrings__StagingSetupDb = 'Server=lpc:(local);Database=PetHotel_Staging;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5'
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Push-Location $web
    try {
        & dotnet run --project (Join-Path $web 'PetHotel.Web.csproj') -c Release --no-build --no-launch-profile -- @seedArgs
        if ($LASTEXITCODE -ne 0) { throw 'Spa seed failed. Check the stage identifier above.' }
    } finally { Pop-Location }
} finally {
    $env:ConnectionStrings__StagingSetupDb = $oldConnection
    $env:DOTNET_ENVIRONMENT = $oldDotnet
    $env:ASPNETCORE_ENVIRONMENT = $oldAspnet
}
