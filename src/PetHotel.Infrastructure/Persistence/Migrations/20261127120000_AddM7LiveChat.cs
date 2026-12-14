using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations;

public partial class AddM7LiveChat : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_SupportRequest_PreferredChannel", "SupportRequest", "dbo");
        migrationBuilder.DropCheckConstraint("CK_SupportRequest_RequiredText", "SupportRequest", "dbo");
        migrationBuilder.AddCheckConstraint("CK_SupportRequest_PreferredChannel", "SupportRequest", "[PreferredChannel] IN (N'PHONE_CALL', N'ZALO', N'EMAIL', N'LIVE_CHAT')", "dbo");
        migrationBuilder.AddCheckConstraint("CK_SupportRequest_RequiredText", "SupportRequest", "LEN(LTRIM(RTRIM([ContactName]))) > 0 AND LEN(LTRIM(RTRIM([TopicSummary]))) > 0 AND (([PreferredChannel] = N'LIVE_CHAT' AND [SourceContext] = N'CHATBOT_ESCALATION' AND [CustomerId] IS NOT NULL AND [RelatedBookingId] IS NULL) OR ([PreferredChannel] <> N'LIVE_CHAT' AND LEN(LTRIM(RTRIM([ContactPhone]))) > 0))", "dbo");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Do not silently delete or rewrite customer conversations when rolling back.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM dbo.SupportRequest WHERE PreferredChannel = N'LIVE_CHAT') THROW 51000, 'Live chat history must be preserved; rollback requires an approved data migration.', 1;");
        migrationBuilder.DropCheckConstraint("CK_SupportRequest_PreferredChannel", "SupportRequest", "dbo");
        migrationBuilder.DropCheckConstraint("CK_SupportRequest_RequiredText", "SupportRequest", "dbo");
        migrationBuilder.AddCheckConstraint("CK_SupportRequest_PreferredChannel", "SupportRequest", "[PreferredChannel] IN (N'PHONE_CALL', N'ZALO', N'EMAIL')", "dbo");
        migrationBuilder.AddCheckConstraint("CK_SupportRequest_RequiredText", "SupportRequest", "LEN(LTRIM(RTRIM([ContactName]))) > 0 AND LEN(LTRIM(RTRIM([ContactPhone]))) > 0 AND LEN(LTRIM(RTRIM([TopicSummary]))) > 0", "dbo");
    }
}
