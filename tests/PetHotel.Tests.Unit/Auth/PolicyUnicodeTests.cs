using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Unit.Auth;

public sealed class PolicyUnicodeTests
{
    [Theory]
    [InlineData("55555555-5555-4555-8555-000000000001", "Chính sách Bảo vệ Dữ liệu Cá nhân (Phiên bản v1.0)", "D6C472D714D9FEF66C04C9885C554CF15D8CCD73A4D2416B7FCF953228DF26B2")]
    [InlineData("55555555-5555-4555-8555-000000000002", "Điều khoản Đồng ý Nhận Thông tin Khuyến mãi & Tiếp thị (Phiên bản v1.0)", "37A2406D0C8DCFD24685632178CD75FA06B0149A1499A2B665C0751544A569E0")]
    public void ApprovedSeedTitlesAndBodiesKeepOrdinalUnicodeAndHashes(string id, string title, string bodyHash)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=Unused;Integrated Security=True").Options);
        var row = db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(PolicyFaqEntry))!.GetSeedData()
            .Single(r => (Guid)r["Id"]! == Guid.Parse(id));
        Assert.Equal(title, row["TitleOrQuestion"]);
        var body = Assert.IsType<string>(row["ApprovedBodyOrAnswer"]);
        Assert.Equal(bodyHash, Convert.ToHexString(SHA256.HashData(Encoding.Unicode.GetBytes(body))));
        var utf8 = new UTF8Encoding(false, true);
        Assert.Equal(title, utf8.GetString(utf8.GetBytes(title)));
        Assert.Equal(body, utf8.GetString(utf8.GetBytes(body)));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        foreach (var canonical in new[] { title, body })
            Assert.NotEqual(canonical, Encoding.GetEncoding(1258).GetString(utf8.GetBytes(canonical)));
    }
}
