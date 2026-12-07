using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DMGoTravel.Infrastructure.Persistence.DataProtection;

public sealed class DataProtectionKeyRecordConfiguration : IEntityTypeConfiguration<DataProtectionKeyRecord>
{
    public void Configure(EntityTypeBuilder<DataProtectionKeyRecord> builder)
    {
        builder.ToTable("data_protection_key");

        builder.HasKey(key => key.Id);
        builder.Property(key => key.Id).UseIdentityAlwaysColumn();

        builder.Property(key => key.FriendlyName).HasMaxLength(200).IsRequired();
        builder.Property(key => key.Xml).IsRequired();
        builder.Property(key => key.CreatedAtUtc).IsRequired();
    }
}
