using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class OperatingCostConfiguration : IEntityTypeConfiguration<OperatingCost>,
    IEntityTypeConfiguration<OperatingCostPayment>, IEntityTypeConfiguration<RecurringCostPlan>,
    IEntityTypeConfiguration<ClosedCostMonth>
{
    private const string Classification =
        "[Category] BETWEEN 0 AND 8 AND [Behavior] IN (0,1) AND [Service] BETWEEN 0 AND 2 AND " +
        "(([Service] = 0 AND [Driver] BETWEEN 1 AND 4) OR ([Service] IN (1,2) AND [Driver] = 0))";

    public void Configure(EntityTypeBuilder<OperatingCost> b)
    {
        b.ToTable("OperatingCost", "dbo", t =>
        {
            t.HasCheckConstraint("CK_OperatingCost_Classification", Classification);
            t.HasCheckConstraint("CK_OperatingCost_Promotion", "[PromotionCodeId] IS NULL OR [Category] = 6");
            t.HasCheckConstraint("CK_OperatingCost_Amount",
                "ABS([Amount]) <= 1000000000000 AND (([AdjustsId] IS NULL AND [Amount] > 0) OR ([AdjustsId] <> [Id] AND [Amount] <> 0))");
            t.HasCheckConstraint("CK_OperatingCost_Plan", "([PlanId] IS NULL AND [OccurrenceMonth] IS NULL) OR " +
                "([PlanId] IS NOT NULL AND [AdjustsId] IS NULL AND [OccurrenceMonth] IS NOT NULL AND DAY([OccurrenceMonth]) = 1 " +
                "AND YEAR([OccurrenceMonth]) = YEAR([IncurredOn]) AND MONTH([OccurrenceMonth]) = MONTH([IncurredOn]))");
        });
        b.HasKey(c => c.Id);
        b.Property(c => c.Name).HasMaxLength(120);
        b.Property(c => c.Reference).HasMaxLength(500);
        b.Property(c => c.Amount).HasPrecision(18, 0);
        b.HasIndex(c => new { c.IncurredOn, c.Id });
        b.HasIndex(c => new { c.PlanId, c.OccurrenceMonth }).IsUnique().HasFilter("[PlanId] IS NOT NULL");
        b.HasOne<OperatingCost>().WithMany().HasForeignKey(c => c.AdjustsId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RecurringCostPlan>().WithMany().HasForeignKey(c => c.PlanId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PromotionCode>().WithMany().HasForeignKey(c => c.PromotionCodeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.RecordedBy).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<OperatingCostPayment> b)
    {
        b.ToTable("OperatingCostPayment", "dbo", t =>
            t.HasCheckConstraint("CK_OperatingCostPayment_Amount", "[Amount] BETWEEN 1 AND 1000000000000"));
        b.HasKey(c => c.Id);
        b.Property(c => c.Reference).HasMaxLength(500);
        b.Property(c => c.Amount).HasPrecision(18, 0);
        b.HasIndex(c => new { c.PaidOn, c.Id });
        b.HasOne<OperatingCost>().WithMany().HasForeignKey(c => c.CostId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.RecordedBy).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<RecurringCostPlan> b)
    {
        b.ToTable("RecurringCostPlan", "dbo", t =>
        {
            t.HasCheckConstraint("CK_RecurringCostPlan_Classification", Classification);
            t.HasCheckConstraint("CK_RecurringCostPlan_Dates",
                "DAY([FirstMonth]) = 1 AND DAY([LastMonth]) = 1 AND [FirstMonth] <= [LastMonth] AND [DueDay] BETWEEN 1 AND 31");
            t.HasCheckConstraint("CK_RecurringCostPlan_Amount", "[Amount] BETWEEN 1 AND 1000000000000");
        });
        b.HasKey(c => c.Id);
        b.Property(c => c.Name).HasMaxLength(120);
        b.Property(c => c.Reference).HasMaxLength(500);
        b.Property(c => c.Amount).HasPrecision(18, 0);
        b.HasIndex(c => new { c.FirstMonth, c.LastMonth });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CreatedBy).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ClosedCostMonth> b)
    {
        b.ToTable("ClosedCostMonth", "dbo", t =>
            t.HasCheckConstraint("CK_ClosedCostMonth_Values", "DAY([Month]) = 1 AND ISJSON([AllocationWeights]) = 1"));
        b.HasKey(c => c.Month);
        b.Property(c => c.StaffMinutesReference).HasMaxLength(500);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ConfirmedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
