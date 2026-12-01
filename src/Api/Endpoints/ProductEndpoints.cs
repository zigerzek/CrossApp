using System.Security.Cryptography;
using Api.Contracts;
using Api.Validation;
using Core;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

/// <summary>
/// Маршрути /api/products (варіант «Склад»).
/// Сховище приходить параметром делегата з DI (ICatalogStore store), а не через статичне поле.
/// Results&lt;...&gt; перелічує всі можливі відповіді — компілятор це перевіряє, а OpenAPI бере звідси коди.
/// </summary>
public static class ProductEndpoints
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int DefaultLowStockThreshold = 5;

    public static IEndpointRouteBuilder MapProducts(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        // GET /api/products?page=1&pageSize=20&search=цем  (дод. завдання 1: пагінація і пошук)
        group.MapGet("/", GetPage)
            .WithName("GetProducts")
            .WithSummary("Список товарів сторінками з пошуком за назвою або SKU")
            .ProducesValidationProblem();

        // GET /api/products/low-stock?threshold=5  (завдання варіанта «Склад»)
        group.MapGet("/low-stock", GetLowStock)
            .WithName("GetLowStockProducts")
            .WithSummary("Товари із залишком, меншим за поріг threshold")
            .ProducesValidationProblem();

        group.MapGet("/{id}", GetById)
            .WithName("GetProductById")
            .WithSummary("Товар за id");

        group.MapPost("/", Create)
            .WithName("CreateProduct")
            .WithSummary("Створити товар (id генерує сервер)")
            .AddEndpointFilter<ValidationFilter<SaveProductRequest>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id}", Replace)
            .WithName("ReplaceProduct")
            .WithSummary("Повністю замінити товар з цим id")
            .AddEndpointFilter<ValidationFilter<SaveProductRequest>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id}", Delete)
            .WithName("DeleteProduct")
            .WithSummary("Видалити товар");

        return app;
    }

    internal static Results<Ok<PagedResponse<ProductDto>>, ValidationProblem> GetPage(
        ICatalogStore store, int? page, int? pageSize, string? search)
    {
        int p = page ?? 1;
        int size = pageSize ?? DefaultPageSize;

        var errors = new Dictionary<string, string[]>();
        if (p < 1) errors["page"] = ["Номер сторінки починається з 1."];
        if (size is < 1 or > MaxPageSize) errors["pageSize"] = [$"Розмір сторінки — від 1 до {MaxPageSize}."];
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

        IEnumerable<Goods> query = store.List();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            query = query.Where(g =>
                g.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                g.Sku.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        List<Goods> filtered = query
            .OrderBy(g => g.Sku, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Id, StringComparer.Ordinal)
            .ToList();

        List<ProductDto> items = filtered
            .Skip((p - 1) * size)
            .Take(size)
            .Select(g => g.ToProductDto())
            .ToList();

        return TypedResults.Ok(new PagedResponse<ProductDto>(items, filtered.Count, p, size));
    }

    internal static Results<Ok<List<ProductDto>>, ValidationProblem> GetLowStock(ICatalogStore store, int? threshold)
    {
        int limit = threshold ?? DefaultLowStockThreshold;
        if (limit < 0)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["threshold"] = ["Поріг не може бути від'ємним."]
            });

        return TypedResults.Ok(store.List()
            .Where(g => g.Quantity < limit)
            .OrderBy(g => g.Quantity)
            .ThenBy(g => g.Sku, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.ToProductDto())
            .ToList());
    }

    internal static Results<Ok<ProductDto>, NotFound> GetById(string id, ICatalogStore store) =>
        store.GetById(id) is { } found
            ? TypedResults.Ok(found.ToProductDto())
            : TypedResults.NotFound();

    internal static Created<ProductDto> Create(SaveProductRequest request, ICatalogStore store)
    {
        // Валідацію вже виконав ValidationFilter; тут лише бізнес-правило унікальності SKU.
        EnsureSkuIsFree(store, request.Sku!, exceptId: null);

        string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        Goods created = Goods.Create(id, request.Sku!, request.Name!, request.Unit!, request.Quantity);
        store.Add(created);

        return TypedResults.Created($"/api/products/{created.Id}", created.ToProductDto());
    }

    internal static Results<Ok<ProductDto>, NotFound> Replace(string id, SaveProductRequest request, ICatalogStore store)
    {
        if (store.GetById(id) is not { } existing)
            return TypedResults.NotFound();

        EnsureSkuIsFree(store, request.Sku!, exceptId: existing.Id);

        // PUT замінює стан повністю: створюємо новий валідний Goods з тим самим id (інваріанти перевіряються знову).
        Goods replacement = Goods.Create(existing.Id, request.Sku!, request.Name!, request.Unit!, request.Quantity);
        store.Update(replacement);
        return TypedResults.Ok(replacement.ToProductDto());
    }

    internal static Results<NoContent, NotFound> Delete(string id, ICatalogStore store) =>
        store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound();

    /// <summary>Бізнес-правило складу: один SKU — один товар. Порушення → DomainException → 409 Conflict.</summary>
    private static void EnsureSkuIsFree(ICatalogStore store, string sku, string? exceptId)
    {
        string normalized = sku.Trim();
        Goods? owner = store.List().FirstOrDefault(g =>
            string.Equals(g.Sku, normalized, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(g.Id, exceptId, StringComparison.OrdinalIgnoreCase));

        if (owner is not null)
            throw new DomainException($"Товар з артикулом {owner.Sku} уже існує (id={owner.Id}).");
    }
}
