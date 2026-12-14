# Restore only matching missing private pet files from the approved Development media store. Never publish private files.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$SourceRoot,
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$source = Get-Item -LiteralPath $SourceRoot
$target = Get-Item -LiteralPath (Join-Path $env:LOCALAPPDATA 'MyPet\Staging\pet-media')
if (!$source.PSIsContainer -or !$target.PSIsContainer -or $source.LinkType -or $target.LinkType -or
    $source.FullName -eq $target.FullName) { throw 'Choose distinct, ordinary source and Staging private pet media directories.' }

$settings = [System.Data.SqlClient.SqlConnectionStringBuilder]::new(
    'Server=lpc:(local);Database=PetHotel_Staging;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5')
$connection = [System.Data.SqlClient.SqlConnection]::new($settings.ConnectionString)
$media = [System.Collections.Generic.List[object]]::new()
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = @'
IF DB_NAME() <> N'PetHotel_Staging' OR NOT EXISTS (
    SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'MyPet.Staging'
        AND CONVERT(nvarchar(100),value)=N'LOCAL_SYNTHETIC_V1')
    THROW 51000, 'Expected the marked Staging database.', 1;

SELECT DISTINCT asset.StorageObjectKey, asset.Sha256Checksum
FROM dbo.PetPhoto AS photo
JOIN dbo.Pet AS pet ON pet.Id=photo.PetId
JOIN dbo.MediaAsset AS asset ON asset.Id=photo.MediaAssetId
WHERE asset.LifecycleStatus=N'ACTIVE'
    AND asset.AssetCategory IN (N'PET_AVATAR',N'PET_ALBUM')
    AND asset.MediaKind=N'IMAGE' AND asset.VisibilityScope=N'OWNER_AND_STAFF'
    AND asset.OwnerCustomerId=pet.CustomerId AND asset.StorageProvider=N'LOCAL_PRIVATE_PET'
    AND RIGHT(photo.Caption,11)=N'DEMO-H01-V1';
'@
    $reader = $command.ExecuteReader()
    try {
        while ($reader.Read()) {
            $media.Add([pscustomobject]@{ Reference = $reader.GetString(0); Sha256 = $reader.GetString(1) })
        }
    } finally { $reader.Dispose() }
} finally { $connection.Dispose() }

$matched = 0
$skipped = 0
$files = 0
foreach ($photo in $media) {
    if ($photo.Reference -cnotmatch '^[0-9a-f]{32}\.jpg\|[0-9a-f]{32}\.jpg$') { $skipped++; continue }
    $keys = $photo.Reference.Split('|')
    if ($keys[0] -ceq $keys[1]) { $skipped++; continue }
    $pair = @($keys | ForEach-Object { Get-Item -LiteralPath (Join-Path $source.FullName $_) -ErrorAction SilentlyContinue })
    if ($pair.Count -ne 2 -or @($pair | Where-Object { $_.PSIsContainer -or $_.LinkType }).Count -ne 0 -or
        (Get-FileHash -LiteralPath $pair[0].FullName -Algorithm SHA256).Hash -ne $photo.Sha256) { $skipped++; continue }
    $matched++
    foreach ($file in $pair) {
        $destination = Join-Path $target.FullName $file.Name
        if (Test-Path -LiteralPath $destination) { continue }
        if ($Apply) { [IO.File]::Copy($file.FullName, $destination, $false) }
        $files++
    }
}
[pscustomobject]@{ Applied = $Apply.IsPresent; MatchedPairs = $matched; UnavailablePairs = $skipped; MissingFiles = $files }
