// Role: Coordinates explicit intent, current staff authority, readiness and generation-checked publication retries.
using Microsoft.Data.SqlClient;
using NbJewel.Api.Businesses;
using NbJewel.Api.Identity;
namespace NbJewel.Api.Knowledge;

public sealed class AutomaticPublicationService(IConfiguration configuration,BusinessContext context,BusinessRegistry registry,
    BusinessStorage storage,IPermissionAdapter permissions,BusinessMemberships memberships,ProductReadiness readiness,ILogger<AutomaticPublicationService>? logger=null)
{
    public bool Enabled => configuration.GetValue<bool>("AutoPublication:Enabled");
    private Business Business => context.Business??registry.Find(BusinessRegistry.DemoSlug)!;
    public IAutomaticPublicationStore Store => storage.Sql ? new SqlAutomaticPublicationStore(configuration["NBJEWEL_SQL_CONNECTION"]!) : storage.For(Business).Publications;
    public static void Validate(IConfiguration configuration)
    {
        if(!configuration.GetValue<bool>("AutoPublication:Enabled") || !string.Equals(configuration["Repository:Provider"],"Sql",StringComparison.OrdinalIgnoreCase))return;
        var catalog=new SqlConnectionStringBuilder(configuration["NBJEWEL_SQL_CONNECTION"]);
        foreach(var key in new[]{"NBJEWEL_IDENTITY_CONNECTION","AI_PLATFORM_CONNECTION"})
        {
            var other=new SqlConnectionStringBuilder(configuration[key]);
            if(string.IsNullOrWhiteSpace(catalog.DataSource)||string.IsNullOrWhiteSpace(catalog.InitialCatalog)||!string.Equals(catalog.DataSource,other.DataSource,StringComparison.OrdinalIgnoreCase)||!string.Equals(catalog.InitialCatalog,other.InitialCatalog,StringComparison.Ordinal))
                throw new InvalidOperationException("Automatic publication requires the same catalog, identity and knowledge SQL database.");
        }
    }
    public async Task<bool> AuthorizedAsync(string? author,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(author))return false;
        var account=await permissions.ResolveAsync(author,ct);
        var member=account is null?null:await memberships.ResolveAsync(account,ct);
        if(member is null||member.Slug!=Business.Slug)return false;
        var effective=BusinessMemberships.Effective(account!,member);
        return effective is {AccountType:"erp",AllStores:true}&&effective.Permissions.Contains("knowledge.manage");
    }
    public async Task<AutomaticPublicationState> SetIntentAsync(int id,bool enabled,long expectedGeneration,string author,CancellationToken ct)
    {
        if(!Enabled)throw new InvalidOperationException("Automatic publication is disabled.");
        if(!await AuthorizedAsync(author,ct))throw new UnauthorizedAccessException();
        await Store.ChangeAsync(id,expectedGeneration,author,enabled?"automatic.enable":"automatic.pause",s=>s with
        {
            Intent=new(id,Business.Slug,enabled,author,checked(s.Generation+1),DateTimeOffset.UtcNow),
            Decision=new(){ItemId=id,Published=false}
        },ct);
        if(enabled)await TryReconcileAsync(id,ct);
        return await Store.ReadAsync(id,ct);
    }
    public async Task ManualAsync(int id,bool published,string author,string? revision,CancellationToken ct)
    {
        if(!await AuthorizedAsync(author,ct))throw new UnauthorizedAccessException();
        if(published)
        {
            var ready=await readiness.EvaluateAsync(id,ct);
            if(!ready.Ready||ready.AssetRevisionId!=revision)throw new ProductNotReadyException();
        }
        await Store.ChangeAsync(id,null,author,published?"automatic.manual_publish":"automatic.pause",s=>s with
        {
            // A manual choice is authoritative. In-flight worker generations cannot overwrite it.
            Intent=new(id,Business.Slug,false,author,checked(s.Generation+1),DateTimeOffset.UtcNow),
            Decision=new(){ItemId=id,Published=published,AssetRevisionId=published?revision:null}
        },ct);
    }
    public async Task ReconcileAsync(int id,CancellationToken ct)
    {
        if(!Enabled)return;
        var snapshot=await Store.ReadAsync(id,ct);
        if(snapshot.Intent is not {Enabled:true} intent || intent.BusinessId!=Business.Slug)return;
        var allowed=await AuthorizedAsync(intent.AuthorId,ct);
        var ready=allowed?await readiness.EvaluateAsync(id,ct):new PublicationReadiness(false,"authorization_required");
        // Readiness awaits data and preview I/O. Revalidate the author after those awaits before publishing.
        if(ready.Ready && !await AuthorizedAsync(intent.AuthorId,ct))ready=new(false,"authorization_required");
        try
        {
            await Store.ChangeAsync(id,snapshot.Generation,intent.AuthorId,ready.Ready?"automatic.publish":"automatic.hide",s=>
            {
                if(s.Intent?.Enabled!=true)return s;
                if(s.Decision.Published==ready.Ready&&s.Decision.AssetRevisionId==(ready.Ready?ready.AssetRevisionId:null))return s;
                return s with{Decision=new(){ItemId=id,Published=ready.Ready,AssetRevisionId=ready.Ready?ready.AssetRevisionId:null}};
            },ct);
        }
        catch(PublicationConflictException){ /* A later staff choice wins. */ }
        catch(ProductNotReadyException){ /* A replacement won the final revision guard. Next tick reevaluates. */ }
    }
    public async Task TryReconcileAsync(int id,CancellationToken ct)
    {
        try{await ReconcileAsync(id,ct);}catch(Exception e)when(e is not OperationCanceledException){ /* Durable intent remains retryable; public reads independently fail closed. */ logger?.LogWarning(e,"Automatic publication check failed for item {ItemId}; it will be retried.",id); }
    }
    public async Task<bool> CanExposeAsync(int id,string? revision,CancellationToken ct)
    {
        if(!Enabled)return true;
        var current=await Store.ReadAsync(id,ct);
        if(!current.Decision.Published||current.Decision.AssetRevisionId!=revision)return false;
        var intent=current.Intent is {Enabled:true}?current.Intent:null;
        if(intent is not null && (intent.BusinessId!=Business.Slug || !await AuthorizedAsync(intent.AuthorId,ct)))return false;
        var ready=await readiness.EvaluateAsync(id,ct);
        if(!ready.Ready || ready.AssetRevisionId!=revision || (intent is not null && !await AuthorizedAsync(intent.AuthorId,ct)))return false;
        // Plain re-read after all awaited work: a pause, replacement or generation bump made meanwhile is visible here.
        var final=await Store.ReadAsync(id,ct);
        return final.Generation==current.Generation && final.Decision.Published && final.Decision.AssetRevisionId==revision;
    }

    // Cheap final guard for list pages whose rows were just verified in full: one store read, no readiness or preview work.
    public async Task<bool> StillPublishedAsync(int id,string? revision,CancellationToken ct)
    {
        var state=await Store.ReadAsync(id,ct);
        return state.Decision.Published && state.Decision.AssetRevisionId==revision;
    }

    public async Task<object> StatusAsync(int id,CancellationToken ct)
    {
        var state=await Store.ReadAsync(id,ct);var ready=await readiness.EvaluateAsync(id,ct);
        var reason=state.Intent is {Enabled:true} intent&&!await AuthorizedAsync(intent.AuthorId,ct)?"authorization_required":ready.Reason;
        return new{itemId=id,published=state.Decision.Published&&await CanExposeAsync(id,state.Decision.AssetRevisionId,ct),assetRevisionId=state.Decision.AssetRevisionId,
            autoPublicationEnabled=true,autoPublishWhenReady=state.Intent?.Enabled??false,intentGeneration=state.Generation,readinessReason=reason};
    }
}

