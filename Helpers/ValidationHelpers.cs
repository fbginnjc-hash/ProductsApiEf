using System.ComponentModel.DataAnnotations;
using ProductsApiEf.Models;

namespace ProductsApiEf.Helpers;

public static class ValidationHelpers
{
    public static IResult? ValidateProduct(Product product)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(product);

        bool isValid = Validator.TryValidateObject(product, context, results, validateAllProperties: true);

        if (isValid)
        {
            return null; // no problems
        }

        // Build a dictionary like: { "Name": ["Name is required"], "Price": ["Price must be > 0"] }
        var errors = results
            .GroupBy(r => r.MemberNames.FirstOrDefault() ?? string.Empty)
            .ToDictionary(
                g => g.Key,
                g => g.Select(r => r.ErrorMessage ?? "Invalid value").ToArray()
            );

        return Results.ValidationProblem(errors);
    }
}
