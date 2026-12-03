// Role: Defines optional durable publication intent and the atomic decision/audit storage boundary.
using System.Security.Cryptography;
using System.Text;
namespace NbJewel.Api.Knowledge;

public sealed record PublicationIntent(int ItemId, string BusinessId, bool Enabled, string AuthorId, long Generation, DateTimeOffset UpdatedAt);
public sealed record PublicationAudit(string Operation, string ActorHash, DateTimeOffset At);
public sealed record AutomaticPublicationState(ProductPublication Decision, PublicationIntent? Intent, IReadOnlyList<PublicationAudit> Audit)
{
    public long Generation => Intent?.Generation ?? 0;
    public static AutomaticPublicationState Empty(int id) => new(new() { ItemId=id }, null, []);
}
public interface IAutomaticPublicationStore : IProductPublicationStore
{
    Task<AutomaticPublicationState> ReadAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<int>> IntentIdsAsync(CancellationToken ct);
    Task<AutomaticPublicationState> ChangeAsync(int id, long? expectedGeneration, string actor, string operation,
        Func<AutomaticPublicationState, AutomaticPublicationState> change, CancellationToken ct);
}
public sealed class PublicationConflictException : Exception;
public static class PublicationAuditHash
{
    public static string Of(string? actor) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(actor ?? "system")));
}
