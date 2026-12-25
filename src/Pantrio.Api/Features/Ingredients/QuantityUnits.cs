using System.Globalization;
using System.Text.RegularExpressions;

namespace Pantrio.Api.Features.Ingredients;

public static partial class QuantityUnits
{
    public const decimal MaxCanonicalQuantity = 999_999_999_999.999999m;

    public static readonly string[] SupportedUnits = ["g", "kg", "ml", "l", "tsp", "tbsp", "piece", "slice", "can", "package"];

    public static bool TryParseQuantity(string? value, out decimal quantity)
    {
        quantity = 0;
        if (value is null || !QuantityPattern().IsMatch(value))
        {
            return false;
        }

        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) ||
            parsed <= 0)
        {
            return false;
        }

        quantity = parsed;
        return true;
    }

    public static bool TryGetConversion(string? unit, out string canonicalUnit, out decimal factor)
    {
        switch (unit)
        {
            case "g":
                canonicalUnit = "g";
                factor = 1m;
                return true;
            case "kg":
                canonicalUnit = "g";
                factor = 1000m;
                return true;
            case "ml":
                canonicalUnit = "ml";
                factor = 1m;
                return true;
            case "l":
                canonicalUnit = "ml";
                factor = 1000m;
                return true;
            case "tsp":
                canonicalUnit = "ml";
                factor = 5m;
                return true;
            case "tbsp":
                canonicalUnit = "ml";
                factor = 15m;
                return true;
            case "piece":
            case "slice":
            case "can":
            case "package":
                canonicalUnit = unit;
                factor = 1m;
                return true;
            default:
                canonicalUnit = string.Empty;
                factor = 0m;
                return false;
        }
    }

    public static string FormatQuantity(decimal quantity) =>
        quantity.ToString("0.000000", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\d+(?:\.\d{1,6})?$", RegexOptions.CultureInvariant)]
    private static partial Regex QuantityPattern();
}
