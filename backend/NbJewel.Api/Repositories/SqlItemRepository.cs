// Role: SQL Server implementation of IItemRepository, using the tables in
// docs/item_catalog_schema.sql. Every query is fixed text with @parameters (no
// free SQL, no values pasted into SQL). It is only used when Repository:Provider
// is "Sql". All table and column names are assumed. It must behave like
// SampleItemRepository: same validation (ItemWriteRules), same ordering (by id),
// same computed net weight (the database column NetWeightG = gross - stone).

using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using NbJewel.Api.Models;

namespace NbJewel.Api.Repositories;

public sealed class SqlItemRepository(string connectionString) : IItemRepository
{
    private static readonly JsonSerializerOptions StorefrontJson = new(JsonSerializerDefaults.Web);

    private const string ItemSelect = """
        SELECT i.ItemId, i.ItemCode, i.Name, i.CategoryId,
               ISNULL(i.DesignId, 0) AS DesignId, ISNULL(d.DesignCode, N'') AS DesignCode,
               m.Name AS MetalType, p.Label AS Purity,
               i.GrossWeightG, i.NetWeightG, i.StoneWeightG, i.MakingType, i.MakingValue,
               i.HuidNumber, i.Status, img.Url AS ImageUrl, i.StorefrontJson, i.StoneCharge, i.VatPercent
        FROM dbo.Item i
        JOIN dbo.Purity p ON p.PurityId = i.PurityId
        JOIN dbo.Metal m ON m.MetalId = p.MetalId
        LEFT JOIN dbo.Design d ON d.DesignId = i.DesignId
        LEFT JOIN dbo.ItemImage img ON img.ItemId = i.ItemId AND img.IsPrimary = 1
        """;

    // Stock is kept per item, optional variant and store. Rows with no variant sort first, like the sample repository.
    private const string StockSelect = "SELECT s.ItemId, s.VariantId, s.StoreId, s.Quantity, s.Reserved FROM dbo.StockByStore s";

    public async Task<PagedResult<Item>> SearchItemsAsync(string? search, int? categoryId, string? metal, string? purity, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var where = new List<string>();
        var parameters = new List<SqlParameter>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Add("(i.Name LIKE @search ESCAPE '\\' OR i.ItemCode LIKE @search ESCAPE '\\' OR d.DesignCode LIKE @search ESCAPE '\\')");
            parameters.Add(new("@search", $"%{EscapeLike(search)}%"));
        }
        if (categoryId.HasValue) { where.Add("i.CategoryId = @category"); parameters.Add(new("@category", categoryId.Value)); }
        if (!string.IsNullOrWhiteSpace(metal)) { where.Add("m.Name = @metal"); parameters.Add(new("@metal", metal)); }
        if (!string.IsNullOrWhiteSpace(purity)) { where.Add("p.Label = @purity"); parameters.Add(new("@purity", purity)); }
        if (!string.IsNullOrWhiteSpace(status)) { where.Add("i.Status = @status"); parameters.Add(new("@status", status)); }
        var clause = where.Count == 0 ? "" : " WHERE " + string.Join(" AND ", where); // only fixed text from the lines above, values stay in parameters

        await using var connection = await OpenAsync(cancellationToken);
        var total = await ScalarAsync<int>(connection, null, "SELECT COUNT(*) FROM dbo.Item i JOIN dbo.Purity p ON p.PurityId = i.PurityId JOIN dbo.Metal m ON m.MetalId = p.MetalId LEFT JOIN dbo.Design d ON d.DesignId = i.DesignId" + clause, Clone(parameters), cancellationToken);

