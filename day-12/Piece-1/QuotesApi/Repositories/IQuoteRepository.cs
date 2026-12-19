
using QuotesApi.DTOs;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public interface IQuoteRepository
{


    Task<List<AuthorWithQuotes>> Fast( //task=promise
       CancellationToken cancellationToken);
    Task<List<AuthorWithQuotes>> Slow( //task=promise
       CancellationToken cancellationToken);
    Task<List<Quote>> GetAllAsync( //task=promise
        int page,
        int size,
        CancellationToken cancellationToken);

    Task<Quote?> GetByIdAsync( //?=result can be null
        int id,
        CancellationToken cancellationToken);

    Task<Quote> AddAsync(
        Quote quote,
        CancellationToken cancellationToken);

    Task<List<AuthorSummary>> GetAuthorSummariesAsync(
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken);
}
