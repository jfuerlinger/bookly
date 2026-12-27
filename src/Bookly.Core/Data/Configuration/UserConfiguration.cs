using Bookly.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookly.Core.Data.Configuration;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Email).HasMaxLength(UserLimits.Email);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.Name).HasMaxLength(UserLimits.Name);
        builder.Property(u => u.NameKey).HasMaxLength(UserLimits.Name * 4);
        builder.HasIndex(u => u.NameKey).IsUnique();
        builder.Property(u => u.Place).HasMaxLength(UserLimits.Place);
    }
}
