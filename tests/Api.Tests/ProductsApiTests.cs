using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

/// <summary>
/// Лаб. 10, дод. завдання 4: API піднімається в пам'яті через WebApplicationFactory&lt;Program&gt;
/// (оточення Development, сховище Memory з демо-каталогом). Кожен тест створює товари з унікальним SKU,
/// тому тести не залежать один від одного й від порядку запуску.
/// </summary>
public sealed class ProductsApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewSku() => "T-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private static SaveProductRequest Valid(string sku, int quantity = 40) =>
        new(sku, "Цемент М400", "мішок", quantity);

    private async Task<ProductDto> CreateAsync(SaveProductRequest request)
    {
        var response = await _client.PostAsJsonAsync("/api/products", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProductDto>(Web))!;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Post_Returns201_AndLocationLeadsTo200()
    {
        string sku = NewSku();

        var response = await _client.PostAsJsonAsync("/api/products", Valid(sku));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var created = await response.Content.ReadFromJsonAsync<ProductDto>(Web);
        Assert.Equal(sku, created!.Sku);
        Assert.Equal(8, created.Id.Length);

        var byLocation = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, byLocation.StatusCode);
        var fetched = await byLocation.Content.ReadFromJsonAsync<ProductDto>(Web);
        Assert.Equal(created, fetched);
    }

    [Fact]
    public async Task CrudCycle_AfterDelete_GetReturns404()
    {
        ProductDto created = await CreateAsync(Valid(NewSku()));
        string url = $"/api/products/{created.Id}";

        var put = await _client.PutAsJsonAsync(url, new SaveProductRequest(created.Sku, "Цемент М500", "мішок", 55));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await put.Content.ReadFromJsonAsync<ProductDto>(Web);
        Assert.Equal(new ProductDto(created.Id, created.Sku, "Цемент М500", "мішок", 55), updated);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Post_InvalidFields_Returns400_WithErrorsPerField()
    {
        var response = await _client.PostAsJsonAsync("/api/products", new SaveProductRequest("", "X", "", -1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        JsonElement errors = body.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Sku", out _));
        Assert.True(errors.TryGetProperty("Unit", out _));
        Assert.True(errors.TryGetProperty("Quantity", out _));
        Assert.False(errors.TryGetProperty("Name", out _));
    }

    [Fact]
    public async Task Post_TooLongName_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new SaveProductRequest(NewSku(), new string('я', 201), "шт", 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadJsonAsync(response)).GetProperty("errors").TryGetProperty("Name", out _));
    }

    [Fact]
    public async Task Put_EmptyName_Returns400_AndKeepsProduct()
    {
        ProductDto created = await CreateAsync(Valid(NewSku()));

        var response = await _client.PutAsJsonAsync($"/api/products/{created.Id}",
            new SaveProductRequest(created.Sku, "", "мішок", 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var still = await _client.GetFromJsonAsync<ProductDto>($"/api/products/{created.Id}", Web);
        Assert.Equal(created, still);
    }

    [Theory]
    [InlineData("""{"sku":"B-1","name":"Пісок","unit":"кг","quantity":"abc"}""")]
    [InlineData("""{"sku":"B-1","name":"Пісок",""")]
    [InlineData("")]
    public async Task Post_UnreadableBody_Returns400_WithoutInternals(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/products", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("   at ", text);
    }

    [Fact]
    public async Task Post_WithoutJsonContentType_Returns415()
    {
        using var content = new StringContent("sku=A", Encoding.UTF8, "text/plain");

        var response = await _client.PostAsync("/api/products", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/products/no-such-id");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(404, (await ReadJsonAsync(response)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Put_UnknownId_Returns404()
    {
        var response = await _client.PutAsJsonAsync("/api/products/no-such-id", Valid(NewSku()));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_DuplicateSku_Returns409Conflict()
    {
        string sku = NewSku();
        await CreateAsync(Valid(sku));

        var response = await _client.PostAsJsonAsync("/api/products", Valid(sku.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal(409, body.GetProperty("status").GetInt32());
        Assert.Contains(sku, body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Put_SkuOfAnotherProduct_Returns409_ButOwnSkuIsAllowed()
    {
        ProductDto first = await CreateAsync(Valid(NewSku()));
        ProductDto second = await CreateAsync(Valid(NewSku()));

        var conflict = await _client.PutAsJsonAsync($"/api/products/{second.Id}", Valid(first.Sku));
        var ownSku = await _client.PutAsJsonAsync($"/api/products/{second.Id}", Valid(second.Sku, 7));

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownSku.StatusCode);
    }

    [Fact]
    public async Task List_SupportsSearchAndPaging()
    {
        string marker = "Q" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        for (int i = 1; i <= 3; i++)
            await CreateAsync(new SaveProductRequest($"{marker}-{i}", $"Товар {marker} {i}", "шт", i));

        var page = await _client.GetFromJsonAsync<PagedResponse<ProductDto>>(
            $"/api/products?search={marker}&page=2&pageSize=2", Web);

        Assert.Equal(3, page!.Total);
        Assert.Equal(2, page.Page);
        Assert.Equal(2, page.PageSize);
        Assert.Single(page.Items);
        Assert.Equal($"{marker}-3", page.Items[0].Sku);
    }

    [Fact]
    public async Task List_DefaultPage_ContainsSeededCatalog()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<ProductDto>>("/api/products", Web);

        Assert.True(page!.Total >= 18);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.True(page.Items.Count <= 20);
    }

    [Theory]
    [InlineData("/api/products?page=0")]
    [InlineData("/api/products?pageSize=0")]
    [InlineData("/api/products?pageSize=101")]
    [InlineData("/api/products/low-stock?threshold=-1")]
    public async Task InvalidQuery_Returns400(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LowStock_ReturnsOnlyItemsBelowThreshold()
    {
        ProductDto low = await CreateAsync(Valid(NewSku(), quantity: 1));
        ProductDto high = await CreateAsync(Valid(NewSku(), quantity: 999));

        var items = await _client.GetFromJsonAsync<List<ProductDto>>("/api/products/low-stock?threshold=5", Web);

        Assert.Contains(items!, p => p.Id == low.Id);
        Assert.DoesNotContain(items!, p => p.Id == high.Id);
        Assert.All(items!, p => Assert.True(p.Quantity < 5));
    }

    [Fact]
    public async Task UnhandledException_Returns500_WithoutDetails()
    {
        var response = await _client.GetAsync("/api/diagnostics/error");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("Секретна", text);
        Assert.DoesNotContain(AppContext.BaseDirectory.TrimEnd('/', '\\'), text);
    }

    [Fact]
    public async Task OpenApiDocument_DescribesAllRoutes()
    {
        string json = await _client.GetStringAsync("/openapi/v1.json");
        JsonElement paths = JsonDocument.Parse(json).RootElement.GetProperty("paths");

        JsonElement list = paths.TryGetProperty("/api/products", out var l) ? l : paths.GetProperty("/api/products/");
        JsonElement item = paths.GetProperty("/api/products/{id}");
        Assert.True(list.TryGetProperty("get", out _));
        Assert.True(list.TryGetProperty("post", out _));
        Assert.True(item.TryGetProperty("get", out _));
        Assert.True(item.TryGetProperty("put", out _));
        Assert.True(item.TryGetProperty("delete", out _));
        Assert.True(paths.TryGetProperty("/api/products/low-stock", out _));
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Responses_KeepCyrillicReadable()
    {
        ProductDto created = await CreateAsync(Valid(NewSku()));

        string raw = await _client.GetStringAsync($"/api/products/{created.Id}");

        Assert.Contains("Цемент М400", raw);
        Assert.Contains("\"quantity\":", raw); // camelCase-контракт для клієнтів
    }
}
