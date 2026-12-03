// Role: Verifies explicit automatic-publication intent through real ERP sessions and protected HTTP mutations.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NbJewel.Api.Identity;
using NbJewel.Api.Businesses;
using NbJewel.Api.Repositories;
using NbJewel.Api.Models;
using NbJewel.Api.Knowledge;
namespace NbJewel.Api.Tests;

public sealed class AutomaticPublicationHttpTests
{
    private static KnowledgeHttpFactory Factory(bool enabled = true) => new() { UseFilePublications = true, TestConfiguration = new() { ["AutoPublication:Enabled"] = enabled.ToString() } };
    private static async Task Token(HttpClient c) { var json = await c.GetFromJsonAsync<JsonElement>("/api/auth/csrf"); c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN"); c.DefaultRequestHeaders.Add("X-CSRF-TOKEN", json.GetProperty("token").GetString()); }
    private static async Task Login(HttpClient c) { await Token(c); Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/auth/login", new { email="admin@example.test", password="PasswordExample123!" })).StatusCode); await Token(c); }
    [Fact]
    public async Task Explicit_intent_publishes_ready_item_and_manual_revoke_pauses_it()
    {
        await using var f = Factory(); await f.Seed("erp", true, ["knowledge.manage"]); using var c=f.CreateClient(); await Login(c);
        var capabilities=await c.GetAsync("/api/ai/knowledge/products/capabilities"); Assert.Equal(HttpStatusCode.OK,capabilities.StatusCode);
        Assert.True((await capabilities.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("enabled").GetBoolean());
        await PreparedStorefrontAsset.Create(f,7);
        var before=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7"); Assert.False(before.GetProperty("autoPublishWhenReady").GetBoolean());
        Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true, confirm=true, expectedGeneration=0})).StatusCode);
        var state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7"); Assert.True(state.GetProperty("published").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/revoke",new {confirm=true})).StatusCode);
        state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7"); Assert.False(state.GetProperty("published").GetBoolean()); Assert.False(state.GetProperty("autoPublishWhenReady").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true,confirm=true,expectedGeneration=1})).StatusCode);
    }
    [Fact]
    public async Task Intent_requires_authority_confirmation_and_csrf_and_feature_off_is_inert()
    {
        await using var f=Factory(); using var c=f.CreateClient(); Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/ai/knowledge/products/capabilities")).StatusCode);
        await f.Seed("erp",true,["knowledge.manage"]); await Login(c);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true,confirm=false,expectedGeneration=0})).StatusCode);
        c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN"); Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true,confirm=true,expectedGeneration=0})).StatusCode);
        await using var off=Factory(false); await off.Seed("erp",true,["knowledge.manage"]); using var other=off.CreateClient(); await Login(other);
        var status=await other.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/capabilities"); Assert.False(status.GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict,(await other.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true,confirm=true,expectedGeneration=0})).StatusCode);
    }
    [Fact]
    public async Task New_creation_enrolls_only_explicit_authorized_opt_in_and_keeps_legacy_clients_unchanged()
    {
        await using var f=Factory();await f.Seed("erp",true,BusinessMemberships.OwnerPermissions);using var c=f.CreateClient();await Login(c);
        using var scope=f.Services.CreateScope();var repo=scope.ServiceProvider.GetRequiredService<IItemRepository>();var item=(await repo.GetItemAsync(7,default))!;
        ItemCreateRequest Request(string code,bool enabled)=>new(code,"Assumed new sample",item.CategoryId,item.DesignId,item.MetalType,item.Purity,item.GrossWt,item.NetWt,item.StoneWt,item.MakingType,item.MakingValue,null,null,new StorefrontMetadata{Description="Assumed demo"},AutoPublishWhenReady:enabled);
        var legacy=await c.PostAsJsonAsync("/api/items",Request("LEGACY-"+Guid.NewGuid().ToString("N")[..8],false));Assert.Equal(HttpStatusCode.Created,legacy.StatusCode);
        var legacyId=(await legacy.Content.ReadFromJsonAsync<Item>())!.Id;var state=await c.GetFromJsonAsync<JsonElement>($"/api/ai/knowledge/products/{legacyId}");Assert.False(state.GetProperty("autoPublishWhenReady").GetBoolean());
        var opted=await c.PostAsJsonAsync("/api/items",Request("OPT-"+Guid.NewGuid().ToString("N")[..8],true));Assert.Equal(HttpStatusCode.Created,opted.StatusCode);
        var id=(await opted.Content.ReadFromJsonAsync<Item>())!.Id;state=await c.GetFromJsonAsync<JsonElement>($"/api/ai/knowledge/products/{id}");Assert.True(state.GetProperty("autoPublishWhenReady").GetBoolean());Assert.False(state.GetProperty("published").GetBoolean());
        var db=scope.ServiceProvider.GetRequiredService<IdentityDatabase>();db.PermissionGrants.RemoveRange(db.PermissionGrants.Where(x=>x.Permission=="knowledge.manage"));await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/items",Request("DENY-"+Guid.NewGuid().ToString("N")[..8],true))).StatusCode);
    }
    [Fact]
    public async Task Manual_review_and_status_mutations_reconcile_immediately()
    {
        await using var f=Factory();await f.Seed("erp",true,BusinessMemberships.OwnerPermissions);using var c=f.CreateClient();await Login(c);var asset=await PreparedStorefrontAsset.Create(f,7);
        using(var scope=f.Services.CreateScope())await scope.ServiceProvider.GetRequiredService<IItemImageAssetRepository>().ReviewAsync(7,asset.RevisionId,false,default);
        Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new{enabled=true,confirm=true,expectedGeneration=0})).StatusCode);
        var state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7");Assert.False(state.GetProperty("published").GetBoolean());Assert.Equal("manual_approval_required",state.GetProperty("readinessReason").GetString());
        Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/items/7/image/review",new{revisionId=asset.RevisionId,approve=true,confirm=true})).StatusCode);
        state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7");Assert.True(state.GetProperty("published").GetBoolean());
        Assert.Equal(HttpStatusCode.OK,(await c.PatchAsJsonAsync("/api/items/7/status",new{status="Draft"})).StatusCode);
        state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7");Assert.False(state.GetProperty("published").GetBoolean());Assert.True(state.GetProperty("autoPublishWhenReady").GetBoolean());
        Assert.Equal(HttpStatusCode.OK,(await c.PatchAsJsonAsync("/api/items/7/status",new{status="Complete"})).StatusCode);
        state=await c.GetFromJsonAsync<JsonElement>("/api/ai/knowledge/products/7");Assert.True(state.GetProperty("published").GetBoolean());
    }
    [Theory]
    [InlineData("/api/storefront/products")]
    [InlineData("/api/storefront/products/7")]
    [InlineData("/api/storefront/products/7/preview")]
    public async Task Pause_between_publication_snapshot_and_response_never_renders_item(string route)
    {
        string actor="";
        await using var f=new KnowledgeHttpFactory{UseFilePublications=true,TestConfiguration=new(){["AutoPublication:Enabled"]="true"},AfterPublicationRead=sp=>sp.GetRequiredService<AutomaticPublicationService>().ManualAsync(7,false,actor,null,default)};
        await f.Seed("erp",true,["knowledge.manage"]);await PreparedStorefrontAsset.Create(f,7);
        using(var scope=f.Services.CreateScope()){actor=(await scope.ServiceProvider.GetRequiredService<IdentityDatabase>().Users.SingleAsync()).Id;await scope.ServiceProvider.GetRequiredService<AutomaticPublicationService>().SetIntentAsync(7,true,0,actor,default);}
        using var c=f.CreateClient();Assert.NotEqual(HttpStatusCode.OK,(await c.GetAsync(route)).StatusCode);
    }
    [Fact]
    public async Task Revoked_authority_hides_automatic_publication_immediately()
    {
        await using var f=Factory(); await f.Seed("erp",true,["knowledge.manage"]); using var c=f.CreateClient(); await Login(c); await PreparedStorefrontAsset.Create(f,7);
        Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/ai/knowledge/products/7/automatic",new {enabled=true,confirm=true,expectedGeneration=0})).StatusCode);
        using var scope=f.Services.CreateScope(); var db=scope.ServiceProvider.GetRequiredService<IdentityDatabase>(); db.PermissionGrants.RemoveRange(db.PermissionGrants); await db.SaveChangesAsync();
        Assert.DoesNotContain(7,await scope.ServiceProvider.GetRequiredService<KnowledgeService>().PublishedItemIdsAsync(default));
    }
}
