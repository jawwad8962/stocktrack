using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StockTrack.Api.Products;

namespace StockTrack.Tests;

public sealed class ProductTests : IAsyncLifetime
{
    private readonly StockTrackApi _api = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await _api.CreateClientAsync(StockTrackApi.Editor);

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Low_stock_includes_a_product_exactly_at_its_reorder_level()
    {
        await _client.AddProductAsync("BELOW", reorderLevel: 5, openingStock: 4);
        await _client.AddProductAsync("EXACT", reorderLevel: 5, openingStock: 5);
        await _client.AddProductAsync("ABOVE", reorderLevel: 5, openingStock: 6);

        var lowStock = await _client.GetFromJsonAsync<List<ProductResponse>>("/products/low-stock");

        Assert.Equal(["BELOW", "EXACT"], lowStock!.Select(p => p.Sku));
    }

    [Fact]
    public async Task A_new_product_starts_with_no_stock()
    {
        var response = await _client.PostAsJsonAsync(
            "/products", new { name = "Green tea", sku = "tea-100", reorderLevel = 5 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await _client.GetFromJsonAsync<ProductResponse>(response.Headers.Location);
        Assert.Equal(new ProductResponse(product!.Id, "Green tea", "TEA-100", 0, 5), product);
    }

    [Fact]
    public async Task A_duplicate_sku_is_refused_whatever_its_case()
    {
        await _client.AddProductAsync("TEA-500");

        var response = await _client.PostAsJsonAsync("/products", new { name = "Other tea", sku = " tea-500 " });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task The_same_sku_added_twice_at_the_same_moment_is_saved_once()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(
            _ => _client.PostAsJsonAsync("/products", new { name = "Tea", sku = "TEA-500" })));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("""{ "sku": "A-1" }""")]
    [InlineData("""{ "name": "   ", "sku": "A-1" }""")]
    [InlineData("""{ "name": "Tea", "sku": "A-1", "reorderLevel": -1 }""")]
    [InlineData("""{ "name": "Tea", "sku": "A-1", "reorderLevel": "many" }""")]
    [InlineData("""{ "name": """)]
    public async Task Bad_input_returns_400(string body)
    {
        var response = await _client.PostAsync("/products", JsonBody(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Update_changes_the_name_and_reorder_level_only()
    {
        var product = await _client.AddProductAsync("TEA-500", openingStock: 8);

        var response = await _client.PutAsJsonAsync(
            $"/products/{product.Id}", new { name = "Strong tea", reorderLevel = 3 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new ProductResponse(product.Id, "Strong tea", "TEA-500", 8, 3),
            await _client.GetFromJsonAsync<ProductResponse>($"/products/{product.Id}"));
    }

    [Fact]
    public async Task Update_refuses_to_set_the_quantity()
    {
        var product = await _client.AddProductAsync(openingStock: 8);

        var response = await _client.PutAsync(
            $"/products/{product.Id}",
            JsonBody("""{ "name": "Tea", "reorderLevel": 3, "quantity": 500 }"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("$.quantity", problem!.Detail);
        Assert.Equal(8, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task A_missing_product_returns_404()
    {
        var get = await _client.GetAsync("/products/999");
        var put = await _client.PutAsJsonAsync("/products/999", new { name = "Tea", reorderLevel = 1 });

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
    }

    private static StringContent JsonBody(string json) => new(json, System.Text.Encoding.UTF8, "application/json");
}
