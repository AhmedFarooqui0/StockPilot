using Microsoft.EntityFrameworkCore;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Data;

public class AppDbContext : DbContext
{
    private readonly ITenantProvider _tenant;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider tenant) : base(options)
        => _tenant = tenant;

    /// <summary>Read by the global query filters below. One database, many shops.</summary>
    public int CurrentTenantId => _tenant.TenantId;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    // DbSet list mein add karein:
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerLedgerEntry> CustomerLedgerEntries => Set<CustomerLedgerEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
        => b.Properties<decimal>().HavePrecision(12, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Product>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<StockMovement>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<Sale>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<SaleItem>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<Supplier>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<Purchase>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<PurchaseItem>().HasQueryFilter(e => e.TenantId == CurrentTenantId);

        b.Entity<AppUser>().HasIndex(u => u.Email).IsUnique();
        b.Entity<Product>().HasIndex(p => new { p.TenantId, p.Sku }).IsUnique();
        b.Entity<Product>().HasIndex(p => new { p.TenantId, p.Barcode });
        b.Entity<Sale>().HasIndex(s => new { s.TenantId, s.ClientId }).IsUnique();
        b.Entity<Sale>().HasIndex(s => new { s.TenantId, s.InvoiceSeq }).IsUnique();
        b.Entity<Supplier>().HasIndex(s => new { s.TenantId, s.Name });
        b.Entity<Purchase>().HasIndex(p => new { p.TenantId, p.PurchaseDate });
        // OnModelCreating ke andar add karein:
        b.Entity<Customer>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<CustomerLedgerEntry>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        b.Entity<Customer>().HasIndex(c => new { c.TenantId, c.Name });
        b.Entity<Customer>().HasIndex(c => new { c.TenantId, c.Phone });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        StampTenant();
        return base.SaveChangesAsync(ct);
    }

    public override int SaveChanges()
    {
        StampTenant();
        return base.SaveChanges();
    }

    private void StampTenant()
    {
        foreach (var e in ChangeTracker.Entries<ITenantEntity>()
                     .Where(e => e.State == EntityState.Added && e.Entity.TenantId == 0))
            e.Entity.TenantId = CurrentTenantId;
    }
    
}