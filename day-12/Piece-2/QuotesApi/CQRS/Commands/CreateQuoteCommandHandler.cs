using MediatR;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

public class CreateQuoteCommandHandler
    : IRequestHandler<CreateQuoteCommand, int>
{
    private readonly QuotesDbContext _context;

    public CreateQuoteCommandHandler(QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(
        CreateQuoteCommand request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Text) ||
            request.Text.Length > 1000)
        {
            throw new ArgumentException("Invalid quote text");
        }

        var authorExists = await _context.Authors
            .AnyAsync(a => a.Id == request.AuthorId, ct);

        if (!authorExists)
            throw new ArgumentException("Author not found");

        var quote = new Quote
        {
            AuthorId = request.AuthorId,
            Text = request.Text,
            CreatedAt = DateTime.UtcNow,
            OwnerId = request.OwnerId
        };

        _context.Quotes.Add(quote);

        await _context.SaveChangesAsync(ct);

        return quote.Id;
    }
}