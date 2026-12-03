using Microsoft.EntityFrameworkCore;

namespace Payments.Core.Data;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public DbSet<Credit> Credits => Set<Credit>();
    public DbSet<Processed> Processed => Set<Processed>();
    public DbSet<SentPayment> SentPayments => Set<SentPayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Credit>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.AccountId).HasMaxLength(64);
            e.Property(c => c.Amount).HasPrecision(18, 2);
            // Deliberately NOT unique on PaymentId: the ledger itself does not stop a double
            // credit. Only the Processed table does, and only if the handler uses it properly.
            e.HasIndex(c => c.AccountId);
            e.HasIndex(c => c.PaymentId);
        });

        modelBuilder.Entity<Processed>(e =>
        {
            e.HasKey(p => p.Key);
            e.Property(p => p.Key).HasMaxLength(128);
        });

        modelBuilder.Entity<SentPayment>(e =>
        {
            e.HasKey(s => s.PaymentId);
            e.Property(s => s.AccountId).HasMaxLength(64);
            e.Property(s => s.Amount).HasPrecision(18, 2);
        });
    }
}
