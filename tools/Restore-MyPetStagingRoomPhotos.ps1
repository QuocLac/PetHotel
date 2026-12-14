# Restore only missing, published illustration files from the approved DEMO-H01-V1 set.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$SourceRoot,
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$source = Get-Item -LiteralPath $SourceRoot
$target = Get-Item -LiteralPath (Join-Path $env:LOCALAPPDATA 'MyPet\Staging\room-catalog')
if (!$source.PSIsContainer -or !$target.PSIsContainer -or $source.LinkType -or $target.LinkType -or
    $source.FullName -eq $target.FullName) { throw 'Choose distinct, ordinary source and Staging room catalogue directories.' }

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
FROM dbo.RoomTypeMedia AS photo
JOIN dbo.RoomType AS room ON room.Id=photo.RoomTypeId
JOIN dbo.MediaAsset AS asset ON asset.Id=photo.MediaAssetId
WHERE room.IsActive=1 AND room.IsPublished=1
    AND asset.LifecycleStatus=N'ACTIVE' AND asset.AssetCategory=N'ROOM_TYPE_PUBLIC'
    AND asset.MediaKind=N'IMAGE' AND asset.VisibilityScope=N'PUBLIC'
    AND asset.OwnerCustomerId IS NULL AND asset.StorageProvider=N'LOCAL_ROOM_CATALOG'
    AND LEFT(photo.Caption,15)=N'[ILLUSTRATION] ' AND RIGHT(photo.Caption,11)=N'DEMO-H01-V1';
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
