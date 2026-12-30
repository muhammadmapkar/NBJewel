// Role: Persists login accounts and explicit permission grants separately from ERP data.
using Microsoft.AspNetCore.Identity;
using NbJewel.Api.Businesses;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace NbJewel.Api.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public string AccountType { get; set; } = "customer";
    public bool AllStores { get; set; }
}

public sealed class CustomerPortalRecord
{
    public string Id { get; set; } = "";
    public string Json { get; set; } = "{}";
    public long Revision { get; set; }
}

public sealed class PermissionGrant
{
    public string UserId { get; set; } = "";
    public string Permission { get; set; } = "";
}

public sealed class StoreGrant
{
    public string UserId { get; set; } = "";
    public int StoreId { get; set; }
}

public sealed class IdentityDatabase(DbContextOptions<IdentityDatabase> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<CustomerPortalRecord> CustomerPortals => Set<CustomerPortalRecord>();
    public DbSet<PermissionGrant> PermissionGrants => Set<PermissionGrant>();
    public DbSet<StoreGrant> StoreGrants => Set<StoreGrant>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // Which shop each staff account belongs to. In SQL it is dbo.BusinessMemberships (docs/business-membership-schema.sql).
        builder.Entity<BusinessMembership>().ToTable("BusinessMemberships").HasKey(x => x.UserId);
        builder.Entity<BusinessMembership>().Property(x => x.BusinessId).HasMaxLength(40);
        builder.Entity<BusinessMembership>().Property(x => x.Role).HasMaxLength(20);
        builder.Entity<CustomerPortalRecord>().HasKey(x => x.Id);
        builder.Entity<CustomerPortalRecord>().Property(x => x.Revision).IsConcurrencyToken();
        builder.Entity<CustomerPortalRecord>().HasOne<ApplicationUser>().WithOne().HasForeignKey<CustomerPortalRecord>(x => x.Id);
        builder.Entity<PermissionGrant>().HasKey(x => new { x.UserId, x.Permission });
        builder.Entity<PermissionGrant>().Property(x => x.Permission).HasMaxLength(100);
        builder.Entity<PermissionGrant>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId);
        builder.Entity<StoreGrant>().HasKey(x => new { x.UserId, x.StoreId });
        builder.Entity<StoreGrant>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId);
    }
}

public sealed record IdentityAvailability(bool Configured);

public sealed record AccountAccess(string Id, string Email, string AccountType,
    string[] Permissions, int[] StoreIds, bool AllStores);

// An external ERP adapter must resolve trusted grants by user ID, never by browser claims.
public interface IPermissionAdapter
{
    Task<AccountAccess?> ResolveAsync(string userId, CancellationToken cancellationToken);
}

public sealed class DatabasePermissionAdapter(IdentityDatabase database, IdentityAvailability availability)
    : IPermissionAdapter
{
    public async Task<AccountAccess?> ResolveAsync(string userId, CancellationToken cancellationToken)
    {
        if (!availability.Configured) return null;
        var user = await database.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null) return null;
        var permissions = await database.PermissionGrants.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => x.Permission).ToArrayAsync(cancellationToken);
        var stores = await database.StoreGrants.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => x.StoreId).ToArrayAsync(cancellationToken);
        return new(user.Id, user.Email ?? "", user.AccountType, permissions, stores, user.AllStores);
    }
}
