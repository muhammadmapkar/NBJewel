// Role: Exercises durable intent, pause/revision races, worker scope and SQL opt-in contracts without a SQL server.
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using NbJewel.Api.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NbJewel.Api.Businesses;
using NbJewel.Api.Identity;
using NbJewel.Api.Jewelry;
using NbJewel.Api.Knowledge;
using NbJewel.Api.Repositories;
namespace NbJewel.Api.Tests;

public sealed class AutomaticPublicationStateTests
{
    private static KnowledgeHttpFactory Factory() => new(){UseFilePublications=true,TestConfiguration=new(){["AutoPublication:Enabled"]="true"}};
    private static async Task<string> Author(IServiceProvider services) => (await services.GetRequiredService<IdentityDatabase>().Users.AsNoTracking().SingleAsync()).Id;
    [Fact]
    public async Task Restart_preserves_intent_decision_and_audit_and_worker_retries_are_idempotent()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var a=scope.ServiceProvider.GetRequiredService<AutomaticPublicationService>();var actor=await Author(scope.ServiceProvider);
        await a.SetIntentAsync(7,true,0,actor,default);var before=await a.Store.ReadAsync(7,default);Assert.True(before.Decision.Published);
        await a.ReconcileAsync(7,default);await a.ReconcileAsync(7,default);
        var restarted=new FileProductPublicationStore(scope.ServiceProvider.GetRequiredService<ItemCutoutOptions>());
        var after=await restarted.ReadAsync(7,default);Assert.Equal(before.Intent,after.Intent);Assert.Equal(before.Decision.AssetRevisionId,after.Decision.AssetRevisionId);Assert.Equal(before.Audit.Count,after.Audit.Count);
        Assert.All(after.Audit,x=>Assert.Equal(64,x.ActorHash.Length));
    }
    [Fact]
    public async Task Snapshot_before_pause_cannot_commit_after_pause_or_across_restart()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);var asset=await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var a=scope.ServiceProvider.GetRequiredService<AutomaticPublicationService>();var actor=await Author(scope.ServiceProvider);
        await a.SetIntentAsync(7,true,0,actor,default);var snapshot=await a.Store.ReadAsync(7,default);
        await a.ManualAsync(7,false,actor,null,default);
        await Assert.ThrowsAsync<PublicationConflictException>(()=>a.Store.ChangeAsync(7,snapshot.Generation,actor,"automatic.publish",s=>s with{Decision=new(){ItemId=7,Published=true,AssetRevisionId=asset.RevisionId}},default));
        await a.ReconcileAsync(7,default);var after=await new FileProductPublicationStore(scope.ServiceProvider.GetRequiredService<ItemCutoutOptions>()).ReadAsync(7,default);
        Assert.False(after.Intent!.Enabled);Assert.False(after.Decision.Published);Assert.True(after.Generation>snapshot.Generation);
    }
    [Fact]
    public async Task Replacement_fails_atomic_commit_without_new_audit_until_exact_revision_is_manually_approved()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);var original=await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var a=scope.ServiceProvider.GetRequiredService<AutomaticPublicationService>();var actor=await Author(scope.ServiceProvider);var assets=scope.ServiceProvider.GetRequiredService<IItemImageAssetRepository>();
        await a.SetIntentAsync(7,true,0,actor,default);var before=await a.Store.ReadAsync(7,default);
        var replacement=await PreparedStorefrontAsset.Create(f,7);await assets.ReviewAsync(7,replacement.RevisionId,false,default);
        await Assert.ThrowsAsync<ProductNotReadyException>(()=>a.Store.ChangeAsync(7,before.Generation,actor,"automatic.publish",s=>s with{Decision=new(){ItemId=7,Published=true,AssetRevisionId=original.RevisionId}},default));
        Assert.Equal(before.Audit.Count,(await a.Store.ReadAsync(7,default)).Audit.Count);Assert.False(await a.CanExposeAsync(7,original.RevisionId,default));
        await a.ReconcileAsync(7,default);Assert.False((await a.Store.ReadAsync(7,default)).Decision.Published);
        await Assert.ThrowsAsync<ItemAssetConflictException>(()=>assets.ReviewAsync(7,original.RevisionId,true,default));
        await assets.ReviewAsync(7,replacement.RevisionId,true,default);await a.ReconcileAsync(7,default);
        Assert.Equal(replacement.RevisionId,(await a.Store.ReadAsync(7,default)).Decision.AssetRevisionId);
    }
    [Fact]
    public async Task Every_gate_and_current_membership_are_rechecked_before_publication()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var services=scope.ServiceProvider;var a=services.GetRequiredService<AutomaticPublicationService>();var actor=await Author(services);var repo=services.GetRequiredService<IItemRepository>();
        await repo.UpdateStatusAsync(7,"Draft",default);await a.SetIntentAsync(7,true,0,actor,default);
        Assert.False((await a.Store.ReadAsync(7,default)).Decision.Published);
        await repo.UpdateStatusAsync(7,"Complete",default);await a.ReconcileAsync(7,default);Assert.True((await a.Store.ReadAsync(7,default)).Decision.Published);
        var db=services.GetRequiredService<IdentityDatabase>();var member=await db.Set<BusinessMembership>().SingleAsync();member.BusinessId="wholesale-demo";await db.SaveChangesAsync();
        Assert.False(await a.CanExposeAsync(7,(await a.Store.ReadAsync(7,default)).Decision.AssetRevisionId,default));await a.ReconcileAsync(7,default);Assert.False((await a.Store.ReadAsync(7,default)).Decision.Published);
    }
    [Fact]
    public async Task Public_exposure_check_is_read_only()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);var asset=await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var a=scope.ServiceProvider.GetRequiredService<AutomaticPublicationService>();var actor=await Author(scope.ServiceProvider);
        await a.SetIntentAsync(7,true,0,actor,default);var before=await a.Store.ReadAsync(7,default);Assert.True(before.Decision.Published);
        Assert.True(await a.CanExposeAsync(7,asset.RevisionId,default));
        var after=await a.Store.ReadAsync(7,default);Assert.Equal(before.Generation,after.Generation);Assert.Equal(before.Audit.Count,after.Audit.Count);
    }
    [Fact]
    public async Task Background_scopes_use_explicit_business_and_never_share_overlapping_item_intents()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);
        using var scope=f.Services.CreateScope();var services=scope.ServiceProvider;var registry=services.GetRequiredService<BusinessRegistry>();var other=registry.All.First(x=>x.Slug!=BusinessRegistry.DemoSlug);
        services.GetRequiredService<BusinessContext>().ResolvePublic(other.Slug);
        Assert.Equal(other, BusinessStorage.Current(services));
        var partition=services.GetRequiredService<BusinessStorage>().For(other);Assert.Same(partition.Items,services.GetRequiredService<IItemRepository>());
        await partition.Publications.ChangeAsync(7,0,"unresolvable-author","automatic.enable",s=>s with{Intent=new(7,other.Slug,true,"unresolvable-author",1,DateTimeOffset.UtcNow)},default);
        var worker=f.Services.GetServices<IHostedService>().OfType<AutomaticPublicationWorker>().Single();await worker.RunOnceAsync(default);
        using var demo=f.Services.CreateScope();Assert.Null((await demo.ServiceProvider.GetRequiredService<AutomaticPublicationService>().Store.ReadAsync(7,default)).Intent);
        Assert.Equal(other.Slug,(await partition.Publications.ReadAsync(7,default)).Intent!.BusinessId);
    }
    [Fact]
    public async Task Pause_during_final_public_readiness_check_is_visible_before_return()
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);var asset=await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var services=scope.ServiceProvider;var a=services.GetRequiredService<AutomaticPublicationService>();var actor=await Author(services);
        await a.SetIntentAsync(7,true,0,actor,default);
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var resume=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proxy=DispatchProxy.Create<IItemRepository,PausingRepository>();var control=(PausingRepository)(object)proxy;control.Inner=services.GetRequiredService<IItemRepository>();control.BeforePrice=async()=>{entered.SetResult();await resume.Task;};
        var delayed=new AutomaticPublicationService(services.GetRequiredService<IConfiguration>(),services.GetRequiredService<BusinessContext>(),services.GetRequiredService<BusinessRegistry>(),services.GetRequiredService<BusinessStorage>(),services.GetRequiredService<IPermissionAdapter>(),services.GetRequiredService<BusinessMemberships>(),new ProductReadiness(proxy,services.GetRequiredService<IItemImageAssetRepository>(),services.GetRequiredService<ItemCutoutPipeline>()));
        var exposure=delayed.CanExposeAsync(7,asset.RevisionId,default);await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await a.ManualAsync(7,false,actor,null,default);resume.SetResult();Assert.False(await exposure);
    }
    [Theory]
    [InlineData("grant")]
    [InlineData("membership")]
    public async Task Authority_revoked_during_readiness_cannot_commit_publication_or_publish_audit(string revoke)
    {
        await using var f=Factory();await f.Seed("erp",true,["knowledge.manage"]);await PreparedStorefrontAsset.Create(f,7);
        using var scope=f.Services.CreateScope();var services=scope.ServiceProvider;var a=services.GetRequiredService<AutomaticPublicationService>();var actor=await Author(services);
        await a.Store.ChangeAsync(7,0,actor,"automatic.enable",s=>s with{Intent=new(7,BusinessRegistry.DemoSlug,true,actor,1,DateTimeOffset.UtcNow)},default);
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var resume=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proxy=DispatchProxy.Create<IItemRepository,PausingRepository>();var control=(PausingRepository)(object)proxy;control.Inner=services.GetRequiredService<IItemRepository>();control.BeforePrice=async()=>{entered.SetResult();await resume.Task;};
        var delayed=new AutomaticPublicationService(services.GetRequiredService<IConfiguration>(),services.GetRequiredService<BusinessContext>(),services.GetRequiredService<BusinessRegistry>(),services.GetRequiredService<BusinessStorage>(),services.GetRequiredService<IPermissionAdapter>(),services.GetRequiredService<BusinessMemberships>(),new ProductReadiness(proxy,services.GetRequiredService<IItemImageAssetRepository>(),services.GetRequiredService<ItemCutoutPipeline>()));
        var reconcile=delayed.ReconcileAsync(7,default);await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using(var revokeScope=f.Services.CreateScope())
        {
            var db=revokeScope.ServiceProvider.GetRequiredService<IdentityDatabase>();
            if(revoke=="grant")db.PermissionGrants.RemoveRange(db.PermissionGrants.Where(x=>x.UserId==actor));
            else db.Set<BusinessMembership>().RemoveRange(db.Set<BusinessMembership>().Where(x=>x.UserId==actor));
            await db.SaveChangesAsync();
        }
        resume.SetResult();await reconcile;
        var after=await a.Store.ReadAsync(7,default);Assert.False(after.Decision.Published);Assert.DoesNotContain(after.Audit,x=>x.Operation=="automatic.publish");
    }
    public class PausingRepository : DispatchProxy
    {
        public IItemRepository Inner {get;set;}=null!;
        public Func<Task> BeforePrice {get;set;}=()=>Task.CompletedTask;
        protected override object? Invoke(MethodInfo? method,object?[]? args)
        {
            var result=method!.Invoke(Inner,args);
            return method.Name==nameof(IItemRepository.GetPriceAsync)?Delay((Task<ItemPrice?>)result!):result;
        }
        private async Task<ItemPrice?> Delay(Task<ItemPrice?> result){await BeforePrice();return await result;}
    }
    [Fact]
    public void Sql_opt_in_requires_one_database_and_does_not_extend_default_knowledge_model()
    {
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Repository:Provider"]="Sql",["NBJEWEL_SQL_CONNECTION"]="Server=synthetic;Database=one",["NBJEWEL_IDENTITY_CONNECTION"]="Server=synthetic;Database=one",["AI_PLATFORM_CONNECTION"]="Server=synthetic;Database=two"}).Build();
        AutomaticPublicationService.Validate(config);config["AutoPublication:Enabled"]="true";Assert.Throws<InvalidOperationException>(()=>AutomaticPublicationService.Validate(config));config["AI_PLATFORM_CONNECTION"]="Server=synthetic;Database=One";Assert.Throws<InvalidOperationException>(()=>AutomaticPublicationService.Validate(config));config["AI_PLATFORM_CONNECTION"]="Data Source=synthetic;Initial Catalog=one";AutomaticPublicationService.Validate(config);
        using var db=new KnowledgeDatabase(new DbContextOptionsBuilder<KnowledgeDatabase>().UseSqlServer("Server=unused;Database=model_only").Options);Assert.DoesNotContain(db.Model.GetEntityTypes(),x=>x.GetTableName()=="AiProductPublicationIntents");
    }
}
