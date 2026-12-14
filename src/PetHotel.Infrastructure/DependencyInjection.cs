using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Persistence.Admin;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Persistence.Payments;

namespace PetHotel.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool staging = false)
    {
        var connection = PetHotelConnection.Validate(configuration.GetConnectionString("PetHotelDb"), staging);
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connection,
            sql => sql.CommandTimeout(15)));
        services.AddScoped<SqlServerApplicationLockManager>();
        services.AddScoped<IApplicationLockManager>(provider => provider.GetRequiredService<SqlServerApplicationLockManager>());
        services.AddScoped<PetHotel.Infrastructure.Persistence.Bookings.SqlStayAvailabilityService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Bookings.SqlBookingService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Bookings.SqlBookingChanges>();
        services.AddScoped<IPaymentService, SqlPaymentService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Grooming.SqlGroomingCatalog>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Grooming.SqlGroomingAppointments>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Bookings.SqlCheckoutService>();
        services.AddScoped<IStaffCodeCorrectionService, SqlStaffCodeCorrectionService>();
        services.AddScoped<IAdminService, SqlAdminService>();
        services.AddSingleton(sp => PetHotel.Infrastructure.Application.PublicInformation.PublicContentApproval.Load(Path.Combine(
            sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>().ContentRootPath, "Content", "G02_PUBLIC_CONTENT_APPROVAL.json")));
        services.AddScoped<PetHotel.Infrastructure.Application.PublicInformation.IPublicInformationReader, PetHotel.Infrastructure.Persistence.PublicInformation.SqlPublicInformationReader>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Support.ISupportCommitObserver, PetHotel.Infrastructure.Application.Support.SupportCommitObserver>();
        services.AddSingleton(new PetHotel.Infrastructure.Persistence.Support.SupportDatabaseTarget(staging));
        services.AddScoped<PetHotel.Infrastructure.Persistence.Support.SupportWriteScope>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Support.ISupportChatDatabaseGuard, PetHotel.Infrastructure.Persistence.Support.SupportChatDatabaseGuard>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Support.SqlSupportChat>();
        services.AddScoped<PetHotel.Infrastructure.Application.Support.ISupportService, PetHotel.Infrastructure.Persistence.Support.SqlSupportService>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Inventory.IInventoryCommitObserver, PetHotel.Infrastructure.Application.Inventory.InventoryCommitObserver>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Inventory.InventoryWriteScope>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Inventory.SqlInventoryService>();
        services.AddScoped<PetHotel.Infrastructure.Application.Inventory.IInventoryAdminService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Inventory.SqlInventoryService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Inventory.IInventoryOperationsReader>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Inventory.SqlInventoryService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Catalog.IPublicRoomCatalogReader, PetHotel.Infrastructure.Persistence.Catalog.SqlPublicCatalogReader>();
        services.AddScoped<PetHotel.Infrastructure.Application.Catalog.ICatalogMediaService, PetHotel.Infrastructure.Persistence.Catalog.SqlCatalogMediaService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.SqlBusinessAdmin>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pricing.SqlBusinessPricing>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pricing.SqlPromotionManagement>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Analytics.SqlOperatingCosts>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Analytics.SqlOperatingResults>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Analytics.SqlBusinessTrends>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pricing.SqlPricingService>();
        services.AddScoped<PetHotel.Infrastructure.Application.Pricing.IPricingAdminService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pricing.SqlPricingService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Pricing.IPriceLookupReader>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pricing.SqlPricingService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Pricing.ISurchargeScheduleReader>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pricing.SqlPricingService>());
        services.AddSingleton<PetHotel.Infrastructure.Application.Catalog.IRoomCatalogMediaStore>(sp =>
        {
            var env=sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>();
            var dev=env.EnvironmentName=="Development";
            var root=configuration["Uploads:RoomCatalogRoot"];
            if(string.IsNullOrWhiteSpace(root)&&dev)root=Path.Combine(env.ContentRootPath,"App_Data","uploads","room-catalog");
            return new PetHotel.Infrastructure.Integrations.Media.RoomCatalogMediaStore(root,dev,env.ContentRootPath);
        });
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlPetService>();
        services.Configure<PetHotel.Infrastructure.Application.Pets.PetCarePolicy>(configuration.GetSection("PetCare"));
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlPetCareService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlStayCareService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlStayNotifications>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewEligibilityReader>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewWriter>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewLifecycle>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlPublicReviews>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewAccess>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewWorkspace>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewFollowUp>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewReplies>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewMedia>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Reviews.SqlReviewInvitations>();
        services.AddSingleton<PetHotel.Infrastructure.Integrations.Media.ReviewImageProcessor>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlStayWorkQueue>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlAdmissionService>();
        services.AddScoped<PetHotel.Infrastructure.Persistence.Pets.SqlPetMediaService>();
        services.AddScoped<PetHotel.Infrastructure.Application.Pets.IPetMediaService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pets.SqlPetMediaService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Pets.IAssignedPetPortraitReader>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pets.SqlPetMediaService>());
        services.AddSingleton<PetHotel.Infrastructure.Application.Pets.IPetImageProcessor, PetHotel.Infrastructure.Integrations.Media.PetImageProcessor>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Pets.IPetMediaStore>(sp =>
        {
            var env = sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>();
            var development = env.EnvironmentName == "Development";
            var root = configuration["Uploads:PetMediaRoot"];
            if (string.IsNullOrWhiteSpace(root) && development) root = Path.Combine(env.ContentRootPath, "App_Data", "uploads", "pet-media");
            return new PetHotel.Infrastructure.Integrations.Media.LocalPetMediaStore(root, development, env.ContentRootPath);
        });
        services.AddScoped<PetHotel.Infrastructure.Application.Workspaces.IWorkspaceReader,PetHotel.Infrastructure.Persistence.Workspaces.SqlWorkspaceReader>();
        services.AddScoped<PetHotel.Infrastructure.Application.Pets.IPetProfileService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pets.SqlPetService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Pets.IEmergencyContactService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pets.SqlPetService>());
        services.AddScoped<PetHotel.Infrastructure.Application.Pets.IPetSupportService>(sp => sp.GetRequiredService<PetHotel.Infrastructure.Persistence.Pets.SqlPetService>());
        services.AddSingleton<PetHotel.Infrastructure.Application.Pets.IPetCommitObserver, PetHotel.Infrastructure.Application.Pets.PetCommitObserver>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Pets.PetLookupThrottle>();
        services.AddScoped<PetHotel.Infrastructure.Application.Profiles.IAvatarService, PetHotel.Infrastructure.Persistence.Profiles.SqlAvatarService>();
        services.AddScoped<PetHotel.Infrastructure.Application.Profiles.IPersonalProfileService, PetHotel.Infrastructure.Persistence.Profiles.SqlPersonalProfileService>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Profiles.IAvatarImageProcessor, PetHotel.Infrastructure.Integrations.Media.AvatarImageProcessor>();
        services.AddSingleton<PetHotel.Infrastructure.Application.Profiles.IAvatarStore, PetHotel.Infrastructure.Integrations.Media.LocalAvatarStore>();
        services.AddScoped<PetHotel.Infrastructure.Application.Analytics.IDashboardReader, PetHotel.Infrastructure.Persistence.Analytics.SqlDashboardReader>();
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("sql", tags: ["ready"]);
        return services;
    }
}
