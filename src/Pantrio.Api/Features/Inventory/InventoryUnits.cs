namespace Pantrio.Api.Features.Inventory;

public static class InventoryUnits
{
    private static readonly string[] SupportedExpirationKinds = ["useBy", "bestBefore", "unknown"];

    public static bool IsExpirationKind(string value) =>
        SupportedExpirationKinds.Contains(value, StringComparer.Ordinal);
}
