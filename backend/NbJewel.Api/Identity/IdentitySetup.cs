// Role: Configures SQL Identity, secure cookies, CSRF, and an explicit development bootstrap command.
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NbJewel.Api.Businesses;

namespace NbJewel.Api.Identity;

// The shop sends "X-NB-Session: shop" to use its own customer cookie. Every other request uses the staff cookie.
// The header only picks which of the browser's own cookies is read; ERP endpoints still require an ERP account.
public static class SessionLanes
{
    public const string Auto = "nbjewel.lane";
    public const string Shop = "nbjewel.shop";
    public const string Header = "X-NB-Session";
    public static string For(HttpContext context) =>
        context.Request.Headers[Header] == "shop" ? Shop : IdentityConstants.ApplicationScheme;
}

public static class IdentitySetup
{
    public static void AddIdentityFoundation(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(services => SampleIdentityOptions.Read(services.GetRequiredService<IConfiguration>(), services.GetRequiredService<IHostEnvironment>()));
        builder.Services.AddHostedService<SampleIdentityBootstrap>();
        builder.Services.AddSingleton(services => new IdentityAvailability(services.GetRequiredService<SampleIdentityOptions>().Enabled ||
            !string.IsNullOrWhiteSpace(services.GetRequiredService<IConfiguration>()["NBJEWEL_IDENTITY_CONNECTION"])));
        // An unconfigured context has no provider and is never used for anonymous/public requests.
        builder.Services.AddDbContext<IdentityDatabase>((services, options) =>
        {
            var sample = services.GetRequiredService<SampleIdentityOptions>();
            var connection = services.GetRequiredService<IConfiguration>()["NBJEWEL_IDENTITY_CONNECTION"];
            if (sample.Enabled) options.UseInMemoryDatabase(sample.DatabaseName);
            else if (!string.IsNullOrWhiteSpace(connection)) options.UseSqlServer(connection);
        });
        builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<IdentityDatabase>().AddDefaultTokenProviders();
        void Session(CookieAuthenticationOptions options, string name)
        {
            options.Cookie.Name = name;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
        }
        builder.Services.ConfigureApplicationCookie(options => Session(options, "nbjewel.session"));
        // Staff and shop customers keep separate cookies, so a shop sign-in in the same browser never replaces the ERP session.
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = SessionLanes.Auto;
            options.DefaultChallengeScheme = SessionLanes.Auto;
            options.DefaultForbidScheme = SessionLanes.Auto;
        })
        .AddCookie(SessionLanes.Shop, options =>
        {
            Session(options, "nbjewel.shop");
            options.Events.OnValidatePrincipal = context =>
            {
                // The stamp validator signs out through SignInManager, so point it at this cookie, not the staff one.
                context.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>().AuthenticationScheme = SessionLanes.Shop;
                return SecurityStampValidator.ValidatePrincipalAsync(context);
            };
        })
        .AddPolicyScheme(SessionLanes.Auto, null, options => options.ForwardDefaultSelector = SessionLanes.For);
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "nbjewel.csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        builder.Services.AddAuthorization();
        builder.Services.AddScoped<IPermissionAdapter, DatabasePermissionAdapter>();
        builder.Services.AddScoped<ErpBoundaryFilter>();
    }

    // Local CLI only. Never mapped to a controller or endpoint, and never changes account privileges.
    public static async Task<int> ResetOwnerPasswordAsync(WebApplication app)
    {
        if (!OwnerCommandAllowed(app.Configuration, app.Environment)) return 1;
        var email = app.Configuration["NBJEWEL_BOOTSTRAP_EMAIL"];
        var password = app.Configuration["NBJEWEL_BOOTSTRAP_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return 1;
        try
        {
            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(email);
            if (user is null || user.AccountType != "erp" || !user.AllStores)
            { Console.Error.WriteLine("Reset requires an existing all-store ERP owner. No account changed."); return 1; }
            var token = await users.GeneratePasswordResetTokenAsync(user);
            if (!(await users.ResetPasswordAsync(user, token, password)).Succeeded)
            { Console.Error.WriteLine("Owner reset failed Identity validation. No account changed."); return 1; }
            Console.WriteLine("Owner password reset. Existing session security stamps have been invalidated.");
            return 0;
        }
        catch (Exception)
        { Console.Error.WriteLine("Owner reset failed. Check private SQL configuration locally."); return 1; }
    }

    // Local CLI only: creates one owner per shop from ShopOwners:{n}:Slug/Email/Password (scripts/run-sql-demo.py passes them).
    // An existing account is never changed or elevated; it is reported and skipped.
    public static async Task<int> BootstrapShopOwnersAsync(WebApplication app)
    {
        if (!OwnerCommandAllowed(app.Configuration, app.Environment)) return 1;
        var owners = app.Configuration.GetSection("ShopOwners").GetChildren()
            .Select(x => new SampleOwner(x["Slug"] ?? "", x["Email"] ?? "", x["Password"] ?? "")).ToArray();
        var registry = app.Services.GetRequiredService<BusinessRegistry>();
        if (owners.Length == 0 || owners.Any(x => registry.Find(x.Slug) is null || !System.Net.Mail.MailAddress.TryCreate(x.Email, out _) || x.Password.Length is < 16 or > 128))
        { Console.Error.WriteLine("Each shop owner needs a known shop, a valid email and a password of 16 to 128 characters."); return 1; }
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
        var memberships = scope.ServiceProvider.GetRequiredService<BusinessMemberships>();
        foreach (var owner in owners)
        {
            if (await users.FindByEmailAsync(owner.Email) is not null) { Console.WriteLine($"Owner for {owner.Slug} already exists, left unchanged."); continue; }
            var user = new ApplicationUser { Email = owner.Email, UserName = owner.Email, AccountType = "erp", AllStores = true, EmailConfirmed = true };
            if (!(await users.CreateAsync(user, owner.Password)).Succeeded) { Console.Error.WriteLine("A shop owner failed Identity validation."); return 1; }
            foreach (var permission in BusinessMemberships.OwnerPermissions)
                database.PermissionGrants.Add(new PermissionGrant { UserId = user.Id, Permission = permission });
            await database.SaveChangesAsync();
            await memberships.AssignAsync(user.Id, owner.Slug, "owner", default);
            Console.WriteLine($"Created owner for {owner.Slug}.");
        }
        return 0;
    }

    public static bool OwnerCommandAllowed(IConfiguration configuration, IHostEnvironment environment) =>
        environment.IsDevelopment() &&
        string.Equals(configuration["Repository:Provider"], "Sql", StringComparison.OrdinalIgnoreCase) &&
        !configuration.GetValue<bool>("SampleIdentity:Enabled") &&
        !configuration.GetValue<bool>("PublicDemo:Enabled") &&
        !string.IsNullOrWhiteSpace(configuration["NBJEWEL_IDENTITY_CONNECTION"]);

    public static async Task<int> BootstrapAsync(WebApplication app)
    {
        if (!OwnerCommandAllowed(app.Configuration, app.Environment))
        {
            Console.Error.WriteLine("Owner setup requires local Development, Sql, and disabled Sample identity/public demo.");
            return 1;
        }
        var email = app.Configuration["NBJEWEL_BOOTSTRAP_EMAIL"];
        var password = app.Configuration["NBJEWEL_BOOTSTRAP_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            Console.Error.WriteLine("Use the owner launcher to supply credentials privately.");
            return 1;
        }
        try
        {
            using var scope = app.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if (await users.FindByEmailAsync(email) is not null)
            {
                Console.Error.WriteLine("Account exists. Setup never changes or elevates an existing account.");
                return 1;
            }
            // The reviewed schema must already exist. No create/migrate/seed operation is performed.
            var database = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
            await using var transaction = await database.Database.BeginTransactionAsync();
            var user = new ApplicationUser { Email = email, UserName = email, AccountType = "erp", AllStores = true, EmailConfirmed = true };
            if (!(await users.CreateAsync(user, password)).Succeeded)
            { Console.Error.WriteLine("Owner setup failed Identity validation."); return 1; }
            foreach (var permission in BusinessMemberships.OwnerPermissions)
                database.PermissionGrants.Add(new PermissionGrant { UserId = user.Id, Permission = permission });
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            Console.WriteLine("Created fixed demo ERP owner. Password and permissions will not change on startup.");
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Owner setup failed. Check the reviewed SQL schema and private configuration locally.");
            return 1;
        }
    }
}
