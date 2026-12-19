using Dapper;
using MediatR;
using QuotesApi.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

public class GetQuotesDapperQueryHandler
    : IRequestHandler<GetQuotesDapperQuery,
        List<QuoteReadModel>>
{
    private readonly QuotesDbContext _context;

    public GetQuotesDapperQueryHandler(
        QuotesDbContext context)
    {
        _context = context;
    }

    public async Task<List<QuoteReadModel>> Handle(
        GetQuotesDapperQuery request,
        CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (@Count)
                q.Id,
                a.Name AS AuthorName,
                q.Text,
                q.CreatedAt
            FROM Quotes q
            INNER JOIN Authors a
                ON q.AuthorId = a.Id
            ORDER BY q.Id;
            """;



        var connection = _context.Database.GetDbConnection();

        var command = new CommandDefinition(
            sql,
            new { Count = 100 },
            cancellationToken: ct);

        var quotes = await connection
            .QueryAsync<QuoteReadModel>(command);

        return quotes.ToList();
    }
}