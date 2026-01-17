using Bank.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bank.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<User> Users => Set<User>();
    public DbSet<BankAccount> Accounts => Set<BankAccount>();
    public DbSet<AccountTransaction> Transactions => Set<AccountTransaction>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // table-neri hamar arandzin ConfigurationModel-ner sarqi u columner@ u indexner@ @ndex define ara

        modelBuilder.Entity<RefreshToken>()
            .HasIndex(x => x.TokenHash)
            .IsUnique();

        modelBuilder.Entity<RefreshToken>()
            .HasIndex(x => x.UserId);

        modelBuilder.Entity<IdempotencyRecord>()
            .HasIndex(x => new { x.UserId, x.Key })
            .IsUnique();


        modelBuilder.Entity<User>()
            .HasIndex(x => x.Email)
            .IsUnique();

        modelBuilder.Entity<BankAccount>()
            .HasIndex(x => x.Iban)
            .IsUnique();

        modelBuilder.Entity<BankAccount>()
            .Property(x => x.BalanceCents)
            .HasDefaultValue(0);

        // ✅ optimistic concurrency
        modelBuilder.Entity<BankAccount>()
            .Property(x => x.RowVersion)
            .IsRowVersion();

        base.OnModelCreating(modelBuilder);
    }

}
