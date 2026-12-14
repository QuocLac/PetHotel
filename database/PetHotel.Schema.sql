-- PetHotel database schema snapshot (SQL Server 2022 or later).
-- Source: schema-only SSMS export dated 2026-11-30, application baseline bb6226d9aad2.
-- Source SHA-256: 6064951b274fbf88a9f5fb674520abf888ad4d10aafdf887ada669e8db4a1b85.
-- Create an EMPTY database named PetHotel_SchemaDemo and select it before execution.
-- For isolated test databases, PetHotel_SchemaDemo_<suffix> is also accepted.
-- No rows, migration history records, credentials, server logins, or seed data.
-- For a runnable application, use EF Core migrations on a DIFFERENT empty database.
-- Do not run migrations on this schema snapshot or run it on an existing application database.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() <> N'PetHotel_SchemaDemo'
   AND DB_NAME() NOT LIKE N'PetHotel[_]SchemaDemo[_]%'
    THROW 51000, 'Select a dedicated PetHotel_SchemaDemo database.', 1;
IF @@TRANCOUNT <> 0
    THROW 51001, 'Run without an existing transaction.', 1;
IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0 AND type NOT IN ('S','IT'))
    THROW 51002, 'Target database must be empty.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    EXEC sys.sp_executesql N'CREATE SEQUENCE [dbo].[BusinessReferenceSequence]
 AS [bigint]
 START WITH 100000
 INCREMENT BY 1
 MINVALUE -9223372036854775808
 MAXVALUE 9223372036854775807
 CACHE;';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[__EFMigrationsHistory](
	[MigrationId] [nvarchar](150) NOT NULL,
	[ProductVersion] [nvarchar](32) NOT NULL,
 CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY CLUSTERED
