using System.Text.Encodings.Web;
using Api.Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Api.Validation;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI-документ /openapi/v1.json (генератор Microsoft.AspNetCore.OpenApi, .NET 9+).
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "CrossApp Warehouse API";
        document.Info.Description = "Лаб. 10: CRUD над Core (варіант «Склад»), валідація, ProblemDetails.";
        return Task.CompletedTask;
    });
});

// Помилки у форматі RFC 9457. Обробники виконуються по черзі: спершу 409 для DomainException, далі решта.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// Кирилиця у відповідях читабельна ("Цемент"), а не "Ц..."; JSON віддається лише як API, не вбудовується в HTML.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

// DI: сховище (Singleton + lock) і валідатор вхідного DTO (без стану → Singleton).
builder.Services.AddCatalogStore(builder.Configuration);
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();

var app = builder.Build();

app.UseExceptionHandler();   // виняток → ProblemDetails, без stack trace у відповіді
app.UseStatusCodePages();    // порожні 404/405/415 теж отримують тіло ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar/v1
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

    // Лише для демонстрації DoD 3: штучний виняток → 500 без деталей для клієнта.
    app.MapGet("/api/diagnostics/error", string () => throw new InvalidOperationException(
            $"Секретна внутрішня деталь: {AppContext.BaseDirectory}"))
        .WithTags("Diagnostics")
        .WithSummary("Штучний виняток (лише Development) — перевірка, що клієнт не бачить деталей");
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }))
    .WithTags("Health")
    .WithSummary("Перевірка, що API запущено");

app.MapProducts();

app.Run();

// Відкриває клас Program для WebApplicationFactory<Program> у tests/Api.Tests.
public partial class Program { }