// Role: Reconciles every registered business in its own explicitly bound scope, with no HTTP/demo partition fallback.
public sealed class AutomaticPublicationWorker(IServiceScopeFactory scopes,IConfiguration configuration,BusinessRegistry registry,ILogger<AutomaticPublicationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if(!configuration.GetValue<bool>("AutoPublication:Enabled"))return;
        // Uploads, edits and reviews already trigger a check; this is only the retry safety net, so a minute is enough.
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(60));
        while(await timer.WaitForNextTickAsync(stoppingToken))await RunOnceAsync(stoppingToken);
    }
    public async Task RunOnceAsync(CancellationToken ct)
    {
        if(!configuration.GetValue<bool>("AutoPublication:Enabled"))return;
        foreach(var business in registry.All)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var scope=scopes.CreateScope();var services=scope.ServiceProvider;
                services.GetRequiredService<BusinessContext>().ResolvePublic(business.Slug);
                var automatic=services.GetRequiredService<AutomaticPublicationService>();
                foreach(var id in await automatic.Store.IntentIdsAsync(ct))await automatic.TryReconcileAsync(id,ct);
            }
            catch(Exception e)when(e is not OperationCanceledException){logger.LogWarning(e,"Automatic publication retry deferred for business {Business}.",business.Slug);}
        }
    }
}
