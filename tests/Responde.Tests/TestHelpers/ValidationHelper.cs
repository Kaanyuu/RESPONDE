using System.ComponentModel.DataAnnotations;

namespace Responde.Tests.TestHelpers;

// Runs the [Required] / [StringLength] / [RegularExpression] attributes on a model,
// the same rules the form uses, without needing a web server.
public static class ValidationHelper
{
    public static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    public static bool HasErrorFor(this IEnumerable<ValidationResult> results, string memberName) =>
        results.Any(r => r.MemberNames.Contains(memberName));
}