        parameters.Add(new("@skip", (page - 1) * pageSize));
        parameters.Add(new("@take", pageSize));
        var rows = await QueryAsync(connection, null, ItemSelect + clause + " ORDER BY i.ItemId OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY", parameters, ReadItem, cancellationToken);
        return new PagedResult<Item>(rows, page, pageSize, total);
    }

    public async Task<Item?> GetItemAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await GetItemAsync(connection, null, id, cancellationToken);
    }

    public async Task<IReadOnlyList<StockRecord>> GetStockAsync(int itemId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryAsync(connection, null, StockSelect + " WHERE s.ItemId = @itemId ORDER BY ISNULL(s.VariantId, 0), s.StoreId", [new("@itemId", itemId)], ReadStock, cancellationToken);
    }

    // One query per chunk of item ids instead of one per item. Only generated parameter names are concatenated into the SQL; ids are always parameters.
    public async Task<IReadOnlyList<StockRecord>> GetStockForItemsAsync(IReadOnlyCollection<int> itemIds, CancellationToken cancellationToken)
    {
        var rows = new List<StockRecord>();
        var ids = itemIds.Distinct().ToArray();
        if (ids.Length == 0) return rows;
        await using var connection = await OpenAsync(cancellationToken);
        foreach (var chunk in ids.Chunk(500))
        {
            var names = chunk.Select((_, i) => "@i" + i).ToArray();
            var parameters = chunk.Select((id, i) => new SqlParameter("@i" + i, id)).ToList();
            rows.AddRange(await QueryAsync(connection, null, StockSelect + " WHERE s.ItemId IN (" + string.Join(",", names) + ") ORDER BY s.ItemId, ISNULL(s.VariantId, 0), s.StoreId", parameters, ReadStock, cancellationToken));
        }
        return rows;
    }

    // Low means on hand minus reserved is below the threshold, the same rule as the sample repository.
    public async Task<IReadOnlyList<StockRecord>> GetLowStockAsync(int threshold, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryAsync(connection, null, StockSelect + " WHERE s.Quantity - s.Reserved < @threshold ORDER BY s.ItemId, ISNULL(s.VariantId, 0), s.StoreId", [new("@threshold", threshold)], ReadStock, cancellationToken);
    }

    public async Task<IReadOnlyList<ItemVariant>> GetVariantsAsync(int itemId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await GetVariantsAsync(connection, null, itemId, cancellationToken);
    }

    public async Task<ItemPrice?> GetPriceAsync(int itemId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var item = await GetItemAsync(connection, null, itemId, cancellationToken);
        if (item is null) return null;
        var history = await QueryAsync(connection, null, """
            SELECT TOP (2) r.RateId, m.Name, p.Label, r.RatePerGram, r.Currency, r.EffectiveAt
            FROM dbo.MetalRate r JOIN dbo.Purity p ON p.PurityId = r.PurityId
            JOIN dbo.Metal m ON m.MetalId = p.MetalId
            WHERE m.Name = @metal AND p.Label = @purity
            ORDER BY r.EffectiveAt DESC, r.RateId DESC
            """, [new("@metal", item.MetalType), new("@purity", item.Purity)],
            r => new MetalRate { Id = r.GetInt32(0), MetalType = r.GetString(1), Purity = r.GetString(2),
                RatePerGram = r.GetDecimal(3), Currency = r.GetString(4), EffectiveDate = DateOnly.FromDateTime(r.GetDateTime(5)) }, cancellationToken);
        return history.Count == 0 ? null : ItemPricing.Calculate(item, history[0], history.ElementAtOrDefault(1));
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryAsync(connection, null, "SELECT CategoryId, Name, ParentId FROM dbo.Category ORDER BY CategoryId", [],
            r => new Category { Id = r.GetInt32(0), Name = r.GetString(1), ParentId = r.IsDBNull(2) ? null : r.GetInt32(2) }, cancellationToken);
    }

    public async Task<IReadOnlyList<Store>> GetStoresAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryAsync(connection, null, "SELECT StoreId, Name, City FROM dbo.Store ORDER BY StoreId", [],
            r => new Store { Id = r.GetInt32(0), Name = r.GetString(1), City = r.IsDBNull(2) ? "" : r.GetString(2) }, cancellationToken);
    }

    public async Task<IReadOnlyList<Design>> GetDesignsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryAsync(connection, null, "SELECT DesignId, DesignCode, Name FROM dbo.Design ORDER BY DesignId", [],
            r => new Design { DesignId = r.GetInt32(0), DesignCode = r.GetString(1), Name = r.GetString(2) }, cancellationToken);
    }

    public async Task<IReadOnlyList<MetalRate>> GetLatestRatesAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await GetLatestRatesAsync(connection, cancellationToken);
    }

    // Prepared, not executed here: inserts one row into dbo.MetalRate. Same checks as the Sample repository.
    public async Task<MetalRate> AddRateAsync(MetalRateRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var metal = request.MetalType?.Trim() ?? ""; var purity = request.Purity?.Trim() ?? "";
            var purityId = await FindPurityAsync(connection, transaction, metal, purity, cancellationToken);
            var latest = await QueryAsync(connection, transaction, "SELECT MAX(EffectiveAt) FROM dbo.MetalRate WHERE PurityId = @id", [new("@id", purityId)],
                r => r.IsDBNull(0) ? (DateOnly?)null : DateOnly.FromDateTime(r.GetDateTime(0)), cancellationToken);
            var (value, date) = ItemWriteRules.ValidateRate(request.RatePerGram, request.EffectiveDate, DateOnly.FromDateTime(DateTime.UtcNow), latest.FirstOrDefault());
            // Each shop database keeps its own currency (INR shops stay INR), like the Sample repository.
            var currency = (await QueryAsync(connection, transaction, "SELECT TOP (1) Currency FROM dbo.MetalRate ORDER BY RateId DESC", [],
                r => r.GetString(0), cancellationToken)).FirstOrDefault() ?? "AED";
            var id = await ScalarAsync<int>(connection, transaction, """
                INSERT dbo.MetalRate (PurityId, RatePerGram, Currency, EffectiveAt) OUTPUT INSERTED.RateId
                VALUES (@purity, @rate, @currency, @at)
                """, [new("@purity", purityId), new("@rate", value), new("@currency", currency), new("@at", date.ToDateTime(TimeOnly.MinValue))], cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new MetalRate { Id = id, MetalType = metal, Purity = purity, RatePerGram = value, Currency = currency, EffectiveDate = date };
        }
        catch (SqlException error) { throw Translate(error); }
    }

    public async Task<Item> CreateAsync(ItemCreateRequest request, CancellationToken cancellationToken)
    {
        var valid = ItemWriteRules.Validate(request.Code, request.Name, request.GrossWt, request.StoneWt, request.MakingType, request.MakingValue, request.Huid, request.ImageUrl, request.Storefront, request.StoneValue ?? 0, request.VatPercent ?? 0);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await EnsureLinksAsync(connection, transaction, request.DesignId, request.CategoryId, cancellationToken);
            var purityId = await FindPurityAsync(connection, transaction, request.MetalType, request.Purity, cancellationToken);
            // NetWeightG is a computed column (gross minus stone), so it is never written here.
            var id = await ScalarAsync<int>(connection, transaction, """
                INSERT dbo.Item (ItemCode, Name, CategoryId, DesignId, PurityId, HuidNumber, Status, GrossWeightG, StoneWeightG, MakingType, MakingValue, StorefrontJson, StoneCharge, VatPercent)
                OUTPUT INSERTED.ItemId
                VALUES (@code, @name, @category, @design, @purity, @huid, @status, @gross, @stone, @makingType, @makingValue, @storefront, @stoneValue, @vatPercent)
                """,
                [.. WriteParameters(valid, request.CategoryId, request.DesignId, purityId), new("@status", ItemStatusRules.Draft)],
                cancellationToken);
            await SetImageAsync(connection, transaction, id, valid.ImageUrl, cancellationToken);
            var item = await GetItemAsync(connection, transaction, id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return item!;
        }
        catch (SqlException ex) { throw Translate(ex); }
    }

    public async Task<Item?> UpdateAsync(int id, ItemUpdateRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var current = await GetItemAsync(connection, transaction, id, cancellationToken);
            if (current is null) return null;
            var valid = ItemWriteRules.Validate(request.Code, request.Name, request.GrossWt, request.StoneWt, request.MakingType, request.MakingValue, request.Huid, request.ImageUrl, request.Storefront, request.StoneValue ?? current.StoneValue, request.VatPercent ?? current.VatPercent);
            await EnsureLinksAsync(connection, transaction, request.DesignId, request.CategoryId, cancellationToken);
            var purityId = await FindPurityAsync(connection, transaction, request.MetalType, request.Purity, cancellationToken);
            // Status is not touched here. It only changes through UpdateStatusAsync.
            await ExecuteAsync(connection, transaction, """
                UPDATE dbo.Item
                SET ItemCode = @code, Name = @name, CategoryId = @category, DesignId = @design, PurityId = @purity,
                    HuidNumber = @huid, GrossWeightG = @gross, StoneWeightG = @stone,
                    MakingType = @makingType, MakingValue = @makingValue, StoneCharge = @stoneValue, VatPercent = @vatPercent,
                    StorefrontJson = COALESCE(@storefront, StorefrontJson), UpdatedAt = SYSUTCDATETIME()
                WHERE ItemId = @id
                """,
                [.. WriteParameters(valid, request.CategoryId, request.DesignId, purityId), new("@id", id)],
                cancellationToken);
            await SetImageAsync(connection, transaction, id, valid.ImageUrl, cancellationToken);
            var item = await GetItemAsync(connection, transaction, id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return item;
        }
        catch (SqlException ex) { throw Translate(ex); }
    }

    public async Task<Item?> UpdateStatusAsync(int id, string status, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        // UPDLOCK keeps two requests from moving the same item at the same time.
        var current = (await QueryAsync(connection, transaction, "SELECT Status FROM dbo.Item WITH (UPDLOCK, ROWLOCK) WHERE ItemId = @id", [new("@id", id)], r => r.GetString(0), cancellationToken)).FirstOrDefault();
        if (current is null) return null;
        var next = ItemStatusRules.Resolve(status);
        // Any known status is allowed. Choosing the current one writes nothing.
        if (!next.Equals(current, StringComparison.Ordinal))
            await ExecuteAsync(connection, transaction, "UPDATE dbo.Item SET Status = @status, UpdatedAt = SYSUTCDATETIME() WHERE ItemId = @id", [new("@status", next), new("@id", id)], cancellationToken);
        var item = await GetItemAsync(connection, transaction, id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return item;
    }

    public async Task<StockRecord?> AddStockAsync(int itemId, StockAddRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            if (await GetItemAsync(connection, transaction, itemId, cancellationToken) is null) return null;
            StockRules.EnsureQuantity(request.Quantity);
            if (await ScalarAsync<int>(connection, transaction, "SELECT COUNT(*) FROM dbo.Store WHERE StoreId = @store", [new("@store", request.StoreId)], cancellationToken) == 0)
                throw new DomainValidationException($"Store {request.StoreId} does not exist.");

            // Same rules as the sample repository: an item with variants needs one of its own variants, an item without variants takes none.
            var itemVariants = await GetVariantsAsync(connection, transaction, itemId, cancellationToken);
            if (itemVariants.Count > 0)
            {
                if (request.VariantId is null) throw new DomainValidationException("variantId is required for an item that has variants.");
                if (itemVariants.All(x => x.Id != request.VariantId)) throw new DomainValidationException($"Variant {request.VariantId} does not belong to item {itemId}.");
            }
            else if (request.VariantId is not null)
            {
                throw new DomainValidationException("This item has no variants, so variantId must be empty.");
            }

            // One statement adds to the row or creates it. VariantKey is the variant id, or 0 when there is no variant.
            var rows = await QueryAsync(connection, transaction, """
                MERGE dbo.StockByStore WITH (HOLDLOCK) AS t
                USING (SELECT @item AS ItemId, ISNULL(@variant, 0) AS VariantKey, @store AS StoreId) AS s
                  ON t.ItemId = s.ItemId AND t.VariantKey = s.VariantKey AND t.StoreId = s.StoreId
                WHEN MATCHED THEN UPDATE SET Quantity = t.Quantity + @qty
                WHEN NOT MATCHED THEN INSERT (ItemId, VariantId, StoreId, Quantity) VALUES (@item, @variant, @store, @qty)
                OUTPUT INSERTED.Quantity, INSERTED.Reserved;
                """,
                [new("@item", itemId), NullableInt("@variant", request.VariantId), new("@store", request.StoreId), new("@qty", request.Quantity)],
                r => (OnHand: r.GetInt32(0), Reserved: r.GetInt32(1)),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new StockRecord { ItemId = itemId, VariantId = request.VariantId, StoreId = request.StoreId, OnHand = rows[0].OnHand, Reserved = rows[0].Reserved };
        }
        catch (SqlException ex) { throw Translate(ex); }
    }

    // ---------- helpers ----------

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static async Task<Item?> GetItemAsync(SqlConnection connection, SqlTransaction? transaction, int id, CancellationToken cancellationToken) =>
        (await QueryAsync(connection, transaction, ItemSelect + " WHERE i.ItemId = @id", [new("@id", id)], ReadItem, cancellationToken)).FirstOrDefault();

    private static Task<IReadOnlyList<ItemVariant>> GetVariantsAsync(SqlConnection connection, SqlTransaction? transaction, int itemId, CancellationToken cancellationToken) =>
        QueryAsync(connection, transaction, "SELECT VariantId, ItemId, ISNULL(SizeLabel, N''), Sku, Color, PriceDelta FROM dbo.ItemVariant WHERE ItemId = @itemId ORDER BY VariantId", [new("@itemId", itemId)],
            r => new ItemVariant { Id = r.GetInt32(0), ItemId = r.GetInt32(1), Size = r.GetString(2), VariantCode = r.GetString(3), Color = r.GetString(4), PriceDelta = r.GetDecimal(5) },
            cancellationToken);

    // Latest rate per purity: newest EffectiveAt wins, the higher RateId wins a tie. Listed by RateId.
    private static Task<IReadOnlyList<MetalRate>> GetLatestRatesAsync(SqlConnection connection, CancellationToken cancellationToken) =>
        QueryAsync(connection, null, """
            SELECT r.RateId, m.Name, p.Label, r.RatePerGram, r.Currency, r.EffectiveAt
            FROM dbo.MetalRate r
            JOIN dbo.Purity p ON p.PurityId = r.PurityId
            JOIN dbo.Metal m ON m.MetalId = p.MetalId
            WHERE r.RateId = (SELECT TOP 1 r2.RateId FROM dbo.MetalRate r2 WHERE r2.PurityId = r.PurityId ORDER BY r2.EffectiveAt DESC, r2.RateId DESC)
            ORDER BY r.RateId
            """, [],
            r => new MetalRate { Id = r.GetInt32(0), MetalType = r.GetString(1), Purity = r.GetString(2), RatePerGram = r.GetDecimal(3), Currency = r.GetString(4), EffectiveDate = DateOnly.FromDateTime(r.GetDateTime(5)) },
            cancellationToken);

    private static StockRecord ReadStock(SqlDataReader r) => new() { ItemId = r.GetInt32(0), VariantId = r.IsDBNull(1) ? null : r.GetInt32(1), StoreId = r.GetInt32(2), OnHand = r.GetInt32(3), Reserved = r.GetInt32(4) };

    private static Item ReadItem(SqlDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Code = r.GetString(1),
        Name = r.GetString(2),
        CategoryId = r.GetInt32(3),
        DesignId = r.GetInt32(4),
        DesignCode = r.GetString(5),
        MetalType = r.GetString(6),
        Purity = r.GetString(7),
        GrossWt = r.GetDecimal(8),
        NetWt = r.GetDecimal(9),
        StoneWt = r.GetDecimal(10),
        MakingType = FromDbMakingType(r.GetString(11)),
        MakingValue = r.GetDecimal(12),
        Huid = r.IsDBNull(13) ? null : r.GetString(13),
        Status = r.GetString(14),
        ImageUrl = r.IsDBNull(15) ? null : r.GetString(15),
        Storefront = r.IsDBNull(16) ? null : JsonSerializer.Deserialize<StorefrontMetadata>(r.GetString(16), StorefrontJson),
        StoneValue = r.GetDecimal(17), VatPercent = r.GetDecimal(18)
    };

    // The API uses perGram, percent, flat. The schema uses PER_GRAM, PERCENT, FIXED.
    private static string FromDbMakingType(string value) => value switch { "PER_GRAM" => "perGram", "PERCENT" => "percent", "FIXED" => "flat", _ => value };

    private static SqlParameter[] WriteParameters(ValidItem v, int categoryId, int designId, int purityId) =>
    [
        new("@code", v.Code), new("@name", v.Name), new("@category", categoryId), new("@design", designId), new("@purity", purityId),
        new("@huid", (object?)v.Huid ?? DBNull.Value), new("@gross", v.GrossWt), new("@stone", v.StoneWt),
        new("@makingType", SqlDatabaseSetup.ToDbMakingType(v.MakingType)), new("@makingValue", v.MakingValue),
        new("@stoneValue", v.StoneValue), new("@vatPercent", v.VatPercent),
        new SqlParameter("@storefront", SqlDbType.NVarChar, -1)
        { Value = v.Storefront is null ? DBNull.Value : JsonSerializer.Serialize(v.Storefront, StorefrontJson) }
    ];

    // Keeps one primary image row per item: no URL removes it, a URL updates it or adds it.
    private static Task SetImageAsync(SqlConnection connection, SqlTransaction transaction, int itemId, string? imageUrl, CancellationToken cancellationToken) =>
        ExecuteAsync(connection, transaction, """
            IF @url IS NULL
                DELETE dbo.ItemImage WHERE ItemId = @item AND IsPrimary = 1;
            ELSE IF EXISTS (SELECT 1 FROM dbo.ItemImage WHERE ItemId = @item AND IsPrimary = 1)
                UPDATE dbo.ItemImage SET Url = @url WHERE ItemId = @item AND IsPrimary = 1;
            ELSE
                INSERT dbo.ItemImage (ItemId, Url, IsPrimary) VALUES (@item, @url, 1);
            """,
            [new("@item", itemId), new SqlParameter("@url", SqlDbType.NVarChar, 500) { Value = (object?)imageUrl ?? DBNull.Value }],
            cancellationToken);

    private static SqlParameter NullableInt(string name, int? value) => new SqlParameter(name, SqlDbType.Int) { Value = (object?)value ?? DBNull.Value };

    private static async Task EnsureLinksAsync(SqlConnection connection, SqlTransaction transaction, int designId, int categoryId, CancellationToken cancellationToken)
    {
        if (await ScalarAsync<int>(connection, transaction, "SELECT COUNT(*) FROM dbo.Design WHERE DesignId = @id", [new("@id", designId)], cancellationToken) == 0)
            throw new DomainValidationException($"Design {designId} does not exist.");
        if (await ScalarAsync<int>(connection, transaction, "SELECT COUNT(*) FROM dbo.Category WHERE CategoryId = @id", [new("@id", categoryId)], cancellationToken) == 0)
            throw new DomainValidationException($"Category {categoryId} does not exist.");
    }

    private static async Task<int> FindPurityAsync(SqlConnection connection, SqlTransaction transaction, string metal, string purity, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(connection, transaction, "SELECT p.PurityId FROM dbo.Purity p JOIN dbo.Metal m ON m.MetalId = p.MetalId WHERE m.Name = @metal AND p.Label = @purity", [new("@metal", metal), new("@purity", purity)], r => r.GetInt32(0), cancellationToken);
        return rows.Count == 1 ? rows[0] : throw new DomainValidationException($"No purity '{purity}' exists for metal '{metal}'.");
    }

    // Turns database rule failures into the same 400 errors the sample repository gives.
    private static Exception Translate(SqlException ex) => ex.Number switch
    {
        2627 or 2601 => new DomainValidationException("That item code already exists."),
        547 => new DomainValidationException("The data breaks a database rule (check weights, quantity, and linked ids)."),
        8115 => new DomainValidationException("Quantity is too large; the on-hand total would overflow."),
        _ => ex
    };

    private static string EscapeLike(string value) => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
    private static List<SqlParameter> Clone(List<SqlParameter> source) => source.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToList();

    private static async Task<IReadOnlyList<T>> QueryAsync<T>(SqlConnection connection, SqlTransaction? transaction, string sql, IEnumerable<SqlParameter> parameters, Func<SqlDataReader, T> read, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(parameters.ToArray());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<T>();
        while (await reader.ReadAsync(cancellationToken)) rows.Add(read(reader));
        return rows;
    }

    private static async Task<T> ScalarAsync<T>(SqlConnection connection, SqlTransaction? transaction, string sql, IEnumerable<SqlParameter> parameters, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(parameters.ToArray());
        return (T)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ExecuteAsync(SqlConnection connection, SqlTransaction? transaction, string sql, IEnumerable<SqlParameter> parameters, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(parameters.ToArray());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
