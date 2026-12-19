using MediatR;

public record GetQuotesDapperQuery()
    : IRequest<List<QuoteReadModel>>;