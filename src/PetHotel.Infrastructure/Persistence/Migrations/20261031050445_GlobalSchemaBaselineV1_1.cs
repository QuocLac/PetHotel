using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GlobalSchemaBaselineV1_1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AddonService",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TargetSpecies = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PricingUnit = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    MinWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaxWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    IsPubliclyVisible = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AddonService", x => x.Id);
                    table.CheckConstraint("CK_AddonService_PricingUnit", "[PricingUnit] IN (N'PER_BOOKING_PET', N'PER_NIGHT', N'PER_OCCURRENCE')");
                    table.CheckConstraint("CK_AddonService_TargetSpecies", "[TargetSpecies] IN (N'DOG', N'CAT', N'BOTH')");
                    table.CheckConstraint("CK_AddonService_UnitPrice", "[UnitPrice] >= 0");
                    table.CheckConstraint("CK_AddonService_WeightBounds", "([MinWeightKg] IS NULL OR [MinWeightKg] >= 0) AND ([MaxWeightKg] IS NULL OR [MaxWeightKg] > 0) AND ([MinWeightKg] IS NULL OR [MaxWeightKg] IS NULL OR [MaxWeightKg] > [MinWeightKg])");
                });

            migrationBuilder.CreateTable(
                name: "Amenity",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IconKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsFilterable = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Amenity", x => x.Id);
                    table.CheckConstraint("CK_Amenity_Category", "[Category] IN (N'CLIMATE', N'SAFETY', N'COMFORT', N'PREFERENCE')");
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    IsSystemRole = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                    table.CheckConstraint("CK_AspNetRoles_SystemCatalog", "[NormalizedName] IN (N'CUSTOMER', N'STAFF', N'ADMIN') AND [IsSystemRole] = 1");
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AccountStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DeactivatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastLoginAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                    table.CheckConstraint("CK_AspNetUsers_AccessFailedCount", "[AccessFailedCount] >= 0");
                    table.CheckConstraint("CK_AspNetUsers_AccountStatus", "[AccountStatus] IN (N'ACTIVE', N'LOCKED', N'DEACTIVATED')");
                    table.CheckConstraint("CK_AspNetUsers_DeactivatedMeta", "[AccountStatus] <> N'DEACTIVATED' OR [DeactivatedAtUtc] IS NOT NULL");
                    table.CheckConstraint("CK_AspNetUsers_FullName", "LEN(LTRIM(RTRIM([FullName]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "RoomType",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    ShortSummary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TargetSpecies = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MinWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MaxWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MaxCombinedWeightKg = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    MaxHeightCm = table.Column<int>(type: "int", nullable: true),
                    AreaSqm = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    LengthCm = table.Column<int>(type: "int", nullable: true),
                    WidthCm = table.Column<int>(type: "int", nullable: true),
                    HeightCm = table.Column<int>(type: "int", nullable: true),
                    MaxSlotsPerRoom = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SuitabilityNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomType", x => x.Id);
                    table.CheckConstraint("CK_RoomType_CombinedWeight", "[MaxCombinedWeightKg] IS NULL OR ([MaxCombinedWeightKg] > 0 AND [MaxCombinedWeightKg] <= 200.00)");
                    table.CheckConstraint("CK_RoomType_Dimensions", "[AreaSqm] > 0 AND ([MaxHeightCm] IS NULL OR [MaxHeightCm] > 0) AND ([LengthCm] IS NULL OR [LengthCm] > 0) AND ([WidthCm] IS NULL OR [WidthCm] > 0) AND ([HeightCm] IS NULL OR [HeightCm] > 0)");
                    table.CheckConstraint("CK_RoomType_MaxSlots", "[MaxSlotsPerRoom] >= 1 AND [MaxSlotsPerRoom] <= 10");
                    table.CheckConstraint("CK_RoomType_TargetSpecies", "[TargetSpecies] IN (N'DOG', N'CAT')");
                    table.CheckConstraint("CK_RoomType_WeightBounds", "[MinWeightKg] >= 0 AND [MaxWeightKg] > [MinWeightKg]");
                });

            migrationBuilder.CreateTable(
                name: "SurchargeRule",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RuleCategory = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CalculationMethod = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    FlatAmountVnd = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    RatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    AppliesFromDate = table.Column<DateOnly>(type: "date", nullable: true),
                    AppliesToDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TriggerTimeStart = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    TriggerTimeEnd = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsPubliclyListed = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SurchargeRule", x => x.Id);
                    table.CheckConstraint("CK_SurchargeRule_CalculationMethod", "[CalculationMethod] IN (N'FIXED_AMOUNT', N'PERCENT_OF_BASE_NIGHT', N'PER_HOUR')");
                    table.CheckConstraint("CK_SurchargeRule_Category", "[RuleCategory] IN (N'EARLY_CHECKIN', N'LATE_CHECKOUT', N'HOLIDAY_SURCHARGE', N'EXTRA_CARE', N'OTHER')");
                    table.CheckConstraint("CK_SurchargeRule_Dates", "[AppliesToDate] IS NULL OR [AppliesFromDate] IS NULL OR [AppliesToDate] >= [AppliesFromDate]");
                    table.CheckConstraint("CK_SurchargeRule_MethodXor", "([CalculationMethod] IN (N'FIXED_AMOUNT', N'PER_HOUR') AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd] >= 0 AND [RatePercent] IS NULL) OR ([CalculationMethod] = N'PERCENT_OF_BASE_NIGHT' AND [RatePercent] IS NOT NULL AND [RatePercent] > 0 AND [RatePercent] <= 300.00 AND [FlatAmountVnd] IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "dbo",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuditLog",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ActorRoleSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ActionCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IpAddressHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IpHashKeyVersion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLog", x => x.Id);
                    table.CheckConstraint("CK_AuditLog_ActorType", "[ActorType] IN (N'USER', N'SYSTEM', N'WEBHOOK', N'ANONYMOUS')");
                    table.CheckConstraint("CK_AuditLog_IpHashPair", "([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL) OR ([IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL)");
                    table.CheckConstraint("CK_AuditLog_TextNonEmpty", "LEN(LTRIM(RTRIM([ActionCode]))) > 0 AND LEN(LTRIM(RTRIM([Summary]))) > 0 AND ([Reason] IS NULL OR LEN(LTRIM(RTRIM([Reason]))) > 0)");
                    table.ForeignKey(
                        name: "FK_AuditLog_ActorUser",
                        column: x => x.ActorUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerProfile",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhoneSecondary = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ZaloPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AddressLine = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    District = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PreferredContactMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "PHONE"),
                    InternalStaffNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerProfile", x => x.Id);
                    table.CheckConstraint("CK_CustomerProfile_PreferredContactMethod", "[PreferredContactMethod] IN (N'PHONE', N'EMAIL', N'ZALO')");
                    table.ForeignKey(
                        name: "FK_CustomerProfile_AspNetUsers",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmailDispatchLog",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecipientEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    TemplateCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    RelatedEntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RelatedEntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ProviderName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    DeliveryStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    NextRetryAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LastErrorSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailDispatchLog", x => x.Id);
                    table.CheckConstraint("CK_EmailDispatchLog_AttemptCount", "[AttemptCount] >= 0");
                    table.CheckConstraint("CK_EmailDispatchLog_DeliveryStatus", "[DeliveryStatus] IN (N'QUEUED', N'SENT_TO_PROVIDER', N'FAILED_RETRYABLE', N'FAILED_PERMANENT', N'FALLBACK_IN_APP_ONLY', N'FALLBACK_LOG_ONLY')");
                    table.CheckConstraint("CK_EmailDispatchLog_ProviderName", "[ProviderName] IN (N'RESEND', N'SMTP', N'FALLBACK_LOG_ONLY')");
                    table.ForeignKey(
                        name: "FK_EmailDispatchLog_RecipientUser",
                        column: x => x.RecipientUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HotelProfileSetting",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    HotelName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AddressText = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OpeningHoursText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StandardCheckInTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    StandardCheckOutTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    HotlinePhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SupportEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    ZaloContactUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    GoogleMapsDirectionsUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GoogleMapsEmbedUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HotelProfileSetting", x => x.Id);
                    table.CheckConstraint("CK_HotelProfileSetting_GeoBounds", "([Latitude] IS NULL OR ([Latitude] >= -90 AND [Latitude] <= 90)) AND ([Longitude] IS NULL OR ([Longitude] >= -180 AND [Longitude] <= 180))");
                    table.CheckConstraint("CK_HotelProfileSetting_Singleton", "[Id] = 1");
                    table.ForeignKey(
                        name: "FK_HotelProfileSetting_UpdatedByUser",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InAppNotification",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotificationType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MessageBody = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    TargetEntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TargetEntityId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DeduplicationKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InAppNotification", x => x.Id);
                    table.CheckConstraint("CK_InAppNotification_Priority", "[Priority] IN (N'NORMAL', N'HIGH', N'CRITICAL_ALERT')");
                    table.ForeignKey(
                        name: "FK_InAppNotification_RecipientUser",
                        column: x => x.RecipientUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PolicyFaqEntry",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TitleOrQuestion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ApprovedBodyOrAnswer = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    VersionTag = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    IsCurrentVersion = table.Column<bool>(type: "bit", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PolicyFaqEntry", x => x.Id);
                    table.UniqueConstraint("UX_PolicyFaqEntry_CodeVersion", x => new { x.EntryCode, x.VersionTag });
                    table.CheckConstraint("CK_PolicyFaqEntry_Category", "[Category] IN (N'BOOKING', N'VACCINE', N'PRICING', N'CARE', N'PRIVACY', N'GENERAL')");
                    table.CheckConstraint("CK_PolicyFaqEntry_ContentType", "[ContentType] IN (N'SERVICE_POLICY', N'FAQ_ITEM', N'PRIVACY_POLICY')");
                    table.CheckConstraint("CK_PolicyFaqEntry_CurrentMustBePublished", "[IsCurrentVersion] = 0 OR [IsPublished] = 1");
                    table.ForeignKey(
                        name: "FK_PolicyFaqEntry_ApprovedByUser",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PromotionCode",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DiscountType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FlatAmountVnd = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    RatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaxDiscountCapAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    MinBookingSubtotalAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    MinNightsRequired = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ValidToUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    MaxTotalUsageCount = table.Column<int>(type: "int", nullable: true),
                    CurrentConfirmedUsageCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MaxUsagePerCustomer = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AllowOnHolidayDates = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionCode", x => x.Id);
                    table.CheckConstraint("CK_PromotionCode_DiscountType", "[DiscountType] IN (N'PERCENTAGE', N'FIXED_AMOUNT')");
                    table.CheckConstraint("CK_PromotionCode_DiscountXor", "([DiscountType] = N'FIXED_AMOUNT' AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd] > 0 AND [RatePercent] IS NULL AND [MaxDiscountCapAmount] IS NULL) OR ([DiscountType] = N'PERCENTAGE' AND [RatePercent] IS NOT NULL AND [RatePercent] > 0 AND [RatePercent] <= 100.00 AND [FlatAmountVnd] IS NULL AND ([MaxDiscountCapAmount] IS NULL OR [MaxDiscountCapAmount] > 0))");
                    table.CheckConstraint("CK_PromotionCode_UsageBounds", "[MinBookingSubtotalAmount] >= 0 AND [MinNightsRequired] >= 1 AND [ValidToUtc] > [ValidFromUtc] AND [MaxUsagePerCustomer] >= 1 AND [CurrentConfirmedUsageCount] >= 0 AND ([MaxTotalUsageCount] IS NULL OR ([MaxTotalUsageCount] >= 1 AND [CurrentConfirmedUsageCount] <= [MaxTotalUsageCount]))");
                    table.ForeignKey(
                        name: "FK_PromotionCode_CreatedByUser",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationRecord",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PeriodStartUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PeriodEndUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    TotalMatchedCount = table.Column<int>(type: "int", nullable: false),
                    TotalDiscrepancyCount = table.Column<int>(type: "int", nullable: false),
                    ProviderReportedNetAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    SystemRecordedNetAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExecutedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationRecord", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationRecord_Counts", "[TotalMatchedCount] >= 0 AND [TotalDiscrepancyCount] >= 0");
                    table.CheckConstraint("CK_ReconciliationRecord_Period", "[PeriodEndUtc] > [PeriodStartUtc]");
                    table.CheckConstraint("CK_ReconciliationRecord_Status", "[Status] IN (N'OPEN', N'BALANCED', N'DISCREPANCY_OPEN', N'RESOLVED')");
                    table.ForeignKey(
                        name: "FK_ReconciliationRecord_ExecutedByUser",
                        column: x => x.ExecutedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffProfile",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    JobTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActiveDuty = table.Column<bool>(type: "bit", nullable: false),
                    HiredDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffProfile", x => x.Id);
                    table.CheckConstraint("CK_StaffProfile_StaffCode", "LEN(LTRIM(RTRIM([StaffCode]))) > 0");
                    table.ForeignKey(
                        name: "FK_StaffProfile_CreatedByUser",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffProfile_User",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Room",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FloorOrZone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OperationalStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    SlotCapacity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Room", x => x.Id);
                    table.CheckConstraint("CK_Room_OperationalStatus", "[OperationalStatus] IN (N'AVAILABLE', N'CLEANING', N'MAINTENANCE', N'OUT_OF_SERVICE')");
                    table.CheckConstraint("CK_Room_SlotCapacity", "[SlotCapacity] >= 1 AND [SlotCapacity] <= 10");
                    table.ForeignKey(
                        name: "FK_Room_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomPricingTier",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TierName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    MinWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    MaxWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    PricePerNightVnd = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    AdditionalPetPricePerNightVnd = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomPricingTier", x => x.Id);
                    table.CheckConstraint("CK_RoomPricingTier_BaseRate", "[PricePerNightVnd] >= 0");
                    table.CheckConstraint("CK_RoomPricingTier_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]");
                    table.CheckConstraint("CK_RoomPricingTier_SharedRate", "[AdditionalPetPricePerNightVnd] IS NULL OR ([AdditionalPetPricePerNightVnd] >= 0 AND [AdditionalPetPricePerNightVnd] <= [PricePerNightVnd])");
                    table.CheckConstraint("CK_RoomPricingTier_WeightBounds", "[MinWeightKg] >= 0 AND [MaxWeightKg] > [MinWeightKg]");
                    table.ForeignKey(
                        name: "FK_RoomPricingTier_CreatedByUser",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomPricingTier_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomTypeAddon",
                schema: "dbo",
                columns: table => new
                {
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddonServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsIncludedComplimentary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypeAddon", x => new { x.RoomTypeId, x.AddonServiceId });
                    table.ForeignKey(
                        name: "FK_RoomTypeAddon_AddonService",
                        column: x => x.AddonServiceId,
                        principalSchema: "dbo",
                        principalTable: "AddonService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomTypeAddon_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoomTypeAmenity",
                schema: "dbo",
                columns: table => new
                {
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmenityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypeAmenity", x => new { x.RoomTypeId, x.AmenityId });
                    table.ForeignKey(
                        name: "FK_RoomTypeAmenity_Amenity",
                        column: x => x.AmenityId,
                        principalSchema: "dbo",
                        principalTable: "Amenity",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomTypeAmenity_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmergencyContact",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AlternatePhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PriorityOrder = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmergencyContact", x => x.Id);
                    table.CheckConstraint("CK_EmergencyContact_NonEmpty", "LEN(LTRIM(RTRIM([FullName]))) > 0 AND LEN(LTRIM(RTRIM([PhoneNumber]))) > 0");
                    table.CheckConstraint("CK_EmergencyContact_PriorityOrder", "[PriorityOrder] >= 1");
                    table.ForeignKey(
                        name: "FK_EmergencyContact_Customer",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MediaAsset",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerCustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetCategory = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    VisibilityScope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MediaKind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    StorageProvider = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StorageObjectKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Checksum = table.Column<string>(type: "char(64)", unicode: false, maxLength: 64, nullable: false),
                    LifecycleStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RetentionExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaAsset", x => x.Id);
                    table.CheckConstraint("CK_MediaAsset_AssetCategory", "[AssetCategory] IN (N'ROOM_TYPE_PUBLIC', N'PET_AVATAR', N'VACCINE_CERTIFICATE', N'STAY_CARE_UPDATE', N'INCIDENT_EVIDENCE')");
                    table.CheckConstraint("CK_MediaAsset_LifecycleStatus", "[LifecycleStatus] IN (N'PENDING_UPLOAD', N'ACTIVE', N'SOFT_DELETED', N'PURGED_RETENTION')");
                    table.CheckConstraint("CK_MediaAsset_MediaKind", "[MediaKind] IN (N'IMAGE', N'VIDEO', N'DOCUMENT_PDF')");
                    table.CheckConstraint("CK_MediaAsset_OwnershipScope", "([VisibilityScope] = N'PUBLIC' AND [AssetCategory] = N'ROOM_TYPE_PUBLIC' AND [OwnerCustomerId] IS NULL) OR ([VisibilityScope] <> N'PUBLIC' AND [AssetCategory] <> N'ROOM_TYPE_PUBLIC' AND [OwnerCustomerId] IS NOT NULL)");
                    table.CheckConstraint("CK_MediaAsset_SizeBytes", "[SizeBytes] > 0");
                    table.CheckConstraint("CK_MediaAsset_VisibilityScope", "[VisibilityScope] IN (N'PUBLIC', N'OWNER_AND_STAFF', N'STAFF_ONLY')");
                    table.ForeignKey(
                        name: "FK_MediaAsset_OwnerCustomer",
                        column: x => x.OwnerCustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MediaAsset_UploadedByUser",
                        column: x => x.UploadedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserConsentRecord",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsentSequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PolicyEntryCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PolicyVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsGranted = table.Column<bool>(type: "bit", nullable: false),
                    SourceChannel = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IpAddressHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IpHashKeyVersion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    ActionAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserConsentRecord", x => x.Id);
                    table.CheckConstraint("CK_UserConsent_ConsentType", "[ConsentType] IN (N'PRIVACY_POLICY', N'MARKETING_COMMUNICATION')");
                    table.CheckConstraint("CK_UserConsent_IpHashPair", "([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL) OR ([IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL)");
                    table.CheckConstraint("CK_UserConsent_PolicyCodeMatch", "([ConsentType] = N'PRIVACY_POLICY' AND [PolicyEntryCode] = N'PRIVACY_POLICY') OR ([ConsentType] = N'MARKETING_COMMUNICATION' AND [PolicyEntryCode] = N'MARKETING_CONSENT_TERMS')");
                    table.CheckConstraint("CK_UserConsent_SourceChannel", "[SourceChannel] IN (N'REGISTRATION_FORM', N'ACCOUNT_PRIVACY_SETTINGS', N'BOOKING_CHECKOUT')");
                    table.ForeignKey(
                        name: "FK_UserConsent_PolicyVersion",
                        columns: x => new { x.PolicyEntryCode, x.PolicyVersion },
                        principalSchema: "dbo",
                        principalTable: "PolicyFaqEntry",
                        principalColumns: new[] { "EntryCode", "VersionTag" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserConsent_User",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Booking",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckInDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CheckOutDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NightsCount = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATEDIFF(DAY, [CheckInDate], [CheckOutDate])", stored: true),
                    PlannedDropOffTime = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    PlannedPickUpTime = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    CustomerNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    StaffInternalNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BookingStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    PaymentStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    AppliedPromotionCodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AppliedPromoCodeSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CurrencyCode = table.Column<string>(type: "char(3)", unicode: false, maxLength: 3, nullable: false),
                    SubtotalRoomAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    SubtotalAddonAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    SubtotalSurchargeAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    FinalTotalAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    RequiredDepositAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    DepositDueAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ActualCheckInAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ActualCheckOutAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Booking", x => x.Id);
                    table.UniqueConstraint("AK_Booking_Id_Customer", x => new { x.Id, x.CustomerId });
                    table.CheckConstraint("CK_Booking_Amounts", "[SubtotalRoomAmount] >= 0 AND [SubtotalAddonAmount] >= 0 AND [SubtotalSurchargeAmount] >= 0 AND [DiscountAmount] >= 0 AND [FinalTotalAmount] >= 0 AND [RequiredDepositAmount] >= 0 AND [RequiredDepositAmount] <= [FinalTotalAmount]");
                    table.CheckConstraint("CK_Booking_BookingStatus", "[BookingStatus] IN (N'PENDING', N'CONFIRMED', N'REJECTED', N'CHECKED_IN', N'CHECKED_OUT', N'CANCELLED', N'NO_SHOW')");
                    table.CheckConstraint("CK_Booking_CancellationMeta", "[BookingStatus] <> N'CANCELLED' OR ([CancelledAtUtc] IS NOT NULL AND [CancellationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([CancellationReason]))) > 0)");
                    table.CheckConstraint("CK_Booking_CurrencyCode", "[CurrencyCode] = 'VND'");
                    table.CheckConstraint("CK_Booking_Dates", "[CheckOutDate] > [CheckInDate]");
                    table.CheckConstraint("CK_Booking_PaymentStatus", "[PaymentStatus] IN (N'UNPAID', N'DEPOSIT_PENDING', N'DEPOSIT_PAID', N'PARTIALLY_PAID', N'PAID_IN_FULL', N'REFUND_PENDING', N'PARTIALLY_REFUNDED', N'REFUNDED')");
                    table.CheckConstraint("CK_Booking_RejectionReason", "[BookingStatus] <> N'REJECTED' OR ([RejectionReason] IS NOT NULL AND LEN(LTRIM(RTRIM([RejectionReason]))) > 0)");
                    table.ForeignKey(
                        name: "FK_Booking_AppliedPromotionCode",
                        column: x => x.AppliedPromotionCodeId,
                        principalSchema: "dbo",
                        principalTable: "PromotionCode",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Booking_Customer",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Booking_ReviewedByUser",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomMaintenanceBlock",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlockType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomMaintenanceBlock", x => x.Id);
                    table.CheckConstraint("CK_RoomMaintenanceBlock_BlockType", "[BlockType] IN (N'DEEP_CLEANING', N'REPAIR_MAINTENANCE', N'QUARANTINE_SANITIZATION', N'OUT_OF_SERVICE')");
                    table.CheckConstraint("CK_RoomMaintenanceBlock_Dates", "[EndDate] > [StartDate]");
                    table.CheckConstraint("CK_RoomMaintenanceBlock_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
                    table.CheckConstraint("CK_RoomMaintenanceBlock_Status", "[Status] IN (N'SCHEDULED', N'IN_PROGRESS', N'COMPLETED', N'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_RoomMaintenanceBlock_CreatedByUser",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomMaintenanceBlock_Room",
                        column: x => x.RoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomNightOwnership",
                schema: "dbo",
                columns: table => new
                {
                    RoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomNightOwnership", x => new { x.RoomId, x.StayDate });
                    table.UniqueConstraint("AK_RoomNightOwnership_Owner", x => new { x.RoomId, x.StayDate, x.CustomerId });
                    table.ForeignKey(
                        name: "FK_RoomNightOwnership_Customer",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomNightOwnership_Room",
                        column: x => x.RoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Pet",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Species = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Breed = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Sex = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    IsNeutered = table.Column<bool>(type: "bit", nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EstimatedAgeMonths = table.Column<int>(type: "int", nullable: true),
                    WeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CoatColor = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    MicrochipNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AvatarMediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreferredEmergencyContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pet", x => x.Id);
                    table.UniqueConstraint("AK_Pet_Id_Customer", x => new { x.Id, x.CustomerId });
                    table.CheckConstraint("CK_Pet_EstimatedAgeMonths", "[EstimatedAgeMonths] IS NULL OR [EstimatedAgeMonths] >= 0");
                    table.CheckConstraint("CK_Pet_Sex", "[Sex] IN (N'MALE', N'FEMALE', N'UNKNOWN')");
                    table.CheckConstraint("CK_Pet_Species", "[Species] IN (N'DOG', N'CAT')");
                    table.CheckConstraint("CK_Pet_WeightKg", "[WeightKg] > 0 AND [WeightKg] <= 150");
                    table.ForeignKey(
                        name: "FK_Pet_AvatarMediaAsset",
                        column: x => x.AvatarMediaAssetId,
                        principalSchema: "dbo",
                        principalTable: "MediaAsset",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pet_Customer",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pet_PreferredEmergencyContact",
                        column: x => x.PreferredEmergencyContactId,
                        principalSchema: "dbo",
                        principalTable: "EmergencyContact",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomTypeMedia",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypeMedia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomTypeMedia_MediaAsset",
                        column: x => x.MediaAssetId,
                        principalSchema: "dbo",
                        principalTable: "MediaAsset",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomTypeMedia_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingChangeRequest",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ProposedCheckInDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ProposedCheckOutDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CustomerReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CalculatedRefundableAmountSnapshot = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    AppliedPolicyNoteSnapshot = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    StaffDecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingChangeRequest", x => x.Id);
                    table.CheckConstraint("CK_BookingChangeRequest_CustomerReason", "LEN(LTRIM(RTRIM([CustomerReason]))) > 0");
                    table.CheckConstraint("CK_BookingChangeRequest_RefundableAmount", "[CalculatedRefundableAmountSnapshot] IS NULL OR [CalculatedRefundableAmountSnapshot] >= 0");
                    table.CheckConstraint("CK_BookingChangeRequest_RequestStatus", "[RequestStatus] IN (N'PENDING', N'APPROVED', N'REJECTED', N'WITHDRAWN')");
                    table.CheckConstraint("CK_BookingChangeRequest_RequestType", "[RequestType] IN (N'DATE_CHANGE', N'CANCELLATION')");
                    table.CheckConstraint("CK_ChangeRequest_Dates", "([RequestType] = N'DATE_CHANGE' AND [ProposedCheckInDate] IS NOT NULL AND [ProposedCheckOutDate] IS NOT NULL AND [ProposedCheckOutDate] > [ProposedCheckInDate]) OR ([RequestType] = N'CANCELLATION' AND [ProposedCheckInDate] IS NULL AND [ProposedCheckOutDate] IS NULL)");
                    table.ForeignKey(
                        name: "FK_BookingChangeRequest_Booking",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChangeRequest_RequestedByUser",
                        column: x => x.RequestedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChangeRequest_ReviewedByUser",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingStatusHistory",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingStatusHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingStatusHistory_Booking",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingStatusHistory_ChangedByUser",
                        column: x => x.ChangedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransaction",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentPurpose = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EnvironmentMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    CurrencyCode = table.Column<string>(type: "char(3)", unicode: false, maxLength: 3, nullable: false),
                    TransactionStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ProviderTransactionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ProviderReferenceCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    InitiatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmedByStaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaidAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FailureCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    FailureMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReconciliationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransaction", x => x.Id);
                    table.UniqueConstraint("AK_PaymentTransaction_Id_Booking", x => new { x.Id, x.BookingId });
                    table.CheckConstraint("CK_PaymentTransaction_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_PaymentTransaction_CurrencyCode", "[CurrencyCode] = 'VND'");
                    table.CheckConstraint("CK_PaymentTransaction_EnvironmentMode", "[EnvironmentMode] IN (N'PRODUCTION', N'SANDBOX', N'MANUAL')");
                    table.CheckConstraint("CK_PaymentTransaction_PaymentMethod", "[PaymentMethod] IN (N'GATEWAY_ONLINE', N'BANK_TRANSFER_VERIFIED', N'CASH_AT_COUNTER')");
                    table.CheckConstraint("CK_PaymentTransaction_PaymentPurpose", "[PaymentPurpose] IN (N'DEPOSIT', N'BALANCE_SETTLEMENT', N'FULL_PAYMENT', N'ADDITIONAL_CHARGE')");
                    table.CheckConstraint("CK_PaymentTransaction_ProviderName", "LEN(LTRIM(RTRIM([ProviderName]))) > 0");
                    table.CheckConstraint("CK_PaymentTransaction_ReconciliationStatus", "[ReconciliationStatus] IN (N'NOT_REQUIRED', N'UNRECONCILED', N'MATCHED', N'DISCREPANCY')");
                    table.CheckConstraint("CK_PaymentTransaction_TransactionStatus", "[TransactionStatus] IN (N'INITIATED', N'PENDING_PROVIDER', N'SUCCEEDED', N'FAILED', N'EXPIRED', N'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_Booking",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_ConfirmedByStaffUser",
                        column: x => x.ConfirmedByStaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransaction_InitiatedByUser",
                        column: x => x.InitiatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PromotionRedemption",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PromotionCodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscountAmountSnapshot = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    RedemptionStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    RedeemedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReleaseReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionRedemption", x => x.Id);
                    table.CheckConstraint("CK_PromotionRedemption_RedemptionStatus", "[RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED', N'RELEASED')");
                    table.CheckConstraint("CK_PromotionRedemption_StatusMeta", "[DiscountAmountSnapshot] > 0 AND (([RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED') AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL) OR ([RedemptionStatus] = N'RELEASED' AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ReleaseReason]))) > 0))");
                    table.ForeignKey(
                        name: "FK_PromotionRedemption_BookingCustomer",
                        columns: x => new { x.BookingId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PromotionRedemption_Code",
                        column: x => x.PromotionCodeId,
                        principalSchema: "dbo",
                        principalTable: "PromotionCode",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StayReview",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    ModerationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ModeratedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModeratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ModerationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StaffPublicReply = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RepliedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StayReview", x => x.Id);
                    table.CheckConstraint("CK_StayReview_Comment", "LEN(LTRIM(RTRIM([Comment]))) > 0");
                    table.CheckConstraint("CK_StayReview_ModerationReason", "[ModerationStatus] <> N'REJECTED_HIDDEN' OR ([ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ModerationReason]))) > 0)");
                    table.CheckConstraint("CK_StayReview_ModerationStatus", "[ModerationStatus] IN (N'PENDING', N'APPROVED_PUBLIC', N'REJECTED_HIDDEN')");
                    table.CheckConstraint("CK_StayReview_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_StayReview_Booking_Customer",
                        columns: x => new { x.BookingId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayReview_ModeratedByUser",
                        column: x => x.ModeratedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayReview_RoomType",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupportRequest",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    PreferredChannel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceContext = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RelatedBookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TopicSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AssignedStaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffResolutionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportRequest", x => x.Id);
                    table.CheckConstraint("CK_SupportRequest_PreferredChannel", "[PreferredChannel] IN (N'PHONE_CALL', N'ZALO', N'EMAIL')");
                    table.CheckConstraint("CK_SupportRequest_RequiredText", "LEN(LTRIM(RTRIM([ContactName]))) > 0 AND LEN(LTRIM(RTRIM([ContactPhone]))) > 0 AND LEN(LTRIM(RTRIM([TopicSummary]))) > 0");
                    table.CheckConstraint("CK_SupportRequest_SourceContext", "[SourceContext] IN (N'CONTACT_PAGE', N'BOOKING_DETAIL', N'CHATBOT_ESCALATION')");
                    table.CheckConstraint("CK_SupportRequest_Status", "[Status] IN (N'OPEN', N'IN_PROGRESS', N'RESOLVED', N'CLOSED')");
                    table.ForeignKey(
                        name: "FK_SupportRequest_AssignedStaffUser",
                        column: x => x.AssignedStaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportRequest_Booking",
                        column: x => x.RelatedBookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportRequest_Customer",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "CustomerProfile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingPetItem",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedRoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomShareGroupNo = table.Column<int>(type: "int", nullable: true),
                    TargetSharedRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PetSpeciesSnapshot = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PetWeightKgSnapshot = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AppliedPricingTierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QuotedBaseNightlyRate = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    QuotedSharedNightlyRate = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    SpecialCareNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StayItemStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingPetItem", x => x.Id);
                    table.UniqueConstraint("AK_BookingPetItem_Id_PetId", x => new { x.Id, x.PetId });
                    table.CheckConstraint("CK_BookingPetItem_SharedRate", "[QuotedSharedNightlyRate] IS NULL OR ([QuotedSharedNightlyRate] >= 0 AND [QuotedSharedNightlyRate] <= [QuotedBaseNightlyRate])");
                    table.CheckConstraint("CK_BookingPetItem_ShareGroup", "[RoomShareGroupNo] IS NULL OR [RoomShareGroupNo] >= 1");
                    table.CheckConstraint("CK_BookingPetItem_SpeciesWeightRate", "[PetSpeciesSnapshot] IN (N'DOG', N'CAT') AND [PetWeightKgSnapshot] > 0 AND [QuotedBaseNightlyRate] >= 0");
                    table.CheckConstraint("CK_BookingPetItem_StayItemStatus", "[StayItemStatus] IN (N'PENDING', N'ALLOCATED', N'CHECKED_IN', N'CHECKED_OUT', N'CANCELLED')");
                    table.CheckConstraint("CK_BookingPetItem_TargetRoomGroup", "[TargetSharedRoomId] IS NULL OR [RoomShareGroupNo] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_BookingPetItem_AppliedPricingTier",
                        column: x => x.AppliedPricingTierId,
                        principalSchema: "dbo",
                        principalTable: "RoomPricingTier",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingPetItem_Booking_Customer",
                        columns: x => new { x.BookingId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingPetItem_Pet_Customer",
                        columns: x => new { x.PetId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingPetItem_RequestedRoomType",
                        column: x => x.RequestedRoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingPetItem_TargetSharedRoom",
                        column: x => x.TargetSharedRoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetHealthProfile",
                schema: "dbo",
                columns: table => new
                {
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Allergies = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MedicalConditions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BehavioralNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FeedingScheduleNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SpecialCareInstructions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    VetClinicName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    VetPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetHealthProfile", x => x.PetId);
                    table.CheckConstraint("CK_PetHealthProfile_FeedingScheduleNote", "LEN(LTRIM(RTRIM([FeedingScheduleNote]))) > 0");
                    table.ForeignKey(
                        name: "FK_PetHealthProfile_Pet",
                        column: x => x.PetId,
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PetHealthProfile_UpdatedByUser",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetMedicationInstruction",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MedicationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Dosage = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FrequencyAndTiming = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AdministrationRoute = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetMedicationInstruction", x => x.Id);
                    table.CheckConstraint("CK_PetMedicationInstruction_Dates", "[EndDate] IS NULL OR [StartDate] IS NULL OR [EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_PetMedicationInstruction_Route", "[AdministrationRoute] IN (N'ORAL', N'TOPICAL', N'EYE_DROPS', N'EAR_DROPS', N'OTHER')");
                    table.ForeignKey(
                        name: "FK_PetMedicationInstruction_Pet",
                        column: x => x.PetId,
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetVaccination",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VaccineTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    VaccineName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BatchOrLotNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AdministeredDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpiresOnDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ClinicOrVetName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CertificateMediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    VerifiedByStaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    VerificationNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetVaccination", x => x.Id);
                    table.CheckConstraint("CK_PetVaccination_Dates", "[ExpiresOnDate] IS NULL OR [ExpiresOnDate] >= [AdministeredDate]");
                    table.CheckConstraint("CK_PetVaccination_VaccineTypeCode", "LEN(LTRIM(RTRIM([VaccineTypeCode]))) > 0");
                    table.CheckConstraint("CK_PetVaccination_VerificationStatus", "[VerificationStatus] IN (N'PENDING_REVIEW', N'VERIFIED', N'REJECTED', N'EXPIRED')");
                    table.ForeignKey(
                        name: "FK_PetVaccination_CertificateMedia",
                        column: x => x.CertificateMediaAssetId,
                        principalSchema: "dbo",
                        principalTable: "MediaAsset",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PetVaccination_Pet",
                        column: x => x.PetId,
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PetVaccination_VerifiedByStaff",
                        column: x => x.VerifiedByStaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentWebhookInbox",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ProviderEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PaymentTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SignatureVerified = table.Column<bool>(type: "bit", nullable: false),
                    PayloadSha256 = table.Column<string>(type: "char(64)", unicode: false, maxLength: 64, nullable: false),
                    SanitizedSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProcessingStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentWebhookInbox", x => x.Id);
                    table.CheckConstraint("CK_PaymentWebhookInbox_ProcessingStatus", "[ProcessingStatus] IN (N'RECEIVED', N'PROCESSED', N'DUPLICATE_IGNORED', N'SIGNATURE_INVALID', N'FAILED')");
                    table.ForeignKey(
                        name: "FK_PaymentWebhookInbox_PaymentTransaction",
                        column: x => x.PaymentTransactionId,
                        principalSchema: "dbo",
                        principalTable: "PaymentTransaction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefundTransaction",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RefundCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalPaymentTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingChangeRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RefundAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    RefundMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EnvironmentMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RefundStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ProviderRefundId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RefundedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReconciliationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefundTransaction", x => x.Id);
                    table.CheckConstraint("CK_RefundTransaction_EnvironmentMode", "[EnvironmentMode] IN (N'PRODUCTION', N'SANDBOX', N'MANUAL')");
                    table.CheckConstraint("CK_RefundTransaction_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
                    table.CheckConstraint("CK_RefundTransaction_ReconciliationStatus", "[ReconciliationStatus] IN (N'NOT_REQUIRED', N'UNRECONCILED', N'MATCHED', N'DISCREPANCY')");
                    table.CheckConstraint("CK_RefundTransaction_RefundAmount", "[RefundAmount] > 0");
                    table.CheckConstraint("CK_RefundTransaction_RefundMethod", "[RefundMethod] IN (N'GATEWAY_REFUND', N'MANUAL_BANK_TRANSFER', N'CASH_AT_COUNTER')");
                    table.CheckConstraint("CK_RefundTransaction_RefundStatus", "[RefundStatus] IN (N'PENDING_APPROVAL', N'APPROVED_PROCESSING', N'SUCCEEDED', N'FAILED', N'REJECTED')");
                    table.ForeignKey(
                        name: "FK_RefundTransaction_ApprovedByUser",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RefundTransaction_BookingChangeRequest",
                        column: x => x.BookingChangeRequestId,
                        principalSchema: "dbo",
                        principalTable: "BookingChangeRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RefundTransaction_Payment_Booking",
                        columns: x => new { x.OriginalPaymentTransactionId, x.BookingId },
                        principalSchema: "dbo",
                        principalTable: "PaymentTransaction",
                        principalColumns: new[] { "Id", "BookingId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RefundTransaction_RequestedByUser",
                        column: x => x.RequestedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingAddonItem",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingPetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddonServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledForDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    ServiceNameSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PricingUnitSnapshot = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    UnitPriceSnapshot = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    LineTotalAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    FulfillmentStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AddedStage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingAddonItem", x => x.Id);
                    table.CheckConstraint("CK_BookingAddonItem_AddedStage", "[AddedStage] IN (N'AT_BOOKING', N'DURING_STAY', N'AT_CHECKOUT')");
                    table.CheckConstraint("CK_BookingAddonItem_Amounts", "[Quantity] >= 1 AND [UnitPriceSnapshot] >= 0 AND [LineTotalAmount] >= 0");
                    table.CheckConstraint("CK_BookingAddonItem_FulfillmentStatus", "[FulfillmentStatus] IN (N'SCHEDULED', N'COMPLETED', N'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_BookingAddonItem_AddonService",
                        column: x => x.AddonServiceId,
                        principalSchema: "dbo",
                        principalTable: "AddonService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingAddonItem_BookingPetItem",
                        column: x => x.BookingPetItemId,
                        principalSchema: "dbo",
                        principalTable: "BookingPetItem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingChargeLine",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingPetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PhysicalRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StayDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LineType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    LineAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedStage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SupersededAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    SupersedesChargeLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PricingMutationKey = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingChargeLine", x => x.Id);
                    table.UniqueConstraint("AK_BookingChargeLine_Id_Booking", x => new { x.Id, x.BookingId });
                    table.CheckConstraint("CK_BookingChargeLine_ActiveLifecycle", "([IsActive] = 1 AND [SupersededAtUtc] IS NULL) OR ([IsActive] = 0 AND [SupersededAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_BookingChargeLine_CreatedStage", "[CreatedStage] IN (N'INITIAL_QUOTE', N'CONFIRMATION', N'MODIFICATION', N'CHECKIN', N'CHECKOUT')");
                    table.CheckConstraint("CK_BookingChargeLine_LineType", "[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET', N'HOLIDAY_SURCHARGE', N'TIME_SURCHARGE', N'CHECKOUT_SURCHARGE', N'ADDON_SERVICE', N'PROMO_DISCOUNT', N'ADJUSTMENT')");
                    table.CheckConstraint("CK_BookingChargeLine_Quantity", "[Quantity] > 0");
                    table.CheckConstraint("CK_BookingChargeLine_RoomNightContract", "([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] = N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL) OR ([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] <> N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NOT NULL AND [Quantity] = 1 AND [LineAmount] = [UnitAmount]) OR ([LineType] NOT IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL)");
                    table.CheckConstraint("CK_BookingChargeLine_Sign", "([LineType] = N'PROMO_DISCOUNT' AND [LineAmount] < 0) OR ([LineType] = N'ADJUSTMENT' AND [LineAmount] <> 0) OR ([LineType] NOT IN (N'PROMO_DISCOUNT', N'ADJUSTMENT') AND [UnitAmount] >= 0 AND [LineAmount] >= 0)");
                    table.ForeignKey(
                        name: "FK_BookingChargeLine_Booking",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChargeLine_BookingPetItem",
                        column: x => x.BookingPetItemId,
                        principalSchema: "dbo",
                        principalTable: "BookingPetItem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChargeLine_CreatedByUser",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChargeLine_PhysicalRoom",
                        column: x => x.PhysicalRoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingChargeLine_Supersedes_SameBooking",
                        columns: x => new { x.SupersedesChargeLineId, x.BookingId },
                        principalSchema: "dbo",
                        principalTable: "BookingChargeLine",
                        principalColumns: new[] { "Id", "BookingId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomAllocation",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingPetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SlotNumber = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AllocatedFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AllocatedToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AllocationStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AllocatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllocatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReleaseReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomAllocation", x => x.Id);
                    table.UniqueConstraint("AK_RoomAllocation_NightKey", x => new { x.Id, x.RoomId, x.SlotNumber, x.PetId, x.AllocatedFromDate, x.AllocatedToDate });
                    table.CheckConstraint("CK_RoomAllocation_Dates", "[AllocatedToDate] > [AllocatedFromDate]");
                    table.CheckConstraint("CK_RoomAllocation_EffectiveTo", "[EffectiveToDate] >= [AllocatedFromDate] AND [EffectiveToDate] <= [AllocatedToDate]");
                    table.CheckConstraint("CK_RoomAllocation_Slot", "[SlotNumber] >= 1 AND [SlotNumber] <= 10");
                    table.CheckConstraint("CK_RoomAllocation_Status", "[AllocationStatus] IN (N'ACTIVE', N'COMPLETED', N'RELEASED')");
                    table.CheckConstraint("CK_RoomAllocation_StatusLifecycle", "([AllocationStatus] IN (N'ACTIVE', N'COMPLETED') AND [EffectiveToDate] > [AllocatedFromDate] AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL) OR ([AllocationStatus] = N'RELEASED' AND [EffectiveToDate] = [AllocatedFromDate] AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ReleaseReason]))) > 0)");
                    table.ForeignKey(
                        name: "FK_RoomAllocation_AllocatedByUser",
                        column: x => x.AllocatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomAllocation_BookingPetItem_Pet",
                        columns: x => new { x.BookingPetItemId, x.PetId },
                        principalSchema: "dbo",
                        principalTable: "BookingPetItem",
                        principalColumns: new[] { "Id", "PetId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomAllocation_Room",
                        column: x => x.RoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StayRecord",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingPetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    CheckedInAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CheckedInByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckInWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    VaccineVerifiedAtCheckIn = table.Column<bool>(type: "bit", nullable: false),
                    VaccineVerificationSummarySnapshot = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IntakeHealthConditionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    HandedOverByPersonName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    HandedOverByPersonPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CheckedOutAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CheckedOutByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckOutWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CheckoutHealthConditionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReceivedByPersonName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ReceivedByPersonPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BelongingsReturnedConfirmed = table.Column<bool>(type: "bit", nullable: true),
                    SettlementConfirmedAtCheckout = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StayRecord", x => x.Id);
                    table.CheckConstraint("CK_StayRecord_CheckOutTime", "[CheckedOutAtUtc] IS NULL OR [CheckedOutAtUtc] >= [CheckedInAtUtc]");
                    table.CheckConstraint("CK_StayRecord_StayStatus", "[StayStatus] IN (N'CHECKED_IN', N'CHECKED_OUT', N'INTERRUPTED_MEDICAL')");
                    table.CheckConstraint("CK_StayRecord_Weights", "[CheckInWeightKg] > 0 AND ([CheckOutWeightKg] IS NULL OR [CheckOutWeightKg] > 0)");
                    table.ForeignKey(
                        name: "FK_StayRecord_AssignedRoom",
                        column: x => x.AssignedRoomId,
                        principalSchema: "dbo",
                        principalTable: "Room",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayRecord_BookingPetItem",
                        column: x => x.BookingPetItemId,
                        principalSchema: "dbo",
                        principalTable: "BookingPetItem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayRecord_CheckedInByUser",
                        column: x => x.CheckedInByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayRecord_CheckedOutByUser",
                        column: x => x.CheckedOutByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationItem",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReconciliationRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RefundTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProviderReference = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProviderAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    SystemAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    MatchStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ResolutionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationItem", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationItem_MatchStatus", "[MatchStatus] IN (N'MATCHED', N'MISSING_IN_SYSTEM', N'MISSING_IN_PROVIDER', N'AMOUNT_MISMATCH', N'STATUS_MISMATCH')");
                    table.CheckConstraint("CK_ReconciliationItem_TxnXor", "NOT ([PaymentTransactionId] IS NOT NULL AND [RefundTransactionId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_Payment",
                        column: x => x.PaymentTransactionId,
                        principalSchema: "dbo",
                        principalTable: "PaymentTransaction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_Record",
                        column: x => x.ReconciliationRecordId,
                        principalSchema: "dbo",
                        principalTable: "ReconciliationRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationItem_Refund",
                        column: x => x.RefundTransactionId,
                        principalSchema: "dbo",
                        principalTable: "RefundTransaction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomAllocationNight",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoomAllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SlotNumber = table.Column<int>(type: "int", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllocatedFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AllocatedToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StayDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomAllocationNight", x => x.Id);
                    table.CheckConstraint("CK_Night_InRange", "[StayDate] >= [AllocatedFromDate] AND [StayDate] < [AllocatedToDate]");
                    table.ForeignKey(
                        name: "FK_Night_Allocation",
                        columns: x => new { x.RoomAllocationId, x.RoomId, x.SlotNumber, x.PetId, x.AllocatedFromDate, x.AllocatedToDate },
                        principalSchema: "dbo",
                        principalTable: "RoomAllocation",
                        principalColumns: new[] { "Id", "RoomId", "SlotNumber", "PetId", "AllocatedFromDate", "AllocatedToDate" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Night_Pet_Customer",
                        columns: x => new { x.PetId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Night_RoomNightOwner",
                        columns: x => new { x.RoomId, x.StayDate, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "RoomNightOwnership",
                        principalColumns: new[] { "RoomId", "StayDate", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CareLog",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CareType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MedicationInstructionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PerformedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PerformedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppetiteOrMoodLevel = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: true),
                    SummaryNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsVisibleToCustomer = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CareLog", x => x.Id);
                    table.CheckConstraint("CK_CareLog_AppetiteOrMood", "[AppetiteOrMoodLevel] IS NULL OR [AppetiteOrMoodLevel] IN (N'NORMAL', N'REDUCED', N'REFUSED', N'ENERGETIC', N'ANXIOUS')");
                    table.CheckConstraint("CK_CareLog_CareType", "[CareType] IN (N'FEEDING', N'WATER', N'EXERCISE_PLAY', N'MEDICATION', N'HYGIENE_GROOMING', N'GENERAL_OBSERVATION')");
                    table.CheckConstraint("CK_CareLog_SummaryNote", "LEN(LTRIM(RTRIM([SummaryNote]))) > 0");
                    table.ForeignKey(
                        name: "FK_CareLog_MedicationInstruction",
                        column: x => x.MedicationInstructionId,
                        principalSchema: "dbo",
                        principalTable: "PetMedicationInstruction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CareLog_PerformedByUser",
                        column: x => x.PerformedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CareLog_StayRecord",
                        column: x => x.StayRecordId,
                        principalSchema: "dbo",
                        principalTable: "StayRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HealthIncident",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IncidentCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StayRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    IncidentStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    DetectedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReportedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SymptomsAndDescription = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    ImmediateFirstAidTaken = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EmergencyContactAttempted = table.Column<bool>(type: "bit", nullable: false),
                    VetEscalationRequired = table.Column<bool>(type: "bit", nullable: false),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ResolutionSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HealthIncident", x => x.Id);
                    table.CheckConstraint("CK_HealthIncident_IncidentStatus", "[IncidentStatus] IN (N'OPEN', N'CONTACTING_OWNER', N'IN_TREATMENT', N'RESOLVED', N'CLOSED')");
                    table.CheckConstraint("CK_HealthIncident_Resolution", "[IncidentStatus] NOT IN (N'RESOLVED', N'CLOSED') OR ([ResolvedAtUtc] IS NOT NULL AND [ResolutionSummary] IS NOT NULL AND LEN(LTRIM(RTRIM([ResolutionSummary]))) > 0)");
                    table.CheckConstraint("CK_HealthIncident_Severity", "[Severity] IN (N'LOW', N'MODERATE', N'URGENT', N'CRITICAL_EMERGENCY')");
                    table.CheckConstraint("CK_HealthIncident_Symptoms", "LEN(LTRIM(RTRIM([SymptomsAndDescription]))) > 0");
                    table.ForeignKey(
                        name: "FK_HealthIncident_ReportedByUser",
                        column: x => x.ReportedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HealthIncident_StayRecord",
                        column: x => x.StayRecordId,
                        principalSchema: "dbo",
                        principalTable: "StayRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StayBelongingItem",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ConditionOnIntake = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    ReturnStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ReturnNote = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StayBelongingItem", x => x.Id);
                    table.CheckConstraint("CK_StayBelongingItem_ItemName", "LEN(LTRIM(RTRIM([ItemName]))) > 0");
                    table.CheckConstraint("CK_StayBelongingItem_Quantity", "[Quantity] >= 1");
                    table.CheckConstraint("CK_StayBelongingItem_ReturnStatus", "[ReturnStatus] IN (N'IN_CUSTODY', N'CONSUMED', N'RETURNED', N'MISSING_OR_DAMAGED')");
                    table.ForeignKey(
                        name: "FK_StayBelongingItem_StayRecord",
                        column: x => x.StayRecordId,
                        principalSchema: "dbo",
                        principalTable: "StayRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HealthIncidentActionLog",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HealthIncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ContactTargetSnapshot = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ContactOutcome = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ActionDetail = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    PerformedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PerformedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HealthIncidentActionLog", x => x.Id);
                    table.CheckConstraint("CK_HealthIncidentActionLog_ActionDetail", "LEN(LTRIM(RTRIM([ActionDetail]))) > 0");
                    table.CheckConstraint("CK_HealthIncidentActionLog_ActionType", "[ActionType] IN (N'CALL_OWNER', N'CALL_EMERGENCY_CONTACT', N'SEND_ALERT', N'FIRST_AID', N'VET_TRANSFER', N'STATUS_UPDATE')");
                    table.CheckConstraint("CK_HealthIncidentActionLog_ContactOutcome", "[ContactOutcome] IS NULL OR [ContactOutcome] IN (N'REACHED_CONFIRMED', N'NO_ANSWER', N'LEFT_MESSAGE', N'NOT_APPLICABLE')");
                    table.ForeignKey(
                        name: "FK_HealthIncidentActionLog_Incident",
                        column: x => x.HealthIncidentId,
                        principalSchema: "dbo",
                        principalTable: "HealthIncident",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HealthIncidentActionLog_PerformedByUser",
                        column: x => x.PerformedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StayMediaAttachment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CareLogId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HealthIncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Caption = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsSharedWithOwner = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StayMediaAttachment", x => x.Id);
                    table.CheckConstraint("CK_StayMediaAttachment_TargetXor", "NOT ([CareLogId] IS NOT NULL AND [HealthIncidentId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_StayMediaAttachment_CareLog",
                        column: x => x.CareLogId,
                        principalSchema: "dbo",
                        principalTable: "CareLog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayMediaAttachment_HealthIncident",
                        column: x => x.HealthIncidentId,
                        principalSchema: "dbo",
                        principalTable: "HealthIncident",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayMediaAttachment_MediaAsset",
                        column: x => x.MediaAssetId,
                        principalSchema: "dbo",
                        principalTable: "MediaAsset",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StayMediaAttachment_StayRecord",
                        column: x => x.StayRecordId,
                        principalSchema: "dbo",
                        principalTable: "StayRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "AspNetRoles",
                columns: new[] { "Id", "ConcurrencyStamp", "Description", "IsSystemRole", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-4111-8111-000000000001"), "11111111-1111-4111-9111-000000000001", "Khách hàng đặt phòng, quản lý hồ sơ thú cưng và theo dõi lưu trú thuộc quyền sở hữu cá nhân.", true, "CUSTOMER", "CUSTOMER" },
                    { new Guid("11111111-1111-4111-8111-000000000002"), "11111111-1111-4111-9111-000000000002", "Nhân viên vận hành quầy, duyệt phân phòng, check-in/out, ghi nhật ký chăm sóc và xử lý hỗ trợ hàng ngày.", true, "STAFF", "STAFF" },
                    { new Guid("11111111-1111-4111-8111-000000000003"), "11111111-1111-4111-9111-000000000003", "Quản trị viên hệ thống, quản lý nhân sự/RBAC, cấu hình danh mục phòng/giá/khuyến mãi, hoàn tiền/đối soát và tra cứu kiểm toán.", true, "ADMIN", "ADMIN" }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "HotelProfileSetting",
                columns: new[] { "Id", "AddressText", "GoogleMapsDirectionsUrl", "GoogleMapsEmbedUrl", "HotelName", "HotlinePhone", "Latitude", "Longitude", "OpeningHoursText", "StandardCheckInTime", "StandardCheckOutTime", "SupportEmail", "UpdatedAtUtc", "UpdatedByUserId", "ZaloContactUrl" },
                values: new object[] { 1, "227 Nguyễn Văn Cừ, Phường 4, Quận 5, TP. Hồ Chí Minh", "https://www.google.com/maps/dir/?api=1&destination=10.762622,106.682172", null, "Pet Hotel Saigon — Khách sạn & Chăm sóc Nội trú Thú cưng", "02838354266", 10.762622m, 106.682172m, "Mở cửa đón khách hàng ngày (Thứ Hai – Chủ Nhật): 08:00 – 20:00. Trực chăm sóc thú nội trú 24/7.", new TimeOnly(14, 0, 0), new TimeOnly(12, 0, 0), "support@pethotel.example.com", new DateTime(2026, 10, 30, 0, 0, 0, 0, DateTimeKind.Utc), null, null });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "PolicyFaqEntry",
                columns: new[] { "Id", "ApprovedAtUtc", "ApprovedBodyOrAnswer", "ApprovedByUserId", "Category", "ContentType", "EntryCode", "IsCurrentVersion", "IsPublished", "SortOrder", "TitleOrQuestion", "UpdatedAtUtc", "VersionTag" },
                values: new object[,]
                {
                    { new Guid("55555555-5555-4555-8555-000000000001"), new DateTime(2026, 10, 30, 0, 0, 0, 0, DateTimeKind.Utc), "1. Phạm vi dữ liệu thu thập: Pet Hotel thu thập thông tin định danh và liên hệ của chủ nuôi (họ tên, email, số điện thoại), người liên hệ khẩn cấp, hồ sơ thú cưng (đặc điểm thể chất, lịch sử tiêm phòng, tình trạng sức khỏe, khẩu phần ăn, hướng dẫn dùng thuốc, hình ảnh/video chăm sóc nội trú), hồ sơ đặt phòng, giao dịch thanh toán/hoàn tiền và dấu vết bảo mật kỹ thuật (mã băm giả danh HMAC-SHA256 IpAddressHash kèm phiên bản khóa, không lưu địa chỉ IP thô trong cơ sở dữ liệu).\n2. Mục đích xử lý: Quản lý tài khoản và xác thực quyền sở hữu; kiểm tra điều kiện an toàn, sức khỏe và sức chứa phòng lưu trú; thực hiện chăm sóc nội trú và liên lạc khẩn cấp khi phát sinh sự cố y tế; xuất bảng kê chi phí, thanh toán, hoàn tiền và đối soát; phòng chống truy cập trái phép và kiểm toán vận hành.\n3. Bảo mật và chia sẻ dữ liệu: Hồ sơ thú cưng và tư liệu hình ảnh chăm sóc được phân quyền truy cập riêng tư giữa chủ sở hữu hợp pháp và nhân sự vận hành (OWNER_AND_STAFF), không công khai tự do. Pet Hotel không bán dữ liệu cá nhân cho bên thứ ba; chỉ chuyển giao thông tin tối thiểu cần thiết cho đối tác hạ tầng thanh toán, gửi email hoặc xác thực đăng nhập khi chức năng tương ứng được kích hoạt hợp lệ.\n4. Lưu trữ và quyền của chủ thể dữ liệu: Sổ cái đồng ý chính sách và nhật ký kiểm toán được lưu giữ tối thiểu 24 tháng phục vụ tra soát an toàn; chứng từ đặt phòng, lưu trú và thanh toán được bảo toàn theo quy định kế toán - vận hành. Khách hàng có quyền xem, cập nhật thông tin liên hệ và gửi yêu cầu hỗ trợ về dữ liệu cá nhân qua kênh hỗ trợ chính thức của khách sạn.", null, "PRIVACY", "PRIVACY_POLICY", "PRIVACY_POLICY", true, true, 10, "Chính sách Bảo vệ Dữ liệu Cá nhân (Phiên bản v1.0)", new DateTime(2026, 10, 30, 0, 0, 0, 0, DateTimeKind.Utc), "v1.0" },
                    { new Guid("55555555-5555-4555-8555-000000000002"), new DateTime(2026, 10, 30, 0, 0, 0, 0, DateTimeKind.Utc), "1. Tính chất tự nguyện: Việc đồng ý nhận thông tin khuyến mãi và tiếp thị từ Pet Hotel là hoàn toàn tự nguyện (mặc định không tích chọn sẵn khi đăng ký) và không phải là điều kiện bắt buộc để tạo tài khoản hay sử dụng dịch vụ đặt phòng nội trú.\n2. Phạm vi thông tin gửi: Khi Quý khách chủ động cấp quyền (Opt-in), Pet Hotel được phép gửi thông báo về chương trình ưu đãi theo mùa, mã giảm giá (Promotion Code) và bản tin chăm sóc thú cưng tới địa chỉ email đăng ký của Quý khách.\n3. Quyền rút lại sự đồng ý bất cứ lúc nào (Opt-out): Quý khách có thể hủy nhận tin tiếp thị bất kỳ lúc nào tại mục Cài đặt Quyền riêng tư của tài khoản. Mọi thao tác cấp hoặc rút lại sự đồng ý đều được ghi nhận minh bạch kèm dấu thời gian và phiên bản điều khoản trong sổ cái UserConsentRecord. Ngay khi rút lại sự đồng ý, hệ thống dừng gửi email tiếp thị nhưng vẫn duy trì các thông báo giao dịch thiết yếu (xác nhận đặt phòng, đặt lại mật khẩu và cảnh báo y tế khẩn cấp của thú cưng đang lưu trú).", null, "PRIVACY", "PRIVACY_POLICY", "MARKETING_CONSENT_TERMS", true, true, 20, "Điều khoản Đồng ý Nhận Thông tin Khuyến mãi & Tiếp thị (Phiên bản v1.0)", new DateTime(2026, 10, 30, 0, 0, 0, 0, DateTimeKind.Utc), "v1.0" }
                });

            migrationBuilder.CreateIndex(
                name: "UX_AddonService_Code",
                schema: "dbo",
                table: "AddonService",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Amenity_Code",
                schema: "dbo",
                table: "Amenity",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                schema: "dbo",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "UX_AspNetRoles_NormalizedName",
                schema: "dbo",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "dbo",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "dbo",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                schema: "dbo",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "UX_AspNetUserRoles_SingleRole",
                schema: "dbo",
                table: "AspNetUserRoles",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AspNetUsers_NormalizedEmail",
                schema: "dbo",
                table: "AspNetUsers",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AspNetUsers_NormalizedUserName",
                schema: "dbo",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_ActorTime",
                schema: "dbo",
                table: "AuditLog",
                columns: new[] { "ActorUserId", "OccurredAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_TimeActorEntity",
                schema: "dbo",
                table: "AuditLog",
                columns: new[] { "OccurredAtUtc", "EntityType", "EntityId" },
                descending: new[] { true, false, false });

            migrationBuilder.CreateIndex(
                name: "IX_Booking_AppliedPromotionCodeId",
                schema: "dbo",
                table: "Booking",
                column: "AppliedPromotionCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_CustomerHistory",
                schema: "dbo",
                table: "Booking",
                columns: new[] { "CustomerId", "SubmittedAtUtc" },
                descending: new[] { false, true })
                .Annotation("SqlServer:Include", new[] { "BookingStatus", "PaymentStatus", "CheckInDate", "CheckOutDate", "FinalTotalAmount" });

            migrationBuilder.CreateIndex(
                name: "IX_Booking_ReviewedByUserId",
                schema: "dbo",
                table: "Booking",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_StaffQueue",
                schema: "dbo",
                table: "Booking",
                columns: new[] { "BookingStatus", "CheckInDate", "SubmittedAtUtc" })
                .Annotation("SqlServer:Include", new[] { "CustomerId", "PaymentStatus", "FinalTotalAmount", "DepositDueAtUtc", "BookingCode" });

            migrationBuilder.CreateIndex(
                name: "UX_Booking_BookingCode",
                schema: "dbo",
                table: "Booking",
                column: "BookingCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingAddonItem_AddonServiceId",
                schema: "dbo",
                table: "BookingAddonItem",
                column: "AddonServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingAddonItem_BookingPetItemId",
                schema: "dbo",
                table: "BookingAddonItem",
                column: "BookingPetItemId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingChangeRequest_RequestedByUserId",
                schema: "dbo",
                table: "BookingChangeRequest",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingChangeRequest_ReviewedByUserId",
                schema: "dbo",
                table: "BookingChangeRequest",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingChangeRequest_Pending",
                schema: "dbo",
                table: "BookingChangeRequest",
                column: "BookingId",
                unique: true,
                filter: "[RequestStatus] = N'PENDING'");

            migrationBuilder.CreateIndex(
                name: "IX_BookingChargeLine_BookingId",
                schema: "dbo",
                table: "BookingChargeLine",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingChargeLine_CreatedByUserId",
                schema: "dbo",
                table: "BookingChargeLine",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingChargeLine_SupersedesChargeLineId_BookingId",
                schema: "dbo",
                table: "BookingChargeLine",
                columns: new[] { "SupersedesChargeLineId", "BookingId" });

            migrationBuilder.CreateIndex(
                name: "UX_BookingChargeLine_MutationKey",
                schema: "dbo",
                table: "BookingChargeLine",
                column: "PricingMutationKey",
                unique: true,
                filter: "[PricingMutationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_BookingChargeLine_SingleActiveBasePerRoomNight",
                schema: "dbo",
                table: "BookingChargeLine",
                columns: new[] { "PhysicalRoomId", "StayDate" },
                unique: true,
                filter: "[LineType] = N'ROOM_BASE' AND [IsActive] = 1 AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_BookingChargeLine_SingleActiveRoomRatePerPetNight",
                schema: "dbo",
                table: "BookingChargeLine",
                columns: new[] { "BookingPetItemId", "StayDate" },
                unique: true,
                filter: "[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [IsActive] = 1 AND [BookingPetItemId] IS NOT NULL AND [StayDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BookingPetItem_AppliedPricingTierId",
                schema: "dbo",
                table: "BookingPetItem",
                column: "AppliedPricingTierId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingPetItem_BookingId_CustomerId",
                schema: "dbo",
                table: "BookingPetItem",
                columns: new[] { "BookingId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingPetItem_PetId_CustomerId",
                schema: "dbo",
                table: "BookingPetItem",
                columns: new[] { "PetId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingPetItem_RequestedRoomTypeId",
                schema: "dbo",
                table: "BookingPetItem",
                column: "RequestedRoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingPetItem_TargetSharedRoomId",
                schema: "dbo",
                table: "BookingPetItem",
                column: "TargetSharedRoomId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingPetItem_BookingPet",
                schema: "dbo",
                table: "BookingPetItem",
                columns: new[] { "BookingId", "PetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistory_BookingId",
                schema: "dbo",
                table: "BookingStatusHistory",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistory_ChangedByUserId",
                schema: "dbo",
                table: "BookingStatusHistory",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CareLog_MedicationInstructionId",
                schema: "dbo",
                table: "CareLog",
                column: "MedicationInstructionId");

            migrationBuilder.CreateIndex(
                name: "IX_CareLog_PerformedByUserId",
                schema: "dbo",
                table: "CareLog",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CareLog_StayRecordId",
                schema: "dbo",
                table: "CareLog",
                column: "StayRecordId");

            migrationBuilder.CreateIndex(
                name: "UX_CustomerProfile_UserId",
                schema: "dbo",
                table: "CustomerProfile",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmailDispatchLog_RecipientUserId",
                schema: "dbo",
                table: "EmailDispatchLog",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "UX_EmailDispatchLog_IdempotencyKey",
                schema: "dbo",
                table: "EmailDispatchLog",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyContact_CustomerId",
                schema: "dbo",
                table: "EmergencyContact",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_HealthIncident_OpenPriority",
                schema: "dbo",
                table: "HealthIncident",
                columns: new[] { "IncidentStatus", "Severity", "DetectedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_HealthIncident_ReportedByUserId",
                schema: "dbo",
                table: "HealthIncident",
                column: "ReportedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HealthIncident_StayRecordId",
                schema: "dbo",
                table: "HealthIncident",
                column: "StayRecordId");

            migrationBuilder.CreateIndex(
                name: "UX_HealthIncident_IncidentCode",
                schema: "dbo",
                table: "HealthIncident",
                column: "IncidentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HealthIncidentActionLog_HealthIncidentId",
                schema: "dbo",
                table: "HealthIncidentActionLog",
                column: "HealthIncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_HealthIncidentActionLog_PerformedByUserId",
                schema: "dbo",
                table: "HealthIncidentActionLog",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HotelProfileSetting_UpdatedByUserId",
                schema: "dbo",
                table: "HotelProfileSetting",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_InAppNotification_Dedup",
                schema: "dbo",
                table: "InAppNotification",
                columns: new[] { "RecipientUserId", "DeduplicationKey" },
                unique: true,
                filter: "[DeduplicationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAsset_OwnerCustomerId",
                schema: "dbo",
                table: "MediaAsset",
                column: "OwnerCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAsset_UploadedByUserId",
                schema: "dbo",
                table: "MediaAsset",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_MediaAsset_StorageKey",
                schema: "dbo",
                table: "MediaAsset",
                columns: new[] { "StorageProvider", "StorageObjectKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_BookingId",
                schema: "dbo",
                table: "PaymentTransaction",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_ConfirmedByStaffUserId",
                schema: "dbo",
                table: "PaymentTransaction",
                column: "ConfirmedByStaffUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransaction_InitiatedByUserId",
                schema: "dbo",
                table: "PaymentTransaction",
                column: "InitiatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PaymentTransaction_IdempotencyKey",
                schema: "dbo",
                table: "PaymentTransaction",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PaymentTransaction_PaymentCode",
                schema: "dbo",
                table: "PaymentTransaction",
                column: "PaymentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PaymentTransaction_ProviderTxn",
                schema: "dbo",
                table: "PaymentTransaction",
                columns: new[] { "ProviderName", "ProviderTransactionId" },
                unique: true,
                filter: "[ProviderTransactionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWebhookInbox_PaymentTransactionId",
                schema: "dbo",
                table: "PaymentWebhookInbox",
                column: "PaymentTransactionId");

            migrationBuilder.CreateIndex(
                name: "UX_PaymentWebhookInbox_ProviderEvent",
                schema: "dbo",
                table: "PaymentWebhookInbox",
                columns: new[] { "ProviderName", "ProviderEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pet_AvatarMediaAssetId",
                schema: "dbo",
                table: "Pet",
                column: "AvatarMediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Pet_CustomerActive",
                schema: "dbo",
                table: "Pet",
                columns: new[] { "CustomerId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Pet_NormalizedName",
                schema: "dbo",
                table: "Pet",
                column: "NormalizedName");

            migrationBuilder.CreateIndex(
                name: "IX_Pet_PreferredEmergencyContactId",
                schema: "dbo",
                table: "Pet",
                column: "PreferredEmergencyContactId");

            migrationBuilder.CreateIndex(
                name: "UX_Pet_PetCode",
                schema: "dbo",
                table: "Pet",
                column: "PetCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PetHealthProfile_UpdatedByUserId",
                schema: "dbo",
                table: "PetHealthProfile",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PetMedicationInstruction_PetId",
                schema: "dbo",
                table: "PetMedicationInstruction",
                column: "PetId");

            migrationBuilder.CreateIndex(
                name: "IX_PetVaccination_CertificateMediaAssetId",
                schema: "dbo",
                table: "PetVaccination",
                column: "CertificateMediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PetVaccination_PetId",
                schema: "dbo",
                table: "PetVaccination",
                column: "PetId");

            migrationBuilder.CreateIndex(
                name: "IX_PetVaccination_VerificationQueue",
                schema: "dbo",
                table: "PetVaccination",
                columns: new[] { "VerificationStatus", "ExpiresOnDate" })
                .Annotation("SqlServer:Include", new[] { "PetId", "VaccineTypeCode" });

            migrationBuilder.CreateIndex(
                name: "IX_PetVaccination_VerifiedByStaffUserId",
                schema: "dbo",
                table: "PetVaccination",
                column: "VerifiedByStaffUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PolicyFaqEntry_ApprovedByUserId",
                schema: "dbo",
                table: "PolicyFaqEntry",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PolicyFaqEntry_CurrentPerCode",
                schema: "dbo",
                table: "PolicyFaqEntry",
                column: "EntryCode",
                unique: true,
                filter: "[IsCurrentVersion] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionCode_CreatedByUserId",
                schema: "dbo",
                table: "PromotionCode",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PromotionCode_Code",
                schema: "dbo",
                table: "PromotionCode",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemption_BookingId_CustomerId",
                schema: "dbo",
                table: "PromotionRedemption",
                columns: new[] { "BookingId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemption_CodeCustomerStatus",
                schema: "dbo",
                table: "PromotionRedemption",
                columns: new[] { "PromotionCodeId", "CustomerId", "RedemptionStatus" });

            migrationBuilder.CreateIndex(
                name: "UX_PromotionRedemption_ActivePerBooking",
                schema: "dbo",
                table: "PromotionRedemption",
                column: "BookingId",
                unique: true,
                filter: "[RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED')");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_PaymentTransactionId",
                schema: "dbo",
                table: "ReconciliationItem",
                column: "PaymentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_ReconciliationRecordId",
                schema: "dbo",
                table: "ReconciliationItem",
                column: "ReconciliationRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationItem_RefundTransactionId",
                schema: "dbo",
                table: "ReconciliationItem",
                column: "RefundTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRecord_ExecutedByUserId",
                schema: "dbo",
                table: "ReconciliationRecord",
                column: "ExecutedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ReconciliationRecord_BatchCode",
                schema: "dbo",
                table: "ReconciliationRecord",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefundTransaction_ApprovedByUserId",
                schema: "dbo",
                table: "RefundTransaction",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundTransaction_BookingChangeRequestId",
                schema: "dbo",
                table: "RefundTransaction",
                column: "BookingChangeRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundTransaction_OriginalPaymentTransactionId_BookingId",
                schema: "dbo",
                table: "RefundTransaction",
                columns: new[] { "OriginalPaymentTransactionId", "BookingId" });

            migrationBuilder.CreateIndex(
                name: "IX_RefundTransaction_RequestedByUserId",
                schema: "dbo",
                table: "RefundTransaction",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_RefundTransaction_IdempotencyKey",
                schema: "dbo",
                table: "RefundTransaction",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_RefundTransaction_RefundCode",
                schema: "dbo",
                table: "RefundTransaction",
                column: "RefundCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Room_AvailabilityLookup",
                schema: "dbo",
                table: "Room",
                columns: new[] { "RoomTypeId", "OperationalStatus", "IsActive" })
                .Annotation("SqlServer:Include", new[] { "RoomCode", "SlotCapacity" });

            migrationBuilder.CreateIndex(
                name: "UX_Room_RoomCode",
                schema: "dbo",
                table: "Room",
                column: "RoomCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocation_AllocatedByUserId",
                schema: "dbo",
                table: "RoomAllocation",
                column: "AllocatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocation_BookingPetItem",
                schema: "dbo",
                table: "RoomAllocation",
                columns: new[] { "BookingPetItemId", "AllocationStatus", "AllocatedFromDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocation_BookingPetItemId_PetId",
                schema: "dbo",
                table: "RoomAllocation",
                columns: new[] { "BookingPetItemId", "PetId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocation_RoomId",
                schema: "dbo",
                table: "RoomAllocation",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Night_RoomDateCustomer",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "RoomId", "StayDate", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocationNight_PetId_CustomerId",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "PetId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomAllocationNight_RoomAllocationId_RoomId_SlotNumber_PetId_AllocatedFromDate_AllocatedToDate",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "RoomAllocationId", "RoomId", "SlotNumber", "PetId", "AllocatedFromDate", "AllocatedToDate" });

            migrationBuilder.CreateIndex(
                name: "UX_Night_AllocDate",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "RoomAllocationId", "StayDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Night_PetDate",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "PetId", "StayDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Night_RoomSlotDate",
                schema: "dbo",
                table: "RoomAllocationNight",
                columns: new[] { "RoomId", "SlotNumber", "StayDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomMaintenanceBlock_CreatedByUserId",
                schema: "dbo",
                table: "RoomMaintenanceBlock",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomMaintenanceBlock_RoomDates",
                schema: "dbo",
                table: "RoomMaintenanceBlock",
                columns: new[] { "RoomId", "StartDate", "EndDate" },
                filter: "[Status] IN (N'SCHEDULED', N'IN_PROGRESS')");

            migrationBuilder.CreateIndex(
                name: "IX_RoomNightOwnership_Customer_Date",
                schema: "dbo",
                table: "RoomNightOwnership",
                columns: new[] { "CustomerId", "StayDate", "RoomId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoomPricingTier_CreatedByUserId",
                schema: "dbo",
                table: "RoomPricingTier",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomPricingTier_RoomTypeId",
                schema: "dbo",
                table: "RoomPricingTier",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomType_CustomerSearch",
                schema: "dbo",
                table: "RoomType",
                columns: new[] { "IsPublished", "IsActive", "TargetSpecies", "MinWeightKg", "MaxWeightKg" })
                .Annotation("SqlServer:Include", new[] { "AreaSqm", "Code", "Name" });

            migrationBuilder.CreateIndex(
                name: "UX_RoomType_Code",
                schema: "dbo",
                table: "RoomType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_RoomType_Slug",
                schema: "dbo",
                table: "RoomType",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomTypeAddon_AddonServiceId",
                schema: "dbo",
                table: "RoomTypeAddon",
                column: "AddonServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomTypeAmenity_AmenityId",
                schema: "dbo",
                table: "RoomTypeAmenity",
                column: "AmenityId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomTypeMedia_MediaAssetId",
                schema: "dbo",
                table: "RoomTypeMedia",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "UX_RoomTypeMedia_Primary",
                schema: "dbo",
                table: "RoomTypeMedia",
                column: "RoomTypeId",
                unique: true,
                filter: "[IsPrimary] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_StaffProfile_CreatedByUserId",
                schema: "dbo",
                table: "StaffProfile",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StaffProfile_StaffCode",
                schema: "dbo",
                table: "StaffProfile",
                column: "StaffCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_StaffProfile_UserId",
                schema: "dbo",
                table: "StaffProfile",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StayBelongingItem_StayRecordId",
                schema: "dbo",
                table: "StayBelongingItem",
                column: "StayRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_StayMediaAttachment_CareLogId",
                schema: "dbo",
                table: "StayMediaAttachment",
                column: "CareLogId");

            migrationBuilder.CreateIndex(
                name: "IX_StayMediaAttachment_HealthIncidentId",
                schema: "dbo",
                table: "StayMediaAttachment",
                column: "HealthIncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_StayMediaAttachment_StayRecordId",
                schema: "dbo",
                table: "StayMediaAttachment",
                column: "StayRecordId");

            migrationBuilder.CreateIndex(
                name: "UX_StayMediaAttachment_MediaAsset",
                schema: "dbo",
                table: "StayMediaAttachment",
                column: "MediaAssetId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StayRecord_AssignedRoomId",
                schema: "dbo",
                table: "StayRecord",
                column: "AssignedRoomId");

            migrationBuilder.CreateIndex(
                name: "IX_StayRecord_CheckedInByUserId",
                schema: "dbo",
                table: "StayRecord",
                column: "CheckedInByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StayRecord_CheckedOutByUserId",
                schema: "dbo",
                table: "StayRecord",
                column: "CheckedOutByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StayRecord_BookingPetItem",
                schema: "dbo",
                table: "StayRecord",
                column: "BookingPetItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StayReview_BookingId_CustomerId",
                schema: "dbo",
                table: "StayReview",
                columns: new[] { "BookingId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_StayReview_ModeratedByUserId",
                schema: "dbo",
                table: "StayReview",
                column: "ModeratedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StayReview_RoomTypeId",
                schema: "dbo",
                table: "StayReview",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_StayReview_BookingId",
                schema: "dbo",
                table: "StayReview",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequest_AssignedStaffUserId",
                schema: "dbo",
                table: "SupportRequest",
                column: "AssignedStaffUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequest_CustomerId",
                schema: "dbo",
                table: "SupportRequest",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequest_RelatedBookingId",
                schema: "dbo",
                table: "SupportRequest",
                column: "RelatedBookingId");

            migrationBuilder.CreateIndex(
                name: "UX_SupportRequest_TicketCode",
                schema: "dbo",
                table: "SupportRequest",
                column: "TicketCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SurchargeRule_Code",
                schema: "dbo",
                table: "SurchargeRule",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserConsentRecord_Lookup",
                schema: "dbo",
                table: "UserConsentRecord",
                columns: new[] { "UserId", "ConsentType", "ActionAtUtc", "ConsentSequence" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_UserConsentRecord_PolicyEntryCode_PolicyVersion",
                schema: "dbo",
                table: "UserConsentRecord",
                columns: new[] { "PolicyEntryCode", "PolicyVersion" });

            migrationBuilder.CreateIndex(
                name: "UX_UserConsentRecord_ConsentSequence",
                schema: "dbo",
                table: "UserConsentRecord",
                column: "ConsentSequence",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetRoleClaims",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AuditLog",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BookingAddonItem",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BookingChargeLine",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BookingStatusHistory",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EmailDispatchLog",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "HealthIncidentActionLog",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "HotelProfileSetting",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InAppNotification",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PaymentWebhookInbox",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PetHealthProfile",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PetVaccination",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PromotionRedemption",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReconciliationItem",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomAllocationNight",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomMaintenanceBlock",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomTypeAddon",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomTypeAmenity",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomTypeMedia",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StaffProfile",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StayBelongingItem",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StayMediaAttachment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StayReview",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SupportRequest",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SurchargeRule",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UserConsentRecord",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetRoles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReconciliationRecord",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RefundTransaction",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomAllocation",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomNightOwnership",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AddonService",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Amenity",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CareLog",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "HealthIncident",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PolicyFaqEntry",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BookingChangeRequest",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PaymentTransaction",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PetMedicationInstruction",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StayRecord",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BookingPetItem",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomPricingTier",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Booking",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Pet",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Room",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PromotionCode",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "MediaAsset",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EmergencyContact",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoomType",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CustomerProfile",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUsers",
                schema: "dbo");
        }
    }
}
