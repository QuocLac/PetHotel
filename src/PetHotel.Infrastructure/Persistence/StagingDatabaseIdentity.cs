using Microsoft.EntityFrameworkCore;

namespace PetHotel.Infrastructure.Persistence;

public static class StagingDatabaseIdentity
{
    public static async Task<bool> IsApproved(AppDbContext db, CancellationToken ct = default) =>
        await db.Database.SqlQueryRaw<int>("""
            SELECT CASE WHEN DB_NAME() = N'PetHotel_Staging'
                AND EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0
                    AND name=N'MyPet.Staging' AND CONVERT(nvarchar(100),value)=N'LOCAL_SYNTHETIC_V1')
                AND ORIGINAL_LOGIN() = N'pethotel_staging_app'
                AND USER_NAME() = N'pethotel_staging_app'
                AND ISNULL(IS_SRVROLEMEMBER('sysadmin'), 1) = 0
                AND ISNULL(IS_MEMBER('db_owner'), 1) = 0
                AND ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CONTROL'), 1) = 0
                AND ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER'), 1) = 0
                AND ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CREATE TABLE'), 1) = 0
                THEN 1 ELSE 0 END AS [Value]
            """).SingleAsync(ct) == 1;
}
