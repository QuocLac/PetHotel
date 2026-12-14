[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$ffmpeg = Get-Command ffmpeg -ErrorAction Stop
$web = Join-Path $root 'src/PetHotel.Web/wwwroot'
$images = Join-Path $web 'images/design-demo'
$dest = Join-Path $web 'media/mypet'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$temp = Join-Path ([IO.Path]::GetTempPath()) ('mypet-film-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $names = @('pet-lounge.jpg','grooming-care.jpg','cat-rest.jpg')
    $segments = @()
    foreach ($name in $names) {
        $inputFile = Join-Path $images $name
        if (!(Test-Path -LiteralPath $inputFile)) { throw "Missing illustration: $name" }
        $segment = Join-Path $temp ($segments.Count.ToString() + '.mp4')
        & $ffmpeg.Source -hide_banner -loglevel error -y -i $inputFile -vf "scale=1600:900:force_original_aspect_ratio=increase,crop=1600:900,zoompan=z='min(zoom+0.0007,1.09)':x='iw/2-iw/zoom/2':y='ih/2-ih/zoom/2':d=125:s=1280x720:fps=25,setsar=1,format=yuv420p" -t 5 -an -c:v libx264 -preset medium -crf 24 -movflags +faststart $segment
        if ($LASTEXITCODE -ne 0) { throw "Could not render $name" }
        $segments += $segment
    }
    $list = Join-Path $temp 'concat.txt'
    @('file 0.mp4','file 1.mp4','file 2.mp4') | Set-Content -LiteralPath $list -Encoding ascii
    $combined = Join-Path $temp 'brand-film.mp4'
    & $ffmpeg.Source -hide_banner -loglevel error -y -f concat -safe 1 -i $list -c copy -movflags +faststart $combined
    if ($LASTEXITCODE -ne 0) { throw 'Could not assemble brand film' }
    Copy-Item -LiteralPath $combined -Destination (Join-Path $dest 'brand-film.mp4') -Force
    Write-Host "Illustrative 15-second MP4 created: $dest"
} finally { Remove-Item -LiteralPath $temp -Recurse -Force }
