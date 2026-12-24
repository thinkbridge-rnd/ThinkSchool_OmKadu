
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.DTOs;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class QuoteRepository : IQuoteRepository
{
    private readonly QuotesDbContext _context;
    private readonly ILogger<QuoteRepository> _logger;

    public QuoteRepository(
        QuotesDbContext context,
        ILogger<QuoteRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    //fast endpoint Piece-2
    public async Task<List<AuthorWithQuotes>> Fast( //task=promise
           CancellationToken cancellationToken)
    {
        var authors = await _context.Authors //retrieving all authors
                    .AsNoTracking()
                    .OrderBy(a => a.Name)
                    .ThenBy(a => a.Id) //is authorName isw same than order by Id
                    .Take(100)
                    .ToListAsync(cancellationToken);

        var authorIds = authors  // Stores IDs of the selected 100 authors
            .Select(a => a.Id)
            .ToList();

        var quotes = await _context.Quotes
            .AsNoTracking()
            .Where(q => authorIds.Contains(q.AuthorId)) //	Filters quotes belonging to those authors
            .ToListAsync(cancellationToken);

        var quotesByAuthor = quotes.ToLookup(q => q.AuthorId); //Groups quotes by AuthorId in memory

        var result = new List<AuthorWithQuotes>();

        foreach (var author in authors)
        {
            result.Add(new AuthorWithQuotes(
                author.Name,
                quotesByAuthor[author.Id] //Retrieves quotes belonging to a particular author
                    .Select(q => new QuoteResponse(
                        q.Id,
                        author.Name,
                        q.Text,
                        q.CreatedAt,
                        q.OwnerId))
                    .ToList()));
        }
        return result;
    }

    //slow endpoint Piece-1
    public async Task<List<AuthorWithQuotes>> Slow( //task=promise
       CancellationToken cancellationToken)
    {
        var authors = await _context.Authors
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .Take(100)
            .ToListAsync(cancellationToken);

        var result = new List<AuthorWithQuotes>();

        foreach (var author in authors) // N+1: one query per author
        {
            var query = _context.Quotes
                    .AsNoTracking()
                    .Where(q => q.AuthorId == author.Id);

            Console.WriteLine(query.ToQueryString());

            var quotes = await query.ToListAsync(cancellationToken);

            result.Add(new AuthorWithQuotes(
                author.Name,
                quotes.Select(q => new QuoteResponse(q.Id, author.Name, q.Text, q.CreatedAt, q.OwnerId)).ToList()));
        }
        return result;
    }
    public async Task<List<Quote>> GetAllAsync(
        int page,
        int size,
        CancellationToken cancellationToken)
    {
        return await _context.Quotes
            .AsNoTracking()
            .Include(q => q.Author) // INNER JOIN Authors
            .OrderByDescending(q => q.Id) // DESC for frontend to show recently added quotes
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    public async Task<Quote?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken)
    {
        return await _context.Quotes
            .AsNoTracking()
            .Include(q => q.Author)
            .FirstOrDefaultAsync(
                q => q.Id == id,
                cancellationToken);
    }

    public async Task<Quote> AddAsync(
        Quote quote,
        CancellationToken cancellationToken)
    {
        // Reuse the author row if the name exists already (collation makes this case-insensitive).
        var name = quote.Author.Name;
        var author = await _context.Authors
            .FirstOrDefaultAsync(a => a.Name == name, cancellationToken);
        if (author is not null)
        {
            quote.Author = author;
        }

        await _context.Quotes.AddAsync(
            quote,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created quote {QuoteId} for user {UserId}",
            quote.Id,
            quote.OwnerId);

        return quote;
    }

    // A CTE cannot be written in LINQ, so this is raw SQL mapped straight onto a DTO.
    public async Task<List<AuthorSummary>> GetAuthorSummariesAsync(
        CancellationToken cancellationToken)
    {
        return await _context.Database
            .SqlQueryRaw<AuthorSummary>(AuthorSummarySql)
            .ToListAsync(cancellationToken);
    }

    private const string AuthorSummarySql = """
        WITH QuoteCounts AS (
            SELECT AuthorId, COUNT(*) AS QuoteCount
            FROM Quotes
            GROUP BY AuthorId
        ),
        RankedQuotes AS (
            SELECT Id, AuthorId, [Text], CreatedAt,
                   ROW_NUMBER() OVER (PARTITION BY AuthorId ORDER BY CreatedAt DESC, Id DESC) AS rn
            FROM Quotes
        )
        SELECT a.Id AS AuthorId,
               a.Name AS Author,
               COALESCE(c.QuoteCount, 0) AS QuoteCount,
               r.Id AS LatestQuoteId,
               r.[Text] AS LatestQuoteText,
               r.CreatedAt AS LatestQuoteAt
        FROM Authors a
        LEFT JOIN QuoteCounts c ON c.AuthorId = a.Id
        LEFT JOIN RankedQuotes r ON r.AuthorId = a.Id AND r.rn = 1
        ORDER BY QuoteCount DESC, Author
        """;

    public async Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var quote = await _context.Quotes
            .FirstOrDefaultAsync(
                q => q.Id == id,
                cancellationToken);

        if (quote is null)
        {
            return false;
        }

        _context.Quotes.Remove(quote);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Deleted quote with ID {QuoteId}",
            id);

        return true;
    }
}
