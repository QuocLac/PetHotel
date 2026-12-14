# Run as the ordinary Windows user, not as an administrator. Keep this shell open while testing.
[CmdletBinding()]
param(
    [switch]$EnableVnPay,
    [switch]$EnableGoogle,
    [switch]$EnableGemini,
    [ValidateSet('Off','Sandbox','Live')] [string]$MailtrapMode = 'Off',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Use Windows PowerShell on the cloudflared host.' }
Add-Type -AssemblyName System.Data
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$web = Join-Path $root 'src\PetHotel.Web'
$project = Join-Path $web 'PetHotel.Web.csproj'
$state = Join-Path $env:LOCALAPPDATA 'MyPet\Staging'
$original = @{}

function Set-ProcessSetting([string]$name, [AllowNull()][string]$value) {
    if (-not $original.ContainsKey($name)) { $original[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
    [Environment]::SetEnvironmentVariable($name,$value,'Process')
}
function Read-Private([string]$label) {
    $secure = Read-Host $label -AsSecureString
    try { return (New-Object System.Management.Automation.PSCredential('local', $secure)).GetNetworkCredential().Password }
    finally { $secure.Dispose() }
}

Push-Location $root
try {
    if (-not $NoBuild) {
        & dotnet build (Join-Path $root 'PetHotel.slnx') -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
    }
    if (Get-NetTCPConnection -State Listen -LocalPort 8081 -ErrorAction SilentlyContinue) {
        throw 'Port 8081 is already in use. Stop the existing process intentionally; do not publish an unknown service.'
    }

    # Selectively reuse provider credentials without printing them or copying the Development DB connection.
    $secrets = @{}
    if ($EnableVnPay -or $EnableGoogle -or $EnableGemini -or $MailtrapMode -eq 'Sandbox') {
        $lines = & dotnet user-secrets list --project $project
        if ($LASTEXITCODE -ne 0) { throw 'Could not read local User Secrets.' }
        foreach ($line in $lines) {
            if ($line -match '^\s*([^=]+?)\s+=\s+(.*)$') { $secrets[$Matches[1].Trim()] = $Matches[2] }
        }
        $lines = $null
    }
    function Copy-ProviderSetting([string]$key, [switch]$Required) {
        $value = $secrets[$key]
        if ($Required -and [string]::IsNullOrWhiteSpace($value)) { throw "Missing User Secrets key: $key" }
        Set-ProcessSetting ($key.Replace(':','__')) $value
    }

    Set-ProcessSetting 'DOTNET_ENVIRONMENT' 'Staging'
    Set-ProcessSetting 'ASPNETCORE_ENVIRONMENT' 'Staging'
    Set-ProcessSetting 'ASPNETCORE_FORWARDEDHEADERS_ENABLED' 'false'
    Set-ProcessSetting 'DOTNET_FORWARDEDHEADERS_ENABLED' 'false'
    Set-ProcessSetting 'PublicStaging__Enabled' 'true'

    $folders = @{
        'DataProtection__KeysDirectory' = 'dpkeys'
        'Uploads__AvatarRoot' = 'avatars'
        'Uploads__PetMediaRoot' = 'pet-media'
        'Uploads__RoomCatalogRoot' = 'room-catalog'
    }
    [void](New-Item -ItemType Directory -Path $state -Force)
    foreach ($key in $folders.Keys) {
        $path = Join-Path $state $folders[$key]
        [void](New-Item -ItemType Directory -Path $path -Force)
        Set-ProcessSetting $key $path
    }

    # Persistent, separate fingerprint key encrypted to this Windows user (DPAPI).
    $keyFile = Join-Path $state 'fingerprint.dpapi'
    if (-not (Test-Path -LiteralPath $keyFile)) {
        $bytes = New-Object byte[] 32
        $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
        $fingerprint = [Convert]::ToBase64String($bytes)
        ConvertFrom-SecureString (ConvertTo-SecureString $fingerprint -AsPlainText -Force) |
            Set-Content -LiteralPath $keyFile -Encoding ASCII
        [Array]::Clear($bytes,0,$bytes.Length)
    } else {
        $secureKey = ConvertTo-SecureString (Get-Content -LiteralPath $keyFile -Raw).Trim()
        try { $fingerprint = (New-Object System.Management.Automation.PSCredential('local',$secureKey)).GetNetworkCredential().Password }
        finally { $secureKey.Dispose() }
    }
    Set-ProcessSetting 'Auth__IpHashKey' $fingerprint
    Set-ProcessSetting 'Auth__IpHashKeyVersion' 'staging-v1'
    $fingerprint = $null

    $password = Read-Private 'Password for pethotel_staging_app'
    # Use canonical SQL keywords to avoid PowerShell's dictionary property adapter.
    $sql = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
    $sql['Data Source'] = 'lpc:(local)'
    $sql['Initial Catalog'] = 'PetHotel_Staging'
    $sql['User ID'] = 'pethotel_staging_app'
    $sql['Password'] = $password
    $sql['Encrypt'] = $true
    $sql['TrustServerCertificate'] = $true
    $sql['Connect Timeout'] = 5
    Set-ProcessSetting 'ConnectionStrings__PetHotelDb' $sql.psbase.ConnectionString
    $password = $null
    $sql.Clear()

    Set-ProcessSetting 'Payments__VnPay__Environment' 'SANDBOX'
    Set-ProcessSetting 'Payments__VnPay__PaymentUrl' 'https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html'
    Set-ProcessSetting 'Payments__VnPay__EnableCustomerSandboxCheckout' 'false'
    Set-ProcessSetting 'Payments__VnPay__TmnCode' $null
    Set-ProcessSetting 'Payments__VnPay__HashSecret' $null
    if ($EnableVnPay) {
        # Read the MyPet merchant configured in local User Secrets.
        $tmn = $secrets['Payments:VnPay:TmnCode']
        if ([string]::IsNullOrWhiteSpace($tmn) -or $tmn.Trim() -notmatch '^[A-Za-z0-9]{8}$') {
            throw 'Missing or invalid User Secrets key: Payments:VnPay:TmnCode'
        }
        $hash = $secrets['Payments:VnPay:HashSecret']
        if ([string]::IsNullOrWhiteSpace($hash)) {
            throw 'Missing User Secrets key: Payments:VnPay:HashSecret'
        }
        Set-ProcessSetting 'Payments__VnPay__TmnCode' $tmn.Trim()
        Set-ProcessSetting 'Payments__VnPay__HashSecret' $hash
        $tmn = $null
        $hash = $null
        Set-ProcessSetting 'Payments__VnPay__EnableCustomerSandboxCheckout' 'true'
    }
    Set-ProcessSetting 'Authentication__Google__ClientId' $null
    Set-ProcessSetting 'Authentication__Google__ClientSecret' $null
    Set-ProcessSetting 'Authentication__Google__CallbackPath' '/signin-google'
    if ($EnableGoogle) {
        Copy-ProviderSetting 'Authentication:Google:ClientId' -Required
        Copy-ProviderSetting 'Authentication:Google:ClientSecret' -Required
    }
    Set-ProcessSetting 'AI__Gemini__ApiKey' $null
    Set-ProcessSetting 'AI__Gemini__Model' $null
    if ($EnableGemini) {
        Copy-ProviderSetting 'AI:Gemini:ApiKey' -Required
        # Optional override; the Gemini integration discovers a compatible model when omitted.
        Copy-ProviderSetting 'AI:Gemini:Model'
    }

    Set-ProcessSetting 'Email__Mailtrap__EnableLiveSending' 'false'
    Set-ProcessSetting 'Email__Mailtrap__Environment' 'OFF'
    foreach ($key in @('Host','Port','Security','Username','Password','FromAddress','OperationalNotificationsFromUtc')) {
        Set-ProcessSetting ('Email__Mailtrap__' + $key) $null
    }
    if ($MailtrapMode -eq 'Sandbox') {
        Set-ProcessSetting 'Email__Mailtrap__Environment' 'SANDBOX'
        foreach ($key in @('Host','Port','Security','Username','Password')) {
            Copy-ProviderSetting ('Email:Mailtrap:' + $key) -Required
        }
        Copy-ProviderSetting 'Email:Mailtrap:FromAddress'
    } elseif ($MailtrapMode -eq 'Live') {
        Write-Host 'Use only the verified MyPet transactional sending domain and an authorized test inbox.'
        Set-ProcessSetting 'Email__Mailtrap__Environment' 'LIVE'
        Set-ProcessSetting 'Email__Mailtrap__Host' 'live.smtp.mailtrap.io'
        Set-ProcessSetting 'Email__Mailtrap__Port' '587'
        Set-ProcessSetting 'Email__Mailtrap__Security' 'STARTTLS'
        Set-ProcessSetting 'Email__Mailtrap__Username' (Read-Host 'Mailtrap live SMTP username')
        Set-ProcessSetting 'Email__Mailtrap__Password' (Read-Private 'Mailtrap live SMTP password/token')
        Set-ProcessSetting 'Email__Mailtrap__FromAddress' 'noreply@mypet.id.vn'
        Set-ProcessSetting 'Email__Mailtrap__AllowedLiveRecipients__0' (Read-Host 'One authorized test recipient email')
        $activation = Join-Path $state 'mail-live-activation.txt'
        if (-not (Test-Path -LiteralPath $activation)) {
            [DateTimeOffset]::UtcNow.ToString('o') | Set-Content -LiteralPath $activation -Encoding ASCII
        }
        Set-ProcessSetting 'Email__Mailtrap__OperationalNotificationsFromUtc' (Get-Content -LiteralPath $activation -Raw).Trim()
        Set-ProcessSetting 'Email__Mailtrap__EnableLiveSending' 'true'
    }
    $secrets.Clear()

    Write-Host 'Starting MyPet Staging on loopback HTTP 127.0.0.1:8081. Press Ctrl+C to stop.'
    Write-Host 'Public route is not configured by this script. Verify health and security before publishing.'
    & dotnet run --project $web --configuration Release --no-build --no-launch-profile
    if ($LASTEXITCODE -ne 0) { throw 'Staging Web failed. Do not enable the public route.' }
} finally {
    foreach ($key in $original.Keys) { [Environment]::SetEnvironmentVariable($key,$original[$key],'Process') }
    Pop-Location
}
