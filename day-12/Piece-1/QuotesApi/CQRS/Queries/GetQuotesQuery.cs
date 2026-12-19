using MediatR;

public record GetQuotesQuery()
    : IRequest<List<QuoteReadModel>>;