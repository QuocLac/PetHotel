[CmdletBinding()]
param([switch]$Pull, [switch]$KeepArtifacts, [switch]$FocusSupport, [switch]$CheckModel)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$branch = 'feature/M7-ANALYTICS-PRODUCT-EXPERIENCE'
function Invoke-Checked {
    param([string]$Program, [string[]]$Arguments)
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed (exit $LASTEXITCODE): $($Arguments -join ' ')" }
}
Push-Location $root
try {
    $current = & git branch --show-current
    if ($LASTEXITCODE -ne 0 -or $current -ne $branch) { throw "Switch to $branch before running M7 QA." }
    if ($Pull) {
        $dirty = & git status --porcelain
        if ($LASTEXITCODE -ne 0 -or $dirty) { throw 'Working tree is not clean. Preserve local changes before pulling; no reset is performed.' }
        Invoke-Checked -Program git -Arguments @('pull','--ff-only','origin',$branch)
    }
    Invoke-Checked -Program git -Arguments @('rev-parse','HEAD')
    $results = Join-Path $root ('artifacts/m7-product-qa/' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $results -Force | Out-Null
    $node = Get-Command node -ErrorAction SilentlyContinue
    if ($node) {
        foreach ($name in @('assistant.js','support-chat.js')) {
            $source = Join-Path $root "src/PetHotel.Web/wwwroot/js/mypet/$name"
            $temp = Join-Path $results ($name + '.mjs')
            Copy-Item -LiteralPath $source -Destination $temp
            try { Invoke-Checked -Program $node.Source -Arguments @('--check',$temp) }
            finally { Remove-Item -LiteralPath $temp -Force }
        }
    } else { Write-Warning 'Node.js unavailable; JavaScript syntax check NOT RUN.' }
    Invoke-Checked -Program dotnet -Arguments @('build','PetHotel.slnx','-c','Release')
    if ($CheckModel) {
        Invoke-Checked -Program dotnet -Arguments @('ef','migrations','has-pending-model-changes','--project','src/PetHotel.Infrastructure','--startup-project','src/PetHotel.Web','--context','AppDbContext','--configuration','Release','--no-build')
    }
    $unit = @('test','tests/PetHotel.Tests.Unit/PetHotel.Tests.Unit.csproj','-c','Release','--no-build','--results-directory',$results,'--logger','trx;LogFileName=unit.trx')
    $integration = @('test','tests/PetHotel.Tests.Integration/PetHotel.Tests.Integration.csproj','-c','Release','--no-build','--results-directory',$results,'--logger','trx;LogFileName=integration.trx')
    if ($FocusSupport) {
        $unit += @('--filter','FullyQualifiedName~Support|FullyQualifiedName~Assistant|FullyQualifiedName~Gemini|FullyQualifiedName~Analytics')
        $integration += @('--filter','FullyQualifiedName~Support|FullyQualifiedName~Assistant|FullyQualifiedName~Dashboard|FullyQualifiedName~AreaRoutingTests|FullyQualifiedName~RoleWorkspaceTests|FullyQualifiedName~WebSmokeTests')
    }
    Invoke-Checked -Program dotnet -Arguments $unit
    Invoke-Checked -Program dotnet -Arguments $integration
    foreach ($name in @('unit.trx','integration.trx')) {
        [xml]$report = Get-Content -LiteralPath (Join-Path $results $name) -Raw
        $counters = $report.SelectSingleNode("//*[local-name()='Counters']")
        if ($counters) { Write-Host "$name total=$($counters.GetAttribute('total')) passed=$($counters.GetAttribute('passed')) failed=$($counters.GetAttribute('failed')) notExecuted=$($counters.GetAttribute('notExecuted'))" }
    }
    & (Join-Path $PSScriptRoot 'Test-M1BookingLocal.ps1') -Suite M7 -KeepArtifacts:$KeepArtifacts
    Write-Host "Unit and integration reports: $results"
    if ($FocusSupport) { Write-Host 'Focused support QA completed; full M7 QA still required.' }
    Write-Host 'Automated command sequence completed. Inspect TRX for skips; browser UX, real Gemini and approved Development/Staging migration are separate acceptance gates.'
} finally { Pop-Location }
