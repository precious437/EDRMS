using System.Text.Json.Serialization;
using NarokEdms.Application.Interfaces;
using NarokEdms.Application.Policy;
using NarokEdms.Application.Services;
using NarokEdms.Infrastructure.Integrations;
using NarokEdms.Infrastructure.Persistence;
using NarokEdms.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        opts.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddCors(opts =>
{
    opts.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

// Core Data & Storage Layer (Section 11)
var objectDir = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Edms:ObjectStorePath"] ?? "data/objects");
var quarantineDir = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Edms:QuarantinePath"] ?? "data/quarantine");
var dbFilePath = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Edms:DatabaseFilePath"] ?? "data/edms-database.json");

builder.Services.AddSingleton<IEdmsStore>(_ => new InMemoryEdmsStore(dbFilePath));
builder.Services.AddSingleton<IObjectStore>(_ => new LocalObjectStore(objectDir, quarantineDir));
builder.Services.AddSingleton<IPkiTrustProvider, GovCaPkiAdapter>();

// Security Policy & Domain Services
builder.Services.AddSingleton<AuditService>();
builder.Services.AddSingleton<AccessControlEngine>();
builder.Services.AddSingleton<OrganizationService>();
builder.Services.AddSingleton<RegistryService>();
builder.Services.AddSingleton<RecordsService>();
builder.Services.AddSingleton<WorkflowService>();
builder.Services.AddSingleton<SigningService>();
builder.Services.AddSingleton<PhysicalFileService>();
builder.Services.AddSingleton<SearchAndAnalyticsService>();
builder.Services.AddSingleton<IIntegrationGateway, CountyIntegrationGateway>();

var app = builder.Build();

// Seed Narok County Government pilot dataset on startup
using (var scope = app.Services.CreateScope())
{
    var store = scope.ServiceProvider.GetRequiredService<IEdmsStore>();
    if (store.OrganizationUnits.Count == 0)
    {
        NarokCountySeedData.Seed(
            store,
            scope.ServiceProvider.GetRequiredService<OrganizationService>(),
            scope.ServiceProvider.GetRequiredService<RegistryService>(),
            scope.ServiceProvider.GetRequiredService<RecordsService>(),
            scope.ServiceProvider.GetRequiredService<WorkflowService>(),
            scope.ServiceProvider.GetRequiredService<PhysicalFileService>());
    }
}

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();

app.MapGet("/api/v1/health", (AuditService audit) =>
{
    var integrity = audit.VerifyChainIntegrity();
    return Results.Ok(new
    {
        System = "Narok County Government EDRMS (Narok EDMS)",
        Status = "Healthy",
        Compliance = new[] { "ICTA.4.2.003:2023", "ICTA-4.3.003:2023", "DPA-2019", "Cap-19", "ATI-2016", "GovCA-NPKI" },
        AuditChainIntact = integrity.IsIntact,
        AuditEvents = integrity.TotalEvents,
        Timestamp = DateTimeOffset.UtcNow
    });
});

app.Run();

