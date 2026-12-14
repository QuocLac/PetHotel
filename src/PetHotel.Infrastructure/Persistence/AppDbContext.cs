using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, SandboxPaymentPolicy? paymentPolicy = null)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    internal SandboxPaymentPolicy? PaymentPolicy => paymentPolicy;
    internal bool BookingOnlineReceiptsEnabled => paymentPolicy?.ApplyBookingOnlineReceipts == true;
    internal bool GroomingOnlineReceiptsEnabled => paymentPolicy?.ApplyGroomingOnlineReceipts == true;

    // M0 — Infrastructure Bootstrap
    public DbSet<BootstrapState> BootstrapStates => Set<BootstrapState>();

    // M1 — Identity Profiles, Consent & Audit
    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();
    public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();
    public DbSet<UserConsentRecord> UserConsentRecords => Set<UserConsentRecord>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // M2 — Pets, Emergency Contacts, Health & Vaccinations
    public DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<PetHealthProfile> PetHealthProfiles => Set<PetHealthProfile>();
    public DbSet<PetMedicationInstruction> PetMedicationInstructions => Set<PetMedicationInstruction>();
    public DbSet<PetVaccination> PetVaccinations => Set<PetVaccination>();

    // M3 — Accommodations & Pricing Catalog
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<RoomTypeAmenity> RoomTypeAmenities => Set<RoomTypeAmenity>();
    public DbSet<RoomTypeMedia> RoomTypeMedias => Set<RoomTypeMedia>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomCapacityEvent> RoomCapacityEvents => Set<RoomCapacityEvent>();
    public DbSet<RoomMaintenanceBlock> RoomMaintenanceBlocks => Set<RoomMaintenanceBlock>();
    public DbSet<RoomPricingTier> RoomPricingTiers => Set<RoomPricingTier>();
    public DbSet<AddonService> AddonServices => Set<AddonService>();
    public DbSet<RoomTypeAddon> RoomTypeAddons => Set<RoomTypeAddon>();
    public DbSet<SurchargeRule> SurchargeRules => Set<SurchargeRule>();

    // M4 — Bookings, Allocations, Room-Night Ownership, Snapshots & Change Requests
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingPetItem> BookingPetItems => Set<BookingPetItem>();
    public DbSet<BookingAddonItem> BookingAddonItems => Set<BookingAddonItem>();
    public DbSet<BookingChargeLine> BookingChargeLines => Set<BookingChargeLine>();
    public DbSet<RoomAllocation> RoomAllocations => Set<RoomAllocation>();
    public DbSet<RoomAllocationNight> RoomAllocationNights => Set<RoomAllocationNight>();
    public DbSet<BookingStatusHistory> BookingStatusHistories => Set<BookingStatusHistory>();
    public DbSet<BookingChangeRequest> BookingChangeRequests => Set<BookingChangeRequest>();
    public DbSet<RoomNightOwnership> RoomNightOwnerships => Set<RoomNightOwnership>();

    // M5 — Stay Execution, Care Logs & Health Incidents
    public DbSet<StayRecord> StayRecords => Set<StayRecord>();
    public DbSet<StayBelongingItem> StayBelongingItems => Set<StayBelongingItem>();
    public DbSet<CareLog> CareLogs => Set<CareLog>();
    public DbSet<HealthIncident> HealthIncidents => Set<HealthIncident>();
    public DbSet<HealthIncidentActionLog> HealthIncidentActionLogs => Set<HealthIncidentActionLog>();
    public DbSet<StayMediaAttachment> StayMediaAttachments => Set<StayMediaAttachment>();

    // M6 — Billing, Webhooks, Refunds, Reconciliation & Promotions
    public DbSet<PromotionCode> PromotionCodes => Set<PromotionCode>();
    public DbSet<PromotionRedemption> PromotionRedemptions => Set<PromotionRedemption>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<PaymentWebhookInbox> PaymentWebhookInboxes => Set<PaymentWebhookInbox>();
    public DbSet<RefundTransaction> RefundTransactions => Set<RefundTransaction>();
    public DbSet<ReconciliationRecord> ReconciliationRecords => Set<ReconciliationRecord>();
    public DbSet<ReconciliationItem> ReconciliationItems => Set<ReconciliationItem>();

    // M7 — Private Media, Notifications, Email & Human Support
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<EmailDispatchLog> EmailDispatchLogs => Set<EmailDispatchLog>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<SupportConversationRead> SupportConversationReads => Set<SupportConversationRead>();

    // M8 — Reviews & Public / Policy / FAQ Content
    public DbSet<StayReview> StayReviews => Set<StayReview>();
    public DbSet<GroomingReview> GroomingReviews => Set<GroomingReview>();
    public DbSet<ReviewRevision> ReviewRevisions => Set<ReviewRevision>();
    public DbSet<ReviewReport> ReviewReports => Set<ReviewReport>();
    public DbSet<ReviewSupportLink> ReviewSupportLinks => Set<ReviewSupportLink>();
    public DbSet<ReviewInvitation> ReviewInvitations => Set<ReviewInvitation>();
    public DbSet<ReviewMedia> ReviewMedia => Set<ReviewMedia>();
    public DbSet<ReviewRevisionMedia> ReviewRevisionMedia => Set<ReviewRevisionMedia>();
    public DbSet<HotelProfileSetting> HotelProfileSettings => Set<HotelProfileSetting>();
    public DbSet<PolicyFaqEntry> PolicyFaqEntries => Set<PolicyFaqEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
