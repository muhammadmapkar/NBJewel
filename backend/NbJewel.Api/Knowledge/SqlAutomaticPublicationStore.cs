// Role: Atomically updates opt-in SQL intent, publication and audit with serializable item/revision guards; never creates schema.
using System.Data;
using Microsoft.Data.SqlClient;
namespace NbJewel.Api.Knowledge;

public sealed class SqlAutomaticPublicationStore(string connectionString) : IAutomaticPublicationStore
{
    private static SqlCommand Command(SqlConnection c,SqlTransaction? tx,string sql,params (string,object?)[] values)
    {
        var command=new SqlCommand(sql,c,tx);
        foreach(var (key,value) in values) command.Parameters.AddWithValue(key,value??DBNull.Value);
        return command;
    }
    public async Task<IReadOnlyList<ProductPublication>> ListAsync(CancellationToken ct)
    {
        await using var c=new SqlConnection(connectionString);await c.OpenAsync(ct);
        await using var command=Command(c,null,"SELECT ItemId,Published,AssetRevisionId FROM dbo.AiPublicationProducts");
        await using var reader=await command.ExecuteReaderAsync(ct);var rows=new List<ProductPublication>();
        while(await reader.ReadAsync(ct)) rows.Add(new(){ItemId=reader.GetInt32(0),Published=reader.GetBoolean(1),AssetRevisionId=reader.IsDBNull(2)?null:reader.GetString(2)});
        return rows;
    }
    public async Task<IReadOnlyList<int>> IntentIdsAsync(CancellationToken ct)
    {
        await using var c=new SqlConnection(connectionString);await c.OpenAsync(ct);
        await using var command=Command(c,null,"SELECT ItemId FROM dbo.AiProductPublicationIntents WHERE Enabled=1");
        await using var reader=await command.ExecuteReaderAsync(ct);var ids=new List<int>();while(await reader.ReadAsync(ct))ids.Add(reader.GetInt32(0));return ids;
    }
    public async Task<AutomaticPublicationState> ReadAsync(int id,CancellationToken ct)
    {
        await using var c=new SqlConnection(connectionString);await c.OpenAsync(ct);return await Read(c,null,id,false,ct);
    }
    private static async Task<AutomaticPublicationState> Read(SqlConnection c,SqlTransaction? tx,int id,bool locked,CancellationToken ct)
    {
        var hint=locked?" WITH (UPDLOCK,HOLDLOCK)":"";
        PublicationIntent? intent=null;var decision=new ProductPublication{ItemId=id};
        await using(var command=Command(c,tx,$"SELECT BusinessId,Enabled,AuthorId,Generation,UpdatedAt FROM dbo.AiProductPublicationIntents{hint} WHERE ItemId=@id",("@id",id)))
        await using(var r=await command.ExecuteReaderAsync(ct))
            if(await r.ReadAsync(ct))intent=new(id,r.GetString(0),r.GetBoolean(1),r.GetString(2),r.GetInt64(3),r.GetFieldValue<DateTimeOffset>(4));
        await using(var command=Command(c,tx,$"SELECT Published,AssetRevisionId FROM dbo.AiPublicationProducts{hint} WHERE ItemId=@id",("@id",id)))
        await using(var r=await command.ExecuteReaderAsync(ct))
            if(await r.ReadAsync(ct)){decision.Published=r.GetBoolean(0);decision.AssetRevisionId=r.IsDBNull(1)?null:r.GetString(1);}
        return new(decision,intent,[]);
    }
    public Task SaveAsync(ProductPublication decision,string? actor,CancellationToken ct) => ChangeAsync(decision.ItemId,null,actor??"system",decision.Published?"product.publish":"product.revoke",s=>s with{Decision=decision,Intent=s.Intent is {} intent?intent with{Enabled=false,Generation=checked(intent.Generation+1),UpdatedAt=DateTimeOffset.UtcNow}:null},ct);
    public async Task<AutomaticPublicationState> ChangeAsync(int id,long? expectedGeneration,string actor,string operation,Func<AutomaticPublicationState,AutomaticPublicationState> change,CancellationToken ct)
    {
        await using var c=new SqlConnection(connectionString);await c.OpenAsync(ct);
        await using var transaction=(SqlTransaction)await c.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var current=await Read(c,transaction,id,true,ct);
        if(expectedGeneration.HasValue&&current.Generation!=expectedGeneration)throw new PublicationConflictException();
        var next=change(current);
        if(next.Decision.Published)
        {
            // Held until commit: replacement or review revocation cannot cross this exact revision check.
            await using var guard=Command(c,transaction,"SELECT RevisionId,State,QualityReview FROM dbo.ItemImageAsset WITH (UPDLOCK,HOLDLOCK) WHERE ItemId=@id",("@id",id));
            await using var r=await guard.ExecuteReaderAsync(ct);
            if(!await r.ReadAsync(ct)||r.GetString(0)!=next.Decision.AssetRevisionId||r.GetString(1)!="ready"||r.GetString(2)!="approved")throw new ProductNotReadyException();
        }
        if(ReferenceEquals(current,next)){await transaction.CommitAsync(ct);return current;}
        if(next.Intent is {} intent)
        {
            await using var command=Command(c,transaction,"UPDATE dbo.AiProductPublicationIntents SET BusinessId=@business,Enabled=@enabled,AuthorId=@author,Generation=@generation,UpdatedAt=@at WHERE ItemId=@id; IF @@ROWCOUNT=0 INSERT dbo.AiProductPublicationIntents(ItemId,BusinessId,Enabled,AuthorId,Generation,UpdatedAt) VALUES(@id,@business,@enabled,@author,@generation,@at);",
                ("@id",id),("@business",intent.BusinessId),("@enabled",intent.Enabled),("@author",intent.AuthorId),("@generation",intent.Generation),("@at",intent.UpdatedAt));
            await command.ExecuteNonQueryAsync(ct);
        }
        await using(var command=Command(c,transaction,"UPDATE dbo.AiPublicationProducts SET Published=@published,AssetRevisionId=@revision WHERE ItemId=@id; IF @@ROWCOUNT=0 INSERT dbo.AiPublicationProducts(ItemId,Published,AssetRevisionId) VALUES(@id,@published,@revision);",("@id",id),("@published",next.Decision.Published),("@revision",next.Decision.AssetRevisionId)))await command.ExecuteNonQueryAsync(ct);
        var audit=new PublicationAudit(operation,PublicationAuditHash.Of(actor),DateTimeOffset.UtcNow);
        await using(var command=Command(c,transaction,"INSERT dbo.AiKnowledgeAudit(Id,ActorHash,Operation,TargetId,Outcome,Timestamp) VALUES(@audit,@actor,@operation,@target,N'confirmed',@at)",("@audit",Guid.NewGuid().ToString("N")),("@actor",audit.ActorHash),("@operation",operation),("@target",id.ToString(System.Globalization.CultureInfo.InvariantCulture)),("@at",audit.At)))await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);return next with{Audit=[audit]};
    }
}
