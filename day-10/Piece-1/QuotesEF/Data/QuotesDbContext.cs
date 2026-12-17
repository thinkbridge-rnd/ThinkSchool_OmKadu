using Microsoft.EntityFrameworkCore;
using QuotesEF.Models;

namespace QuotesEF.Data;

public class QuotesDbContext : DbContext
{
    public QuotesDbContext(DbContextOptions<QuotesDbContext> options) //DI base=DbContextOptions
        : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();
}
