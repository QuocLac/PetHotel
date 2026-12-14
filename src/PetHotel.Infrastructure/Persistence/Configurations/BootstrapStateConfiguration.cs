using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BootstrapStateConfiguration : IEntityTypeConfiguration<BootstrapState>
{
    public void Configure(EntityTypeBuilder<BootstrapState> builder)
    {
        builder.ToTable("BootstrapState", "dbo");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Version).HasMaxLength(32).IsRequired();
        builder.HasData(new BootstrapState { Id = 1, Version = "OPS-01" });
    }
}
