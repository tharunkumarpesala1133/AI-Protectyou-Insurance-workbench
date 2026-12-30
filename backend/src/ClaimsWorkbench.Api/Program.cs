using System.Text.Json.Serialization;
using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Endpoints;
using ClaimsWorkbench.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var connection = builder.Configuration.GetConnectionString("Default") ?? "Data Source=data/workbench.db";
if (connection.Contains("data/")) Directory.CreateDirectory("data");
builder.Services.AddDbContext<WorkbenchDb>(o => o.UseSqlite(connection));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IDocumentStore, LocalDocumentStore>();
builder.Services.AddSingleton<IRepairerGateway, SimulatedRepairerGateway>();
builder.Services.AddScoped<ClaimService>();
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddHostedService<OutboxWorker>();

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:4200"])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WorkbenchDb>();
    db.Database.EnsureCreated();
    if (app.Configuration.GetValue("Seed", true))
        Seeder.Seed(db, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
}

app.UseExceptionHandler();
app.UseCors();
app.MapGet("/", () => Results.Redirect("/api/workbench/summary"));
app.MapWorkbenchApi();
app.Run();

public partial class Program;
