using System.ComponentModel.DataAnnotations;
using QuotesApi.Models;

public record CreateQuoteCqrsRequest(


     [Required(ErrorMessage = "AuthorId is required.")]
    int AuthorId,

     [Required(ErrorMessage = "Quote text is required.")]
    [StringLength(Quote.TextMaxLength, MinimumLength = Quote.TextMinLength)]
    string Text,

    [Required(ErrorMessage = "OwnerId is required.")]
    string OwnerId
);