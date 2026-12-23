using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Data;

public class StockDbContext(DbContextOptions<StockDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Name).HasMaxLength(Product.MaxNameLength);
            product.Property(p => p.Sku).HasMaxLength(Product.MaxSkuLength);
            product.HasIndex(p => p.Sku).IsUnique();

            // The API already refuses these. The constraints hold even if a future bug does not.
            product.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Products_Quantity", "Quantity >= 0");
                t.HasCheckConstraint("CK_Products_ReorderLevel", "ReorderLevel >= 0");
            });
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Username).HasMaxLength(User.MaxUsernameLength);
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(10);
            user.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<StockMovement>(movement =>
        {
            movement.Property(m => m.Type).HasConversion<string>().HasMaxLength(3);
            movement.Property(m => m.Note).HasMaxLength(StockMovement.MaxNoteLength);

            // SQLite does not store the time zone, so mark the value as UTC when it is read back.
            movement.Property(m => m.CreatedAt)
                .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

            movement.HasOne<Product>()
                .WithMany()
                .HasForeignKey(m => m.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            movement.ToTable(t => t.HasCheckConstraint("CK_StockMovements_Quantity", "Quantity > 0"));
        });
    }
}
