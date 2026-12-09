using System.ComponentModel.DataAnnotations;

namespace Quotes.Tests.Unit.Support;

public static class Validation
{
    /// <summary>Runs DataAnnotations exactly like the API endpoints do and returns the failures.</summary>
    public static List<ValidationResult> Run(object instance)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            instance,
            new ValidationContext(instance),
            results,
            validateAllProperties: true);
        return results;
    }
}
