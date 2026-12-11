// DbContext is the bridge between C# application and database.
using Microsoft.EntityFrameworkCore;
using QuotesApi.Models;

namespace QuotesApi.Data;

public class QuotesDbContext : DbContext
{
    public QuotesDbContext(DbContextOptions<QuotesDbContext> options) //DI base=DbContextOptions
        : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(user => user.Email)
                // Case-insensitive, accent-sensitive. Explicit (not left to the server default) so
                // "Alice@x.com" and "alice@x.com" can never be two accounts, on any server.
                .UseCollation("SQL_Latin1_General_CP1_CI_AS")
                // SQL Server cannot put a unique index on nvarchar(max); 254 is the max email length.
                .HasMaxLength(254)
                .IsRequired();

            entity.Property(user => user.PasswordHash)
                .IsRequired();

            entity.HasIndex(user => user.Email)
                .IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(token => token.TokenHash);

            entity.Property(token => token.TokenHash)
                .HasColumnName("Token")
                .HasMaxLength(64)
                .IsRequired();

            entity.Property(token => token.ReplacedByTokenHash)
                .HasColumnName("ReplacedByToken")
                .HasMaxLength(64);

            entity.Property(token => token.ExpiresAt)
                .HasConversion(
                    expiresAt => expiresAt.ToUnixTimeMilliseconds(),
                    unixTime => DateTimeOffset.FromUnixTimeMilliseconds(unixTime))
                .IsRequired();

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(token => token.UserId);
            entity.HasIndex(token => token.FamilyId);
        });
    }
}
