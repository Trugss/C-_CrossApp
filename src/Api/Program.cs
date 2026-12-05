using System.Text.Encodings.Web;
using System.Text.Json;
using Api.Endpoints;
using Api.Errors;
using Api.Health;
using Api.Logging;
using Api.Validation;
using Core;
using Core.Abstractions;
using Core.Services;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Infrastructure.Seeding;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    ctx.ProblemDetails.Instance ??= ctx.HttpContext.Request.Path;
    ctx.ProblemDetails.Extensions.TryAdd("traceId", ctx.HttpContext.TraceIdentifier);
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
});

var connectionString = DatabasePath.Resolve(
    builder.Configuration.GetConnectionString("AppDb"), builder.Environment.ContentRootPath);

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddScoped<IAsyncCatalogStore, EfAsyncCatalogStore>();
builder.Services.AddScoped<AsyncCatalogService>();
builder.Services.AddValidatorsFromAssemblyContaining<SaveBookRequestValidator>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var webOrigin = builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:5090";
builder.Services.AddCors(o => o.AddPolicy("web", p => p.WithOrigins(webOrigin).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddHttpLogging(o =>
{
    o.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath | HttpLoggingFields.RequestQuery
        | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
    o.CombineLogs = true;
});

var app = builder.Build();

if (app.Configuration.GetValue("Database:Migrate", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var databaseFile = DatabasePath.FileOf(connectionString);
    var pending = db.Database.GetPendingMigrations().ToList();
    var names = string.Join(", ", pending);
    db.Database.Migrate();
    app.Logger.Migrated(databaseFile, pending.Count, names);

    if (app.Configuration.GetValue<bool>("Database:Seed"))
    {
        var seeded = CatalogSeeder.SeedIfEmpty(db, SampleData.Catalog());
        app.Logger.Seeded(databaseFile, seeded);
    }
}

app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/health"), b => b.UseHttpLogging());
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors("web");

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

if (app.Environment.IsDevelopment())
{
    app.MapPost("/dev/fail", () => { throw new InvalidOperationException("Тестовий збій: внутрішні деталі сервера"); })
        .ExcludeFromDescription();
}

app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponse.WriteAsync });
app.MapBooks();

app.Run();

public partial class Program;
