using Boodschap.Components;
using Boodschap.Features.Assistant;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Presentation;
using Boodschap.Features.Authentication;
using Boodschap.Features.Authentication.Infrastructure.Persistence;
using Boodschap.Features.Nutrition;
using Boodschap.Features.Nutrition.Application;
using Boodschap.Features.Nutrition.Infrastructure.Persistence;
using Boodschap.Features.Nutrition.Presentation;
using Boodschap.Features.Recipes;
using Boodschap.Features.Recipes.Infrastructure.Persistence;
using Boodschap.Features.Recipes.Presentation;
using Boodschap.Features.ShoppingLists;
using Boodschap.Features.ShoppingLists.Infrastructure.Mcp;
using Boodschap.Features.ShoppingLists.Infrastructure.Persistence;
using Boodschap.Infrastructure;
using Boodschap.Features.ShoppingLists.Presentation.Mcp;
using Boodschap.Shared.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using ModelContextProtocol;
using System.Globalization;
using Azure.Identity;

var builder = WebApplication.CreateBuilder(args);
var supportedCultures = new[] { new CultureInfo("nl-NL") };

CultureInfo.DefaultThreadCurrentCulture = supportedCultures[0];
CultureInfo.DefaultThreadCurrentUICulture = supportedCultures[0];

var sqliteConnectionString = SqliteConnectionStringResolver.Normalize(
    builder.Configuration.GetConnectionString("Boodschap"),
    builder.Environment.ContentRootPath);
var nutritionFeatureEnabled = builder.Configuration.IsNutritionFeatureEnabled();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = NevoImportLimits.MaxFileSize);

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddOpenApi(options =>
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1);
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(supportedCultures[0]);
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

builder.Services.AddSingleton<DefaultAzureCredential>();
builder.Services.AddSingleton<IFoundryAccessTokenProvider, AzureFoundryAccessTokenProvider>();
builder.Services.AddAssistantFeature(builder.Configuration);

builder.Services.AddAuthenticationFeature(sqliteConnectionString);
builder.Services.AddShoppingListsFeature(sqliteConnectionString);
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<ShoppingListMcpTools>();
builder.Services.AddNutritionFeature(builder.Configuration, sqliteConnectionString);
builder.Services.AddRecipesFeature(builder.Configuration, sqliteConnectionString);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                             | ForwardedHeaders.XForwardedProto
                             | ForwardedHeaders.XForwardedHost;
    // Accept forwarded headers from any proxy (Docker network, load balancer, etc.)
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

await AuthenticationStoreInitializer.InitializeAsync(app.Services);
await ShoppingListsInitializer.InitializeAsync(app.Services);

if (nutritionFeatureEnabled)
{
    await NutritionInitializer.InitializeAsync(app.Services);
}

if (builder.Configuration.IsRecipesFeatureEnabled())
{
    await RecipesInitializer.InitializeAsync(app.Services);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await AuthenticationDevelopmentSeeder.SeedAsync(app.Services);

    if (nutritionFeatureEnabled)
    {
        await NutritionDevelopmentSeeder.SeedAsync(app.Services);
    }
}

app.UseForwardedHeaders();
app.UseRequestLocalization();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.MapStaticAssets();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.UseWebSockets();
app.UseAntiforgery();
app.MapAuthenticationFeature();
app.MapAssistantChatApiEndpoints();
app.MapShoppingListsFeature();
if (nutritionFeatureEnabled)
{
    app.MapNutritionApiEndpoints();
}
if (builder.Configuration.IsRecipesFeatureEnabled())
{
    app.MapRecipeApiEndpoints();
}

var mcpPolicy = new AuthorizationPolicyBuilder(ShoppingListsMcpDefaults.AuthenticationScheme)
    .RequireAuthenticatedUser()
    .Build();
app.MapMcp(ShoppingListsMcpDefaults.Route)
    .RequireAuthorization(mcpPolicy);

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(
        typeof(AuthenticationModule).Assembly,
        typeof(AssistantModule).Assembly,
        typeof(ShoppingListsModule).Assembly,
        typeof(NutritionModule).Assembly,
        typeof(RecipesModule).Assembly);

app.Run();
