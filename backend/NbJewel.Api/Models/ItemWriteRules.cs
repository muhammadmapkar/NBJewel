// Role: The one place that validates an item before it is saved. Both the sample
// and SQL repositories call it, so the two cannot drift apart. Net weight is
// always gross minus stone: any NetWt a client sends is ignored. A stone weight
// above the gross weight is refused with a validation error (HTTP 400).
// Length and range limits match the columns in docs/item_catalog_schema.sql (assumed).

namespace NbJewel.Api.Models;

// The cleaned values that are safe to store. NetWt is computed, never taken from the client.
public sealed record ValidItem(string Code, string Name, decimal GrossWt, decimal StoneWt, decimal NetWt, string MakingType, decimal MakingValue, string? Huid, string? ImageUrl, StorefrontMetadata? Storefront = null, decimal StoneValue = 0, decimal VatPercent = 0);

public static class ItemWriteRules
{
    // Making types the API accepts, in the spelling the API returns.
    public static readonly IReadOnlyList<string> MakingTypes = ["perGram", "percent", "flat"];

    public static ValidItem Validate(string? code, string? name, decimal grossWt, decimal stoneWt, string? makingType, decimal makingValue, string? huid, string? imageUrl, StorefrontMetadata? storefront = null, decimal stoneValue = 0, decimal vatPercent = 0)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainValidationException("Item code is required.");
        if (code.Length > 30) throw new DomainValidationException("Item code can be at most 30 characters.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Item name is required.");
        if (name.Length > 200) throw new DomainValidationException("Item name can be at most 200 characters.");
        if (huid is { Length: > 20 }) throw new DomainValidationException("HUID can be at most 20 characters.");
        if (imageUrl is { Length: > 500 }) throw new DomainValidationException("Image URL can be at most 500 characters.");

        // The database stores weights with 3 decimals and the making value with 2. Round the same way here.
        var gross = Math.Round(grossWt, 3, MidpointRounding.AwayFromZero);
        var stone = Math.Round(stoneWt, 3, MidpointRounding.AwayFromZero);
        if (gross <= 0) throw new DomainValidationException("Gross weight must be greater than 0.");
        if (gross > 9_999_999.999m) throw new DomainValidationException("Gross weight is too large.");
        if (stone < 0) throw new DomainValidationException("Stone weight cannot be negative.");
        if (stone > gross) throw new DomainValidationException("Stone weight cannot be greater than gross weight.");

        var making = MakingTypes.FirstOrDefault(x => x.Equals(makingType?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainValidationException($"Unsupported making type '{makingType}'. Allowed: {string.Join(", ", MakingTypes)}.");
        var value = Math.Round(makingValue, 2, MidpointRounding.AwayFromZero);
        if (value < 0) throw new DomainValidationException("Making value cannot be negative.");
        if (value > 99_999_999.99m) throw new DomainValidationException("Making value is too large.");

        if (stoneValue < 0 || stoneValue > 9_999_999_999.99m)
            throw new DomainValidationException("Stone value must be between 0 and 9999999999.99.");
        if (vatPercent < 0 || vatPercent > 100)
            throw new DomainValidationException("VAT percentage must be between 0 and 100.");
        return new ValidItem(code, name, gross, stone, gross - stone, making, value, huid, imageUrl,
            ValidateStorefront(storefront), Math.Round(stoneValue, 2, MidpointRounding.AwayFromZero),
            Math.Round(vatPercent, 2, MidpointRounding.AwayFromZero));
    }

    // Assumed display-copy limits keep the optional JSON small and identical on both providers.
    public static StorefrontMetadata? ValidateStorefront(StorefrontMetadata? value)
    {
        if (value is null) return null;
        if (string.IsNullOrWhiteSpace(value.Description))
            throw new DomainValidationException("Storefront description is required when metadata is supplied.");
        if (value.Badge is not (null or "new" or "bestseller"))
            throw new DomainValidationException("Storefront badge must be new, bestseller, or null.");
        if (value.Popularity < 0)
            throw new DomainValidationException("Storefront popularity cannot be negative.");
        return value with
        {
            Note = Text(value.Note, 200, "note"),
            Description = Text(value.Description, 4000, "description"),
            Collection = Text(value.Collection, 100, "collection"),
            Size = Text(value.Size, 100, "size"),
            Occasions = Labels(value.Occasions, "occasions"),
            Stones = Labels(value.Stones, "stones")
        };
    }

    // Shared by both repositories so a staff-entered rate is accepted or refused the same way everywhere.
    // "today" is passed in (UTC date); one extra day is allowed so a Gulf-time morning is not "the future".
    public static (decimal Rate, DateOnly Date) ValidateRate(decimal rate, DateOnly? date, DateOnly today, DateOnly? latest)
    {
        var value = Math.Round(rate, 2, MidpointRounding.AwayFromZero); // column is DECIMAL(12,2)
        if (value <= 0) throw new DomainValidationException("Rate per gram must be greater than 0.");
        if (value > 100_000m) throw new DomainValidationException("Rate per gram is too large.");
        var effective = date ?? today;
        if (effective > today.AddDays(1)) throw new DomainValidationException("The rate date cannot be in the future.");
        // An older date would never become the latest rate, so staff would see no change. Refuse instead of hiding it.
        if (latest is { } last && effective < last)
            throw new DomainValidationException($"A rate dated {last:yyyy-MM-dd} is already recorded. Use that date or a later one.");
        return (value, effective);
    }

    private static string Text(string? value, int limit, string field)
    {
        if (value is { Length: var length } && length > limit)
            throw new DomainValidationException($"Storefront {field} can be at most {limit} characters.");
        return value?.Trim() ?? "";
    }

    private static string[] Labels(string[]? values, string field)
    {
        if (values is null || values.Length > 16 || values.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100))
            throw new DomainValidationException($"Storefront {field} must contain at most 16 nonempty labels of at most 100 characters.");
        return values.Select(x => x.Trim()).ToArray();
    }
}
