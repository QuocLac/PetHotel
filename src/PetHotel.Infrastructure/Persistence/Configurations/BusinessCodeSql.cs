namespace PetHotel.Infrastructure.Persistence.Configurations;

internal static class BusinessCodeSql
{
    // An insert receives a unique placeholder until the SQL trigger issues the visible reference.
    internal const string TemporaryDefault = "N'~' + LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 31)";
}
