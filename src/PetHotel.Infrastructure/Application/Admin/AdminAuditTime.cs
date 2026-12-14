using System.Globalization;
namespace PetHotel.Infrastructure.Application.Admin;
public static class AdminAuditTime
{
    // AuditLog uses datetime2(3); date-only inputs mean full Vietnamese calendar days.
    public static DateTime? Bound(string? raw,DateTime? parsed,bool upper)
    {
        if(raw is {Length:10}&&DateOnly.TryParseExact(raw,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
        {var start=DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue).AddHours(-7),DateTimeKind.Utc);return upper?start.AddDays(1).AddMilliseconds(-1):start;}
        return parsed;
    }
}
