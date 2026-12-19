using MediatR;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

public class GetQuotesQueryHandler
    : IRequestHandler<GetQuotesQuery, List<QuoteReadModel>>
{
    private readonly QuotesDbContext _context;

    public GetQuotesQueryHandler(QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<List<QuoteReadModel>> Handle(
    GetQuotesQuery request,
    CancellationToken ct)
    {
        return await _context.Quotes
            .AsNoTracking()
            .Join(
                _context.Authors,
                q => q.AuthorId,
                a => a.Id,
                (q, a) => new { Quote = q, Author = a })
            .OrderBy(x => x.Quote.Id)
            .Take(100)
            .Select(x => new QuoteReadModel(
                x.Quote.Id,
                x.Author.Name,
                x.Quote.Text,
                x.Quote.CreatedAt))
            .ToListAsync(ct);
    }
}