(
	[MigrationId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AddonService](
	[Id] [uniqueidentifier] NOT NULL,
	[Code] [nvarchar](40) NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Description] [nvarchar](500) NULL,
	[TargetSpecies] [nvarchar](20) NOT NULL,
	[PricingUnit] [nvarchar](25) NOT NULL,
	[UnitPrice] [decimal](18, 0) NOT NULL,
	[MinWeightKg] [decimal](5, 2) NULL,
	[MaxWeightKg] [decimal](5, 2) NULL,
	[IsPubliclyVisible] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_AddonService] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[Amenity](
	[Id] [uniqueidentifier] NOT NULL,
	[Code] [nvarchar](50) NOT NULL,
	[Name] [nvarchar](100) NOT NULL,
	[Category] [nvarchar](50) NOT NULL,
	[IconKey] [nvarchar](50) NULL,
	[IsFilterable] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
 CONSTRAINT [PK_Amenity] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetRoleClaims](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[RoleId] [uniqueidentifier] NOT NULL,
	[ClaimType] [nvarchar](max) NULL,
	[ClaimValue] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetRoles](
	[Id] [uniqueidentifier] NOT NULL,
	[Description] [nvarchar](250) NULL,
	[IsSystemRole] [bit] NOT NULL,
	[Name] [nvarchar](256) NOT NULL,
	[NormalizedName] [nvarchar](256) NOT NULL,
	[ConcurrencyStamp] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetRoles] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetUserClaims](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[UserId] [uniqueidentifier] NOT NULL,
	[ClaimType] [nvarchar](max) NULL,
	[ClaimValue] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetUserLogins](
	[LoginProvider] [nvarchar](128) NOT NULL,
	[ProviderKey] [nvarchar](128) NOT NULL,
	[ProviderDisplayName] [nvarchar](256) NULL,
	[UserId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY CLUSTERED
(
	[LoginProvider] ASC,
	[ProviderKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetUserRoles](
	[UserId] [uniqueidentifier] NOT NULL,
	[RoleId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY CLUSTERED
(
	[UserId] ASC,
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetUsers](
	[Id] [uniqueidentifier] NOT NULL,
	[FullName] [nvarchar](150) NOT NULL,
	[AccountStatus] [nvarchar](20) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[DeactivatedAtUtc] [datetime2](3) NULL,
	[LastLoginAtUtc] [datetime2](3) NULL,
	[UserName] [nvarchar](256) NOT NULL,
	[NormalizedUserName] [nvarchar](256) NOT NULL,
	[Email] [nvarchar](256) NOT NULL,
	[NormalizedEmail] [nvarchar](256) NOT NULL,
	[EmailConfirmed] [bit] NOT NULL,
	[PasswordHash] [nvarchar](max) NULL,
	[SecurityStamp] [nvarchar](max) NOT NULL,
	[ConcurrencyStamp] [nvarchar](max) NULL,
	[PhoneNumber] [nvarchar](20) NULL,
	[PhoneNumberConfirmed] [bit] NOT NULL,
	[TwoFactorEnabled] [bit] NOT NULL,
	[LockoutEnd] [datetimeoffset](7) NULL,
	[LockoutEnabled] [bit] NOT NULL,
	[AccessFailedCount] [int] NOT NULL,
	[AvatarStorageKey] [varchar](36) NULL,
 CONSTRAINT [PK_AspNetUsers] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AspNetUserTokens](
	[UserId] [uniqueidentifier] NOT NULL,
	[LoginProvider] [nvarchar](128) NOT NULL,
	[Name] [nvarchar](128) NOT NULL,
	[Value] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY CLUSTERED
(
	[UserId] ASC,
	[LoginProvider] ASC,
	[Name] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[AuditLog](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[OccurredAtUtc] [datetime2](3) NOT NULL,
	[ActorUserId] [uniqueidentifier] NULL,
	[ActorType] [nvarchar](20) NOT NULL,
	[ActorRoleSnapshot] [nvarchar](50) NULL,
	[ActionCode] [nvarchar](80) NOT NULL,
	[EntityType] [nvarchar](80) NOT NULL,
	[EntityId] [nvarchar](64) NOT NULL,
	[Summary] [nvarchar](500) NOT NULL,
	[Reason] [nvarchar](500) NULL,
	[CorrelationId] [nvarchar](64) NULL,
	[IpAddressHash] [nvarchar](64) NULL,
	[IpHashKeyVersion] [nvarchar](16) NULL,
 CONSTRAINT [PK_AuditLog] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[Booking](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingCode] [nvarchar](32) NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[CheckInDate] [date] NOT NULL,
	[CheckOutDate] [date] NOT NULL,
	[NightsCount]  AS (datediff(day,[CheckInDate],[CheckOutDate])) PERSISTED,
	[PlannedDropOffTime] [time](0) NULL,
	[PlannedPickUpTime] [time](0) NULL,
	[CustomerNote] [nvarchar](1000) NULL,
	[StaffInternalNote] [nvarchar](1000) NULL,
	[BookingStatus] [nvarchar](25) NOT NULL,
	[PaymentStatus] [nvarchar](25) NOT NULL,
	[AppliedPromotionCodeId] [uniqueidentifier] NULL,
	[AppliedPromoCodeSnapshot] [nvarchar](50) NULL,
	[CurrencyCode] [char](3) NOT NULL,
	[SubtotalRoomAmount] [decimal](18, 0) NOT NULL,
	[SubtotalAddonAmount] [decimal](18, 0) NOT NULL,
	[SubtotalSurchargeAmount] [decimal](18, 0) NOT NULL,
	[DiscountAmount] [decimal](18, 0) NOT NULL,
	[FinalTotalAmount] [decimal](18, 0) NOT NULL,
	[RequiredDepositAmount] [decimal](18, 0) NOT NULL,
	[DepositDueAtUtc] [datetime2](3) NULL,
	[SubmittedAtUtc] [datetime2](3) NOT NULL,
	[ReviewedByUserId] [uniqueidentifier] NULL,
	[ReviewedAtUtc] [datetime2](3) NULL,
	[RejectionReason] [nvarchar](500) NULL,
	[CancelledAtUtc] [datetime2](3) NULL,
	[CancellationReason] [nvarchar](500) NULL,
	[ActualCheckInAtUtc] [datetime2](3) NULL,
	[ActualCheckOutAtUtc] [datetime2](3) NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
	[ResponsibleStaffUserId] [uniqueidentifier] NULL,
	[SubmissionKey] [nvarchar](24) NULL,
	[AcceptedTermsSnapshot] [nvarchar](max) NULL,
	[TimedDepartureLocal] [datetime2](0) NULL,
 CONSTRAINT [PK_Booking] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_Booking_Id_Customer] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BookingAddonItem](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingPetItemId] [uniqueidentifier] NOT NULL,
	[AddonServiceId] [uniqueidentifier] NOT NULL,
	[ScheduledForDate] [date] NULL,
	[Quantity] [int] NOT NULL,
	[ServiceNameSnapshot] [nvarchar](120) NOT NULL,
	[PricingUnitSnapshot] [nvarchar](25) NOT NULL,
	[UnitPriceSnapshot] [decimal](18, 0) NOT NULL,
	[LineTotalAmount] [decimal](18, 0) NOT NULL,
	[FulfillmentStatus] [nvarchar](20) NOT NULL,
	[AddedStage] [nvarchar](20) NOT NULL,
	[FulfilledQuantity] [int] NULL,
 CONSTRAINT [PK_BookingAddonItem] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_BookingAddonItem_Id_BookingPetItemId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[BookingPetItemId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BookingChangeRequest](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[RequestedByUserId] [uniqueidentifier] NOT NULL,
	[RequestType] [nvarchar](20) NOT NULL,
	[ProposedCheckInDate] [date] NULL,
	[ProposedCheckOutDate] [date] NULL,
	[CustomerReason] [nvarchar](500) NOT NULL,
	[RequestStatus] [nvarchar](20) NOT NULL,
	[CalculatedRefundableAmountSnapshot] [decimal](18, 0) NULL,
	[AppliedPolicyNoteSnapshot] [nvarchar](300) NULL,
	[ReviewedByUserId] [uniqueidentifier] NULL,
	[ReviewedAtUtc] [datetime2](3) NULL,
	[StaffDecisionNote] [nvarchar](500) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[ProposalSnapshot] [nvarchar](max) NULL,
	[TimingSettlementSnapshot] [nvarchar](max) NULL,
 CONSTRAINT [PK_BookingChangeRequest] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BookingChargeLine](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[BookingPetItemId] [uniqueidentifier] NULL,
	[PhysicalRoomId] [uniqueidentifier] NULL,
	[StayDate] [date] NULL,
	[LineType] [nvarchar](30) NOT NULL,
	[SourceRuleId] [uniqueidentifier] NULL,
	[Description] [nvarchar](250) NOT NULL,
	[Quantity] [decimal](10, 2) NOT NULL,
	[UnitAmount] [decimal](18, 0) NOT NULL,
	[LineAmount] [decimal](18, 0) NOT NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedStage] [nvarchar](20) NOT NULL,
	[CreatedByUserId] [uniqueidentifier] NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[SupersededAtUtc] [datetime2](3) NULL,
	[SupersedesChargeLineId] [uniqueidentifier] NULL,
	[PricingMutationKey] [nvarchar](140) NULL,
	[PriceSnapshot] [nvarchar](max) NULL,
 CONSTRAINT [PK_BookingChargeLine] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_BookingChargeLine_Id_Booking] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BookingPetItem](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[RequestedRoomTypeId] [uniqueidentifier] NOT NULL,
	[RoomShareGroupNo] [int] NULL,
	[TargetSharedRoomId] [uniqueidentifier] NULL,
	[PetSpeciesSnapshot] [nvarchar](20) NOT NULL,
	[PetWeightKgSnapshot] [decimal](5, 2) NOT NULL,
	[AppliedPricingTierId] [uniqueidentifier] NULL,
	[QuotedBaseNightlyRate] [decimal](18, 0) NOT NULL,
	[QuotedSharedNightlyRate] [decimal](18, 0) NULL,
	[SpecialCareNote] [nvarchar](500) NULL,
	[StayItemStatus] [nvarchar](25) NOT NULL,
	[IntakeHoldReason] [nvarchar](500) NULL,
	[IntakeObservationOnHold] [nvarchar](1000) NULL,
 CONSTRAINT [PK_BookingPetItem] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_BookingPetItem_Id_PetId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BookingStatusHistory](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[FromStatus] [nvarchar](25) NULL,
	[ToStatus] [nvarchar](25) NOT NULL,
	[ChangedByUserId] [uniqueidentifier] NULL,
	[ChangedAtUtc] [datetime2](3) NOT NULL,
	[Note] [nvarchar](500) NULL,
 CONSTRAINT [PK_BookingStatusHistory] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BootstrapState](
	[Id] [int] NOT NULL,
	[Version] [nvarchar](32) NOT NULL,
 CONSTRAINT [PK_BootstrapState] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BusinessPriceProgram](
	[Id] [uniqueidentifier] NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Service] [int] NOT NULL,
	[Species] [nvarchar](3) NULL,
	[MinWeightKg] [decimal](5, 2) NULL,
	[MaxWeightKg] [decimal](5, 2) NULL,
	[MinMinutes] [int] NULL,
	[MaxMinutes] [int] NULL,
	[MinPets] [int] NULL,
	[MaxPets] [int] NULL,
	[From] [date] NOT NULL,
	[To] [date] NOT NULL,
	[Weekdays] [int] NOT NULL,
	[FromTime] [time](7) NULL,
	[ToTime] [time](7) NULL,
	[Adjustment] [int] NOT NULL,
	[Value] [decimal](16, 2) NOT NULL,
	[Priority] [int] NOT NULL,
	[Stackable] [bit] NOT NULL,
	[CreatedBy] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](7) NOT NULL,
	[PublishedAtUtc] [datetime2](7) NULL,
	[StoppedAtUtc] [datetime2](7) NULL,
	[StopReason] [nvarchar](500) NULL,
 CONSTRAINT [PK_BusinessPriceProgram] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[BusinessPriceTarget](
	[ProgramId] [uniqueidentifier] NOT NULL,
	[CatalogId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_BusinessPriceTarget] PRIMARY KEY CLUSTERED
(
	[ProgramId] ASC,
	[CatalogId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[CareLog](
	[Id] [uniqueidentifier] NOT NULL,
	[StayRecordId] [uniqueidentifier] NOT NULL,
	[CareType] [nvarchar](30) NOT NULL,
	[MedicationInstructionId] [uniqueidentifier] NULL,
	[PerformedAtUtc] [datetime2](3) NOT NULL,
	[PerformedByUserId] [uniqueidentifier] NOT NULL,
	[AppetiteOrMoodLevel] [nvarchar](25) NULL,
	[SummaryNote] [nvarchar](1000) NOT NULL,
	[IsVisibleToCustomer] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_CareLog] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[CatalogRateRevision](
	[Id] [uniqueidentifier] NOT NULL,
	[Service] [int] NOT NULL,
	[SourceId] [uniqueidentifier] NOT NULL,
	[From] [date] NOT NULL,
	[To] [date] NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[Reason] [nvarchar](500) NOT NULL,
	[PublishedAtUtc] [datetime2](7) NOT NULL,
	[PublishedBy] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_CatalogRateRevision] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ClosedCostMonth](
	[Month] [date] NOT NULL,
	[ConfirmedBy] [uniqueidentifier] NOT NULL,
	[ConfirmedAtUtc] [datetime2](7) NOT NULL,
	[AllocationWeights] [nvarchar](max) NOT NULL,
	[StaffMinutesReference] [nvarchar](500) NULL,
 CONSTRAINT [PK_ClosedCostMonth] PRIMARY KEY CLUSTERED
(
	[Month] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[CustomerProfile](
	[Id] [uniqueidentifier] NOT NULL,
	[UserId] [uniqueidentifier] NOT NULL,
	[PhoneSecondary] [nvarchar](20) NULL,
	[ZaloPhone] [nvarchar](20) NULL,
	[AddressLine] [nvarchar](300) NULL,
	[District] [nvarchar](100) NULL,
	[City] [nvarchar](100) NULL,
	[PreferredContactMethod] [nvarchar](20) NOT NULL,
	[InternalStaffNote] [nvarchar](1000) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_CustomerProfile] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[EmailDispatchLog](
	[Id] [uniqueidentifier] NOT NULL,
	[RecipientUserId] [uniqueidentifier] NULL,
	[RecipientEmail] [nvarchar](254) NOT NULL,
	[TemplateCode] [nvarchar](60) NOT NULL,
	[Subject] [nvarchar](250) NOT NULL,
	[RelatedEntityType] [nvarchar](50) NULL,
	[RelatedEntityId] [nvarchar](64) NULL,
	[ProviderName] [nvarchar](40) NOT NULL,
	[DeliveryStatus] [nvarchar](25) NOT NULL,
	[AttemptCount] [int] NOT NULL,
	[NextRetryAtUtc] [datetime2](3) NULL,
	[ProviderMessageId] [nvarchar](128) NULL,
	[LastErrorSummary] [nvarchar](500) NULL,
	[IdempotencyKey] [nvarchar](120) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[SentAtUtc] [datetime2](3) NULL,
	[EnvironmentMode] [nvarchar](20) NULL,
	[ProtectedToken] [nvarchar](max) NULL,
 CONSTRAINT [PK_EmailDispatchLog] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[EmergencyContact](
	[Id] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[FullName] [nvarchar](150) NOT NULL,
	[Relationship] [nvarchar](80) NOT NULL,
	[PhoneNumber] [nvarchar](20) NOT NULL,
	[AlternatePhone] [nvarchar](20) NULL,
	[PriorityOrder] [int] NOT NULL,
	[Notes] [nvarchar](500) NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_EmergencyContact] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingAppointment](
	[Id] [uniqueidentifier] NOT NULL,
	[RequestKey] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[StaffUserId] [uniqueidentifier] NULL,
	[BookingPetItemId] [uniqueidentifier] NULL,
	[BookingAddonItemId] [uniqueidentifier] NULL,
	[PetName] [nvarchar](100) NOT NULL,
	[Species] [nvarchar](10) NOT NULL,
	[Coat] [nvarchar](10) NOT NULL,
	[QuotedWeightKg] [decimal](5, 2) NOT NULL,
	[IntakeWeightKg] [decimal](5, 2) NULL,
	[CustomerNote] [nvarchar](600) NULL,
	[IntakeNote] [nvarchar](600) NULL,
	[StopReason] [nvarchar](600) NULL,
	[Status] [nvarchar](30) NOT NULL,
	[StartsAtUtc] [datetime2](7) NOT NULL,
	[ReservedUntilUtc] [datetime2](7) NOT NULL,
	[RequestedStartUtc] [datetime2](7) NULL,
	[CreatedAtUtc] [datetime2](7) NOT NULL,
	[ConfirmedAtUtc] [datetime2](7) NULL,
	[CheckedInAtUtc] [datetime2](7) NULL,
	[StartedAtUtc] [datetime2](7) NULL,
	[WorkEndedAtUtc] [datetime2](7) NULL,
	[HandedOverAtUtc] [datetime2](7) NULL,
	[CancelledAtUtc] [datetime2](7) NULL,
	[PerformedByUserId] [uniqueidentifier] NULL,
	[OriginalQuote] [decimal](18, 0) NOT NULL,
	[FinalAmount] [decimal](18, 0) NULL,
 CONSTRAINT [PK_GroomingAppointment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_GroomingAppointment_Id_CustomerId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingCapability](
	[StaffUserId] [uniqueidentifier] NOT NULL,
	[ServiceId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_GroomingCapability] PRIMARY KEY CLUSTERED
(
	[StaffUserId] ASC,
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingCategory](
	[Id] [uniqueidentifier] NOT NULL,
	[Name] [nvarchar](100) NOT NULL,
	[IsActive] [bit] NOT NULL,
 CONSTRAINT [PK_GroomingCategory] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingChargeAdjustment](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[RequestKey] [uniqueidentifier] NOT NULL,
	[Reduction] [decimal](18, 0) NOT NULL,
	[Reason] [nvarchar](400) NOT NULL,
	[EvidenceReference] [nvarchar](100) NOT NULL,
	[RecordedByUserId] [uniqueidentifier] NOT NULL,
	[RecordedAtUtc] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_GroomingChargeAdjustment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingEvent](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[ActorUserId] [uniqueidentifier] NOT NULL,
	[Kind] [nvarchar](30) NOT NULL,
	[OccurredAtUtc] [datetime2](7) NOT NULL,
	[Note] [nvarchar](700) NULL,
	[VisibleToCustomer] [bit] NOT NULL,
 CONSTRAINT [PK_GroomingEvent] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingLine](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[ServiceId] [uniqueidentifier] NOT NULL,
	[RateId] [uniqueidentifier] NOT NULL,
	[ReplacesLineId] [uniqueidentifier] NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Components] [nvarchar](1000) NOT NULL,
	[IsPackage] [bit] NOT NULL,
	[Price] [decimal](18, 0) NOT NULL,
	[Minutes] [int] NOT NULL,
	[BufferMinutes] [int] NOT NULL,
	[Status] [nvarchar](25) NOT NULL,
	[AcceptedByUserId] [uniqueidentifier] NULL,
	[AcceptedAtUtc] [datetime2](7) NULL,
	[PriceSnapshot] [nvarchar](max) NULL,
 CONSTRAINT [PK_GroomingLine] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_GroomingLine_Id_AppointmentId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingPackageItem](
	[PackageId] [uniqueidentifier] NOT NULL,
	[ServiceId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_GroomingPackageItem] PRIMARY KEY CLUSTERED
(
	[PackageId] ASC,
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingPayment](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[RequestKey] [uniqueidentifier] NOT NULL,
	[Kind] [nvarchar](20) NOT NULL,
	[Status] [nvarchar](20) NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[Reference] [nvarchar](100) NULL,
	[RefundedPaymentId] [uniqueidentifier] NULL,
	[RecordedByUserId] [uniqueidentifier] NOT NULL,
	[RecordedAtUtc] [datetime2](7) NOT NULL,
	[ConfirmedByUserId] [uniqueidentifier] NULL,
	[ConfirmedAtUtc] [datetime2](7) NULL,
 CONSTRAINT [PK_GroomingPayment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_GroomingPayment_Id_AppointmentId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingPhoto](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[StorageKey] [nvarchar](180) NOT NULL,
	[Stage] [nvarchar](10) NOT NULL,
	[UploadedByUserId] [uniqueidentifier] NOT NULL,
	[UploadedAtUtc] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_GroomingPhoto] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingRate](
	[Id] [uniqueidentifier] NOT NULL,
	[ServiceId] [uniqueidentifier] NOT NULL,
	[Species] [nvarchar](10) NOT NULL,
	[Coat] [nvarchar](10) NOT NULL,
	[FromKg] [decimal](5, 2) NOT NULL,
	[UnderKg] [decimal](5, 2) NULL,
	[Price] [decimal](18, 0) NOT NULL,
	[Minutes] [int] NOT NULL,
	[BufferMinutes] [int] NOT NULL,
	[IsActive] [bit] NOT NULL,
 CONSTRAINT [PK_GroomingRate] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_GroomingRate_Id_ServiceId] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingReview](
	[Id] [uniqueidentifier] NOT NULL,
	[AppointmentId] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[Rating] [tinyint] NOT NULL,
	[Title] [nvarchar](150) NULL,
	[Comment] [nvarchar](1500) NOT NULL,
	[ModerationStatus] [nvarchar](25) NOT NULL,
	[ModeratedByUserId] [uniqueidentifier] NULL,
	[ModeratedAtUtc] [datetime2](3) NULL,
	[ModerationReason] [nvarchar](500) NULL,
	[StaffPublicReply] [nvarchar](1000) NULL,
	[RepliedAtUtc] [datetime2](3) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[LatestRevisionNumber] [int] NOT NULL,
	[PublishedRevisionNumber] [int] NULL,
	[PublishedAtUtc] [datetime2](3) NULL,
	[WithdrawnAtUtc] [datetime2](3) NULL,
	[ServiceSnapshotJson] [nvarchar](max) NULL,
	[RowVersion] [timestamp] NOT NULL,
	[ReplyRevisionNumber] [int] NULL,
 CONSTRAINT [PK_GroomingReview] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingService](
	[Id] [uniqueidentifier] NOT NULL,
	[CategoryId] [uniqueidentifier] NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Description] [nvarchar](650) NULL,
	[CoverPath] [nvarchar](150) NULL,
	[IsPackage] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
	[HotelAddonServiceId] [uniqueidentifier] NULL,
 CONSTRAINT [PK_GroomingService] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[GroomingShift](
	[Id] [uniqueidentifier] NOT NULL,
	[StaffUserId] [uniqueidentifier] NOT NULL,
	[StartsAtUtc] [datetime2](7) NOT NULL,
	[EndsAtUtc] [datetime2](7) NOT NULL,
	[IsUnavailable] [bit] NOT NULL,
	[Note] [nvarchar](200) NULL,
 CONSTRAINT [PK_GroomingShift] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[HealthIncident](
	[Id] [uniqueidentifier] NOT NULL,
	[IncidentCode] [nvarchar](32) NOT NULL,
	[StayRecordId] [uniqueidentifier] NOT NULL,
	[Severity] [nvarchar](25) NOT NULL,
	[IncidentStatus] [nvarchar](25) NOT NULL,
	[DetectedAtUtc] [datetime2](3) NOT NULL,
	[ReportedByUserId] [uniqueidentifier] NOT NULL,
	[SymptomsAndDescription] [nvarchar](1500) NOT NULL,
	[ImmediateFirstAidTaken] [nvarchar](1000) NULL,
	[EmergencyContactAttempted] [bit] NOT NULL,
	[VetEscalationRequired] [bit] NOT NULL,
	[ResolvedAtUtc] [datetime2](3) NULL,
	[ResolutionSummary] [nvarchar](1000) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_HealthIncident] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[HealthIncidentActionLog](
	[Id] [uniqueidentifier] NOT NULL,
	[HealthIncidentId] [uniqueidentifier] NOT NULL,
	[ActionType] [nvarchar](30) NOT NULL,
	[ContactTargetSnapshot] [nvarchar](150) NULL,
	[ContactOutcome] [nvarchar](30) NULL,
	[ActionDetail] [nvarchar](1000) NOT NULL,
	[PerformedAtUtc] [datetime2](3) NOT NULL,
	[PerformedByUserId] [uniqueidentifier] NOT NULL,
 CONSTRAINT [PK_HealthIncidentActionLog] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[HotelProfileSetting](
	[Id] [int] NOT NULL,
	[HotelName] [nvarchar](150) NOT NULL,
	[AddressText] [nvarchar](300) NOT NULL,
	[OpeningHoursText] [nvarchar](500) NOT NULL,
	[StandardCheckInTime] [time](0) NOT NULL,
	[StandardCheckOutTime] [time](0) NOT NULL,
	[HotlinePhone] [nvarchar](20) NOT NULL,
	[SupportEmail] [nvarchar](254) NOT NULL,
	[ZaloContactUrl] [nvarchar](300) NULL,
	[GoogleMapsDirectionsUrl] [nvarchar](500) NULL,
	[GoogleMapsEmbedUrl] [nvarchar](500) NULL,
	[Latitude] [decimal](9, 6) NULL,
	[Longitude] [decimal](9, 6) NULL,
	[UpdatedByUserId] [uniqueidentifier] NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_HotelProfileSetting] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[InAppNotification](
	[Id] [uniqueidentifier] NOT NULL,
	[RecipientUserId] [uniqueidentifier] NOT NULL,
	[NotificationType] [nvarchar](40) NOT NULL,
	[Priority] [nvarchar](15) NOT NULL,
	[Title] [nvarchar](200) NOT NULL,
	[MessageBody] [nvarchar](1000) NOT NULL,
	[TargetEntityType] [nvarchar](50) NULL,
	[TargetEntityId] [nvarchar](64) NULL,
	[IsRead] [bit] NOT NULL,
	[ReadAtUtc] [datetime2](3) NULL,
	[DeduplicationKey] [nvarchar](120) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_InAppNotification] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[MediaAsset](
	[Id] [uniqueidentifier] NOT NULL,
	[OwnerCustomerId] [uniqueidentifier] NULL,
	[UploadedByUserId] [uniqueidentifier] NOT NULL,
	[AssetCategory] [nvarchar](30) NOT NULL,
	[VisibilityScope] [nvarchar](20) NOT NULL,
	[MediaKind] [nvarchar](15) NOT NULL,
	[StorageProvider] [nvarchar](30) NOT NULL,
	[StorageObjectKey] [nvarchar](500) NOT NULL,
	[OriginalFileName] [nvarchar](255) NOT NULL,
	[ContentType] [nvarchar](100) NOT NULL,
	[SizeBytes] [bigint] NOT NULL,
	[Sha256Checksum] [char](64) NOT NULL,
	[LifecycleStatus] [nvarchar](20) NOT NULL,
	[RetentionExpiresAtUtc] [datetime2](3) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[DeletedAtUtc] [datetime2](3) NULL,
 CONSTRAINT [PK_MediaAsset] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[OperatingCost](
	[Id] [uniqueidentifier] NOT NULL,
	[PlanId] [uniqueidentifier] NULL,
	[AdjustsId] [uniqueidentifier] NULL,
	[OccurrenceMonth] [date] NULL,
	[IncurredOn] [date] NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Reference] [nvarchar](500) NOT NULL,
	[Category] [int] NOT NULL,
	[Behavior] [int] NOT NULL,
	[Service] [int] NOT NULL,
	[Driver] [int] NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[RecordedBy] [uniqueidentifier] NOT NULL,
	[RecordedAtUtc] [datetime2](7) NOT NULL,
	[PromotionCodeId] [uniqueidentifier] NULL,
 CONSTRAINT [PK_OperatingCost] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[OperatingCostPayment](
	[Id] [uniqueidentifier] NOT NULL,
	[CostId] [uniqueidentifier] NOT NULL,
	[PaidOn] [date] NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[Reference] [nvarchar](500) NOT NULL,
	[RecordedBy] [uniqueidentifier] NOT NULL,
	[RecordedAtUtc] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_OperatingCostPayment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PaymentTransaction](
	[Id] [uniqueidentifier] NOT NULL,
	[PaymentCode] [nvarchar](40) NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[PaymentPurpose] [nvarchar](25) NOT NULL,
	[PaymentMethod] [nvarchar](30) NOT NULL,
	[ProviderName] [nvarchar](40) NOT NULL,
	[EnvironmentMode] [nvarchar](20) NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[CurrencyCode] [char](3) NOT NULL,
	[TransactionStatus] [nvarchar](25) NOT NULL,
	[ProviderTransactionId] [nvarchar](128) NULL,
	[ProviderReferenceCode] [nvarchar](128) NULL,
	[IdempotencyKey] [nvarchar](100) NOT NULL,
	[InitiatedByUserId] [uniqueidentifier] NULL,
	[ConfirmedByStaffUserId] [uniqueidentifier] NULL,
	[PaidAtUtc] [datetime2](3) NULL,
	[ExpiresAtUtc] [datetime2](3) NULL,
	[FailureCode] [nvarchar](80) NULL,
	[FailureMessage] [nvarchar](500) NULL,
	[ReconciliationStatus] [nvarchar](25) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_PaymentTransaction] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_PaymentTransaction_Id_Booking] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PaymentWebhookInbox](
	[Id] [uniqueidentifier] NOT NULL,
	[ProviderName] [nvarchar](40) NOT NULL,
	[ProviderEventId] [nvarchar](128) NOT NULL,
	[EventType] [nvarchar](80) NOT NULL,
	[PaymentTransactionId] [uniqueidentifier] NULL,
	[SignatureVerified] [bit] NOT NULL,
	[PayloadSha256] [char](64) NOT NULL,
	[SanitizedSummary] [nvarchar](1000) NULL,
	[ProcessingStatus] [nvarchar](25) NOT NULL,
	[ReceivedAtUtc] [datetime2](3) NOT NULL,
	[ProcessedAtUtc] [datetime2](3) NULL,
	[ErrorMessage] [nvarchar](500) NULL,
 CONSTRAINT [PK_PaymentWebhookInbox] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[Pet](
	[Id] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[PetCode] [nvarchar](32) NOT NULL,
	[Name] [nvarchar](100) NOT NULL,
	[NormalizedName] [nvarchar](100) NOT NULL,
	[Species] [nvarchar](20) NOT NULL,
	[Breed] [nvarchar](100) NULL,
	[Sex] [nvarchar](15) NOT NULL,
	[IsNeutered] [bit] NULL,
	[BirthDate] [date] NULL,
	[EstimatedAgeMonths] [int] NULL,
	[WeightKg] [decimal](5, 2) NOT NULL,
	[CoatColor] [nvarchar](80) NULL,
	[MicrochipNumber] [nvarchar](50) NULL,
	[AvatarMediaAssetId] [uniqueidentifier] NULL,
	[PreferredEmergencyContactId] [uniqueidentifier] NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_Pet] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_Pet_Id_Customer] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PetHealthProfile](
	[PetId] [uniqueidentifier] NOT NULL,
	[Allergies] [nvarchar](1000) NULL,
	[MedicalConditions] [nvarchar](1000) NULL,
	[BehavioralNotes] [nvarchar](1000) NULL,
	[FeedingScheduleNote] [nvarchar](1000) NOT NULL,
	[SpecialCareInstructions] [nvarchar](1000) NULL,
	[VetClinicName] [nvarchar](150) NULL,
	[VetPhone] [nvarchar](20) NULL,
	[UpdatedByUserId] [uniqueidentifier] NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_PetHealthProfile] PRIMARY KEY CLUSTERED
(
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PetMedicationInstruction](
	[Id] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[MedicationName] [nvarchar](150) NOT NULL,
	[Dosage] [nvarchar](100) NOT NULL,
	[FrequencyAndTiming] [nvarchar](150) NOT NULL,
	[AdministrationRoute] [nvarchar](50) NOT NULL,
	[StartDate] [date] NULL,
	[EndDate] [date] NULL,
	[Notes] [nvarchar](500) NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_PetMedicationInstruction] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PetPhoto](
	[MediaAssetId] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[Caption] [nvarchar](500) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_PetPhoto] PRIMARY KEY CLUSTERED
(
	[MediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PetVaccination](
	[Id] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[VaccineTypeCode] [nvarchar](50) NOT NULL,
	[VaccineName] [nvarchar](150) NOT NULL,
	[BatchOrLotNumber] [nvarchar](80) NULL,
	[AdministeredDate] [date] NOT NULL,
	[ExpiresOnDate] [date] NULL,
	[ClinicOrVetName] [nvarchar](150) NULL,
	[CertificateMediaAssetId] [uniqueidentifier] NULL,
	[VerificationStatus] [nvarchar](25) NOT NULL,
	[VerifiedByStaffUserId] [uniqueidentifier] NULL,
	[VerifiedAtUtc] [datetime2](3) NULL,
	[VerificationNote] [nvarchar](500) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[VerificationSource] [nvarchar](15) NULL,
 CONSTRAINT [PK_PetVaccination] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PolicyFaqEntry](
	[Id] [uniqueidentifier] NOT NULL,
	[EntryCode] [nvarchar](50) NOT NULL,
	[ContentType] [nvarchar](30) NOT NULL,
	[Category] [nvarchar](80) NOT NULL,
	[TitleOrQuestion] [nvarchar](250) NOT NULL,
	[ApprovedBodyOrAnswer] [nvarchar](4000) NOT NULL,
	[VersionTag] [nvarchar](32) NOT NULL,
	[SortOrder] [int] NOT NULL,
	[IsPublished] [bit] NOT NULL,
	[IsCurrentVersion] [bit] NOT NULL,
	[ApprovedByUserId] [uniqueidentifier] NULL,
	[ApprovedAtUtc] [datetime2](3) NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_PolicyFaqEntry] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [UX_PolicyFaqEntry_CodeVersion] UNIQUE NONCLUSTERED
(
	[EntryCode] ASC,
	[VersionTag] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PromotionCode](
	[Id] [uniqueidentifier] NOT NULL,
	[Code] [nvarchar](40) NOT NULL,
	[Name] [nvarchar](150) NOT NULL,
	[Description] [nvarchar](500) NULL,
	[DiscountType] [nvarchar](20) NOT NULL,
	[FlatAmountVnd] [decimal](18, 0) NULL,
	[RatePercent] [decimal](5, 2) NULL,
	[MaxDiscountCapAmount] [decimal](18, 0) NULL,
	[MinBookingSubtotalAmount] [decimal](18, 0) NOT NULL,
	[MinNightsRequired] [int] NOT NULL,
	[ValidFromUtc] [datetime2](3) NOT NULL,
	[ValidToUtc] [datetime2](3) NOT NULL,
	[MaxTotalUsageCount] [int] NULL,
	[CurrentConfirmedUsageCount] [int] NOT NULL,
	[MaxUsagePerCustomer] [int] NOT NULL,
	[AllowOnHolidayDates] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedByUserId] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
	[AllowWithPricePrograms] [bit] NULL,
	[Audience] [int] NOT NULL,
	[BudgetVnd] [decimal](18, 0) NULL,
	[RoomTypeId] [uniqueidentifier] NULL,
	[IsPubliclyListed] [bit] NOT NULL,
	[AutoApply] [bit] NOT NULL,
 CONSTRAINT [PK_PromotionCode] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[PromotionRedemption](
	[Id] [uniqueidentifier] NOT NULL,
	[PromotionCodeId] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[DiscountAmountSnapshot] [decimal](18, 0) NOT NULL,
	[RedemptionStatus] [nvarchar](25) NOT NULL,
	[RedeemedAtUtc] [datetime2](3) NOT NULL,
	[ReleasedAtUtc] [datetime2](3) NULL,
	[ReleaseReason] [nvarchar](200) NULL,
 CONSTRAINT [PK_PromotionRedemption] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReconciliationItem](
	[Id] [uniqueidentifier] NOT NULL,
	[ReconciliationRecordId] [uniqueidentifier] NOT NULL,
	[PaymentTransactionId] [uniqueidentifier] NULL,
	[RefundTransactionId] [uniqueidentifier] NULL,
	[ProviderReference] [nvarchar](128) NOT NULL,
	[ProviderAmount] [decimal](18, 0) NOT NULL,
	[SystemAmount] [decimal](18, 0) NOT NULL,
	[MatchStatus] [nvarchar](30) NOT NULL,
	[ResolutionNote] [nvarchar](500) NULL,
 CONSTRAINT [PK_ReconciliationItem] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReconciliationRecord](
	[Id] [uniqueidentifier] NOT NULL,
	[BatchCode] [nvarchar](40) NOT NULL,
	[ProviderName] [nvarchar](40) NOT NULL,
	[PeriodStartUtc] [datetime2](3) NOT NULL,
	[PeriodEndUtc] [datetime2](3) NOT NULL,
	[TotalMatchedCount] [int] NOT NULL,
	[TotalDiscrepancyCount] [int] NOT NULL,
	[ProviderReportedNetAmount] [decimal](18, 0) NOT NULL,
	[SystemRecordedNetAmount] [decimal](18, 0) NOT NULL,
	[Status] [nvarchar](25) NOT NULL,
	[Notes] [nvarchar](1000) NULL,
	[ExecutedByUserId] [uniqueidentifier] NOT NULL,
	[ExecutedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_ReconciliationRecord] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RecurringCostPlan](
	[Id] [uniqueidentifier] NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Reference] [nvarchar](500) NOT NULL,
	[FirstMonth] [date] NOT NULL,
	[LastMonth] [date] NOT NULL,
	[DueDay] [int] NOT NULL,
	[Category] [int] NOT NULL,
	[Behavior] [int] NOT NULL,
	[Service] [int] NOT NULL,
	[Driver] [int] NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[CreatedBy] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_RecurringCostPlan] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RefundTransaction](
	[Id] [uniqueidentifier] NOT NULL,
	[RefundCode] [nvarchar](40) NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[OriginalPaymentTransactionId] [uniqueidentifier] NOT NULL,
	[BookingChangeRequestId] [uniqueidentifier] NULL,
	[RefundAmount] [decimal](18, 0) NOT NULL,
	[RefundMethod] [nvarchar](30) NOT NULL,
	[EnvironmentMode] [nvarchar](20) NOT NULL,
	[RefundStatus] [nvarchar](25) NOT NULL,
	[ProviderRefundId] [nvarchar](128) NULL,
	[IdempotencyKey] [nvarchar](100) NOT NULL,
	[Reason] [nvarchar](500) NOT NULL,
	[RequestedByUserId] [uniqueidentifier] NOT NULL,
	[ApprovedByUserId] [uniqueidentifier] NULL,
	[RefundedAtUtc] [datetime2](3) NULL,
	[ReconciliationStatus] [nvarchar](25) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_RefundTransaction] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewInvitation](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NULL,
	[AppointmentId] [uniqueidentifier] NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[RoomTypeId] [uniqueidentifier] NULL,
	[EligibleAtUtc] [datetime2](3) NOT NULL,
	[DeadlineUtc] [datetime2](3) NOT NULL,
	[ServiceSnapshotJson] [nvarchar](max) NOT NULL,
	[Stage] [int] NOT NULL,
	[OptedOutAtUtc] [datetime2](3) NULL,
	[StoppedAtUtc] [datetime2](3) NULL,
 CONSTRAINT [PK_ReviewInvitation] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewMedia](
	[Id] [uniqueidentifier] NOT NULL,
	[OriginalRevisionId] [uniqueidentifier] NOT NULL,
	[Image] [varbinary](max) NOT NULL,
	[Thumbnail] [varbinary](max) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_ReviewMedia] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewReport](
	[Id] [uniqueidentifier] NOT NULL,
	[ReviewRevisionId] [uniqueidentifier] NOT NULL,
	[ReporterUserId] [uniqueidentifier] NOT NULL,
	[Category] [nvarchar](32) NOT NULL,
	[Reason] [nvarchar](500) NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[Status] [nvarchar](16) NOT NULL,
	[ResolvedByUserId] [uniqueidentifier] NULL,
	[ResolvedAtUtc] [datetime2](3) NULL,
	[Resolution] [nvarchar](500) NULL,
 CONSTRAINT [PK_ReviewReport] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewRevision](
	[Id] [uniqueidentifier] NOT NULL,
	[StayReviewId] [uniqueidentifier] NULL,
	[GroomingReviewId] [uniqueidentifier] NULL,
	[RevisionNumber] [int] NOT NULL,
	[Rating] [tinyint] NOT NULL,
	[Title] [nvarchar](150) NULL,
	[Comment] [nvarchar](1500) NOT NULL,
	[ModerationStatus] [nvarchar](25) NOT NULL,
	[CreatedByUserId] [uniqueidentifier] NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[ModeratedByUserId] [uniqueidentifier] NULL,
	[ModeratedAtUtc] [datetime2](3) NULL,
	[ModerationReason] [nvarchar](500) NULL,
 CONSTRAINT [PK_ReviewRevision] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewRevisionMedia](
	[RevisionId] [uniqueidentifier] NOT NULL,
	[MediaId] [uniqueidentifier] NOT NULL,
	[Position] [int] NOT NULL,
 CONSTRAINT [PK_ReviewRevisionMedia] PRIMARY KEY CLUSTERED
(
	[RevisionId] ASC,
	[MediaId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[ReviewSupportLink](
	[Id] [uniqueidentifier] NOT NULL,
	[SupportRequestId] [uniqueidentifier] NOT NULL,
	[StayReviewId] [uniqueidentifier] NULL,
	[GroomingReviewId] [uniqueidentifier] NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_ReviewSupportLink] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[Room](
	[Id] [uniqueidentifier] NOT NULL,
	[RoomTypeId] [uniqueidentifier] NOT NULL,
	[RoomCode] [nvarchar](32) NOT NULL,
	[FloorOrZone] [nvarchar](50) NULL,
	[OperationalStatus] [nvarchar](25) NOT NULL,
	[SlotCapacity] [int] NOT NULL,
	[Notes] [nvarchar](500) NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_Room] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomAllocation](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingPetItemId] [uniqueidentifier] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[RoomId] [uniqueidentifier] NOT NULL,
	[SlotNumber] [int] NOT NULL,
	[AllocatedFromDate] [date] NOT NULL,
	[AllocatedToDate] [date] NOT NULL,
	[EffectiveToDate] [date] NOT NULL,
	[AllocationStatus] [nvarchar](20) NOT NULL,
	[AllocatedByUserId] [uniqueidentifier] NOT NULL,
	[AllocatedAtUtc] [datetime2](3) NOT NULL,
	[ReleasedAtUtc] [datetime2](3) NULL,
	[ReleaseReason] [nvarchar](300) NULL,
 CONSTRAINT [PK_RoomAllocation] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_RoomAllocation_NightKey] UNIQUE NONCLUSTERED
(
	[Id] ASC,
	[RoomId] ASC,
	[SlotNumber] ASC,
	[PetId] ASC,
	[AllocatedFromDate] ASC,
	[AllocatedToDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomAllocationNight](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[RoomAllocationId] [uniqueidentifier] NOT NULL,
	[RoomId] [uniqueidentifier] NOT NULL,
	[SlotNumber] [int] NOT NULL,
	[PetId] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[AllocatedFromDate] [date] NOT NULL,
	[AllocatedToDate] [date] NOT NULL,
	[StayDate] [date] NOT NULL,
 CONSTRAINT [PK_RoomAllocationNight] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomCapacityEvent](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[RoomId] [uniqueidentifier] NULL,
	[AtUtc] [datetime2](7) NOT NULL,
	[InService] [bit] NOT NULL,
 CONSTRAINT [PK_RoomCapacityEvent] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomMaintenanceBlock](
	[Id] [uniqueidentifier] NOT NULL,
	[RoomId] [uniqueidentifier] NOT NULL,
	[BlockType] [nvarchar](30) NOT NULL,
	[StartDate] [date] NOT NULL,
	[EndDate] [date] NOT NULL,
	[Status] [nvarchar](20) NOT NULL,
	[Reason] [nvarchar](500) NOT NULL,
	[CreatedByUserId] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[CompletedAtUtc] [datetime2](3) NULL,
 CONSTRAINT [PK_RoomMaintenanceBlock] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomNightOwnership](
	[RoomId] [uniqueidentifier] NOT NULL,
	[StayDate] [date] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[ClaimedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_RoomNightOwnership] PRIMARY KEY CLUSTERED
(
	[RoomId] ASC,
	[StayDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [AK_RoomNightOwnership_Owner] UNIQUE NONCLUSTERED
(
	[RoomId] ASC,
	[StayDate] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomPricingTier](
	[Id] [uniqueidentifier] NOT NULL,
	[RoomTypeId] [uniqueidentifier] NOT NULL,
	[TierName] [nvarchar](80) NOT NULL,
	[MinWeightKg] [decimal](5, 2) NOT NULL,
	[MaxWeightKg] [decimal](5, 2) NOT NULL,
	[PricePerNightVnd] [decimal](18, 0) NOT NULL,
	[AdditionalPetPricePerNightVnd] [decimal](18, 0) NULL,
	[EffectiveFrom] [date] NOT NULL,
	[EffectiveTo] [date] NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedByUserId] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[PricePerHourVnd] [decimal](18, 0) NULL,
 CONSTRAINT [PK_RoomPricingTier] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomType](
	[Id] [uniqueidentifier] NOT NULL,
	[Code] [nvarchar](32) NOT NULL,
	[Name] [nvarchar](120) NOT NULL,
	[Slug] [nvarchar](140) NOT NULL,
	[ShortSummary] [nvarchar](300) NOT NULL,
	[Description] [nvarchar](2000) NOT NULL,
	[TargetSpecies] [nvarchar](20) NOT NULL,
	[MinWeightKg] [decimal](5, 2) NOT NULL,
	[MaxWeightKg] [decimal](5, 2) NOT NULL,
	[MaxCombinedWeightKg] [decimal](6, 2) NULL,
	[MaxHeightCm] [int] NULL,
	[AreaSqm] [decimal](6, 2) NOT NULL,
	[LengthCm] [int] NULL,
	[WidthCm] [int] NULL,
	[HeightCm] [int] NULL,
	[MaxSlotsPerRoom] [int] NOT NULL,
	[SuitabilityNote] [nvarchar](500) NULL,
	[DisplayOrder] [int] NOT NULL,
	[IsPublished] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[RowVersion] [timestamp] NOT NULL,
 CONSTRAINT [PK_RoomType] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomTypeAddon](
	[RoomTypeId] [uniqueidentifier] NOT NULL,
	[AddonServiceId] [uniqueidentifier] NOT NULL,
	[IsIncludedComplimentary] [bit] NOT NULL,
 CONSTRAINT [PK_RoomTypeAddon] PRIMARY KEY CLUSTERED
(
	[RoomTypeId] ASC,
	[AddonServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomTypeAmenity](
	[RoomTypeId] [uniqueidentifier] NOT NULL,
	[AmenityId] [uniqueidentifier] NOT NULL,
	[Note] [nvarchar](200) NULL,
 CONSTRAINT [PK_RoomTypeAmenity] PRIMARY KEY CLUSTERED
(
	[RoomTypeId] ASC,
	[AmenityId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[RoomTypeMedia](
	[Id] [uniqueidentifier] NOT NULL,
	[RoomTypeId] [uniqueidentifier] NOT NULL,
	[MediaAssetId] [uniqueidentifier] NOT NULL,
	[Caption] [nvarchar](200) NULL,
	[SortOrder] [int] NOT NULL,
	[IsPrimary] [bit] NOT NULL,
 CONSTRAINT [PK_RoomTypeMedia] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[StaffProfile](
	[Id] [uniqueidentifier] NOT NULL,
	[UserId] [uniqueidentifier] NOT NULL,
	[StaffCode] [nvarchar](32) NOT NULL,
	[JobTitle] [nvarchar](100) NULL,
	[IsActiveDuty] [bit] NOT NULL,
	[HiredDate] [date] NULL,
	[CreatedByUserId] [uniqueidentifier] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_StaffProfile] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[StayBelongingItem](
	[Id] [uniqueidentifier] NOT NULL,
	[StayRecordId] [uniqueidentifier] NOT NULL,
	[ItemName] [nvarchar](150) NOT NULL,
	[Quantity] [int] NOT NULL,
	[ConditionOnIntake] [nvarchar](250) NULL,
	[ReturnStatus] [nvarchar](25) NOT NULL,
	[ReturnNote] [nvarchar](250) NULL,
 CONSTRAINT [PK_StayBelongingItem] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[StayMediaAttachment](
	[Id] [uniqueidentifier] NOT NULL,
	[MediaAssetId] [uniqueidentifier] NOT NULL,
	[StayRecordId] [uniqueidentifier] NOT NULL,
	[CareLogId] [uniqueidentifier] NULL,
	[HealthIncidentId] [uniqueidentifier] NULL,
	[Caption] [nvarchar](300) NULL,
	[IsSharedWithOwner] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_StayMediaAttachment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[StayRecord](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingPetItemId] [uniqueidentifier] NOT NULL,
	[AssignedRoomId] [uniqueidentifier] NOT NULL,
	[StayStatus] [nvarchar](25) NOT NULL,
	[CheckedInAtUtc] [datetime2](3) NOT NULL,
	[CheckedInByUserId] [uniqueidentifier] NOT NULL,
	[CheckInWeightKg] [decimal](5, 2) NOT NULL,
	[VaccineVerifiedAtCheckIn] [bit] NOT NULL,
	[VaccineVerificationSummarySnapshot] [nvarchar](500) NOT NULL,
	[IntakeHealthConditionNote] [nvarchar](1000) NOT NULL,
	[HandedOverByPersonName] [nvarchar](150) NOT NULL,
	[HandedOverByPersonPhone] [nvarchar](20) NULL,
	[CheckedOutAtUtc] [datetime2](3) NULL,
	[CheckedOutByUserId] [uniqueidentifier] NULL,
	[CheckOutWeightKg] [decimal](5, 2) NULL,
	[CheckoutHealthConditionNote] [nvarchar](1000) NULL,
	[ReceivedByPersonName] [nvarchar](150) NULL,
	[ReceivedByPersonPhone] [nvarchar](20) NULL,
	[BelongingsReturnedConfirmed] [bit] NULL,
	[SettlementConfirmedAtCheckout] [bit] NULL,
	[IntakeCareSnapshotJson] [nvarchar](max) NULL,
 CONSTRAINT [PK_StayRecord] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[StayReview](
	[Id] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NOT NULL,
	[CustomerId] [uniqueidentifier] NOT NULL,
	[RoomTypeId] [uniqueidentifier] NULL,
	[Rating] [tinyint] NOT NULL,
	[Title] [nvarchar](150) NULL,
	[Comment] [nvarchar](1500) NOT NULL,
	[ModerationStatus] [nvarchar](25) NOT NULL,
	[ModeratedByUserId] [uniqueidentifier] NULL,
	[ModeratedAtUtc] [datetime2](3) NULL,
	[ModerationReason] [nvarchar](500) NULL,
	[StaffPublicReply] [nvarchar](1000) NULL,
	[RepliedAtUtc] [datetime2](3) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
	[LatestRevisionNumber] [int] NOT NULL,
	[PublishedAtUtc] [datetime2](3) NULL,
	[PublishedRevisionNumber] [int] NULL,
	[RowVersion] [timestamp] NOT NULL,
	[ServiceSnapshotJson] [nvarchar](max) NULL,
	[WithdrawnAtUtc] [datetime2](3) NULL,
	[ReplyRevisionNumber] [int] NULL,
 CONSTRAINT [PK_StayReview] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[SupportConversationRead](
	[SupportRequestId] [uniqueidentifier] NOT NULL,
	[UserId] [uniqueidentifier] NOT NULL,
	[LastReadMessageId] [bigint] NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_SupportConversationRead] PRIMARY KEY CLUSTERED
(
	[SupportRequestId] ASC,
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[SupportMessage](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[SupportRequestId] [uniqueidentifier] NOT NULL,
	[SenderUserId] [uniqueidentifier] NOT NULL,
	[ClientMessageId] [uniqueidentifier] NOT NULL,
	[SenderRole] [nvarchar](20) NOT NULL,
	[Body] [nvarchar](2000) NOT NULL,
	[Image] [varbinary](max) NULL,
	[Thumbnail] [varbinary](max) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_SupportMessage] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[SupportRequest](
	[Id] [uniqueidentifier] NOT NULL,
	[TicketCode] [nvarchar](32) NOT NULL,
	[CustomerId] [uniqueidentifier] NULL,
	[ContactName] [nvarchar](150) NOT NULL,
	[ContactPhone] [nvarchar](20) NOT NULL,
	[ContactEmail] [nvarchar](254) NULL,
	[PreferredChannel] [nvarchar](20) NOT NULL,
	[SourceContext] [nvarchar](30) NOT NULL,
	[RelatedBookingId] [uniqueidentifier] NULL,
	[TopicSummary] [nvarchar](500) NOT NULL,
	[Status] [nvarchar](20) NOT NULL,
	[AssignedStaffUserId] [uniqueidentifier] NULL,
	[StaffResolutionNote] [nvarchar](1000) NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[ResolvedAtUtc] [datetime2](3) NULL,
 CONSTRAINT [PK_SupportRequest] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[SurchargeRule](
	[Id] [uniqueidentifier] NOT NULL,
	[Code] [nvarchar](50) NOT NULL,
	[Name] [nvarchar](150) NOT NULL,
	[RuleCategory] [nvarchar](30) NOT NULL,
	[CalculationMethod] [nvarchar](25) NOT NULL,
	[FlatAmountVnd] [decimal](18, 0) NULL,
	[RatePercent] [decimal](5, 2) NULL,
	[AppliesFromDate] [date] NULL,
	[AppliesToDate] [date] NULL,
	[TriggerTimeStart] [time](0) NULL,
	[TriggerTimeEnd] [time](0) NULL,
	[Description] [nvarchar](500) NULL,
	[IsPubliclyListed] [bit] NOT NULL,
	[IsActive] [bit] NOT NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[UpdatedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_SurchargeRule] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[UserConsentRecord](
	[Id] [uniqueidentifier] NOT NULL,
	[ConsentSequence] [bigint] IDENTITY(1,1) NOT NULL,
	[UserId] [uniqueidentifier] NOT NULL,
	[ConsentType] [nvarchar](40) NOT NULL,
	[PolicyEntryCode] [nvarchar](50) NOT NULL,
	[PolicyVersion] [nvarchar](32) NOT NULL,
	[IsGranted] [bit] NOT NULL,
	[SourceChannel] [nvarchar](40) NOT NULL,
	[IpAddressHash] [nvarchar](64) NULL,
	[IpHashKeyVersion] [nvarchar](16) NULL,
	[ActionAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_UserConsentRecord] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[VnPaySandboxPayment](
	[Id] [uniqueidentifier] NOT NULL,
	[CustomerUserId] [uniqueidentifier] NOT NULL,
	[BookingId] [uniqueidentifier] NULL,
	[GroomingAppointmentId] [uniqueidentifier] NULL,
	[Purpose] [nvarchar](20) NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[Status] [nvarchar](25) NOT NULL,
	[ProviderTransactionId] [nvarchar](15) NULL,
	[Note] [nvarchar](100) NULL,
	[CreatedAtUtc] [datetime2](7) NOT NULL,
	[ExpiresAtUtc] [datetime2](7) NOT NULL,
	[ConfirmedAtUtc] [datetime2](7) NULL,
	[LastQueryAtUtc] [datetime2](7) NULL,
	[IsSimulated] [bit] NOT NULL,
 CONSTRAINT [PK_VnPaySandboxPayment] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[VnPaySandboxRefund](
	[Id] [uniqueidentifier] NOT NULL,
	[PaymentId] [uniqueidentifier] NOT NULL,
	[RequestedByUserId] [uniqueidentifier] NOT NULL,
	[Amount] [decimal](18, 0) NOT NULL,
	[Reason] [nvarchar](300) NOT NULL,
	[Status] [nvarchar](25) NOT NULL,
	[ProviderRefundId] [nvarchar](15) NULL,
	[CreatedAtUtc] [datetime2](7) NOT NULL,
	[LastQueryAtUtc] [datetime2](7) NULL,
	[ConfirmedAtUtc] [datetime2](7) NULL,
 CONSTRAINT [PK_VnPaySandboxRefund] PRIMARY KEY CLUSTERED
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AddonService_Code] ON [dbo].[AddonService]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Amenity_Code] ON [dbo].[Amenity]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AspNetRoleClaims_RoleId] ON [dbo].[AspNetRoleClaims]
(
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AspNetRoles_NormalizedName] ON [dbo].[AspNetRoles]
(
	[NormalizedName] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AspNetUserClaims_UserId] ON [dbo].[AspNetUserClaims]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AspNetUserLogins_UserId] ON [dbo].[AspNetUserLogins]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AspNetUserRoles_RoleId] ON [dbo].[AspNetUserRoles]
(
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AspNetUserRoles_SingleRole] ON [dbo].[AspNetUserRoles]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AspNetUsers_NormalizedEmail] ON [dbo].[AspNetUsers]
(
	[NormalizedEmail] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AspNetUsers_NormalizedUserName] ON [dbo].[AspNetUsers]
(
	[NormalizedUserName] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AuditLog_ActorTime] ON [dbo].[AuditLog]
(
	[ActorUserId] ASC,
	[OccurredAtUtc] DESC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_AuditLog_TimeActorEntity] ON [dbo].[AuditLog]
(
	[OccurredAtUtc] DESC,
	[EntityType] ASC,
	[EntityId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Booking_AppliedPromotionCodeId] ON [dbo].[Booking]
(
	[AppliedPromotionCodeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Booking_CustomerHistory] ON [dbo].[Booking]
(
	[CustomerId] ASC,
	[SubmittedAtUtc] DESC
)
INCLUDE([BookingStatus],[PaymentStatus],[CheckInDate],[CheckOutDate],[FinalTotalAmount]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Booking_ResponsibleStaff_Status_Date] ON [dbo].[Booking]
(
	[ResponsibleStaffUserId] ASC,
	[BookingStatus] ASC,
	[CheckInDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Booking_ReviewedByUserId] ON [dbo].[Booking]
(
	[ReviewedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Booking_StaffQueue] ON [dbo].[Booking]
(
	[BookingStatus] ASC,
	[CheckInDate] ASC,
	[SubmittedAtUtc] ASC
)
INCLUDE([CustomerId],[PaymentStatus],[FinalTotalAmount],[DepositDueAtUtc],[BookingCode]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Booking_BookingCode] ON [dbo].[Booking]
(
	[BookingCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Booking_Customer_SubmissionKey] ON [dbo].[Booking]
(
	[CustomerId] ASC,
	[SubmissionKey] ASC
)
WHERE ([SubmissionKey] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingAddonItem_AddonServiceId] ON [dbo].[BookingAddonItem]
(
	[AddonServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingAddonItem_BookingPetItemId] ON [dbo].[BookingAddonItem]
(
	[BookingPetItemId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingChangeRequest_RequestedByUserId] ON [dbo].[BookingChangeRequest]
(
	[RequestedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingChangeRequest_ReviewedByUserId] ON [dbo].[BookingChangeRequest]
(
	[ReviewedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingChangeRequest_Pending] ON [dbo].[BookingChangeRequest]
(
	[BookingId] ASC
)
WHERE ([RequestStatus]=N''PENDING'')
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingChargeLine_BookingId] ON [dbo].[BookingChargeLine]
(
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingChargeLine_CreatedByUserId] ON [dbo].[BookingChargeLine]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingChargeLine_SupersedesChargeLineId_BookingId] ON [dbo].[BookingChargeLine]
(
	[SupersedesChargeLineId] ASC,
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingChargeLine_MutationKey] ON [dbo].[BookingChargeLine]
(
	[PricingMutationKey] ASC
)
WHERE ([PricingMutationKey] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingChargeLine_SingleActiveBasePerRoomNight] ON [dbo].[BookingChargeLine]
(
	[PhysicalRoomId] ASC,
	[StayDate] ASC
)
WHERE ([LineType]=N''ROOM_BASE'' AND [IsActive]=(1) AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingChargeLine_SingleActiveRoomRatePerPetNight] ON [dbo].[BookingChargeLine]
(
	[BookingPetItemId] ASC,
	[StayDate] ASC
)
WHERE (([LineType] IN (N''ROOM_BASE'', N''ROOM_SHARED_PET'')) AND [IsActive]=(1) AND [BookingPetItemId] IS NOT NULL AND [StayDate] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingChargeLine_SingleActiveTimedRoomRate] ON [dbo].[BookingChargeLine]
(
	[BookingPetItemId] ASC
)
WHERE (([LineType] IN (N''ROOM_BASE'', N''ROOM_SHARED_PET'')) AND [IsActive]=(1) AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingPetItem_AppliedPricingTierId] ON [dbo].[BookingPetItem]
(
	[AppliedPricingTierId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingPetItem_BookingId_CustomerId] ON [dbo].[BookingPetItem]
(
	[BookingId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingPetItem_PetId_CustomerId] ON [dbo].[BookingPetItem]
(
	[PetId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingPetItem_RequestedRoomTypeId] ON [dbo].[BookingPetItem]
(
	[RequestedRoomTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingPetItem_TargetSharedRoomId] ON [dbo].[BookingPetItem]
(
	[TargetSharedRoomId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_BookingPetItem_BookingPet] ON [dbo].[BookingPetItem]
(
	[BookingId] ASC,
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingStatusHistory_BookingId] ON [dbo].[BookingStatusHistory]
(
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BookingStatusHistory_ChangedByUserId] ON [dbo].[BookingStatusHistory]
(
	[ChangedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BusinessPriceProgram_CreatedBy] ON [dbo].[BusinessPriceProgram]
(
	[CreatedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BusinessPriceProgram_Service_From_To] ON [dbo].[BusinessPriceProgram]
(
	[Service] ASC,
	[From] ASC,
	[To] ASC
)
WHERE ([PublishedAtUtc] IS NOT NULL AND [StoppedAtUtc] IS NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_BusinessPriceTarget_CatalogId] ON [dbo].[BusinessPriceTarget]
(
	[CatalogId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_CareLog_MedicationInstructionId] ON [dbo].[CareLog]
(
	[MedicationInstructionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_CareLog_PerformedByUserId] ON [dbo].[CareLog]
(
	[PerformedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_CareLog_StayRecordId] ON [dbo].[CareLog]
(
	[StayRecordId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_CatalogRateRevision_PublishedBy] ON [dbo].[CatalogRateRevision]
(
	[PublishedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_CatalogRateRevision_Service_SourceId_From] ON [dbo].[CatalogRateRevision]
(
	[Service] ASC,
	[SourceId] ASC,
	[From] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ClosedCostMonth_ConfirmedBy] ON [dbo].[ClosedCostMonth]
(
	[ConfirmedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_CustomerProfile_UserId] ON [dbo].[CustomerProfile]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_EmailDispatchLog_ProviderName_DeliveryStatus_NextRetryAtUtc] ON [dbo].[EmailDispatchLog]
(
	[ProviderName] ASC,
	[DeliveryStatus] ASC,
	[NextRetryAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_EmailDispatchLog_RecipientUserId] ON [dbo].[EmailDispatchLog]
(
	[RecipientUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_EmailDispatchLog_IdempotencyKey] ON [dbo].[EmailDispatchLog]
(
	[IdempotencyKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_EmergencyContact_CustomerId] ON [dbo].[EmergencyContact]
(
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingAppointment_BookingAddonItemId] ON [dbo].[GroomingAppointment]
(
	[BookingAddonItemId] ASC
)
WHERE ([BookingAddonItemId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_BookingAddonItemId_BookingPetItemId] ON [dbo].[GroomingAppointment]
(
	[BookingAddonItemId] ASC,
	[BookingPetItemId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_BookingPetItemId_PetId] ON [dbo].[GroomingAppointment]
(
	[BookingPetItemId] ASC,
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingAppointment_CustomerId_RequestKey] ON [dbo].[GroomingAppointment]
(
	[CustomerId] ASC,
	[RequestKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_PerformedByUserId] ON [dbo].[GroomingAppointment]
(
	[PerformedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_PetId_CustomerId] ON [dbo].[GroomingAppointment]
(
	[PetId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_PetId_StartsAtUtc_ReservedUntilUtc] ON [dbo].[GroomingAppointment]
(
	[PetId] ASC,
	[StartsAtUtc] ASC,
	[ReservedUntilUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingAppointment_StaffUserId_StartsAtUtc_ReservedUntilUtc] ON [dbo].[GroomingAppointment]
(
	[StaffUserId] ASC,
	[StartsAtUtc] ASC,
	[ReservedUntilUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingCapability_ServiceId] ON [dbo].[GroomingCapability]
(
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingCategory_Name] ON [dbo].[GroomingCategory]
(
	[Name] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingChargeAdjustment_AppointmentId_RequestKey] ON [dbo].[GroomingChargeAdjustment]
(
	[AppointmentId] ASC,
	[RequestKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingChargeAdjustment_RecordedByUserId] ON [dbo].[GroomingChargeAdjustment]
(
	[RecordedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingEvent_ActorUserId] ON [dbo].[GroomingEvent]
(
	[ActorUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingEvent_AppointmentId_OccurredAtUtc] ON [dbo].[GroomingEvent]
(
	[AppointmentId] ASC,
	[OccurredAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingLine_AcceptedByUserId] ON [dbo].[GroomingLine]
(
	[AcceptedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingLine_AppointmentId] ON [dbo].[GroomingLine]
(
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingLine_RateId_ServiceId] ON [dbo].[GroomingLine]
(
	[RateId] ASC,
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingLine_ReplacesLineId_AppointmentId] ON [dbo].[GroomingLine]
(
	[ReplacesLineId] ASC,
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPackageItem_ServiceId] ON [dbo].[GroomingPackageItem]
(
	[ServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingPayment_AppointmentId_RequestKey] ON [dbo].[GroomingPayment]
(
	[AppointmentId] ASC,
	[RequestKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPayment_ConfirmedByUserId] ON [dbo].[GroomingPayment]
(
	[ConfirmedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPayment_RecordedByUserId] ON [dbo].[GroomingPayment]
(
	[RecordedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingPayment_Reference] ON [dbo].[GroomingPayment]
(
	[Reference] ASC
)
WHERE ([Reference] IS NOT NULL AND [Status]=''Confirmed'')
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPayment_RefundedPaymentId_AppointmentId] ON [dbo].[GroomingPayment]
(
	[RefundedPaymentId] ASC,
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPhoto_AppointmentId] ON [dbo].[GroomingPhoto]
(
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingPhoto_StorageKey] ON [dbo].[GroomingPhoto]
(
	[StorageKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingPhoto_UploadedByUserId] ON [dbo].[GroomingPhoto]
(
	[UploadedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingRate_ServiceId_Species_Coat_IsActive_FromKg] ON [dbo].[GroomingRate]
(
	[ServiceId] ASC,
	[Species] ASC,
	[Coat] ASC,
	[IsActive] ASC,
	[FromKg] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingReview_AppointmentId_CustomerId] ON [dbo].[GroomingReview]
(
	[AppointmentId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingReview_ModeratedByUserId] ON [dbo].[GroomingReview]
(
	[ModeratedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_GroomingReview_AppointmentId] ON [dbo].[GroomingReview]
(
	[AppointmentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingService_CategoryId_Name] ON [dbo].[GroomingService]
(
	[CategoryId] ASC,
	[Name] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_GroomingService_HotelAddonServiceId] ON [dbo].[GroomingService]
(
	[HotelAddonServiceId] ASC
)
WHERE ([HotelAddonServiceId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_GroomingShift_StaffUserId_StartsAtUtc_EndsAtUtc] ON [dbo].[GroomingShift]
(
	[StaffUserId] ASC,
	[StartsAtUtc] ASC,
	[EndsAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HealthIncident_OpenPriority] ON [dbo].[HealthIncident]
(
	[IncidentStatus] ASC,
	[Severity] ASC,
	[DetectedAtUtc] DESC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HealthIncident_ReportedByUserId] ON [dbo].[HealthIncident]
(
	[ReportedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HealthIncident_StayRecordId] ON [dbo].[HealthIncident]
(
	[StayRecordId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_HealthIncident_IncidentCode] ON [dbo].[HealthIncident]
(
	[IncidentCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HealthIncidentActionLog_HealthIncidentId] ON [dbo].[HealthIncidentActionLog]
(
	[HealthIncidentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HealthIncidentActionLog_PerformedByUserId] ON [dbo].[HealthIncidentActionLog]
(
	[PerformedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_HotelProfileSetting_UpdatedByUserId] ON [dbo].[HotelProfileSetting]
(
	[UpdatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_InAppNotification_Dedup] ON [dbo].[InAppNotification]
(
	[RecipientUserId] ASC,
	[DeduplicationKey] ASC
)
WHERE ([DeduplicationKey] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_MediaAsset_OwnerCustomerId] ON [dbo].[MediaAsset]
(
	[OwnerCustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_MediaAsset_UploadedByUserId] ON [dbo].[MediaAsset]
(
	[UploadedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MediaAsset_StorageKey] ON [dbo].[MediaAsset]
(
	[StorageProvider] ASC,
	[StorageObjectKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCost_AdjustsId] ON [dbo].[OperatingCost]
(
	[AdjustsId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCost_IncurredOn_Id] ON [dbo].[OperatingCost]
(
	[IncurredOn] ASC,
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_OperatingCost_PlanId_OccurrenceMonth] ON [dbo].[OperatingCost]
(
	[PlanId] ASC,
	[OccurrenceMonth] ASC
)
WHERE ([PlanId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCost_PromotionCodeId] ON [dbo].[OperatingCost]
(
	[PromotionCodeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCost_RecordedBy] ON [dbo].[OperatingCost]
(
	[RecordedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCostPayment_CostId] ON [dbo].[OperatingCostPayment]
(
	[CostId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCostPayment_PaidOn_Id] ON [dbo].[OperatingCostPayment]
(
	[PaidOn] ASC,
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_OperatingCostPayment_RecordedBy] ON [dbo].[OperatingCostPayment]
(
	[RecordedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PaymentTransaction_BookingId] ON [dbo].[PaymentTransaction]
(
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PaymentTransaction_ConfirmedByStaffUserId] ON [dbo].[PaymentTransaction]
(
	[ConfirmedByStaffUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PaymentTransaction_InitiatedByUserId] ON [dbo].[PaymentTransaction]
(
	[InitiatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PaymentTransaction_IdempotencyKey] ON [dbo].[PaymentTransaction]
(
	[IdempotencyKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PaymentTransaction_PaymentCode] ON [dbo].[PaymentTransaction]
(
	[PaymentCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PaymentTransaction_ProviderTxn] ON [dbo].[PaymentTransaction]
(
	[ProviderName] ASC,
	[ProviderTransactionId] ASC
)
WHERE ([ProviderTransactionId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PaymentWebhookInbox_PaymentTransactionId] ON [dbo].[PaymentWebhookInbox]
(
	[PaymentTransactionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PaymentWebhookInbox_ProviderEvent] ON [dbo].[PaymentWebhookInbox]
(
	[ProviderName] ASC,
	[ProviderEventId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Pet_AvatarMediaAssetId] ON [dbo].[Pet]
(
	[AvatarMediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Pet_CustomerActive] ON [dbo].[Pet]
(
	[CustomerId] ASC,
	[IsActive] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Pet_NormalizedName] ON [dbo].[Pet]
(
	[NormalizedName] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Pet_PreferredEmergencyContactId] ON [dbo].[Pet]
(
	[PreferredEmergencyContactId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Pet_PetCode] ON [dbo].[Pet]
(
	[PetCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetHealthProfile_UpdatedByUserId] ON [dbo].[PetHealthProfile]
(
	[UpdatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetMedicationInstruction_PetId] ON [dbo].[PetMedicationInstruction]
(
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetPhoto_PetId_CreatedAtUtc_MediaAssetId] ON [dbo].[PetPhoto]
(
	[PetId] ASC,
	[CreatedAtUtc] ASC,
	[MediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetVaccination_CertificateMediaAssetId] ON [dbo].[PetVaccination]
(
	[CertificateMediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetVaccination_PetId] ON [dbo].[PetVaccination]
(
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetVaccination_VerificationQueue] ON [dbo].[PetVaccination]
(
	[VerificationStatus] ASC,
	[ExpiresOnDate] ASC
)
INCLUDE([PetId],[VaccineTypeCode]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PetVaccination_VerifiedByStaffUserId] ON [dbo].[PetVaccination]
(
	[VerifiedByStaffUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PolicyFaqEntry_ApprovedByUserId] ON [dbo].[PolicyFaqEntry]
(
	[ApprovedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PolicyFaqEntry_CurrentPerCode] ON [dbo].[PolicyFaqEntry]
(
	[EntryCode] ASC
)
WHERE ([IsCurrentVersion]=(1))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PromotionCode_CreatedByUserId] ON [dbo].[PromotionCode]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PromotionCode_RoomTypeId] ON [dbo].[PromotionCode]
(
	[RoomTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PromotionCode_Code] ON [dbo].[PromotionCode]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PromotionRedemption_BookingId_CustomerId] ON [dbo].[PromotionRedemption]
(
	[BookingId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_PromotionRedemption_CodeCustomerStatus] ON [dbo].[PromotionRedemption]
(
	[PromotionCodeId] ASC,
	[CustomerId] ASC,
	[RedemptionStatus] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_PromotionRedemption_ActivePerBooking] ON [dbo].[PromotionRedemption]
(
	[BookingId] ASC
)
WHERE ([RedemptionStatus] IN (N''RESERVED_ON_QUOTE'', N''APPLIED''))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReconciliationItem_PaymentTransactionId] ON [dbo].[ReconciliationItem]
(
	[PaymentTransactionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReconciliationItem_ReconciliationRecordId] ON [dbo].[ReconciliationItem]
(
	[ReconciliationRecordId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReconciliationItem_RefundTransactionId] ON [dbo].[ReconciliationItem]
(
	[RefundTransactionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReconciliationRecord_ExecutedByUserId] ON [dbo].[ReconciliationRecord]
(
	[ExecutedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_ReconciliationRecord_BatchCode] ON [dbo].[ReconciliationRecord]
(
	[BatchCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RecurringCostPlan_CreatedBy] ON [dbo].[RecurringCostPlan]
(
	[CreatedBy] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RecurringCostPlan_FirstMonth_LastMonth] ON [dbo].[RecurringCostPlan]
(
	[FirstMonth] ASC,
	[LastMonth] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RefundTransaction_ApprovedByUserId] ON [dbo].[RefundTransaction]
(
	[ApprovedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RefundTransaction_BookingChangeRequestId] ON [dbo].[RefundTransaction]
(
	[BookingChangeRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RefundTransaction_OriginalPaymentTransactionId_BookingId] ON [dbo].[RefundTransaction]
(
	[OriginalPaymentTransactionId] ASC,
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RefundTransaction_RequestedByUserId] ON [dbo].[RefundTransaction]
(
	[RequestedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_RefundTransaction_IdempotencyKey] ON [dbo].[RefundTransaction]
(
	[IdempotencyKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_RefundTransaction_RefundCode] ON [dbo].[RefundTransaction]
(
	[RefundCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewInvitation_AppointmentId] ON [dbo].[ReviewInvitation]
(
	[AppointmentId] ASC
)
WHERE ([AppointmentId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewInvitation_AppointmentId_CustomerId] ON [dbo].[ReviewInvitation]
(
	[AppointmentId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewInvitation_BookingId] ON [dbo].[ReviewInvitation]
(
	[BookingId] ASC
)
WHERE ([BookingId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewInvitation_BookingId_CustomerId] ON [dbo].[ReviewInvitation]
(
	[BookingId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewInvitation_RoomTypeId] ON [dbo].[ReviewInvitation]
(
	[RoomTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewInvitation_StoppedAtUtc_DeadlineUtc] ON [dbo].[ReviewInvitation]
(
	[StoppedAtUtc] ASC,
	[DeadlineUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewMedia_OriginalRevisionId] ON [dbo].[ReviewMedia]
(
	[OriginalRevisionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewReport_ReporterUserId] ON [dbo].[ReviewReport]
(
	[ReporterUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewReport_ResolvedByUserId] ON [dbo].[ReviewReport]
(
	[ResolvedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewReport_ReviewRevisionId_ReporterUserId] ON [dbo].[ReviewReport]
(
	[ReviewRevisionId] ASC,
	[ReporterUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewReport_Status_CreatedAtUtc] ON [dbo].[ReviewReport]
(
	[Status] ASC,
	[CreatedAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewRevision_CreatedByUserId] ON [dbo].[ReviewRevision]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewRevision_ModeratedByUserId] ON [dbo].[ReviewRevision]
(
	[ModeratedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_ReviewRevision_Grooming_Version] ON [dbo].[ReviewRevision]
(
	[GroomingReviewId] ASC,
	[RevisionNumber] ASC
)
WHERE ([GroomingReviewId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_ReviewRevision_Stay_Version] ON [dbo].[ReviewRevision]
(
	[StayReviewId] ASC,
	[RevisionNumber] ASC
)
WHERE ([StayReviewId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewRevisionMedia_MediaId] ON [dbo].[ReviewRevisionMedia]
(
	[MediaId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewRevisionMedia_RevisionId_Position] ON [dbo].[ReviewRevisionMedia]
(
	[RevisionId] ASC,
	[Position] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewSupportLink_GroomingReviewId] ON [dbo].[ReviewSupportLink]
(
	[GroomingReviewId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_ReviewSupportLink_StayReviewId] ON [dbo].[ReviewSupportLink]
(
	[StayReviewId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewSupportLink_SupportRequestId_GroomingReviewId] ON [dbo].[ReviewSupportLink]
(
	[SupportRequestId] ASC,
	[GroomingReviewId] ASC
)
WHERE ([GroomingReviewId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_ReviewSupportLink_SupportRequestId_StayReviewId] ON [dbo].[ReviewSupportLink]
(
	[SupportRequestId] ASC,
	[StayReviewId] ASC
)
WHERE ([StayReviewId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Room_AvailabilityLookup] ON [dbo].[Room]
(
	[RoomTypeId] ASC,
	[OperationalStatus] ASC,
	[IsActive] ASC
)
INCLUDE([RoomCode],[SlotCapacity]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Room_RoomCode] ON [dbo].[Room]
(
	[RoomCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocation_AllocatedByUserId] ON [dbo].[RoomAllocation]
(
	[AllocatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocation_BookingPetItem] ON [dbo].[RoomAllocation]
(
	[BookingPetItemId] ASC,
	[AllocationStatus] ASC,
	[AllocatedFromDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocation_BookingPetItemId_PetId] ON [dbo].[RoomAllocation]
(
	[BookingPetItemId] ASC,
	[PetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocation_RoomId] ON [dbo].[RoomAllocation]
(
	[RoomId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Night_RoomDateCustomer] ON [dbo].[RoomAllocationNight]
(
	[RoomId] ASC,
	[StayDate] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocationNight_PetId_CustomerId] ON [dbo].[RoomAllocationNight]
(
	[PetId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomAllocationNight_RoomAllocationId_RoomId_SlotNumber_PetId_AllocatedFromDate_AllocatedToDate] ON [dbo].[RoomAllocationNight]
(
	[RoomAllocationId] ASC,
	[RoomId] ASC,
	[SlotNumber] ASC,
	[PetId] ASC,
	[AllocatedFromDate] ASC,
	[AllocatedToDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Night_AllocDate] ON [dbo].[RoomAllocationNight]
(
	[RoomAllocationId] ASC,
	[StayDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Night_PetDate] ON [dbo].[RoomAllocationNight]
(
	[PetId] ASC,
	[StayDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Night_RoomSlotDate] ON [dbo].[RoomAllocationNight]
(
	[RoomId] ASC,
	[SlotNumber] ASC,
	[StayDate] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomCapacityEvent_Room_Time] ON [dbo].[RoomCapacityEvent]
(
	[RoomId] ASC,
	[AtUtc] ASC,
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomMaintenanceBlock_CreatedByUserId] ON [dbo].[RoomMaintenanceBlock]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomMaintenanceBlock_RoomDates] ON [dbo].[RoomMaintenanceBlock]
(
	[RoomId] ASC,
	[StartDate] ASC,
	[EndDate] ASC
)
WHERE ([Status] IN (N''SCHEDULED'', N''IN_PROGRESS''))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomNightOwnership_Customer_Date] ON [dbo].[RoomNightOwnership]
(
	[CustomerId] ASC,
	[StayDate] ASC,
	[RoomId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomPricingTier_CreatedByUserId] ON [dbo].[RoomPricingTier]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomPricingTier_RoomTypeId] ON [dbo].[RoomPricingTier]
(
	[RoomTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomType_CustomerSearch] ON [dbo].[RoomType]
(
	[IsPublished] ASC,
	[IsActive] ASC,
	[TargetSpecies] ASC,
	[MinWeightKg] ASC,
	[MaxWeightKg] ASC
)
INCLUDE([AreaSqm],[Code],[Name]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_RoomType_Code] ON [dbo].[RoomType]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_RoomType_Slug] ON [dbo].[RoomType]
(
	[Slug] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomTypeAddon_AddonServiceId] ON [dbo].[RoomTypeAddon]
(
	[AddonServiceId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomTypeAmenity_AmenityId] ON [dbo].[RoomTypeAmenity]
(
	[AmenityId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_RoomTypeMedia_MediaAssetId] ON [dbo].[RoomTypeMedia]
(
	[MediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_RoomTypeMedia_Primary] ON [dbo].[RoomTypeMedia]
(
	[RoomTypeId] ASC
)
WHERE ([IsPrimary]=(1))
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StaffProfile_CreatedByUserId] ON [dbo].[StaffProfile]
(
	[CreatedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_StaffProfile_StaffCode] ON [dbo].[StaffProfile]
(
	[StaffCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_StaffProfile_UserId] ON [dbo].[StaffProfile]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayBelongingItem_StayRecordId] ON [dbo].[StayBelongingItem]
(
	[StayRecordId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayMediaAttachment_CareLogId] ON [dbo].[StayMediaAttachment]
(
	[CareLogId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayMediaAttachment_HealthIncidentId] ON [dbo].[StayMediaAttachment]
(
	[HealthIncidentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayMediaAttachment_StayRecordId] ON [dbo].[StayMediaAttachment]
(
	[StayRecordId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_StayMediaAttachment_MediaAsset] ON [dbo].[StayMediaAttachment]
(
	[MediaAssetId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayRecord_AssignedRoomId] ON [dbo].[StayRecord]
(
	[AssignedRoomId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayRecord_CheckedInByUserId] ON [dbo].[StayRecord]
(
	[CheckedInByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayRecord_CheckedOutByUserId] ON [dbo].[StayRecord]
(
	[CheckedOutByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_StayRecord_BookingPetItem] ON [dbo].[StayRecord]
(
	[BookingPetItemId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayReview_BookingId_CustomerId] ON [dbo].[StayReview]
(
	[BookingId] ASC,
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayReview_ModeratedByUserId] ON [dbo].[StayReview]
(
	[ModeratedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_StayReview_RoomTypeId] ON [dbo].[StayReview]
(
	[RoomTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_StayReview_BookingId] ON [dbo].[StayReview]
(
	[BookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportConversationRead_UserId] ON [dbo].[SupportConversationRead]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportMessage_SenderUserId] ON [dbo].[SupportMessage]
(
	[SenderUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportMessage_SupportRequestId_Id] ON [dbo].[SupportMessage]
(
	[SupportRequestId] ASC,
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_SupportMessage_SupportRequestId_SenderUserId_ClientMessageId] ON [dbo].[SupportMessage]
(
	[SupportRequestId] ASC,
	[SenderUserId] ASC,
	[ClientMessageId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportRequest_AssignedStaffUserId] ON [dbo].[SupportRequest]
(
	[AssignedStaffUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportRequest_CustomerId] ON [dbo].[SupportRequest]
(
	[CustomerId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_SupportRequest_RelatedBookingId] ON [dbo].[SupportRequest]
(
	[RelatedBookingId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_SupportRequest_TicketCode] ON [dbo].[SupportRequest]
(
	[TicketCode] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_SurchargeRule_Code] ON [dbo].[SurchargeRule]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_UserConsentRecord_Lookup] ON [dbo].[UserConsentRecord]
(
	[UserId] ASC,
	[ConsentType] ASC,
	[ActionAtUtc] DESC,
	[ConsentSequence] DESC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_UserConsentRecord_PolicyEntryCode_PolicyVersion] ON [dbo].[UserConsentRecord]
(
	[PolicyEntryCode] ASC,
	[PolicyVersion] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_UserConsentRecord_ConsentSequence] ON [dbo].[UserConsentRecord]
(
	[ConsentSequence] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_VnPaySandboxPayment_BookingId_CreatedAtUtc] ON [dbo].[VnPaySandboxPayment]
(
	[BookingId] ASC,
	[CreatedAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_VnPaySandboxPayment_CustomerUserId_CreatedAtUtc] ON [dbo].[VnPaySandboxPayment]
(
	[CustomerUserId] ASC,
	[CreatedAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_VnPaySandboxPayment_GroomingAppointmentId_CreatedAtUtc] ON [dbo].[VnPaySandboxPayment]
(
	[GroomingAppointmentId] ASC,
	[CreatedAtUtc] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_VnPaySandboxPayment_ProviderTransactionId] ON [dbo].[VnPaySandboxPayment]
(
	[ProviderTransactionId] ASC
)
WHERE ([ProviderTransactionId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_VnPaySandboxRefund_PaymentId] ON [dbo].[VnPaySandboxRefund]
(
	[PaymentId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [IX_VnPaySandboxRefund_ProviderRefundId] ON [dbo].[VnPaySandboxRefund]
(
	[ProviderRefundId] ASC
)
WHERE ([ProviderRefundId] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_VnPaySandboxRefund_RequestedByUserId] ON [dbo].[VnPaySandboxRefund]
(
	[RequestedByUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsPubliclyVisible];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Amenity] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsFilterable];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Amenity] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetRoles] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsSystemRole];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] ADD  DEFAULT (CONVERT([bit],(0))) FOR [PhoneNumberConfirmed];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] ADD  DEFAULT (CONVERT([bit],(0))) FOR [TwoFactorEnabled];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] ADD  DEFAULT (CONVERT([bit],(1))) FOR [LockoutEnabled];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] ADD  DEFAULT ((0)) FOR [AccessFailedCount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] ADD  CONSTRAINT [DF_Booking_BookingCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [BookingCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsVisibleToCustomer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CustomerProfile] ADD  DEFAULT (N''PHONE'') FOR [PreferredContactMethod];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog] ADD  DEFAULT ((0)) FOR [AttemptCount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] ADD  DEFAULT ((1)) FOR [LatestRevisionNumber];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] ADD  CONSTRAINT [DF_HealthIncident_IncidentCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [IncidentCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[InAppNotification] ADD  DEFAULT (CONVERT([bit],(0))) FOR [IsRead];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] ADD  CONSTRAINT [DF_PaymentTransaction_PaymentCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [PaymentCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] ADD  CONSTRAINT [DF_Pet_PetCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [PetCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT ((1)) FOR [MinNightsRequired];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT ((0)) FOR [CurrentConfirmedUsageCount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT ((1)) FOR [MaxUsagePerCustomer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT ((0)) FOR [Audience];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT (CONVERT([bit],(0))) FOR [IsPubliclyListed];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] ADD  DEFAULT (CONVERT([bit],(0))) FOR [AutoApply];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] ADD  CONSTRAINT [DF_RefundTransaction_RefundCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [RefundCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room] ADD  DEFAULT ((1)) FOR [SlotCapacity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] ADD  DEFAULT ((1)) FOR [SlotNumber];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] ADD  DEFAULT ((1)) FOR [MaxSlotsPerRoom];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAddon] ADD  DEFAULT (CONVERT([bit],(0))) FOR [IsIncludedComplimentary];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia] ADD  DEFAULT ((0)) FOR [SortOrder];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia] ADD  DEFAULT (CONVERT([bit],(0))) FOR [IsPrimary];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile] ADD  CONSTRAINT [DF_StaffProfile_StaffCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [StaffCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem] ADD  DEFAULT ((1)) FOR [Quantity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsSharedWithOwner];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] ADD  DEFAULT ((0)) FOR [LatestRevisionNumber];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] ADD  CONSTRAINT [DF_SupportRequest_TicketCode_Auto]  DEFAULT (N''~''+left(replace(CONVERT([nvarchar](36),newid()),N''-'',N''''),(31))) FOR [TicketCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsPubliclyListed];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] ADD  DEFAULT (CONVERT([bit],(1))) FOR [IsActive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] ADD  DEFAULT (CONVERT([bit],(0))) FOR [IsSimulated];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetRoleClaims]  WITH CHECK ADD  CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY([RoleId])
REFERENCES [dbo].[AspNetRoles] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetRoleClaims] CHECK CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserClaims]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserClaims] CHECK CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserLogins]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserLogins] CHECK CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserRoles]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY([RoleId])
REFERENCES [dbo].[AspNetRoles] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserRoles] CHECK CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserRoles]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserRoles] CHECK CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserTokens]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUserTokens] CHECK CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog]  WITH CHECK ADD  CONSTRAINT [FK_AuditLog_ActorUser] FOREIGN KEY([ActorUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog] CHECK CONSTRAINT [FK_AuditLog_ActorUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [FK_Booking_AppliedPromotionCode] FOREIGN KEY([AppliedPromotionCodeId])
REFERENCES [dbo].[PromotionCode] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [FK_Booking_AppliedPromotionCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [FK_Booking_Customer] FOREIGN KEY([CustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [FK_Booking_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [FK_Booking_ResponsibleStaffUser] FOREIGN KEY([ResponsibleStaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [FK_Booking_ResponsibleStaffUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [FK_Booking_ReviewedByUser] FOREIGN KEY([ReviewedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [FK_Booking_ReviewedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingAddonItem_AddonService] FOREIGN KEY([AddonServiceId])
REFERENCES [dbo].[AddonService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [FK_BookingAddonItem_AddonService];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingAddonItem_BookingPetItem] FOREIGN KEY([BookingPetItemId])
REFERENCES [dbo].[BookingPetItem] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [FK_BookingAddonItem_BookingPetItem];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [FK_BookingChangeRequest_Booking] FOREIGN KEY([BookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [FK_BookingChangeRequest_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [FK_BookingChangeRequest_RequestedByUser] FOREIGN KEY([RequestedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [FK_BookingChangeRequest_RequestedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [FK_BookingChangeRequest_ReviewedByUser] FOREIGN KEY([ReviewedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [FK_BookingChangeRequest_ReviewedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [FK_BookingChargeLine_Booking] FOREIGN KEY([BookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [FK_BookingChargeLine_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [FK_BookingChargeLine_BookingPetItem] FOREIGN KEY([BookingPetItemId])
REFERENCES [dbo].[BookingPetItem] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [FK_BookingChargeLine_BookingPetItem];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [FK_BookingChargeLine_CreatedByUser] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [FK_BookingChargeLine_CreatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [FK_BookingChargeLine_PhysicalRoom] FOREIGN KEY([PhysicalRoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [FK_BookingChargeLine_PhysicalRoom];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [FK_BookingChargeLine_Supersedes_SameBooking] FOREIGN KEY([SupersedesChargeLineId], [BookingId])
REFERENCES [dbo].[BookingChargeLine] ([Id], [BookingId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [FK_BookingChargeLine_Supersedes_SameBooking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingPetItem_AppliedPricingTier] FOREIGN KEY([AppliedPricingTierId])
REFERENCES [dbo].[RoomPricingTier] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [FK_BookingPetItem_AppliedPricingTier];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingPetItem_Booking_Customer] FOREIGN KEY([BookingId], [CustomerId])
REFERENCES [dbo].[Booking] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [FK_BookingPetItem_Booking_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingPetItem_Pet_Customer] FOREIGN KEY([PetId], [CustomerId])
REFERENCES [dbo].[Pet] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [FK_BookingPetItem_Pet_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingPetItem_RequestedRoomType] FOREIGN KEY([RequestedRoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [FK_BookingPetItem_RequestedRoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [FK_BookingPetItem_TargetSharedRoom] FOREIGN KEY([TargetSharedRoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [FK_BookingPetItem_TargetSharedRoom];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingStatusHistory]  WITH CHECK ADD  CONSTRAINT [FK_BookingStatusHistory_Booking] FOREIGN KEY([BookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingStatusHistory] CHECK CONSTRAINT [FK_BookingStatusHistory_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingStatusHistory]  WITH CHECK ADD  CONSTRAINT [FK_BookingStatusHistory_ChangedByUser] FOREIGN KEY([ChangedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingStatusHistory] CHECK CONSTRAINT [FK_BookingStatusHistory_ChangedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram]  WITH CHECK ADD  CONSTRAINT [FK_BusinessPriceProgram_AspNetUsers_CreatedBy] FOREIGN KEY([CreatedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram] CHECK CONSTRAINT [FK_BusinessPriceProgram_AspNetUsers_CreatedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceTarget]  WITH CHECK ADD  CONSTRAINT [FK_BusinessPriceTarget_BusinessPriceProgram_ProgramId] FOREIGN KEY([ProgramId])
REFERENCES [dbo].[BusinessPriceProgram] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceTarget] CHECK CONSTRAINT [FK_BusinessPriceTarget_BusinessPriceProgram_ProgramId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [FK_CareLog_MedicationInstruction] FOREIGN KEY([MedicationInstructionId])
REFERENCES [dbo].[PetMedicationInstruction] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [FK_CareLog_MedicationInstruction];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [FK_CareLog_PerformedByUser] FOREIGN KEY([PerformedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [FK_CareLog_PerformedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [FK_CareLog_StayRecord] FOREIGN KEY([StayRecordId])
REFERENCES [dbo].[StayRecord] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [FK_CareLog_StayRecord];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CatalogRateRevision]  WITH CHECK ADD  CONSTRAINT [FK_CatalogRateRevision_AspNetUsers_PublishedBy] FOREIGN KEY([PublishedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CatalogRateRevision] CHECK CONSTRAINT [FK_CatalogRateRevision_AspNetUsers_PublishedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ClosedCostMonth]  WITH CHECK ADD  CONSTRAINT [FK_ClosedCostMonth_AspNetUsers_ConfirmedBy] FOREIGN KEY([ConfirmedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ClosedCostMonth] CHECK CONSTRAINT [FK_ClosedCostMonth_AspNetUsers_ConfirmedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CustomerProfile]  WITH CHECK ADD  CONSTRAINT [FK_CustomerProfile_AspNetUsers] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CustomerProfile] CHECK CONSTRAINT [FK_CustomerProfile_AspNetUsers];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog]  WITH CHECK ADD  CONSTRAINT [FK_EmailDispatchLog_RecipientUser] FOREIGN KEY([RecipientUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog] CHECK CONSTRAINT [FK_EmailDispatchLog_RecipientUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact]  WITH CHECK ADD  CONSTRAINT [FK_EmergencyContact_Customer] FOREIGN KEY([CustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact] CHECK CONSTRAINT [FK_EmergencyContact_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingAppointment_AspNetUsers_PerformedByUserId] FOREIGN KEY([PerformedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [FK_GroomingAppointment_AspNetUsers_PerformedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingAppointment_AspNetUsers_StaffUserId] FOREIGN KEY([StaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [FK_GroomingAppointment_AspNetUsers_StaffUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingAppointment_BookingAddonItem_BookingAddonItemId_BookingPetItemId] FOREIGN KEY([BookingAddonItemId], [BookingPetItemId])
REFERENCES [dbo].[BookingAddonItem] ([Id], [BookingPetItemId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [FK_GroomingAppointment_BookingAddonItem_BookingAddonItemId_BookingPetItemId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingAppointment_BookingPetItem_BookingPetItemId_PetId] FOREIGN KEY([BookingPetItemId], [PetId])
REFERENCES [dbo].[BookingPetItem] ([Id], [PetId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [FK_GroomingAppointment_BookingPetItem_BookingPetItemId_PetId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingAppointment_Pet_PetId_CustomerId] FOREIGN KEY([PetId], [CustomerId])
REFERENCES [dbo].[Pet] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [FK_GroomingAppointment_Pet_PetId_CustomerId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingCapability]  WITH CHECK ADD  CONSTRAINT [FK_GroomingCapability_AspNetUsers_StaffUserId] FOREIGN KEY([StaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingCapability] CHECK CONSTRAINT [FK_GroomingCapability_AspNetUsers_StaffUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingCapability]  WITH CHECK ADD  CONSTRAINT [FK_GroomingCapability_GroomingService_ServiceId] FOREIGN KEY([ServiceId])
REFERENCES [dbo].[GroomingService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingCapability] CHECK CONSTRAINT [FK_GroomingCapability_GroomingService_ServiceId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingChargeAdjustment_AspNetUsers_RecordedByUserId] FOREIGN KEY([RecordedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment] CHECK CONSTRAINT [FK_GroomingChargeAdjustment_AspNetUsers_RecordedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingChargeAdjustment_GroomingAppointment_AppointmentId] FOREIGN KEY([AppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment] CHECK CONSTRAINT [FK_GroomingChargeAdjustment_GroomingAppointment_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingEvent]  WITH CHECK ADD  CONSTRAINT [FK_GroomingEvent_AspNetUsers_ActorUserId] FOREIGN KEY([ActorUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingEvent] CHECK CONSTRAINT [FK_GroomingEvent_AspNetUsers_ActorUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingEvent]  WITH CHECK ADD  CONSTRAINT [FK_GroomingEvent_GroomingAppointment_AppointmentId] FOREIGN KEY([AppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingEvent] CHECK CONSTRAINT [FK_GroomingEvent_GroomingAppointment_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine]  WITH CHECK ADD  CONSTRAINT [FK_GroomingLine_AspNetUsers_AcceptedByUserId] FOREIGN KEY([AcceptedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine] CHECK CONSTRAINT [FK_GroomingLine_AspNetUsers_AcceptedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine]  WITH CHECK ADD  CONSTRAINT [FK_GroomingLine_GroomingAppointment_AppointmentId] FOREIGN KEY([AppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine] CHECK CONSTRAINT [FK_GroomingLine_GroomingAppointment_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine]  WITH CHECK ADD  CONSTRAINT [FK_GroomingLine_GroomingLine_ReplacesLineId_AppointmentId] FOREIGN KEY([ReplacesLineId], [AppointmentId])
REFERENCES [dbo].[GroomingLine] ([Id], [AppointmentId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine] CHECK CONSTRAINT [FK_GroomingLine_GroomingLine_ReplacesLineId_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine]  WITH CHECK ADD  CONSTRAINT [FK_GroomingLine_GroomingRate_RateId_ServiceId] FOREIGN KEY([RateId], [ServiceId])
REFERENCES [dbo].[GroomingRate] ([Id], [ServiceId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine] CHECK CONSTRAINT [FK_GroomingLine_GroomingRate_RateId_ServiceId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPackageItem_GroomingService_PackageId] FOREIGN KEY([PackageId])
REFERENCES [dbo].[GroomingService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem] CHECK CONSTRAINT [FK_GroomingPackageItem_GroomingService_PackageId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPackageItem_GroomingService_ServiceId] FOREIGN KEY([ServiceId])
REFERENCES [dbo].[GroomingService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem] CHECK CONSTRAINT [FK_GroomingPackageItem_GroomingService_ServiceId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPayment_AspNetUsers_ConfirmedByUserId] FOREIGN KEY([ConfirmedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment] CHECK CONSTRAINT [FK_GroomingPayment_AspNetUsers_ConfirmedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPayment_AspNetUsers_RecordedByUserId] FOREIGN KEY([RecordedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment] CHECK CONSTRAINT [FK_GroomingPayment_AspNetUsers_RecordedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPayment_GroomingAppointment_AppointmentId] FOREIGN KEY([AppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment] CHECK CONSTRAINT [FK_GroomingPayment_GroomingAppointment_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPayment_GroomingPayment_RefundedPaymentId_AppointmentId] FOREIGN KEY([RefundedPaymentId], [AppointmentId])
REFERENCES [dbo].[GroomingPayment] ([Id], [AppointmentId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment] CHECK CONSTRAINT [FK_GroomingPayment_GroomingPayment_RefundedPaymentId_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPhoto_AspNetUsers_UploadedByUserId] FOREIGN KEY([UploadedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto] CHECK CONSTRAINT [FK_GroomingPhoto_AspNetUsers_UploadedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto]  WITH CHECK ADD  CONSTRAINT [FK_GroomingPhoto_GroomingAppointment_AppointmentId] FOREIGN KEY([AppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto] CHECK CONSTRAINT [FK_GroomingPhoto_GroomingAppointment_AppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingRate]  WITH CHECK ADD  CONSTRAINT [FK_GroomingRate_GroomingService_ServiceId] FOREIGN KEY([ServiceId])
REFERENCES [dbo].[GroomingService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingRate] CHECK CONSTRAINT [FK_GroomingRate_GroomingService_ServiceId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [FK_GroomingReview_Appointment_Customer] FOREIGN KEY([AppointmentId], [CustomerId])
REFERENCES [dbo].[GroomingAppointment] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [FK_GroomingReview_Appointment_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [FK_GroomingReview_ModeratedByUser] FOREIGN KEY([ModeratedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [FK_GroomingReview_ModeratedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingService]  WITH CHECK ADD  CONSTRAINT [FK_GroomingService_AddonService_HotelAddonServiceId] FOREIGN KEY([HotelAddonServiceId])
REFERENCES [dbo].[AddonService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingService] CHECK CONSTRAINT [FK_GroomingService_AddonService_HotelAddonServiceId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingService]  WITH CHECK ADD  CONSTRAINT [FK_GroomingService_GroomingCategory_CategoryId] FOREIGN KEY([CategoryId])
REFERENCES [dbo].[GroomingCategory] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingService] CHECK CONSTRAINT [FK_GroomingService_GroomingCategory_CategoryId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingShift]  WITH CHECK ADD  CONSTRAINT [FK_GroomingShift_AspNetUsers_StaffUserId] FOREIGN KEY([StaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingShift] CHECK CONSTRAINT [FK_GroomingShift_AspNetUsers_StaffUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [FK_HealthIncident_ReportedByUser] FOREIGN KEY([ReportedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [FK_HealthIncident_ReportedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [FK_HealthIncident_StayRecord] FOREIGN KEY([StayRecordId])
REFERENCES [dbo].[StayRecord] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [FK_HealthIncident_StayRecord];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog]  WITH CHECK ADD  CONSTRAINT [FK_HealthIncidentActionLog_Incident] FOREIGN KEY([HealthIncidentId])
REFERENCES [dbo].[HealthIncident] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog] CHECK CONSTRAINT [FK_HealthIncidentActionLog_Incident];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog]  WITH CHECK ADD  CONSTRAINT [FK_HealthIncidentActionLog_PerformedByUser] FOREIGN KEY([PerformedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog] CHECK CONSTRAINT [FK_HealthIncidentActionLog_PerformedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting]  WITH CHECK ADD  CONSTRAINT [FK_HotelProfileSetting_UpdatedByUser] FOREIGN KEY([UpdatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting] CHECK CONSTRAINT [FK_HotelProfileSetting_UpdatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[InAppNotification]  WITH CHECK ADD  CONSTRAINT [FK_InAppNotification_RecipientUser] FOREIGN KEY([RecipientUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[InAppNotification] CHECK CONSTRAINT [FK_InAppNotification_RecipientUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [FK_MediaAsset_OwnerCustomer] FOREIGN KEY([OwnerCustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [FK_MediaAsset_OwnerCustomer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [FK_MediaAsset_UploadedByUser] FOREIGN KEY([UploadedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [FK_MediaAsset_UploadedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCost_AspNetUsers_RecordedBy] FOREIGN KEY([RecordedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [FK_OperatingCost_AspNetUsers_RecordedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCost_OperatingCost_AdjustsId] FOREIGN KEY([AdjustsId])
REFERENCES [dbo].[OperatingCost] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [FK_OperatingCost_OperatingCost_AdjustsId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCost_PromotionCode_PromotionCodeId] FOREIGN KEY([PromotionCodeId])
REFERENCES [dbo].[PromotionCode] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [FK_OperatingCost_PromotionCode_PromotionCodeId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCost_RecurringCostPlan_PlanId] FOREIGN KEY([PlanId])
REFERENCES [dbo].[RecurringCostPlan] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [FK_OperatingCost_RecurringCostPlan_PlanId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCostPayment_AspNetUsers_RecordedBy] FOREIGN KEY([RecordedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment] CHECK CONSTRAINT [FK_OperatingCostPayment_AspNetUsers_RecordedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment]  WITH CHECK ADD  CONSTRAINT [FK_OperatingCostPayment_OperatingCost_CostId] FOREIGN KEY([CostId])
REFERENCES [dbo].[OperatingCost] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment] CHECK CONSTRAINT [FK_OperatingCostPayment_OperatingCost_CostId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [FK_PaymentTransaction_Booking] FOREIGN KEY([BookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [FK_PaymentTransaction_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [FK_PaymentTransaction_ConfirmedByStaffUser] FOREIGN KEY([ConfirmedByStaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [FK_PaymentTransaction_ConfirmedByStaffUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [FK_PaymentTransaction_InitiatedByUser] FOREIGN KEY([InitiatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [FK_PaymentTransaction_InitiatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentWebhookInbox]  WITH CHECK ADD  CONSTRAINT [FK_PaymentWebhookInbox_PaymentTransaction] FOREIGN KEY([PaymentTransactionId])
REFERENCES [dbo].[PaymentTransaction] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentWebhookInbox] CHECK CONSTRAINT [FK_PaymentWebhookInbox_PaymentTransaction];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [FK_Pet_AvatarMediaAsset] FOREIGN KEY([AvatarMediaAssetId])
REFERENCES [dbo].[MediaAsset] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [FK_Pet_AvatarMediaAsset];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [FK_Pet_Customer] FOREIGN KEY([CustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [FK_Pet_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [FK_Pet_PreferredEmergencyContact] FOREIGN KEY([PreferredEmergencyContactId])
REFERENCES [dbo].[EmergencyContact] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [FK_Pet_PreferredEmergencyContact];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile]  WITH CHECK ADD  CONSTRAINT [FK_PetHealthProfile_Pet] FOREIGN KEY([PetId])
REFERENCES [dbo].[Pet] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile] CHECK CONSTRAINT [FK_PetHealthProfile_Pet];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile]  WITH CHECK ADD  CONSTRAINT [FK_PetHealthProfile_UpdatedByUser] FOREIGN KEY([UpdatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile] CHECK CONSTRAINT [FK_PetHealthProfile_UpdatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction]  WITH CHECK ADD  CONSTRAINT [FK_PetMedicationInstruction_Pet] FOREIGN KEY([PetId])
REFERENCES [dbo].[Pet] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction] CHECK CONSTRAINT [FK_PetMedicationInstruction_Pet];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetPhoto]  WITH CHECK ADD  CONSTRAINT [FK_PetPhoto_MediaAsset_MediaAssetId] FOREIGN KEY([MediaAssetId])
REFERENCES [dbo].[MediaAsset] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetPhoto] CHECK CONSTRAINT [FK_PetPhoto_MediaAsset_MediaAssetId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetPhoto]  WITH CHECK ADD  CONSTRAINT [FK_PetPhoto_Pet_PetId] FOREIGN KEY([PetId])
REFERENCES [dbo].[Pet] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetPhoto] CHECK CONSTRAINT [FK_PetPhoto_Pet_PetId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [FK_PetVaccination_CertificateMedia] FOREIGN KEY([CertificateMediaAssetId])
REFERENCES [dbo].[MediaAsset] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [FK_PetVaccination_CertificateMedia];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [FK_PetVaccination_Pet] FOREIGN KEY([PetId])
REFERENCES [dbo].[Pet] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [FK_PetVaccination_Pet];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [FK_PetVaccination_VerifiedByStaff] FOREIGN KEY([VerifiedByStaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [FK_PetVaccination_VerifiedByStaff];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry]  WITH CHECK ADD  CONSTRAINT [FK_PolicyFaqEntry_ApprovedByUser] FOREIGN KEY([ApprovedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry] CHECK CONSTRAINT [FK_PolicyFaqEntry_ApprovedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [FK_PromotionCode_CreatedByUser] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [FK_PromotionCode_CreatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [FK_PromotionCode_RoomType_RoomTypeId] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [FK_PromotionCode_RoomType_RoomTypeId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption]  WITH CHECK ADD  CONSTRAINT [FK_PromotionRedemption_BookingCustomer] FOREIGN KEY([BookingId], [CustomerId])
REFERENCES [dbo].[Booking] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption] CHECK CONSTRAINT [FK_PromotionRedemption_BookingCustomer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption]  WITH CHECK ADD  CONSTRAINT [FK_PromotionRedemption_Code] FOREIGN KEY([PromotionCodeId])
REFERENCES [dbo].[PromotionCode] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption] CHECK CONSTRAINT [FK_PromotionRedemption_Code];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem]  WITH CHECK ADD  CONSTRAINT [FK_ReconciliationItem_Payment] FOREIGN KEY([PaymentTransactionId])
REFERENCES [dbo].[PaymentTransaction] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem] CHECK CONSTRAINT [FK_ReconciliationItem_Payment];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem]  WITH CHECK ADD  CONSTRAINT [FK_ReconciliationItem_Record] FOREIGN KEY([ReconciliationRecordId])
REFERENCES [dbo].[ReconciliationRecord] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem] CHECK CONSTRAINT [FK_ReconciliationItem_Record];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem]  WITH CHECK ADD  CONSTRAINT [FK_ReconciliationItem_Refund] FOREIGN KEY([RefundTransactionId])
REFERENCES [dbo].[RefundTransaction] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem] CHECK CONSTRAINT [FK_ReconciliationItem_Refund];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord]  WITH CHECK ADD  CONSTRAINT [FK_ReconciliationRecord_ExecutedByUser] FOREIGN KEY([ExecutedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord] CHECK CONSTRAINT [FK_ReconciliationRecord_ExecutedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan]  WITH CHECK ADD  CONSTRAINT [FK_RecurringCostPlan_AspNetUsers_CreatedBy] FOREIGN KEY([CreatedBy])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan] CHECK CONSTRAINT [FK_RecurringCostPlan_AspNetUsers_CreatedBy];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [FK_RefundTransaction_ApprovedByUser] FOREIGN KEY([ApprovedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [FK_RefundTransaction_ApprovedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [FK_RefundTransaction_BookingChangeRequest] FOREIGN KEY([BookingChangeRequestId])
REFERENCES [dbo].[BookingChangeRequest] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [FK_RefundTransaction_BookingChangeRequest];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [FK_RefundTransaction_Payment_Booking] FOREIGN KEY([OriginalPaymentTransactionId], [BookingId])
REFERENCES [dbo].[PaymentTransaction] ([Id], [BookingId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [FK_RefundTransaction_Payment_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [FK_RefundTransaction_RequestedByUser] FOREIGN KEY([RequestedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [FK_RefundTransaction_RequestedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation]  WITH CHECK ADD  CONSTRAINT [FK_ReviewInvitation_Booking_BookingId_CustomerId] FOREIGN KEY([BookingId], [CustomerId])
REFERENCES [dbo].[Booking] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation] CHECK CONSTRAINT [FK_ReviewInvitation_Booking_BookingId_CustomerId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation]  WITH CHECK ADD  CONSTRAINT [FK_ReviewInvitation_GroomingAppointment_AppointmentId_CustomerId] FOREIGN KEY([AppointmentId], [CustomerId])
REFERENCES [dbo].[GroomingAppointment] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation] CHECK CONSTRAINT [FK_ReviewInvitation_GroomingAppointment_AppointmentId_CustomerId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation]  WITH CHECK ADD  CONSTRAINT [FK_ReviewInvitation_RoomType_RoomTypeId] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation] CHECK CONSTRAINT [FK_ReviewInvitation_RoomType_RoomTypeId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewMedia]  WITH CHECK ADD  CONSTRAINT [FK_ReviewMedia_ReviewRevision_OriginalRevisionId] FOREIGN KEY([OriginalRevisionId])
REFERENCES [dbo].[ReviewRevision] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewMedia] CHECK CONSTRAINT [FK_ReviewMedia_ReviewRevision_OriginalRevisionId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [FK_ReviewReport_AspNetUsers_ReporterUserId] FOREIGN KEY([ReporterUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [FK_ReviewReport_AspNetUsers_ReporterUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [FK_ReviewReport_AspNetUsers_ResolvedByUserId] FOREIGN KEY([ResolvedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [FK_ReviewReport_AspNetUsers_ResolvedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [FK_ReviewReport_ReviewRevision_ReviewRevisionId] FOREIGN KEY([ReviewRevisionId])
REFERENCES [dbo].[ReviewRevision] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [FK_ReviewReport_ReviewRevision_ReviewRevisionId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevision_AspNetUsers_CreatedByUserId] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [FK_ReviewRevision_AspNetUsers_CreatedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevision_AspNetUsers_ModeratedByUserId] FOREIGN KEY([ModeratedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [FK_ReviewRevision_AspNetUsers_ModeratedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevision_GroomingReview_GroomingReviewId] FOREIGN KEY([GroomingReviewId])
REFERENCES [dbo].[GroomingReview] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [FK_ReviewRevision_GroomingReview_GroomingReviewId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevision_StayReview_StayReviewId] FOREIGN KEY([StayReviewId])
REFERENCES [dbo].[StayReview] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [FK_ReviewRevision_StayReview_StayReviewId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevisionMedia_ReviewMedia_MediaId] FOREIGN KEY([MediaId])
REFERENCES [dbo].[ReviewMedia] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia] CHECK CONSTRAINT [FK_ReviewRevisionMedia_ReviewMedia_MediaId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia]  WITH CHECK ADD  CONSTRAINT [FK_ReviewRevisionMedia_ReviewRevision_RevisionId] FOREIGN KEY([RevisionId])
REFERENCES [dbo].[ReviewRevision] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia] CHECK CONSTRAINT [FK_ReviewRevisionMedia_ReviewRevision_RevisionId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink]  WITH CHECK ADD  CONSTRAINT [FK_ReviewSupportLink_GroomingReview_GroomingReviewId] FOREIGN KEY([GroomingReviewId])
REFERENCES [dbo].[GroomingReview] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink] CHECK CONSTRAINT [FK_ReviewSupportLink_GroomingReview_GroomingReviewId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink]  WITH CHECK ADD  CONSTRAINT [FK_ReviewSupportLink_StayReview_StayReviewId] FOREIGN KEY([StayReviewId])
REFERENCES [dbo].[StayReview] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink] CHECK CONSTRAINT [FK_ReviewSupportLink_StayReview_StayReviewId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink]  WITH CHECK ADD  CONSTRAINT [FK_ReviewSupportLink_SupportRequest_SupportRequestId] FOREIGN KEY([SupportRequestId])
REFERENCES [dbo].[SupportRequest] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink] CHECK CONSTRAINT [FK_ReviewSupportLink_SupportRequest_SupportRequestId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room]  WITH CHECK ADD  CONSTRAINT [FK_Room_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room] CHECK CONSTRAINT [FK_Room_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [FK_RoomAllocation_AllocatedByUser] FOREIGN KEY([AllocatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [FK_RoomAllocation_AllocatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [FK_RoomAllocation_BookingPetItem_Pet] FOREIGN KEY([BookingPetItemId], [PetId])
REFERENCES [dbo].[BookingPetItem] ([Id], [PetId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [FK_RoomAllocation_BookingPetItem_Pet];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [FK_RoomAllocation_Room] FOREIGN KEY([RoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [FK_RoomAllocation_Room];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight]  WITH CHECK ADD  CONSTRAINT [FK_Night_Allocation] FOREIGN KEY([RoomAllocationId], [RoomId], [SlotNumber], [PetId], [AllocatedFromDate], [AllocatedToDate])
REFERENCES [dbo].[RoomAllocation] ([Id], [RoomId], [SlotNumber], [PetId], [AllocatedFromDate], [AllocatedToDate]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight] CHECK CONSTRAINT [FK_Night_Allocation];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight]  WITH CHECK ADD  CONSTRAINT [FK_Night_Pet_Customer] FOREIGN KEY([PetId], [CustomerId])
REFERENCES [dbo].[Pet] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight] CHECK CONSTRAINT [FK_Night_Pet_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight]  WITH CHECK ADD  CONSTRAINT [FK_Night_RoomNightOwner] FOREIGN KEY([RoomId], [StayDate], [CustomerId])
REFERENCES [dbo].[RoomNightOwnership] ([RoomId], [StayDate], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight] CHECK CONSTRAINT [FK_Night_RoomNightOwner];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [FK_RoomMaintenanceBlock_CreatedByUser] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [FK_RoomMaintenanceBlock_CreatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [FK_RoomMaintenanceBlock_Room] FOREIGN KEY([RoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [FK_RoomMaintenanceBlock_Room];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomNightOwnership]  WITH CHECK ADD  CONSTRAINT [FK_RoomNightOwnership_Customer] FOREIGN KEY([CustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomNightOwnership] CHECK CONSTRAINT [FK_RoomNightOwnership_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomNightOwnership]  WITH CHECK ADD  CONSTRAINT [FK_RoomNightOwnership_Room] FOREIGN KEY([RoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomNightOwnership] CHECK CONSTRAINT [FK_RoomNightOwnership_Room];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [FK_RoomPricingTier_CreatedByUser] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [FK_RoomPricingTier_CreatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [FK_RoomPricingTier_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [FK_RoomPricingTier_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAddon]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeAddon_AddonService] FOREIGN KEY([AddonServiceId])
REFERENCES [dbo].[AddonService] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAddon] CHECK CONSTRAINT [FK_RoomTypeAddon_AddonService];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAddon]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeAddon_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAddon] CHECK CONSTRAINT [FK_RoomTypeAddon_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAmenity]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeAmenity_Amenity] FOREIGN KEY([AmenityId])
REFERENCES [dbo].[Amenity] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAmenity] CHECK CONSTRAINT [FK_RoomTypeAmenity_Amenity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAmenity]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeAmenity_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id])
ON DELETE CASCADE;';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeAmenity] CHECK CONSTRAINT [FK_RoomTypeAmenity_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeMedia_MediaAsset] FOREIGN KEY([MediaAssetId])
REFERENCES [dbo].[MediaAsset] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia] CHECK CONSTRAINT [FK_RoomTypeMedia_MediaAsset];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia]  WITH CHECK ADD  CONSTRAINT [FK_RoomTypeMedia_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomTypeMedia] CHECK CONSTRAINT [FK_RoomTypeMedia_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile]  WITH CHECK ADD  CONSTRAINT [FK_StaffProfile_CreatedByUser] FOREIGN KEY([CreatedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile] CHECK CONSTRAINT [FK_StaffProfile_CreatedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile]  WITH CHECK ADD  CONSTRAINT [FK_StaffProfile_User] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile] CHECK CONSTRAINT [FK_StaffProfile_User];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem]  WITH CHECK ADD  CONSTRAINT [FK_StayBelongingItem_StayRecord] FOREIGN KEY([StayRecordId])
REFERENCES [dbo].[StayRecord] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem] CHECK CONSTRAINT [FK_StayBelongingItem_StayRecord];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment]  WITH CHECK ADD  CONSTRAINT [FK_StayMediaAttachment_CareLog] FOREIGN KEY([CareLogId])
REFERENCES [dbo].[CareLog] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] CHECK CONSTRAINT [FK_StayMediaAttachment_CareLog];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment]  WITH CHECK ADD  CONSTRAINT [FK_StayMediaAttachment_HealthIncident] FOREIGN KEY([HealthIncidentId])
REFERENCES [dbo].[HealthIncident] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] CHECK CONSTRAINT [FK_StayMediaAttachment_HealthIncident];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment]  WITH CHECK ADD  CONSTRAINT [FK_StayMediaAttachment_MediaAsset] FOREIGN KEY([MediaAssetId])
REFERENCES [dbo].[MediaAsset] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] CHECK CONSTRAINT [FK_StayMediaAttachment_MediaAsset];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment]  WITH CHECK ADD  CONSTRAINT [FK_StayMediaAttachment_StayRecord] FOREIGN KEY([StayRecordId])
REFERENCES [dbo].[StayRecord] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] CHECK CONSTRAINT [FK_StayMediaAttachment_StayRecord];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [FK_StayRecord_AssignedRoom] FOREIGN KEY([AssignedRoomId])
REFERENCES [dbo].[Room] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [FK_StayRecord_AssignedRoom];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [FK_StayRecord_BookingPetItem] FOREIGN KEY([BookingPetItemId])
REFERENCES [dbo].[BookingPetItem] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [FK_StayRecord_BookingPetItem];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [FK_StayRecord_CheckedInByUser] FOREIGN KEY([CheckedInByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [FK_StayRecord_CheckedInByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [FK_StayRecord_CheckedOutByUser] FOREIGN KEY([CheckedOutByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [FK_StayRecord_CheckedOutByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [FK_StayReview_Booking_Customer] FOREIGN KEY([BookingId], [CustomerId])
REFERENCES [dbo].[Booking] ([Id], [CustomerId]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [FK_StayReview_Booking_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [FK_StayReview_ModeratedByUser] FOREIGN KEY([ModeratedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [FK_StayReview_ModeratedByUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [FK_StayReview_RoomType] FOREIGN KEY([RoomTypeId])
REFERENCES [dbo].[RoomType] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [FK_StayReview_RoomType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead]  WITH CHECK ADD  CONSTRAINT [FK_SupportConversationRead_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead] CHECK CONSTRAINT [FK_SupportConversationRead_AspNetUsers_UserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead]  WITH CHECK ADD  CONSTRAINT [FK_SupportConversationRead_SupportRequest_SupportRequestId] FOREIGN KEY([SupportRequestId])
REFERENCES [dbo].[SupportRequest] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead] CHECK CONSTRAINT [FK_SupportConversationRead_SupportRequest_SupportRequestId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage]  WITH CHECK ADD  CONSTRAINT [FK_SupportMessage_AspNetUsers_SenderUserId] FOREIGN KEY([SenderUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage] CHECK CONSTRAINT [FK_SupportMessage_AspNetUsers_SenderUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage]  WITH CHECK ADD  CONSTRAINT [FK_SupportMessage_SupportRequest_SupportRequestId] FOREIGN KEY([SupportRequestId])
REFERENCES [dbo].[SupportRequest] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage] CHECK CONSTRAINT [FK_SupportMessage_SupportRequest_SupportRequestId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [FK_SupportRequest_AssignedStaffUser] FOREIGN KEY([AssignedStaffUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [FK_SupportRequest_AssignedStaffUser];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [FK_SupportRequest_Booking] FOREIGN KEY([RelatedBookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [FK_SupportRequest_Booking];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [FK_SupportRequest_Customer] FOREIGN KEY([CustomerId])
REFERENCES [dbo].[CustomerProfile] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [FK_SupportRequest_Customer];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [FK_UserConsent_PolicyVersion] FOREIGN KEY([PolicyEntryCode], [PolicyVersion])
REFERENCES [dbo].[PolicyFaqEntry] ([EntryCode], [VersionTag]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [FK_UserConsent_PolicyVersion];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [FK_UserConsent_User] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [FK_UserConsent_User];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [FK_VnPaySandboxPayment_AspNetUsers_CustomerUserId] FOREIGN KEY([CustomerUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [FK_VnPaySandboxPayment_AspNetUsers_CustomerUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [FK_VnPaySandboxPayment_Booking_BookingId] FOREIGN KEY([BookingId])
REFERENCES [dbo].[Booking] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [FK_VnPaySandboxPayment_Booking_BookingId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [FK_VnPaySandboxPayment_GroomingAppointment_GroomingAppointmentId] FOREIGN KEY([GroomingAppointmentId])
REFERENCES [dbo].[GroomingAppointment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [FK_VnPaySandboxPayment_GroomingAppointment_GroomingAppointmentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund]  WITH CHECK ADD  CONSTRAINT [FK_VnPaySandboxRefund_AspNetUsers_RequestedByUserId] FOREIGN KEY([RequestedByUserId])
REFERENCES [dbo].[AspNetUsers] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund] CHECK CONSTRAINT [FK_VnPaySandboxRefund_AspNetUsers_RequestedByUserId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund]  WITH CHECK ADD  CONSTRAINT [FK_VnPaySandboxRefund_VnPaySandboxPayment_PaymentId] FOREIGN KEY([PaymentId])
REFERENCES [dbo].[VnPaySandboxPayment] ([Id]);';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund] CHECK CONSTRAINT [FK_VnPaySandboxRefund_VnPaySandboxPayment_PaymentId];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService]  WITH CHECK ADD  CONSTRAINT [CK_AddonService_PricingUnit] CHECK  (([PricingUnit]=N''PER_OCCURRENCE'' OR [PricingUnit]=N''PER_NIGHT'' OR [PricingUnit]=N''PER_BOOKING_PET''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] CHECK CONSTRAINT [CK_AddonService_PricingUnit];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService]  WITH CHECK ADD  CONSTRAINT [CK_AddonService_TargetSpecies] CHECK  (([TargetSpecies]=N''BOTH'' OR [TargetSpecies]=N''CAT'' OR [TargetSpecies]=N''DOG''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] CHECK CONSTRAINT [CK_AddonService_TargetSpecies];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService]  WITH CHECK ADD  CONSTRAINT [CK_AddonService_UnitPrice] CHECK  (([UnitPrice]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] CHECK CONSTRAINT [CK_AddonService_UnitPrice];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService]  WITH CHECK ADD  CONSTRAINT [CK_AddonService_WeightBounds] CHECK  ((([MinWeightKg] IS NULL OR [MinWeightKg]>=(0)) AND ([MaxWeightKg] IS NULL OR [MaxWeightKg]>(0)) AND ([MinWeightKg] IS NULL OR [MaxWeightKg] IS NULL OR [MaxWeightKg]>[MinWeightKg])));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AddonService] CHECK CONSTRAINT [CK_AddonService_WeightBounds];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Amenity]  WITH CHECK ADD  CONSTRAINT [CK_Amenity_Category] CHECK  (([Category]=N''PREFERENCE'' OR [Category]=N''COMFORT'' OR [Category]=N''SAFETY'' OR [Category]=N''CLIMATE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Amenity] CHECK CONSTRAINT [CK_Amenity_Category];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetRoles]  WITH CHECK ADD  CONSTRAINT [CK_AspNetRoles_SystemCatalog] CHECK  ((([NormalizedName]=N''ADMIN'' OR [NormalizedName]=N''STAFF'' OR [NormalizedName]=N''CUSTOMER'') AND [IsSystemRole]=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetRoles] CHECK CONSTRAINT [CK_AspNetRoles_SystemCatalog];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers]  WITH CHECK ADD  CONSTRAINT [CK_AspNetUsers_AccessFailedCount] CHECK  (([AccessFailedCount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] CHECK CONSTRAINT [CK_AspNetUsers_AccessFailedCount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers]  WITH CHECK ADD  CONSTRAINT [CK_AspNetUsers_AccountStatus] CHECK  (([AccountStatus]=N''DEACTIVATED'' OR [AccountStatus]=N''LOCKED'' OR [AccountStatus]=N''ACTIVE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] CHECK CONSTRAINT [CK_AspNetUsers_AccountStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers]  WITH CHECK ADD  CONSTRAINT [CK_AspNetUsers_DeactivatedMeta] CHECK  (([AccountStatus]<>N''DEACTIVATED'' OR [DeactivatedAtUtc] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] CHECK CONSTRAINT [CK_AspNetUsers_DeactivatedMeta];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers]  WITH CHECK ADD  CONSTRAINT [CK_AspNetUsers_FullName] CHECK  ((len(ltrim(rtrim([FullName])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AspNetUsers] CHECK CONSTRAINT [CK_AspNetUsers_FullName];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog]  WITH CHECK ADD  CONSTRAINT [CK_AuditLog_ActorType] CHECK  (([ActorType]=N''ANONYMOUS'' OR [ActorType]=N''WEBHOOK'' OR [ActorType]=N''SYSTEM'' OR [ActorType]=N''USER''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog] CHECK CONSTRAINT [CK_AuditLog_ActorType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog]  WITH CHECK ADD  CONSTRAINT [CK_AuditLog_IpHashPair] CHECK  (([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL OR [IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog] CHECK CONSTRAINT [CK_AuditLog_IpHashPair];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog]  WITH CHECK ADD  CONSTRAINT [CK_AuditLog_TextNonEmpty] CHECK  ((len(ltrim(rtrim([ActionCode])))>(0) AND len(ltrim(rtrim([Summary])))>(0) AND ([Reason] IS NULL OR len(ltrim(rtrim([Reason])))>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[AuditLog] CHECK CONSTRAINT [CK_AuditLog_TextNonEmpty];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_Amounts] CHECK  (([SubtotalRoomAmount]>=(0) AND [SubtotalAddonAmount]>=(0) AND [SubtotalSurchargeAmount]>=(0) AND [DiscountAmount]>=(0) AND [FinalTotalAmount]>=(0) AND [RequiredDepositAmount]>=(0) AND [RequiredDepositAmount]<=[FinalTotalAmount]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_Amounts];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_BookingStatus] CHECK  (([BookingStatus]=N''NO_SHOW'' OR [BookingStatus]=N''CANCELLED'' OR [BookingStatus]=N''CHECKED_OUT'' OR [BookingStatus]=N''CHECKED_IN'' OR [BookingStatus]=N''REJECTED'' OR [BookingStatus]=N''CONFIRMED'' OR [BookingStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_BookingStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_CancellationMeta] CHECK  (([BookingStatus]<>N''CANCELLED'' OR [CancelledAtUtc] IS NOT NULL AND [CancellationReason] IS NOT NULL AND len(ltrim(rtrim([CancellationReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_CancellationMeta];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_CurrencyCode] CHECK  (([CurrencyCode]=''VND''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_CurrencyCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_Dates] CHECK  (([CheckOutDate]>[CheckInDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_PaymentStatus] CHECK  (([PaymentStatus]=N''REFUNDED'' OR [PaymentStatus]=N''PARTIALLY_REFUNDED'' OR [PaymentStatus]=N''REFUND_PENDING'' OR [PaymentStatus]=N''PAID_IN_FULL'' OR [PaymentStatus]=N''PARTIALLY_PAID'' OR [PaymentStatus]=N''DEPOSIT_PAID'' OR [PaymentStatus]=N''DEPOSIT_PENDING'' OR [PaymentStatus]=N''UNPAID''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_PaymentStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_RejectionReason] CHECK  (([BookingStatus]<>N''REJECTED'' OR [RejectionReason] IS NOT NULL AND len(ltrim(rtrim([RejectionReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_RejectionReason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking]  WITH CHECK ADD  CONSTRAINT [CK_Booking_TimedStay] CHECK  (([TimedDepartureLocal] IS NULL OR [PlannedDropOffTime] IS NOT NULL AND [PlannedPickUpTime] IS NOT NULL AND CONVERT([time](0),[TimedDepartureLocal])=[PlannedPickUpTime] AND [TimedDepartureLocal]<=CONVERT([datetime2](0),[CheckOutDate]) AND [TimedDepartureLocal]>CONVERT([datetime2](0),dateadd(day,(-1),[CheckOutDate])) AND [TimedDepartureLocal]>CONVERT([datetime2](0),dateadd(second,datediff(second,CONVERT([time],''00:00:00''),[PlannedDropOffTime]),CONVERT([datetime2](0),[CheckInDate])))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Booking] CHECK CONSTRAINT [CK_Booking_TimedStay];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingAddonItem_AddedStage] CHECK  (([AddedStage]=N''AT_CHECKOUT'' OR [AddedStage]=N''DURING_STAY'' OR [AddedStage]=N''AT_BOOKING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [CK_BookingAddonItem_AddedStage];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingAddonItem_Amounts] CHECK  (([Quantity]>=(1) AND [UnitPriceSnapshot]>=(0) AND [LineTotalAmount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [CK_BookingAddonItem_Amounts];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingAddonItem_FulfilledQuantity] CHECK  (([FulfilledQuantity] IS NULL OR [FulfillmentStatus]=N''COMPLETED'' AND ([FulfilledQuantity]>=(1) AND [FulfilledQuantity]<=[Quantity]) OR [FulfillmentStatus]=N''CANCELLED'' AND [FulfilledQuantity]=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [CK_BookingAddonItem_FulfilledQuantity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingAddonItem_FulfillmentStatus] CHECK  (([FulfillmentStatus]=N''CANCELLED'' OR [FulfillmentStatus]=N''COMPLETED'' OR [FulfillmentStatus]=N''IN_PROGRESS'' OR [FulfillmentStatus]=N''SCHEDULED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingAddonItem] CHECK CONSTRAINT [CK_BookingAddonItem_FulfillmentStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_BookingChangeRequest_CustomerReason] CHECK  ((len(ltrim(rtrim([CustomerReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_BookingChangeRequest_CustomerReason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_BookingChangeRequest_RefundableAmount] CHECK  (([CalculatedRefundableAmountSnapshot] IS NULL OR [CalculatedRefundableAmountSnapshot]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_BookingChangeRequest_RefundableAmount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_BookingChangeRequest_RequestStatus] CHECK  (([RequestStatus]=N''WITHDRAWN'' OR [RequestStatus]=N''REJECTED'' OR [RequestStatus]=N''APPROVED'' OR [RequestStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_BookingChangeRequest_RequestStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_BookingChangeRequest_RequestType] CHECK  (([RequestType]=N''ADDON'' OR [RequestType]=N''TIME_CHANGE'' OR [RequestType]=N''CANCELLATION'' OR [RequestType]=N''DATE_CHANGE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_BookingChangeRequest_RequestType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_BookingChangeRequest_TimingSettlement] CHECK  (([TimingSettlementSnapshot] IS NULL OR [RequestType]=N''TIME_CHANGE'' AND [RequestStatus]=N''APPROVED'' AND isjson([TimingSettlementSnapshot])=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_BookingChangeRequest_TimingSettlement];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest]  WITH CHECK ADD  CONSTRAINT [CK_ChangeRequest_Dates] CHECK  (([RequestType]=N''DATE_CHANGE'' AND [ProposedCheckInDate] IS NOT NULL AND [ProposedCheckOutDate] IS NOT NULL AND [ProposedCheckOutDate]>[ProposedCheckInDate] OR ([RequestType]=N''ADDON'' OR [RequestType]=N''TIME_CHANGE'' OR [RequestType]=N''CANCELLATION'') AND [ProposedCheckInDate] IS NULL AND [ProposedCheckOutDate] IS NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChangeRequest] CHECK CONSTRAINT [CK_ChangeRequest_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_ActiveLifecycle] CHECK  (([IsActive]=(1) AND [SupersededAtUtc] IS NULL OR [IsActive]=(0) AND [SupersededAtUtc] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_ActiveLifecycle];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_CreatedStage] CHECK  (([CreatedStage]=N''CHECKOUT'' OR [CreatedStage]=N''CHECKIN'' OR [CreatedStage]=N''MODIFICATION'' OR [CreatedStage]=N''CONFIRMATION'' OR [CreatedStage]=N''INITIAL_QUOTE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_CreatedStage];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_LineType] CHECK  (([LineType]=N''ADJUSTMENT'' OR [LineType]=N''PROMO_DISCOUNT'' OR [LineType]=N''ADDON_SERVICE'' OR [LineType]=N''CHECKOUT_SURCHARGE'' OR [LineType]=N''TIME_SURCHARGE'' OR [LineType]=N''HOLIDAY_SURCHARGE'' OR [LineType]=N''ROOM_SHARED_PET'' OR [LineType]=N''ROOM_BASE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_LineType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_Quantity] CHECK  (([Quantity]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_Quantity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_RoomNightContract] CHECK  ((([LineType]=N''ROOM_SHARED_PET'' OR [LineType]=N''ROOM_BASE'') AND [CreatedStage]=N''INITIAL_QUOTE'' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL OR ([LineType]=N''ROOM_SHARED_PET'' OR [LineType]=N''ROOM_BASE'') AND [CreatedStage]<>N''INITIAL_QUOTE'' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NOT NULL AND [Quantity]=(1) AND [LineAmount]=[UnitAmount] OR NOT ([LineType]=N''ROOM_SHARED_PET'' OR [LineType]=N''ROOM_BASE'') AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_RoomNightContract];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine]  WITH CHECK ADD  CONSTRAINT [CK_BookingChargeLine_Sign] CHECK  (([LineType]=N''PROMO_DISCOUNT'' AND [LineAmount]<(0) OR [LineType]=N''ADJUSTMENT'' AND [LineAmount]<>(0) OR NOT ([LineType]=N''ADJUSTMENT'' OR [LineType]=N''PROMO_DISCOUNT'') AND [UnitAmount]>=(0) AND [LineAmount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingChargeLine] CHECK CONSTRAINT [CK_BookingChargeLine_Sign];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingPetItem_SharedRate] CHECK  (([QuotedSharedNightlyRate] IS NULL OR [QuotedSharedNightlyRate]>=(0) AND [QuotedSharedNightlyRate]<=[QuotedBaseNightlyRate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [CK_BookingPetItem_SharedRate];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingPetItem_ShareGroup] CHECK  (([RoomShareGroupNo] IS NULL OR [RoomShareGroupNo]>=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [CK_BookingPetItem_ShareGroup];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingPetItem_SpeciesWeightRate] CHECK  ((([PetSpeciesSnapshot]=N''CAT'' OR [PetSpeciesSnapshot]=N''DOG'') AND [PetWeightKgSnapshot]>(0) AND [QuotedBaseNightlyRate]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [CK_BookingPetItem_SpeciesWeightRate];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingPetItem_StayItemStatus] CHECK  (([StayItemStatus]=N''CANCELLED'' OR [StayItemStatus]=N''CHECKED_OUT'' OR [StayItemStatus]=N''CHECKED_IN'' OR [StayItemStatus]=N''ALLOCATED'' OR [StayItemStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [CK_BookingPetItem_StayItemStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem]  WITH CHECK ADD  CONSTRAINT [CK_BookingPetItem_TargetRoomGroup] CHECK  (([TargetSharedRoomId] IS NULL OR [RoomShareGroupNo] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BookingPetItem] CHECK CONSTRAINT [CK_BookingPetItem_TargetRoomGroup];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram]  WITH CHECK ADD  CONSTRAINT [CK_BusinessPriceProgram_Amount] CHECK  (([Adjustment]=(0) AND ([Value]>=(-100) AND [Value]<=(300)) AND [Value]<>(0) OR [Adjustment]=(1) AND [Value]<>(0) AND ([Value]>=(-1000000000) AND [Value]<=(1000000000)) AND floor([Value])=[Value] OR [Adjustment]=(2) AND ([Value]>=(0) AND [Value]<=(1000000000)) AND floor([Value])=[Value] AND [Stackable]=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram] CHECK CONSTRAINT [CK_BusinessPriceProgram_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram]  WITH CHECK ADD  CONSTRAINT [CK_BusinessPriceProgram_Dates] CHECK  (([From]<=[To] AND ([StoppedAtUtc] IS NULL OR [StoppedAtUtc]>=[PublishedAtUtc] AND [PublishedAtUtc] IS NOT NULL)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram] CHECK CONSTRAINT [CK_BusinessPriceProgram_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram]  WITH CHECK ADD  CONSTRAINT [CK_BusinessPriceProgram_Scope] CHECK  (([Service]>=(0) AND [Service]<=(3) AND ([Weekdays]>=(1) AND [Weekdays]<=(127)) AND ([Priority]>=(0) AND [Priority]<=(1000))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[BusinessPriceProgram] CHECK CONSTRAINT [CK_BusinessPriceProgram_Scope];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [CK_CareLog_AppetiteOrMood] CHECK  (([AppetiteOrMoodLevel] IS NULL OR ([AppetiteOrMoodLevel]=N''ANXIOUS'' OR [AppetiteOrMoodLevel]=N''ENERGETIC'' OR [AppetiteOrMoodLevel]=N''REFUSED'' OR [AppetiteOrMoodLevel]=N''REDUCED'' OR [AppetiteOrMoodLevel]=N''NORMAL'')));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [CK_CareLog_AppetiteOrMood];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [CK_CareLog_CareType] CHECK  (([CareType]=N''GENERAL_OBSERVATION'' OR [CareType]=N''HYGIENE_GROOMING'' OR [CareType]=N''MEDICATION'' OR [CareType]=N''EXERCISE_PLAY'' OR [CareType]=N''WATER'' OR [CareType]=N''FEEDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [CK_CareLog_CareType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog]  WITH CHECK ADD  CONSTRAINT [CK_CareLog_SummaryNote] CHECK  ((len(ltrim(rtrim([SummaryNote])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CareLog] CHECK CONSTRAINT [CK_CareLog_SummaryNote];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CatalogRateRevision]  WITH CHECK ADD  CONSTRAINT [CK_CatalogRateRevision_Values] CHECK  ((([Service]=(3) OR [Service]=(2)) AND [From]<=[To] AND [Amount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CatalogRateRevision] CHECK CONSTRAINT [CK_CatalogRateRevision_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ClosedCostMonth]  WITH CHECK ADD  CONSTRAINT [CK_ClosedCostMonth_Values] CHECK  ((datepart(day,[Month])=(1) AND isjson([AllocationWeights])=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ClosedCostMonth] CHECK CONSTRAINT [CK_ClosedCostMonth_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CustomerProfile]  WITH CHECK ADD  CONSTRAINT [CK_CustomerProfile_PreferredContactMethod] CHECK  (([PreferredContactMethod]=N''ZALO'' OR [PreferredContactMethod]=N''EMAIL'' OR [PreferredContactMethod]=N''PHONE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[CustomerProfile] CHECK CONSTRAINT [CK_CustomerProfile_PreferredContactMethod];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog]  WITH CHECK ADD  CONSTRAINT [CK_EmailDispatchLog_AttemptCount] CHECK  (([AttemptCount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog] CHECK CONSTRAINT [CK_EmailDispatchLog_AttemptCount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog]  WITH CHECK ADD  CONSTRAINT [CK_EmailDispatchLog_DeliveryStatus] CHECK  (([DeliveryStatus]=N''FALLBACK_LOG_ONLY'' OR [DeliveryStatus]=N''FALLBACK_IN_APP_ONLY'' OR [DeliveryStatus]=N''FAILED_PERMANENT'' OR [DeliveryStatus]=N''FAILED_RETRYABLE'' OR [DeliveryStatus]=N''SENDING'' OR [DeliveryStatus]=N''SENT_TO_PROVIDER'' OR [DeliveryStatus]=N''QUEUED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog] CHECK CONSTRAINT [CK_EmailDispatchLog_DeliveryStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog]  WITH CHECK ADD  CONSTRAINT [CK_EmailDispatchLog_ProviderName] CHECK  (([ProviderName]=N''FALLBACK_LOG_ONLY'' OR [ProviderName]=N''SMTP'' OR [ProviderName]=N''RESEND''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmailDispatchLog] CHECK CONSTRAINT [CK_EmailDispatchLog_ProviderName];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact]  WITH CHECK ADD  CONSTRAINT [CK_EmergencyContact_NonEmpty] CHECK  ((len(ltrim(rtrim([FullName])))>(0) AND len(ltrim(rtrim([PhoneNumber])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact] CHECK CONSTRAINT [CK_EmergencyContact_NonEmpty];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact]  WITH CHECK ADD  CONSTRAINT [CK_EmergencyContact_PriorityOrder] CHECK  (([PriorityOrder]>=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[EmergencyContact] CHECK CONSTRAINT [CK_EmergencyContact_PriorityOrder];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [CK_GroomingAppointment_Amounts] CHECK  (([OriginalQuote]>=(0) AND ([FinalAmount] IS NULL OR [FinalAmount]>=(0)) AND [QuotedWeightKg]>(0) AND ([IntakeWeightKg] IS NULL OR [IntakeWeightKg]>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [CK_GroomingAppointment_Amounts];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [CK_GroomingAppointment_Hotel] CHECK  (([BookingAddonItemId] IS NULL AND [BookingPetItemId] IS NULL OR [BookingAddonItemId] IS NOT NULL AND [BookingPetItemId] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [CK_GroomingAppointment_Hotel];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment]  WITH CHECK ADD  CONSTRAINT [CK_GroomingAppointment_Range] CHECK  (([StartsAtUtc]<[ReservedUntilUtc]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingAppointment] CHECK CONSTRAINT [CK_GroomingAppointment_Range];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment]  WITH CHECK ADD  CONSTRAINT [CK_GroomingChargeAdjustment_Positive] CHECK  (([Reduction]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingChargeAdjustment] CHECK CONSTRAINT [CK_GroomingChargeAdjustment_Positive];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine]  WITH CHECK ADD  CONSTRAINT [CK_GroomingLine_Values] CHECK  (([Price]>=(0) AND ([Minutes]>=(5) AND [Minutes]<=(360)) AND ([BufferMinutes]>=(0) AND [BufferMinutes]<=(120))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingLine] CHECK CONSTRAINT [CK_GroomingLine_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem]  WITH CHECK ADD  CONSTRAINT [CK_GroomingPackageItem_Distinct] CHECK  (([PackageId]<>[ServiceId]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPackageItem] CHECK CONSTRAINT [CK_GroomingPackageItem_Distinct];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment]  WITH CHECK ADD  CONSTRAINT [CK_GroomingPayment_Values] CHECK  (([Amount]>(0) AND ([Kind]=''Refund'' AND [RefundedPaymentId] IS NOT NULL OR [Kind]<>''Refund'' AND [RefundedPaymentId] IS NULL)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPayment] CHECK CONSTRAINT [CK_GroomingPayment_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto]  WITH CHECK ADD  CONSTRAINT [CK_GroomingPhoto_Stage] CHECK  (([Stage]=''AFTER'' OR [Stage]=''BEFORE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingPhoto] CHECK CONSTRAINT [CK_GroomingPhoto_Stage];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingRate]  WITH CHECK ADD  CONSTRAINT [CK_GroomingRate_Values] CHECK  ((([Species]=''CAT'' OR [Species]=''DOG'') AND ([Coat]=''LONG'' OR [Coat]=''SHORT'') AND [FromKg]>=(0) AND ([UnderKg] IS NULL OR [UnderKg]>[FromKg]) AND [Price]>=(0) AND ([Minutes]>=(5) AND [Minutes]<=(360)) AND ([BufferMinutes]>=(0) AND [BufferMinutes]<=(120))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingRate] CHECK CONSTRAINT [CK_GroomingRate_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [CK_GroomingReview_ModerationReason] CHECK  (([ModerationStatus]<>N''REJECTED_HIDDEN'' OR [ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND len(ltrim(rtrim([ModerationReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [CK_GroomingReview_ModerationReason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [CK_GroomingReview_ModerationStatus] CHECK  (([ModerationStatus]=N''REJECTED_HIDDEN'' OR [ModerationStatus]=N''APPROVED_PUBLIC'' OR [ModerationStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [CK_GroomingReview_ModerationStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [CK_GroomingReview_Rating] CHECK  (([Rating]>=(1) AND [Rating]<=(5)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [CK_GroomingReview_Rating];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview]  WITH CHECK ADD  CONSTRAINT [CK_GroomingReview_RevisionNumbers] CHECK  (([LatestRevisionNumber]>=(1) AND ([PublishedRevisionNumber] IS NULL OR [PublishedRevisionNumber]>=(1) AND [PublishedRevisionNumber]<=[LatestRevisionNumber])));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingReview] CHECK CONSTRAINT [CK_GroomingReview_RevisionNumbers];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingShift]  WITH CHECK ADD  CONSTRAINT [CK_GroomingShift_Range] CHECK  (([StartsAtUtc]<[EndsAtUtc]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[GroomingShift] CHECK CONSTRAINT [CK_GroomingShift_Range];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncident_IncidentStatus] CHECK  (([IncidentStatus]=N''CLOSED'' OR [IncidentStatus]=N''RESOLVED'' OR [IncidentStatus]=N''IN_TREATMENT'' OR [IncidentStatus]=N''CONTACTING_OWNER'' OR [IncidentStatus]=N''OPEN''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [CK_HealthIncident_IncidentStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncident_Resolution] CHECK  ((NOT ([IncidentStatus]=N''CLOSED'' OR [IncidentStatus]=N''RESOLVED'') OR [ResolvedAtUtc] IS NOT NULL AND [ResolutionSummary] IS NOT NULL AND len(ltrim(rtrim([ResolutionSummary])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [CK_HealthIncident_Resolution];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncident_Severity] CHECK  (([Severity]=N''CRITICAL_EMERGENCY'' OR [Severity]=N''URGENT'' OR [Severity]=N''MODERATE'' OR [Severity]=N''LOW''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [CK_HealthIncident_Severity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncident_Symptoms] CHECK  ((len(ltrim(rtrim([SymptomsAndDescription])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncident] CHECK CONSTRAINT [CK_HealthIncident_Symptoms];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncidentActionLog_ActionDetail] CHECK  ((len(ltrim(rtrim([ActionDetail])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog] CHECK CONSTRAINT [CK_HealthIncidentActionLog_ActionDetail];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncidentActionLog_ActionType] CHECK  (([ActionType]=N''STATUS_UPDATE'' OR [ActionType]=N''VET_TRANSFER'' OR [ActionType]=N''FIRST_AID'' OR [ActionType]=N''SEND_ALERT'' OR [ActionType]=N''CALL_EMERGENCY_CONTACT'' OR [ActionType]=N''CALL_OWNER''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog] CHECK CONSTRAINT [CK_HealthIncidentActionLog_ActionType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog]  WITH CHECK ADD  CONSTRAINT [CK_HealthIncidentActionLog_ContactOutcome] CHECK  (([ContactOutcome] IS NULL OR ([ContactOutcome]=N''NOT_APPLICABLE'' OR [ContactOutcome]=N''LEFT_MESSAGE'' OR [ContactOutcome]=N''NO_ANSWER'' OR [ContactOutcome]=N''REACHED_CONFIRMED'')));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HealthIncidentActionLog] CHECK CONSTRAINT [CK_HealthIncidentActionLog_ContactOutcome];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting]  WITH CHECK ADD  CONSTRAINT [CK_HotelProfileSetting_GeoBounds] CHECK  ((([Latitude] IS NULL OR [Latitude]>=(-90) AND [Latitude]<=(90)) AND ([Longitude] IS NULL OR [Longitude]>=(-180) AND [Longitude]<=(180))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting] CHECK CONSTRAINT [CK_HotelProfileSetting_GeoBounds];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting]  WITH CHECK ADD  CONSTRAINT [CK_HotelProfileSetting_Singleton] CHECK  (([Id]=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[HotelProfileSetting] CHECK CONSTRAINT [CK_HotelProfileSetting_Singleton];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[InAppNotification]  WITH CHECK ADD  CONSTRAINT [CK_InAppNotification_Priority] CHECK  (([Priority]=N''CRITICAL_ALERT'' OR [Priority]=N''HIGH'' OR [Priority]=N''NORMAL''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[InAppNotification] CHECK CONSTRAINT [CK_InAppNotification_Priority];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_AssetCategory] CHECK  (([AssetCategory]=N''INCIDENT_EVIDENCE'' OR [AssetCategory]=N''STAY_CARE_UPDATE'' OR [AssetCategory]=N''VACCINE_CERTIFICATE'' OR [AssetCategory]=N''PET_ALBUM'' OR [AssetCategory]=N''PET_AVATAR'' OR [AssetCategory]=N''ROOM_TYPE_PUBLIC''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_AssetCategory];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_LifecycleStatus] CHECK  (([LifecycleStatus]=N''PURGED_RETENTION'' OR [LifecycleStatus]=N''SOFT_DELETED'' OR [LifecycleStatus]=N''ACTIVE'' OR [LifecycleStatus]=N''PENDING_UPLOAD''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_LifecycleStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_MediaKind] CHECK  (([MediaKind]=N''DOCUMENT_PDF'' OR [MediaKind]=N''VIDEO'' OR [MediaKind]=N''IMAGE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_MediaKind];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_OwnershipScope] CHECK  (([VisibilityScope]=N''PUBLIC'' AND [AssetCategory]=N''ROOM_TYPE_PUBLIC'' AND [OwnerCustomerId] IS NULL OR [VisibilityScope]<>N''PUBLIC'' AND [AssetCategory]<>N''ROOM_TYPE_PUBLIC'' AND [OwnerCustomerId] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_OwnershipScope];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_SizeBytes] CHECK  (([SizeBytes]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_SizeBytes];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset]  WITH CHECK ADD  CONSTRAINT [CK_MediaAsset_VisibilityScope] CHECK  (([VisibilityScope]=N''STAFF_ONLY'' OR [VisibilityScope]=N''OWNER_AND_STAFF'' OR [VisibilityScope]=N''PUBLIC''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[MediaAsset] CHECK CONSTRAINT [CK_MediaAsset_VisibilityScope];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [CK_OperatingCost_Amount] CHECK  ((abs([Amount])<=(1000000000000.) AND ([AdjustsId] IS NULL AND [Amount]>(0) OR [AdjustsId]<>[Id] AND [Amount]<>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [CK_OperatingCost_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [CK_OperatingCost_Classification] CHECK  (([Category]>=(0) AND [Category]<=(8) AND ([Behavior]=(1) OR [Behavior]=(0)) AND ([Service]>=(0) AND [Service]<=(2)) AND ([Service]=(0) AND ([Driver]>=(1) AND [Driver]<=(4)) OR ([Service]=(2) OR [Service]=(1)) AND [Driver]=(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [CK_OperatingCost_Classification];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [CK_OperatingCost_Plan] CHECK  (([PlanId] IS NULL AND [OccurrenceMonth] IS NULL OR [PlanId] IS NOT NULL AND [AdjustsId] IS NULL AND [OccurrenceMonth] IS NOT NULL AND datepart(day,[OccurrenceMonth])=(1) AND datepart(year,[OccurrenceMonth])=datepart(year,[IncurredOn]) AND datepart(month,[OccurrenceMonth])=datepart(month,[IncurredOn])));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [CK_OperatingCost_Plan];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost]  WITH CHECK ADD  CONSTRAINT [CK_OperatingCost_Promotion] CHECK  (([PromotionCodeId] IS NULL OR [Category]=(6)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCost] CHECK CONSTRAINT [CK_OperatingCost_Promotion];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment]  WITH CHECK ADD  CONSTRAINT [CK_OperatingCostPayment_Amount] CHECK  (([Amount]>=(1) AND [Amount]<=(1000000000000.)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[OperatingCostPayment] CHECK CONSTRAINT [CK_OperatingCostPayment_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_Amount] CHECK  (([Amount]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_CurrencyCode] CHECK  (([CurrencyCode]=''VND''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_CurrencyCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_EnvironmentMode] CHECK  (([EnvironmentMode]=N''MANUAL'' OR [EnvironmentMode]=N''SANDBOX'' OR [EnvironmentMode]=N''PRODUCTION''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_EnvironmentMode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_PaymentMethod] CHECK  (([PaymentMethod]=N''CASH_AT_COUNTER'' OR [PaymentMethod]=N''BANK_TRANSFER_VERIFIED'' OR [PaymentMethod]=N''GATEWAY_ONLINE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_PaymentMethod];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_PaymentPurpose] CHECK  (([PaymentPurpose]=N''ADDITIONAL_CHARGE'' OR [PaymentPurpose]=N''FULL_PAYMENT'' OR [PaymentPurpose]=N''BALANCE_SETTLEMENT'' OR [PaymentPurpose]=N''DEPOSIT''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_PaymentPurpose];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_ProviderName] CHECK  ((len(ltrim(rtrim([ProviderName])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_ProviderName];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_ReconciliationStatus] CHECK  (([ReconciliationStatus]=N''DISCREPANCY'' OR [ReconciliationStatus]=N''MATCHED'' OR [ReconciliationStatus]=N''UNRECONCILED'' OR [ReconciliationStatus]=N''NOT_REQUIRED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_ReconciliationStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction]  WITH CHECK ADD  CONSTRAINT [CK_PaymentTransaction_TransactionStatus] CHECK  (([TransactionStatus]=N''CANCELLED'' OR [TransactionStatus]=N''EXPIRED'' OR [TransactionStatus]=N''FAILED'' OR [TransactionStatus]=N''SUCCEEDED'' OR [TransactionStatus]=N''PENDING_PROVIDER'' OR [TransactionStatus]=N''INITIATED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentTransaction] CHECK CONSTRAINT [CK_PaymentTransaction_TransactionStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentWebhookInbox]  WITH CHECK ADD  CONSTRAINT [CK_PaymentWebhookInbox_ProcessingStatus] CHECK  (([ProcessingStatus]=N''FAILED'' OR [ProcessingStatus]=N''SIGNATURE_INVALID'' OR [ProcessingStatus]=N''DUPLICATE_IGNORED'' OR [ProcessingStatus]=N''PROCESSED'' OR [ProcessingStatus]=N''RECEIVED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PaymentWebhookInbox] CHECK CONSTRAINT [CK_PaymentWebhookInbox_ProcessingStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [CK_Pet_EstimatedAgeMonths] CHECK  (([EstimatedAgeMonths] IS NULL OR [EstimatedAgeMonths]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [CK_Pet_EstimatedAgeMonths];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [CK_Pet_Sex] CHECK  (([Sex]=N''UNKNOWN'' OR [Sex]=N''FEMALE'' OR [Sex]=N''MALE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [CK_Pet_Sex];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [CK_Pet_Species] CHECK  (([Species]=N''CAT'' OR [Species]=N''DOG''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [CK_Pet_Species];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet]  WITH CHECK ADD  CONSTRAINT [CK_Pet_WeightKg] CHECK  (([WeightKg]>(0) AND [WeightKg]<=(150)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Pet] CHECK CONSTRAINT [CK_Pet_WeightKg];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile]  WITH CHECK ADD  CONSTRAINT [CK_PetHealthProfile_FeedingScheduleNote] CHECK  ((len(ltrim(rtrim([FeedingScheduleNote])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetHealthProfile] CHECK CONSTRAINT [CK_PetHealthProfile_FeedingScheduleNote];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction]  WITH CHECK ADD  CONSTRAINT [CK_PetMedicationInstruction_Dates] CHECK  (([EndDate] IS NULL OR [StartDate] IS NULL OR [EndDate]>=[StartDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction] CHECK CONSTRAINT [CK_PetMedicationInstruction_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction]  WITH CHECK ADD  CONSTRAINT [CK_PetMedicationInstruction_Route] CHECK  (([AdministrationRoute]=N''OTHER'' OR [AdministrationRoute]=N''EAR_DROPS'' OR [AdministrationRoute]=N''EYE_DROPS'' OR [AdministrationRoute]=N''TOPICAL'' OR [AdministrationRoute]=N''ORAL''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetMedicationInstruction] CHECK CONSTRAINT [CK_PetMedicationInstruction_Route];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [CK_PetVaccination_Dates] CHECK  (([ExpiresOnDate] IS NULL OR [ExpiresOnDate]>=[AdministeredDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [CK_PetVaccination_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [CK_PetVaccination_VaccineTypeCode] CHECK  ((len(ltrim(rtrim([VaccineTypeCode])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [CK_PetVaccination_VaccineTypeCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination]  WITH CHECK ADD  CONSTRAINT [CK_PetVaccination_VerificationStatus] CHECK  (([VerificationStatus]=N''EXPIRED'' OR [VerificationStatus]=N''REJECTED'' OR [VerificationStatus]=N''VERIFIED'' OR [VerificationStatus]=N''PENDING_REVIEW''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PetVaccination] CHECK CONSTRAINT [CK_PetVaccination_VerificationStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry]  WITH CHECK ADD  CONSTRAINT [CK_PolicyFaqEntry_Category] CHECK  (([Category]=N''GENERAL'' OR [Category]=N''PRIVACY'' OR [Category]=N''CARE'' OR [Category]=N''PRICING'' OR [Category]=N''VACCINE'' OR [Category]=N''BOOKING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry] CHECK CONSTRAINT [CK_PolicyFaqEntry_Category];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry]  WITH CHECK ADD  CONSTRAINT [CK_PolicyFaqEntry_ContentType] CHECK  (([ContentType]=N''PRIVACY_POLICY'' OR [ContentType]=N''FAQ_ITEM'' OR [ContentType]=N''SERVICE_POLICY''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry] CHECK CONSTRAINT [CK_PolicyFaqEntry_ContentType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry]  WITH CHECK ADD  CONSTRAINT [CK_PolicyFaqEntry_CurrentMustBePublished] CHECK  (([IsCurrentVersion]=(0) OR [IsPublished]=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PolicyFaqEntry] CHECK CONSTRAINT [CK_PolicyFaqEntry_CurrentMustBePublished];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [CK_PromotionCode_AutoPublic] CHECK  (([AutoApply]=(0) OR [IsPubliclyListed]=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [CK_PromotionCode_AutoPublic];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [CK_PromotionCode_BudgetAndAudience] CHECK  ((([BudgetVnd] IS NULL OR [BudgetVnd]>(0)) AND ([Audience]=(2) OR [Audience]=(1) OR [Audience]=(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [CK_PromotionCode_BudgetAndAudience];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [CK_PromotionCode_DiscountType] CHECK  (([DiscountType]=N''FIXED_AMOUNT'' OR [DiscountType]=N''PERCENTAGE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [CK_PromotionCode_DiscountType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [CK_PromotionCode_DiscountXor] CHECK  (([DiscountType]=N''FIXED_AMOUNT'' AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd]>(0) AND [RatePercent] IS NULL AND [MaxDiscountCapAmount] IS NULL OR [DiscountType]=N''PERCENTAGE'' AND [RatePercent] IS NOT NULL AND [RatePercent]>(0) AND [RatePercent]<=(100.00) AND [FlatAmountVnd] IS NULL AND ([MaxDiscountCapAmount] IS NULL OR [MaxDiscountCapAmount]>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [CK_PromotionCode_DiscountXor];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode]  WITH CHECK ADD  CONSTRAINT [CK_PromotionCode_UsageBounds] CHECK  (([MinBookingSubtotalAmount]>=(0) AND [MinNightsRequired]>=(1) AND [ValidToUtc]>[ValidFromUtc] AND [MaxUsagePerCustomer]>=(1) AND [CurrentConfirmedUsageCount]>=(0) AND ([MaxTotalUsageCount] IS NULL OR [MaxTotalUsageCount]>=(1) AND [CurrentConfirmedUsageCount]<=[MaxTotalUsageCount])));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionCode] CHECK CONSTRAINT [CK_PromotionCode_UsageBounds];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption]  WITH CHECK ADD  CONSTRAINT [CK_PromotionRedemption_RedemptionStatus] CHECK  (([RedemptionStatus]=N''RELEASED'' OR [RedemptionStatus]=N''APPLIED'' OR [RedemptionStatus]=N''RESERVED_ON_QUOTE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption] CHECK CONSTRAINT [CK_PromotionRedemption_RedemptionStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption]  WITH CHECK ADD  CONSTRAINT [CK_PromotionRedemption_StatusMeta] CHECK  (([DiscountAmountSnapshot]>(0) AND (([RedemptionStatus]=N''APPLIED'' OR [RedemptionStatus]=N''RESERVED_ON_QUOTE'') AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL OR [RedemptionStatus]=N''RELEASED'' AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND len(ltrim(rtrim([ReleaseReason])))>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[PromotionRedemption] CHECK CONSTRAINT [CK_PromotionRedemption_StatusMeta];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem]  WITH CHECK ADD  CONSTRAINT [CK_ReconciliationItem_MatchStatus] CHECK  (([MatchStatus]=N''STATUS_MISMATCH'' OR [MatchStatus]=N''AMOUNT_MISMATCH'' OR [MatchStatus]=N''MISSING_IN_PROVIDER'' OR [MatchStatus]=N''MISSING_IN_SYSTEM'' OR [MatchStatus]=N''MATCHED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem] CHECK CONSTRAINT [CK_ReconciliationItem_MatchStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem]  WITH CHECK ADD  CONSTRAINT [CK_ReconciliationItem_TxnXor] CHECK  ((NOT ([PaymentTransactionId] IS NOT NULL AND [RefundTransactionId] IS NOT NULL)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationItem] CHECK CONSTRAINT [CK_ReconciliationItem_TxnXor];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord]  WITH CHECK ADD  CONSTRAINT [CK_ReconciliationRecord_Counts] CHECK  (([TotalMatchedCount]>=(0) AND [TotalDiscrepancyCount]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord] CHECK CONSTRAINT [CK_ReconciliationRecord_Counts];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord]  WITH CHECK ADD  CONSTRAINT [CK_ReconciliationRecord_Period] CHECK  (([PeriodEndUtc]>[PeriodStartUtc]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord] CHECK CONSTRAINT [CK_ReconciliationRecord_Period];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord]  WITH CHECK ADD  CONSTRAINT [CK_ReconciliationRecord_Status] CHECK  (([Status]=N''RESOLVED'' OR [Status]=N''DISCREPANCY_OPEN'' OR [Status]=N''BALANCED'' OR [Status]=N''OPEN''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReconciliationRecord] CHECK CONSTRAINT [CK_ReconciliationRecord_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan]  WITH CHECK ADD  CONSTRAINT [CK_RecurringCostPlan_Amount] CHECK  (([Amount]>=(1) AND [Amount]<=(1000000000000.)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan] CHECK CONSTRAINT [CK_RecurringCostPlan_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan]  WITH CHECK ADD  CONSTRAINT [CK_RecurringCostPlan_Classification] CHECK  (([Category]>=(0) AND [Category]<=(8) AND ([Behavior]=(1) OR [Behavior]=(0)) AND ([Service]>=(0) AND [Service]<=(2)) AND ([Service]=(0) AND ([Driver]>=(1) AND [Driver]<=(4)) OR ([Service]=(2) OR [Service]=(1)) AND [Driver]=(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan] CHECK CONSTRAINT [CK_RecurringCostPlan_Classification];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan]  WITH CHECK ADD  CONSTRAINT [CK_RecurringCostPlan_Dates] CHECK  ((datepart(day,[FirstMonth])=(1) AND datepart(day,[LastMonth])=(1) AND [FirstMonth]<=[LastMonth] AND ([DueDay]>=(1) AND [DueDay]<=(31))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RecurringCostPlan] CHECK CONSTRAINT [CK_RecurringCostPlan_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_EnvironmentMode] CHECK  (([EnvironmentMode]=N''MANUAL'' OR [EnvironmentMode]=N''SANDBOX'' OR [EnvironmentMode]=N''PRODUCTION''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_EnvironmentMode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_Reason] CHECK  ((len(ltrim(rtrim([Reason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_Reason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_ReconciliationStatus] CHECK  (([ReconciliationStatus]=N''DISCREPANCY'' OR [ReconciliationStatus]=N''MATCHED'' OR [ReconciliationStatus]=N''UNRECONCILED'' OR [ReconciliationStatus]=N''NOT_REQUIRED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_ReconciliationStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_RefundAmount] CHECK  (([RefundAmount]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_RefundAmount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_RefundMethod] CHECK  (([RefundMethod]=N''CASH_AT_COUNTER'' OR [RefundMethod]=N''MANUAL_BANK_TRANSFER'' OR [RefundMethod]=N''GATEWAY_REFUND''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_RefundMethod];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction]  WITH CHECK ADD  CONSTRAINT [CK_RefundTransaction_RefundStatus] CHECK  (([RefundStatus]=N''REJECTED'' OR [RefundStatus]=N''FAILED'' OR [RefundStatus]=N''SUCCEEDED'' OR [RefundStatus]=N''APPROVED_PROCESSING'' OR [RefundStatus]=N''PENDING_APPROVAL''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RefundTransaction] CHECK CONSTRAINT [CK_RefundTransaction_RefundStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation]  WITH CHECK ADD  CONSTRAINT [CK_ReviewInvitation_Source] CHECK  (([BookingId] IS NOT NULL AND [AppointmentId] IS NULL OR [BookingId] IS NULL AND [AppointmentId] IS NOT NULL AND [RoomTypeId] IS NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation] CHECK CONSTRAINT [CK_ReviewInvitation_Source];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation]  WITH CHECK ADD  CONSTRAINT [CK_ReviewInvitation_Window] CHECK  (([DeadlineUtc]=dateadd(day,(14),[EligibleAtUtc]) AND ([Stage]>=(0) AND [Stage]<=(3))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewInvitation] CHECK CONSTRAINT [CK_ReviewInvitation_Window];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewMedia]  WITH CHECK ADD  CONSTRAINT [CK_ReviewMedia_Bytes] CHECK  ((datalength([Image])>=(1) AND datalength([Image])<=(2097152) AND (datalength([Thumbnail])>=(1) AND datalength([Thumbnail])<=(2097152))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewMedia] CHECK CONSTRAINT [CK_ReviewMedia_Bytes];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [CK_ReviewReport_Category] CHECK  (([Category]=N''UnrelatedContent'' OR [Category]=N''IllegalOrUnsafeContent'' OR [Category]=N''SpamOrFraud'' OR [Category]=N''HarassmentOrAbuse'' OR [Category]=N''Privacy''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [CK_ReviewReport_Category];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [CK_ReviewReport_Reason] CHECK  ((len(ltrim(rtrim([Reason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [CK_ReviewReport_Reason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport]  WITH CHECK ADD  CONSTRAINT [CK_ReviewReport_Resolution] CHECK  (([Status]=N''OPEN'' AND [ResolvedByUserId] IS NULL AND [ResolvedAtUtc] IS NULL AND [Resolution] IS NULL OR ([Status]=N''REVIEWED'' OR [Status]=N''DISMISSED'') AND [ResolvedByUserId] IS NOT NULL AND [ResolvedAtUtc] IS NOT NULL AND [Resolution] IS NOT NULL AND len(ltrim(rtrim([Resolution])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewReport] CHECK CONSTRAINT [CK_ReviewReport_Resolution];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [CK_ReviewRevision_ExactlyOneRoot] CHECK  (([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL OR [StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [CK_ReviewRevision_ExactlyOneRoot];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [CK_ReviewRevision_RejectionReason] CHECK  (([ModerationStatus]<>N''REJECTED_HIDDEN'' OR [ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND len(ltrim(rtrim([ModerationReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [CK_ReviewRevision_RejectionReason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [CK_ReviewRevision_Status] CHECK  (([ModerationStatus]=N''REJECTED_HIDDEN'' OR [ModerationStatus]=N''APPROVED_PUBLIC'' OR [ModerationStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [CK_ReviewRevision_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision]  WITH CHECK ADD  CONSTRAINT [CK_ReviewRevision_Values] CHECK  (([RevisionNumber]>=(1) AND ([Rating]>=(1) AND [Rating]<=(5))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevision] CHECK CONSTRAINT [CK_ReviewRevision_Values];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia]  WITH CHECK ADD  CONSTRAINT [CK_ReviewRevisionMedia_Position] CHECK  (([Position]>=(1) AND [Position]<=(5)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewRevisionMedia] CHECK CONSTRAINT [CK_ReviewRevisionMedia_Position];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink]  WITH CHECK ADD  CONSTRAINT [CK_ReviewSupportLink_Root] CHECK  (([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL OR [StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[ReviewSupportLink] CHECK CONSTRAINT [CK_ReviewSupportLink_Root];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room]  WITH CHECK ADD  CONSTRAINT [CK_Room_OperationalStatus] CHECK  (([OperationalStatus]=N''OUT_OF_SERVICE'' OR [OperationalStatus]=N''MAINTENANCE'' OR [OperationalStatus]=N''CLEANING'' OR [OperationalStatus]=N''AVAILABLE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room] CHECK CONSTRAINT [CK_Room_OperationalStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room]  WITH CHECK ADD  CONSTRAINT [CK_Room_SlotCapacity] CHECK  (([SlotCapacity]>=(1) AND [SlotCapacity]<=(10)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[Room] CHECK CONSTRAINT [CK_Room_SlotCapacity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [CK_RoomAllocation_Dates] CHECK  (([AllocatedToDate]>[AllocatedFromDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [CK_RoomAllocation_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [CK_RoomAllocation_EffectiveTo] CHECK  (([EffectiveToDate]>=[AllocatedFromDate] AND [EffectiveToDate]<=[AllocatedToDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [CK_RoomAllocation_EffectiveTo];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [CK_RoomAllocation_Slot] CHECK  (([SlotNumber]>=(1) AND [SlotNumber]<=(10)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [CK_RoomAllocation_Slot];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [CK_RoomAllocation_Status] CHECK  (([AllocationStatus]=N''RELEASED'' OR [AllocationStatus]=N''COMPLETED'' OR [AllocationStatus]=N''ACTIVE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [CK_RoomAllocation_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation]  WITH CHECK ADD  CONSTRAINT [CK_RoomAllocation_StatusLifecycle] CHECK  ((([AllocationStatus]=N''COMPLETED'' OR [AllocationStatus]=N''ACTIVE'') AND [EffectiveToDate]>[AllocatedFromDate] AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL OR [AllocationStatus]=N''RELEASED'' AND [EffectiveToDate]=[AllocatedFromDate] AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND len(ltrim(rtrim([ReleaseReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocation] CHECK CONSTRAINT [CK_RoomAllocation_StatusLifecycle];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight]  WITH CHECK ADD  CONSTRAINT [CK_Night_InRange] CHECK  (([StayDate]>=[AllocatedFromDate] AND [StayDate]<[AllocatedToDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomAllocationNight] CHECK CONSTRAINT [CK_Night_InRange];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [CK_RoomMaintenanceBlock_BlockType] CHECK  (([BlockType]=N''OUT_OF_SERVICE'' OR [BlockType]=N''QUARANTINE_SANITIZATION'' OR [BlockType]=N''REPAIR_MAINTENANCE'' OR [BlockType]=N''DEEP_CLEANING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [CK_RoomMaintenanceBlock_BlockType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [CK_RoomMaintenanceBlock_Dates] CHECK  (([EndDate]>[StartDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [CK_RoomMaintenanceBlock_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [CK_RoomMaintenanceBlock_Reason] CHECK  ((len(ltrim(rtrim([Reason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [CK_RoomMaintenanceBlock_Reason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock]  WITH CHECK ADD  CONSTRAINT [CK_RoomMaintenanceBlock_Status] CHECK  (([Status]=N''CANCELLED'' OR [Status]=N''COMPLETED'' OR [Status]=N''IN_PROGRESS'' OR [Status]=N''SCHEDULED''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomMaintenanceBlock] CHECK CONSTRAINT [CK_RoomMaintenanceBlock_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [CK_RoomPricingTier_BaseRate] CHECK  (([PricePerNightVnd]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [CK_RoomPricingTier_BaseRate];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [CK_RoomPricingTier_Dates] CHECK  (([EffectiveTo] IS NULL OR [EffectiveTo]>=[EffectiveFrom]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [CK_RoomPricingTier_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [CK_RoomPricingTier_HourlyRate] CHECK  (([PricePerHourVnd] IS NULL OR [PricePerHourVnd]>(0) AND [PricePerHourVnd]<=[PricePerNightVnd] AND [PricePerHourVnd]*(24)>=[PricePerNightVnd]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [CK_RoomPricingTier_HourlyRate];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [CK_RoomPricingTier_SharedRate] CHECK  (([AdditionalPetPricePerNightVnd] IS NULL OR [AdditionalPetPricePerNightVnd]>=(0) AND [AdditionalPetPricePerNightVnd]<=[PricePerNightVnd]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [CK_RoomPricingTier_SharedRate];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier]  WITH CHECK ADD  CONSTRAINT [CK_RoomPricingTier_WeightBounds] CHECK  (([MinWeightKg]>=(0) AND [MaxWeightKg]>[MinWeightKg]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomPricingTier] CHECK CONSTRAINT [CK_RoomPricingTier_WeightBounds];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType]  WITH CHECK ADD  CONSTRAINT [CK_RoomType_CombinedWeight] CHECK  (([MaxCombinedWeightKg] IS NULL OR [MaxCombinedWeightKg]>(0) AND [MaxCombinedWeightKg]<=(200.00)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] CHECK CONSTRAINT [CK_RoomType_CombinedWeight];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType]  WITH CHECK ADD  CONSTRAINT [CK_RoomType_Dimensions] CHECK  (([AreaSqm]>(0) AND ([MaxHeightCm] IS NULL OR [MaxHeightCm]>(0)) AND ([LengthCm] IS NULL OR [LengthCm]>(0)) AND ([WidthCm] IS NULL OR [WidthCm]>(0)) AND ([HeightCm] IS NULL OR [HeightCm]>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] CHECK CONSTRAINT [CK_RoomType_Dimensions];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType]  WITH CHECK ADD  CONSTRAINT [CK_RoomType_MaxSlots] CHECK  (([MaxSlotsPerRoom]>=(1) AND [MaxSlotsPerRoom]<=(10)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] CHECK CONSTRAINT [CK_RoomType_MaxSlots];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType]  WITH CHECK ADD  CONSTRAINT [CK_RoomType_TargetSpecies] CHECK  (([TargetSpecies]=N''CAT'' OR [TargetSpecies]=N''DOG''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] CHECK CONSTRAINT [CK_RoomType_TargetSpecies];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType]  WITH CHECK ADD  CONSTRAINT [CK_RoomType_WeightBounds] CHECK  (([MinWeightKg]>=(0) AND [MaxWeightKg]>[MinWeightKg]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[RoomType] CHECK CONSTRAINT [CK_RoomType_WeightBounds];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile]  WITH CHECK ADD  CONSTRAINT [CK_StaffProfile_StaffCode] CHECK  ((len(ltrim(rtrim([StaffCode])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StaffProfile] CHECK CONSTRAINT [CK_StaffProfile_StaffCode];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem]  WITH CHECK ADD  CONSTRAINT [CK_StayBelongingItem_ItemName] CHECK  ((len(ltrim(rtrim([ItemName])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem] CHECK CONSTRAINT [CK_StayBelongingItem_ItemName];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem]  WITH CHECK ADD  CONSTRAINT [CK_StayBelongingItem_Quantity] CHECK  (([Quantity]>=(1)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem] CHECK CONSTRAINT [CK_StayBelongingItem_Quantity];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem]  WITH CHECK ADD  CONSTRAINT [CK_StayBelongingItem_ReturnStatus] CHECK  (([ReturnStatus]=N''MISSING_OR_DAMAGED'' OR [ReturnStatus]=N''RETURNED'' OR [ReturnStatus]=N''CONSUMED'' OR [ReturnStatus]=N''IN_CUSTODY''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayBelongingItem] CHECK CONSTRAINT [CK_StayBelongingItem_ReturnStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment]  WITH CHECK ADD  CONSTRAINT [CK_StayMediaAttachment_TargetXor] CHECK  ((NOT ([CareLogId] IS NOT NULL AND [HealthIncidentId] IS NOT NULL)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayMediaAttachment] CHECK CONSTRAINT [CK_StayMediaAttachment_TargetXor];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [CK_StayRecord_CheckOutTime] CHECK  (([CheckedOutAtUtc] IS NULL OR [CheckedOutAtUtc]>=[CheckedInAtUtc]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [CK_StayRecord_CheckOutTime];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [CK_StayRecord_StayStatus] CHECK  (([StayStatus]=N''INTERRUPTED_MEDICAL'' OR [StayStatus]=N''CHECKED_OUT'' OR [StayStatus]=N''CHECKED_IN''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [CK_StayRecord_StayStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord]  WITH CHECK ADD  CONSTRAINT [CK_StayRecord_Weights] CHECK  (([CheckInWeightKg]>(0) AND ([CheckOutWeightKg] IS NULL OR [CheckOutWeightKg]>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayRecord] CHECK CONSTRAINT [CK_StayRecord_Weights];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [CK_StayReview_ModerationReason] CHECK  (([ModerationStatus]<>N''REJECTED_HIDDEN'' OR [ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND len(ltrim(rtrim([ModerationReason])))>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [CK_StayReview_ModerationReason];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [CK_StayReview_ModerationStatus] CHECK  (([ModerationStatus]=N''REJECTED_HIDDEN'' OR [ModerationStatus]=N''APPROVED_PUBLIC'' OR [ModerationStatus]=N''PENDING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [CK_StayReview_ModerationStatus];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [CK_StayReview_Rating] CHECK  (([Rating]>=(1) AND [Rating]<=(5)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [CK_StayReview_Rating];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview]  WITH CHECK ADD  CONSTRAINT [CK_StayReview_RevisionNumbers] CHECK  (([LatestRevisionNumber]>=(0) AND ([PublishedRevisionNumber] IS NULL OR [PublishedRevisionNumber]>=(1) AND [PublishedRevisionNumber]<=[LatestRevisionNumber])));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[StayReview] CHECK CONSTRAINT [CK_StayReview_RevisionNumbers];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead]  WITH CHECK ADD  CONSTRAINT [CK_SupportConversationRead_Cursor] CHECK  (([LastReadMessageId]>=(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportConversationRead] CHECK CONSTRAINT [CK_SupportConversationRead_Cursor];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage]  WITH CHECK ADD  CONSTRAINT [CK_SupportMessage_Body] CHECK  ((len(ltrim(rtrim([Body])))>=(1) AND len(ltrim(rtrim([Body])))<=(2000)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage] CHECK CONSTRAINT [CK_SupportMessage_Body];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage]  WITH CHECK ADD  CONSTRAINT [CK_SupportMessage_Photo] CHECK  (([Image] IS NULL AND [Thumbnail] IS NULL OR [Image] IS NOT NULL AND [Thumbnail] IS NOT NULL AND (datalength([Image])>=(1) AND datalength([Image])<=(2097152)) AND (datalength([Thumbnail])>=(1) AND datalength([Thumbnail])<=(2097152)) AND [SenderRole]<>N''AI_CONTEXT''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage] CHECK CONSTRAINT [CK_SupportMessage_Photo];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage]  WITH CHECK ADD  CONSTRAINT [CK_SupportMessage_Role] CHECK  (([SenderRole]=N''AI_CONTEXT'' OR [SenderRole]=N''STAFF'' OR [SenderRole]=N''CUSTOMER''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportMessage] CHECK CONSTRAINT [CK_SupportMessage_Role];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [CK_SupportRequest_PreferredChannel] CHECK  (([PreferredChannel]=N''LIVE_CHAT'' OR [PreferredChannel]=N''EMAIL'' OR [PreferredChannel]=N''ZALO'' OR [PreferredChannel]=N''PHONE_CALL''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [CK_SupportRequest_PreferredChannel];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [CK_SupportRequest_RequiredText] CHECK  ((len(ltrim(rtrim([ContactName])))>(0) AND len(ltrim(rtrim([TopicSummary])))>(0) AND ([PreferredChannel]=N''LIVE_CHAT'' AND [SourceContext]=N''CHATBOT_ESCALATION'' AND [CustomerId] IS NOT NULL AND [RelatedBookingId] IS NULL OR [PreferredChannel]<>N''LIVE_CHAT'' AND len(ltrim(rtrim([ContactPhone])))>(0))));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [CK_SupportRequest_RequiredText];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [CK_SupportRequest_SourceContext] CHECK  (([SourceContext]=N''CHATBOT_ESCALATION'' OR [SourceContext]=N''BOOKING_DETAIL'' OR [SourceContext]=N''CONTACT_PAGE''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [CK_SupportRequest_SourceContext];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest]  WITH CHECK ADD  CONSTRAINT [CK_SupportRequest_Status] CHECK  (([Status]=N''CLOSED'' OR [Status]=N''RESOLVED'' OR [Status]=N''IN_PROGRESS'' OR [Status]=N''OPEN''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SupportRequest] CHECK CONSTRAINT [CK_SupportRequest_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule]  WITH CHECK ADD  CONSTRAINT [CK_SurchargeRule_CalculationMethod] CHECK  (([CalculationMethod]=N''PER_HOUR'' OR [CalculationMethod]=N''PERCENT_OF_BASE_NIGHT'' OR [CalculationMethod]=N''FIXED_AMOUNT''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] CHECK CONSTRAINT [CK_SurchargeRule_CalculationMethod];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule]  WITH CHECK ADD  CONSTRAINT [CK_SurchargeRule_Category] CHECK  (([RuleCategory]=N''OTHER'' OR [RuleCategory]=N''EXTRA_CARE'' OR [RuleCategory]=N''HOLIDAY_SURCHARGE'' OR [RuleCategory]=N''LATE_CHECKOUT'' OR [RuleCategory]=N''EARLY_CHECKIN''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] CHECK CONSTRAINT [CK_SurchargeRule_Category];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule]  WITH CHECK ADD  CONSTRAINT [CK_SurchargeRule_Dates] CHECK  (([AppliesToDate] IS NULL OR [AppliesFromDate] IS NULL OR [AppliesToDate]>=[AppliesFromDate]));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] CHECK CONSTRAINT [CK_SurchargeRule_Dates];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule]  WITH CHECK ADD  CONSTRAINT [CK_SurchargeRule_MethodXor] CHECK  ((([CalculationMethod]=N''PER_HOUR'' OR [CalculationMethod]=N''FIXED_AMOUNT'') AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd]>=(0) AND [RatePercent] IS NULL OR [CalculationMethod]=N''PERCENT_OF_BASE_NIGHT'' AND [RatePercent] IS NOT NULL AND [RatePercent]>(0) AND [RatePercent]<=(300.00) AND [FlatAmountVnd] IS NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[SurchargeRule] CHECK CONSTRAINT [CK_SurchargeRule_MethodXor];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [CK_UserConsent_ConsentType] CHECK  (([ConsentType]=N''MARKETING_COMMUNICATION'' OR [ConsentType]=N''PRIVACY_POLICY''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [CK_UserConsent_ConsentType];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [CK_UserConsent_IpHashPair] CHECK  (([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL OR [IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [CK_UserConsent_IpHashPair];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [CK_UserConsent_PolicyCodeMatch] CHECK  (([ConsentType]=N''PRIVACY_POLICY'' AND [PolicyEntryCode]=N''PRIVACY_POLICY'' OR [ConsentType]=N''MARKETING_COMMUNICATION'' AND [PolicyEntryCode]=N''MARKETING_CONSENT_TERMS''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [CK_UserConsent_PolicyCodeMatch];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord]  WITH CHECK ADD  CONSTRAINT [CK_UserConsent_SourceChannel] CHECK  (([SourceChannel]=N''BOOKING_CHECKOUT'' OR [SourceChannel]=N''ACCOUNT_PRIVACY_SETTINGS'' OR [SourceChannel]=N''REGISTRATION_FORM''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[UserConsentRecord] CHECK CONSTRAINT [CK_UserConsent_SourceChannel];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxPayment_Amount] CHECK  (([Amount]>=(5000)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [CK_VnPaySandboxPayment_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxPayment_Service] CHECK  (([BookingId] IS NOT NULL AND [GroomingAppointmentId] IS NULL AND ([Purpose]=''BALANCE'' OR [Purpose]=''DEPOSIT'') OR [BookingId] IS NULL AND [GroomingAppointmentId] IS NOT NULL AND [Purpose]=''GROOMING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [CK_VnPaySandboxPayment_Service];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxPayment_Simulation] CHECK  (([IsSimulated]=(0) OR [ProviderTransactionId] IS NULL));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [CK_VnPaySandboxPayment_Simulation];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxPayment_Status] CHECK  (([Status]=''DISCREPANCY'' OR [Status]=''EXPIRED'' OR [Status]=''CANCELLED'' OR [Status]=''FAILED'' OR [Status]=''SUCCEEDED'' OR [Status]=''PENDING_PROVIDER''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxPayment] CHECK CONSTRAINT [CK_VnPaySandboxPayment_Status];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxRefund_Amount] CHECK  (([Amount]>(0)));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund] CHECK CONSTRAINT [CK_VnPaySandboxRefund_Amount];';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund]  WITH CHECK ADD  CONSTRAINT [CK_VnPaySandboxRefund_Status] CHECK  (([Status]=''NEEDS_REVIEW'' OR [Status]=''REJECTED'' OR [Status]=''SUCCEEDED'' OR [Status]=''PROCESSING''));';

    EXEC sys.sp_executesql N'ALTER TABLE [dbo].[VnPaySandboxRefund] CHECK CONSTRAINT [CK_VnPaySandboxRefund_Status];';
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
PRINT N'PetHotel schema snapshot created successfully.';
