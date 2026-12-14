# Run explicitly as the Human SQL setup operator. Never changes the PetHotel Development database.
[CmdletBinding()]
param([switch]$NoBuild)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Run this script on the Windows SQL Server host.' }
Add-Type -AssemblyName System.Data
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$instance = 'lpc:(local)'
$dbName = 'PetHotel_Staging'
$login = 'pethotel_staging_app'
$project = Join-Path $root 'src\PetHotel.Infrastructure'
$web = Join-Path $root 'src\PetHotel.Web'
$acl = Join-Path $root 'database\GrantMyPetStagingRuntime.sql'

function New-SetupConnection([string]$database) {
    # Windows PowerShell adapts SqlConnectionStringBuilder as a dictionary.
    # Use canonical SQL keywords, not CLR property names such as DataSource.
    $b = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
    $b['Data Source'] = $instance
    $b['Initial Catalog'] = $database
    $b['Integrated Security'] = $true
    $b['Encrypt'] = $true
    $b['TrustServerCertificate'] = $true
    $b['Connect Timeout'] = 5
    return $b.psbase.ConnectionString
}

function Invoke-SetupSql([string]$database, [string]$sql, [switch]$Scalar, [string]$secret) {
    $cn = [System.Data.SqlClient.SqlConnection]::new((New-SetupConnection $database))
    try {
        $cn.Open()
        $cmd = $cn.CreateCommand()
        $cmd.CommandTimeout = 180
        $cmd.CommandText = $sql
        if ($PSBoundParameters.ContainsKey('secret')) {
            $p = $cmd.Parameters.Add('@secret', [System.Data.SqlDbType]::NVarChar, 128)
            $p.Value = $secret
        }
        if ($Scalar) { return $cmd.ExecuteScalar() }
        [void]$cmd.ExecuteNonQuery()
    } finally { $cn.Dispose() }
}

Push-Location $root
$envKeys = @('DOTNET_ENVIRONMENT','ASPNETCORE_ENVIRONMENT','ConnectionStrings__PetHotelDb','ConnectionStrings__StagingSetupDb')
$original = @{}
foreach ($key in $envKeys) { $original[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
try {
    if ((Invoke-SetupSql master "SELECT ISNULL(IS_SRVROLEMEMBER('sysadmin'),0)" -Scalar) -ne 1) {
        throw 'Use your authorized SQL sysadmin Windows account for this setup step only.'
    }
    if ((Invoke-SetupSql master "SELECT CONVERT(int,SERVERPROPERTY('IsIntegratedSecurityOnly'))" -Scalar) -eq 1) {
        throw 'SQL Server is Windows-auth-only. Enable Mixed Mode through SSMS and restart the intended local SQL instance only after approving that change. Do not use sysadmin as Web runtime.'
    }
    & dotnet ef --version
    if ($LASTEXITCODE -ne 0) { throw 'dotnet ef is not available.' }
    if (-not $NoBuild) {
        & dotnet build (Join-Path $root 'PetHotel.slnx') -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Release build failed; no database changes made.' }
    }
    if ((Invoke-SetupSql master "SELECT CASE WHEN DB_ID(N'PetHotel_Staging') IS NULL THEN 0 ELSE 1 END" -Scalar) -eq 0) {
        Invoke-SetupSql master 'CREATE DATABASE [PetHotel_Staging];'
        Invoke-SetupSql $dbName "EXEC sys.sp_addextendedproperty @name=N'MyPet.Staging', @value=N'LOCAL_SYNTHETIC_V1';"
    }
    $marker = Invoke-SetupSql $dbName "SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'MyPet.Staging' AND CONVERT(nvarchar(100),value)=N'LOCAL_SYNTHETIC_V1'" -Scalar
    if ($marker -ne 1) { throw 'Existing database lacks the staging marker. No migration or ACL changes performed.' }

    # EF tooling uses the ordinary Development host for design-time services, but the explicit
    # --connection argument targets only the isolated, marked staging database.
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__PetHotelDb = New-SetupConnection 'PetHotel'
    $target = New-SetupConnection $dbName
    & dotnet ef database update --project $project --startup-project $web --context AppDbContext --configuration Release --no-build --connection $target -- --environment Development
    if ($LASTEXITCODE -ne 0) { throw 'Staging migration failed; do not publish the route.' }

    $hasLogin = Invoke-SetupSql master "SELECT COUNT(*) FROM sys.server_principals WHERE name=N'pethotel_staging_app'" -Scalar
    if ($hasLogin -eq 0) {
        Write-Host 'Create the dedicated staging SQL login. Save the password in your password manager.'
        $secure = Read-Host 'SQL runtime password (at least 16 characters)' -AsSecureString
        $plain = (New-Object System.Management.Automation.PSCredential($login, $secure)).GetNetworkCredential().Password
        try {
            if ($plain.Length -lt 16 -or $plain.Length -gt 128) { throw 'SQL password length must be 16-128.' }
            Invoke-SetupSql master @'
DECLARE @statement nvarchar(max) = N'CREATE LOGIN [pethotel_staging_app] WITH PASSWORD = '
    + QUOTENAME(@secret,'''') + N', CHECK_POLICY=ON, CHECK_EXPIRATION=OFF, DEFAULT_DATABASE=[PetHotel_Staging];';
EXEC sys.sp_executesql @statement;
'@ -secret $plain
        } finally { $plain = $null; $secure.Dispose() }
    }
    if ((Invoke-SetupSql master "SELECT COUNT(*) FROM sys.server_principals WHERE name=N'pethotel_staging_app' AND type_desc=N'SQL_LOGIN' AND is_disabled=0" -Scalar) -ne 1) {
        throw 'The staging login is not an enabled dedicated SQL login. No password reset was attempted.'
    }
    Invoke-SetupSql $dbName @'
IF DB_NAME() <> N'PetHotel_Staging' THROW 51000,'Wrong database',1;
IF DATABASE_PRINCIPAL_ID(N'pethotel_staging_app') IS NULL
    CREATE USER [pethotel_staging_app] FOR LOGIN [pethotel_staging_app];
IF NOT EXISTS (SELECT 1 FROM sys.database_principals
    WHERE name=N'pethotel_staging_app' AND sid=SUSER_SID(N'pethotel_staging_app'))
    THROW 51000,'Runtime user mapping mismatch',1;
'@
    Invoke-SetupSql $dbName ([IO.File]::ReadAllText($acl))
    $latest = Invoke-SetupSql $dbName "SELECT TOP(1) MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId DESC" -Scalar
    Write-Host "STAGING_SCHEMA_READY: $latest"
    $env:ConnectionStrings__StagingSetupDb = $target
    & dotnet run --project $web --configuration Release --no-build --no-launch-profile -- --provision-staging-admin
    if ($LASTEXITCODE -ne 0) { throw 'Initial staging admin provisioning did not complete.' }
    Write-Host 'STAGING_DATABASE_SETUP_OK. No Development data was copied. Continue with Start-MyPetStaging.ps1.'
} finally {
    foreach ($key in $envKeys) { [Environment]::SetEnvironmentVariable($key, $original[$key], 'Process') }
    Pop-Location
}
