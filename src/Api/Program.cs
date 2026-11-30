using System.Text.Encodings.Web;
using Api.Endpoints;
using Api.Errors;
using Api.Validation;
using Core;
using Core.Abstractions;
using Core.Services;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

var connectionString = DatabasePath.Resolve(
    builder.Configuration.GetConnectionString("AppDb"), builder.Environment.ContentRootPath);

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddScoped<IAsyncCatalogStore, EfAsyncCatalogStore>();
builder.Services.AddScoped<AsyncCatalogService>();
builder.Services.AddValidatorsFromAssemblyContaining<SaveBookRequestValidator>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (app.Configuration.GetValue<bool>("Database:Seed"))
    {
        var seeded = CatalogSeeder.SeedIfEmpty(db, SampleData.Catalog());
        app.Logger.LogInformation("База {Path}: seeder додав {Count} книг", DatabasePath.FileOf(connectionString), seeded);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapPost("/dev/fail", () => { throw new InvalidOperationException("Тестовий збій: внутрішні деталі сервера"); })
        .ExcludeFromDescription();
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).WithTags("Health");
app.MapBooks();

app.Run();

public partial class Program;
