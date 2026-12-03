// Role: Atomically persists Sample decisions, optional automatic intent and hashed audit in one per-item envelope.
using System.Text.Json;
using NbJewel.Api.Jewelry;
using NbJewel.Api.Repositories;
namespace NbJewel.Api.Knowledge;
public sealed class FileProductPublicationStore(ItemCutoutOptions options) : IAutomaticPublicationStore
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private SemaphoreSlim Gate => ItemAssetFileGate.For(options.StoragePath);
    private string Folder => Path.Combine(options.StoragePath,"publications");
    private sealed record Stored(ProductPublication Decision,string ActorHash,DateTimeOffset UpdatedAt,PublicationIntent? Intent=null,IReadOnlyList<PublicationAudit>? Audit=null);
    public async Task<AutomaticPublicationState> ReadAsync(int id,CancellationToken ct)
    {
        var path=Path.Combine(Folder,$"item-{id}.json");
        if(!File.Exists(path)) return AutomaticPublicationState.Empty(id);
        var stored=JsonSerializer.Deserialize<Stored>(await File.ReadAllTextAsync(path,ct),Json);
        if(stored?.Decision is not {ItemId:>0} row || row.ItemId!=id || (row.Published&&!Guid.TryParseExact(row.AssetRevisionId,"N",out _)) ||
            (stored.Intent is {} intent && (intent.ItemId!=id || intent.Generation<1 || string.IsNullOrWhiteSpace(intent.AuthorId) || string.IsNullOrWhiteSpace(intent.BusinessId))))
            throw new InvalidDataException("Invalid publication decision.");
        return new(row,stored.Intent,stored.Audit??[]);
    }
    public async Task<IReadOnlyList<ProductPublication>> ListAsync(CancellationToken ct) => (await Rows(ct)).Select(x=>x.Decision).ToArray();
    public async Task<IReadOnlyList<int>> IntentIdsAsync(CancellationToken ct) => (await Rows(ct)).Where(x=>x.Intent?.Enabled==true).Select(x=>x.Decision.ItemId).ToArray();
    private async Task<List<AutomaticPublicationState>> Rows(CancellationToken ct)
    {
        var rows=new List<AutomaticPublicationState>(); if(!Directory.Exists(Folder)) return rows;
        foreach(var path in Directory.GetFiles(Folder,"item-*.json"))
        {
            if(!int.TryParse(Path.GetFileNameWithoutExtension(path)[5..],out var id)) throw new InvalidDataException("Invalid publication filename.");
            rows.Add(await ReadAsync(id,ct));
        }
        return rows;
    }
    public Task SaveAsync(ProductPublication decision,string? actor,CancellationToken ct) => ChangeAsync(decision.ItemId,null,actor??"system",decision.Published?"product.publish":"product.revoke",s=>s with {Decision=decision,Intent=s.Intent is {} intent?intent with{Enabled=false,Generation=checked(intent.Generation+1),UpdatedAt=DateTimeOffset.UtcNow}:null},ct);
    public async Task<AutomaticPublicationState> ChangeAsync(int id,long? expectedGeneration,string actor,string operation,Func<AutomaticPublicationState,AutomaticPublicationState> change,CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            using var fileLock=ItemAssetFileGate.Lock(options.StoragePath);
            var current=await ReadAsync(id,ct);
            if(expectedGeneration.HasValue&&current.Generation!=expectedGeneration) throw new PublicationConflictException();
            var next=change(current);
            if(next.Decision.Published)
            {
                var asset=await new FileItemImageAssetRepository(options).GetAsync(id,ct);
                // Legacy manual SaveAsync keeps its old contract; automatic operations always need current evidence.
                if(operation.StartsWith("automatic.",StringComparison.Ordinal) && (asset is not {State:"ready",QualityReview:"approved"} || asset.RevisionId!=next.Decision.AssetRevisionId)) throw new ProductNotReadyException();
            }
            if(ReferenceEquals(current,next)) return current;
            var audit=new PublicationAudit(operation,PublicationAuditHash.Of(actor),DateTimeOffset.UtcNow);
            next=next with {Audit=current.Audit.Append(audit).ToArray()};
            Directory.CreateDirectory(Folder);var path=Path.Combine(Folder,$"item-{id}.json");var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(new Stored(next.Decision,audit.ActorHash,audit.At,next.Intent,next.Audit),Json),ct);
            File.Move(temp,path,true);return next;
        }
        finally {Gate.Release();}
    }
}
