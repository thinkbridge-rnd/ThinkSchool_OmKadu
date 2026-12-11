using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuotesApi.Data;

/// <summary>
/// Used ONLY by `dotnet ef` (migrations add / script). It lets the tool build the DbContext without
/// starting the whole web app, which would demand JWT secrets. The server in this string is never
/// contacted when generating migrations.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<QuotesDbContext>
{
    public QuotesDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<QuotesDbContext>()
            .UseSqlServer("Server=(local);Database=QuotesDesignTime;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}
