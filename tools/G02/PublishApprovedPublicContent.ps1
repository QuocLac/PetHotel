param(
    [Parameter(Mandatory=$true)][string]$ConnectionString,
    [string]$ApprovalPath = 'src/PetHotel.Web/Content/G02_PUBLIC_CONTENT_APPROVAL.json',
    [switch]$Apply,
    [string]$ExpectedBeforeHash,
    [Parameter(Mandatory=$true)][string]$ReceiptPath
)
$ErrorActionPreference='Stop'
$approval=Get-Content -LiteralPath $ApprovalPath -Raw -Encoding UTF8 | ConvertFrom-Json
if($approval.release -ne 'G02-2026-11-11-v1.0' -or $approval.policies.Count -ne 5 -or $approval.approvalRecord -notlike '*G02_EXECUTION_APPROVAL_AND_GO_RECORD.md') { throw 'Exact approved content release required.' }
$expectedCodes=@('G02_LODGING_OVERVIEW','G02_SAME_OWNER_SHARING','G02_PREPARE_FOR_STAY','G02_SUPPORT_PURPOSE','G02_SUPPORT_FOLLOWUP')
$allowedDevDestinations=@('PHONE_CALL','EMAIL','ZALO','DIRECTIONS')
if((($approval.policies.entryCode | Sort-Object) -join ',') -cne (($expectedCodes | Sort-Object) -join ',') -or
    $approval.verifiedDestinations.Count -ne 0 -or
    !$approval.assumedDevelopmentProfile -or
    @($approval.developmentDestinations | Where-Object { $_ -notin $allowedDevDestinations }).Count -gt 0) {
    throw 'Only the approved G02 entries and Development-only placeholder destinations are permitted.'
}
$builder=[System.Data.SqlClient.SqlConnectionStringBuilder]::new($ConnectionString)
if($builder.DataSource -ne '.' -or $builder.InitialCatalog -ne 'PetHotel' -or !$builder.IntegratedSecurity) { throw 'Authorized local Windows setup identity required.' }
$db=[System.Data.SqlClient.SqlConnection]::new($ConnectionString);$db.Open();$transaction=$null
function Command([string]$sql,[hashtable]$parameters=@{}) {
    $command=$db.CreateCommand();$command.CommandText=$sql;$command.CommandTimeout=20
    if($null -ne $transaction){$command.Transaction=$transaction}
    foreach($name in $parameters.Keys){$value=$parameters[$name];if($null -eq $value){$value=[DBNull]::Value};[void]$command.Parameters.AddWithValue($name,$value)}
    return $command
}
try {
    $check=Command "SELECT CASE WHEN DB_NAME()=N'PetHotel' AND EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7') AND ORIGINAL_LOGIN()<>N'pethotel_app' THEN 1 ELSE 0 END"
    if([int]$check.ExecuteScalar() -ne 1){throw 'Wrong target or setup identity.'}
    $transaction=$db.BeginTransaction([System.Data.IsolationLevel]::ReadCommitted)
    $lock=Command "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'pethotel:admin-invariant',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=5000; SELECT @r;"
    if([int]$lock.ExecuteScalar() -lt 0){throw 'Publication lock unavailable.'}
    $snapshot=(Command "SELECT CAST((SELECT (SELECT * FROM dbo.HotelProfileSetting WHERE Id=1 FOR JSON PATH,INCLUDE_NULL_VALUES) AS Profile,(SELECT * FROM dbo.PolicyFaqEntry WHERE EntryCode IN(N'G02_LODGING_OVERVIEW',N'G02_SAME_OWNER_SHARING',N'G02_PREPARE_FOR_STAY',N'G02_SUPPORT_PURPOSE',N'G02_SUPPORT_FOLLOWUP') ORDER BY EntryCode,VersionTag FOR JSON PATH,INCLUDE_NULL_VALUES) AS Policies FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) AS nvarchar(max))").ExecuteScalar().ToString()
    $sha=[System.Security.Cryptography.SHA256]::Create();$beforeHash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($snapshot)))).Replace('-','');$sha.Dispose()
    $receipt=[ordered]@{Release=$approval.release;Go=$approval.approvalRecord;Database='PetHotel';DatabaseGuid='53a98005-ef14-4f87-b41d-4aab688ae9d7';BeforeHash=$beforeHash;Mode='DRY_RUN';Before=($snapshot | ConvertFrom-Json);PolicyCount=5;AtUtc=[DateTime]::UtcNow.ToString('O')}
    if(!$Apply){$transaction.Rollback();$transaction=$null;$receipt | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath $ReceiptPath -Encoding UTF8;Write-Output "DRY_RUN: expected-before hash $beforeHash";return}
    if($ExpectedBeforeHash -cne $beforeHash){throw 'Expected-before mismatch. Review a new dry-run before applying.'}
    $profile=$approval.profile
    $profileSame=Command 'SELECT COUNT(*) FROM dbo.HotelProfileSetting WHERE Id=1 AND HotelName=@name AND AddressText=@address AND OpeningHoursText=@hours AND StandardCheckInTime=@checkin AND StandardCheckOutTime=@checkout AND HotlinePhone=@phone AND SupportEmail=@email AND ZaloContactUrl=@zalo AND GoogleMapsDirectionsUrl=@maps AND GoogleMapsEmbedUrl IS NULL AND Latitude IS NULL AND Longitude IS NULL' @{ '@name'=$profile.hotelName;'@address'=$profile.addressText;'@hours'=$profile.openingHoursText;'@checkin'=[TimeSpan]::Parse($profile.standardCheckInTime);'@checkout'=[TimeSpan]::Parse($profile.standardCheckOutTime);'@phone'=$profile.hotlinePhone;'@email'=$profile.supportEmail;'@zalo'=$profile.zaloContactUrl;'@maps'=$profile.googleMapsDirectionsUrl }
    $profileChanged=[int]$profileSame.ExecuteScalar() -ne 1
    $profileUpdate=Command 'UPDATE dbo.HotelProfileSetting SET HotelName=@name,AddressText=@address,OpeningHoursText=@hours,StandardCheckInTime=@checkin,StandardCheckOutTime=@checkout,HotlinePhone=@phone,SupportEmail=@email,ZaloContactUrl=@zalo,GoogleMapsDirectionsUrl=@maps,GoogleMapsEmbedUrl=NULL,Latitude=NULL,Longitude=NULL,UpdatedByUserId=NULL,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=1' @{ '@name'=$profile.hotelName;'@address'=$profile.addressText;'@hours'=$profile.openingHoursText;'@checkin'=[TimeSpan]::Parse($profile.standardCheckInTime);'@checkout'=[TimeSpan]::Parse($profile.standardCheckOutTime);'@phone'=$profile.hotlinePhone;'@email'=$profile.supportEmail;'@zalo'=$profile.zaloContactUrl;'@maps'=$profile.googleMapsDirectionsUrl }
    if($profileChanged -and $profileUpdate.ExecuteNonQuery() -ne 1){throw 'Existing profile singleton required.'}
    $inserted=0
    foreach($policy in $approval.policies){
        $existing=Command 'SELECT COUNT(*) FROM dbo.PolicyFaqEntry WHERE EntryCode=@code' @{'@code'=$policy.entryCode}
        if([int]$existing.ExecuteScalar() -gt 0){
            $same=Command 'SELECT COUNT(*) FROM dbo.PolicyFaqEntry WHERE EntryCode=@code AND VersionTag=@version AND ContentType=@type AND Category=@category AND TitleOrQuestion=@title AND ApprovedBodyOrAnswer=@body AND IsPublished=1 AND IsCurrentVersion=1 AND ApprovedAtUtc IS NOT NULL' @{'@code'=$policy.entryCode;'@version'=$policy.versionTag;'@type'=$policy.contentType;'@category'=$policy.category;'@title'=$policy.titleOrQuestion;'@body'=$policy.approvedBodyOrAnswer}
            if([int]$same.ExecuteScalar() -ne 1){throw 'Existing publication differs; immutable history preserved.'};continue
        }
        $insert=Command 'INSERT dbo.PolicyFaqEntry(Id,EntryCode,ContentType,Category,TitleOrQuestion,ApprovedBodyOrAnswer,VersionTag,SortOrder,IsPublished,IsCurrentVersion,ApprovedByUserId,ApprovedAtUtc,UpdatedAtUtc) VALUES(NEWID(),@code,@type,@category,@title,@body,@version,@sort,1,1,NULL,SYSUTCDATETIME(),SYSUTCDATETIME())' @{'@code'=$policy.entryCode;'@type'=$policy.contentType;'@category'=$policy.category;'@title'=$policy.titleOrQuestion;'@body'=$policy.approvedBodyOrAnswer;'@version'=$policy.versionTag;'@sort'=$policy.sortOrder}
        [void]$insert.ExecuteNonQuery();$inserted++
    }
    if(!$profileChanged -and $inserted -eq 0){$transaction.Rollback();$transaction=$null;$receipt.Mode='NO_CHANGE';$receipt | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath $ReceiptPath -Encoding UTF8;Write-Output 'NO_CHANGE: approved content already matches; no rows or audit appended.';return}
    $audit=Command "INSERT dbo.AuditLog(ActorUserId,ActorType,ActorRoleSnapshot,ActionCode,EntityType,EntityId,Summary,Reason,CorrelationId,OccurredAtUtc) VALUES(NULL,N'SYSTEM',NULL,N'G02_CONTENT_PUBLISHED',N'PublicContentRelease',N'G02-2026-11-11-v1.0',N'Updated approved G02 Development profile and content; placeholder destinations are not externally verified.',N'GO-G02-ONEPASS-01',@correlation,SYSUTCDATETIME())" @{'@correlation'=[Guid]::NewGuid().ToString('N')}
    [void]$audit.ExecuteNonQuery();$transaction.Commit();$transaction=$null;$receipt.Mode='APPLIED';$receipt | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath $ReceiptPath -Encoding UTF8;Write-Output 'APPLIED: approved Development profile and content; placeholder links enabled in Development only.'
} finally {if($null -ne $transaction){$transaction.Rollback()};$db.Dispose()}
