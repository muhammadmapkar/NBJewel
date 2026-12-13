// Role: Data shapes for the virtual try-on jewelry feature (separate from the ERP item catalog
// and from the chatbot). A JewelryItem is one uploaded 2D image with a name, a type
// (earring, necklace or ring) and an Active flag. ImageUrl is relative to the API address.

namespace NbJewel.Api.Jewelry;

public static class JewelryTypes
{
    public const string Earring = "earring";
    public const string Necklace = "necklace";
    public const string Ring = "ring";
    public static readonly IReadOnlyList<string> All = [Earring, Necklace, Ring];

    // Retain historical records while limiting customer previews and new uploads to supported pieces.
    public static bool IsCustomerVisible(string type) => type is Earring or Necklace;

    // Returns the canonical lower case type, or null when the value is not a known type.
    public static string? Resolve(string? value)
    {
        var trimmed = value?.Trim().ToLowerInvariant();
        return trimmed is not null && All.Contains(trimmed) ? trimmed : null;
    }
}
