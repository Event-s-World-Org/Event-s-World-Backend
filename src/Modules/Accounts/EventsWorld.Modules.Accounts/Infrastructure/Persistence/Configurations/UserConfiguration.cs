using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Accounts.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Accounts.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_global_role", "global_role IN ('user', 'super_admin')");
            table.HasCheckConstraint("ck_users_status", "status IN ('active', 'suspended')");
            table.HasCheckConstraint(
                "ck_users_suspension_reason",
                "status <> 'suspended' OR suspension_reason IS NOT NULL");
            table.HasCheckConstraint("ck_users_theme", "theme IN ('light', 'dark', 'system')");
        });

        builder.HasKey(u => u.Id);

        // Same id as the Supabase user: never generated here.
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.FirstNames).HasMaxLength(100).IsRequired();
        builder.Property(u => u.LastNames).HasMaxLength(100).IsRequired();
        builder.Property(u => u.Email).HasColumnType("citext").IsRequired();

        builder.Property(u => u.GlobalRole)
            .HasConversion(role => ToDatabase(role), value => ToGlobalRole(value))
            .HasDefaultValue(GlobalRole.User)
            .HasSentinel((GlobalRole)(-1))
            .IsRequired();

        builder.Property(u => u.Status)
            .HasConversion(status => ToDatabase(status), value => ToUserStatus(value))
            .HasDefaultValue(UserStatus.Active)
            .HasSentinel((UserStatus)(-1))
            .IsRequired();

        builder.Property(u => u.Theme).HasDefaultValue(User.Themes.System).IsRequired();
        builder.Property(u => u.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(u => u.UpdatedAt).HasDefaultValueSql("now()");

        builder.HasIndex(u => u.Email);
    }

    internal static string ToDatabase(GlobalRole role) => role switch
    {
        GlobalRole.SuperAdmin => "super_admin",
        _ => "user",
    };

    internal static GlobalRole ToGlobalRole(string value) =>
        value == "super_admin" ? GlobalRole.SuperAdmin : GlobalRole.User;

    internal static string ToDatabase(UserStatus status) => status switch
    {
        UserStatus.Suspended => "suspended",
        _ => "active",
    };

    internal static UserStatus ToUserStatus(string value) =>
        value == "suspended" ? UserStatus.Suspended : UserStatus.Active;
}
