using System.Text.Json.Serialization;
using LeadCustomerTracker.Api.Data;
using LeadCustomerTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Mini CRM — Lead & Customer Tracker API",
        Version = "v1",
        Description = "ASP.NET Core Web API with EF Core, REST CRUD endpoints, Lead-to-Customer conversion, and SOAP/Webhook CRM connectors."
    });
});

var provider = builder.Configuration["DatabaseProvider"] ?? "Sqlite";
builder.Services.AddDbContext<CrmDbContext>(options =>
{
    if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        var sqlServerConn = builder.Configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is missing.");
        options.UseSqlServer(sqlServerConn);
    }
    else
    {
        var sqliteConn = builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=lead_customer_tracker.db";
        options.UseSqlite(sqliteConn);
    }
});

var timeoutSeconds = builder.Configuration.GetValue<int?>("ConnectorSettings:TimeoutSeconds") ?? 10;
builder.Services.AddHttpClient("CrmConnector", client =>
{
    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
});

builder.Services.AddScoped<ICrmConnectorService, CrmConnectorService>();
builder.Services.AddScoped<ILeadConversionService, LeadConversionService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    if (db.Database.GetMigrations().Any())
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }

    await DbInitializer.SeedAsync(db);
}

app.UseExceptionHandler();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Mini CRM API v1");
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

app.Run();

public partial class Program { }
