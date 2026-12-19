using MediatR;

//This command contains the information required to create a quote and returns its generated ID.
public record CreateQuoteCommand(
    int AuthorId,
    string Text,
    string OwnerId
) : IRequest<int>;