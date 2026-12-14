# Fetch the ten individually reviewed public room images, never private customer files.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$manifest = Get-Content -LiteralPath (Join-Path $root 'tests\PetHotel.Tests.Integration\DevelopmentData\demo-h01-v1.json') -Raw | ConvertFrom-Json
$target = Join-Path $root 'src\PetHotel.Web\wwwroot\images\mypet\rooms'
[void](New-Item -ItemType Directory -Path $target -Force)
$slots = @($manifest.mediaSlots | Where-Object { $_.Category -eq 'ROOM_TYPE_PUBLIC' -and $_.IsPrimary -eq $true })
if ($slots.Count -ne 10) { throw 'Expected ten distinct reviewed room covers.' }
$seen = @{}
foreach ($slot in $slots) {
    $key = ([string]$slot.Entity).ToLowerInvariant()
    $uri = [Uri]$slot.DownloadUrl
    if ($key -cnotmatch '^[dc]0[1-6]$' -or $seen.ContainsKey($key) -or
        $slot.Platform -ne 'Pexels' -or !$slot.FreeLicenseVerified -or !$slot.EntityAssignmentVerified -or
        $uri.Scheme -ne 'https' -or $uri.Host -ne 'images.pexels.com' -or
        $slot.SourceSha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Unreviewed photo source.' }
    $seen[$key] = $true
    $destination = Join-Path $target ($key + '.jpg')
    if ((Test-Path -LiteralPath $destination) -and (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -eq $slot.SourceSha256) {
        Write-Host "$key : verified existing cover"
        continue
    }
    # Never leave a failed hash in the publicly served cover directory.
    if (Test-Path -LiteralPath $destination) {
        $quarantine = Join-Path $root 'artifacts\room-cover-quarantine'
        [void](New-Item -ItemType Directory -Path $quarantine -Force)
        Move-Item -LiteralPath $destination -Destination (Join-Path $quarantine ($key + '-' + [Guid]::NewGuid().ToString('N') + '.jpg'))
    }
    $temporary = $destination + '.' + [Guid]::NewGuid().ToString('N') + '.pending'
    try {
        Invoke-WebRequest -Uri $uri -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25 -OutFile $temporary
        if ((Get-Item -LiteralPath $temporary).Length -ne [long]$slot.RawBytes -or
            (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne $slot.SourceSha256) {
            throw 'Source bytes changed; do not publish unverified replacement.'
        }
        Move-Item -LiteralPath $temporary -Destination $destination -Force
        Write-Host "$key : downloaded and verified"
    } catch {
        Write-Warning "$key : source unavailable or changed; existing built-in cover remains available."
    } finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
    }
}
$verified = @($slots | Where-Object {
    $path = Join-Path $target (([string]$_.Entity).ToLowerInvariant() + '.jpg')
    (Test-Path -LiteralPath $path) -and (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $_.SourceSha256
}).Count
Write-Host "Verified room covers: $verified / 10"
if ($verified -ne 10) { Write-Warning 'Some original sources could not be verified. Do not mark the photo set complete.' }
