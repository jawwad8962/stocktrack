using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StockTrack.Api.Domain;
using StockTrack.Api.Movements;

namespace StockTrack.Tests;

public sealed class StockMovementTests : IAsyncLifetime
{
    private readonly StockTrackApi _api = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await _api.CreateClientAsync(StockTrackApi.Editor);

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Stock_in_increases_the_quantity()
    {
        var product = await _client.AddProductAsync(openingStock: 10);

        var response = await _client.MoveStockAsync(product.Id, "In", 5);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(15, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task Stock_out_decreases_the_quantity()
    {
        var product = await _client.AddProductAsync(openingStock: 10);

        var response = await _client.MoveStockAsync(product.Id, "Out", 4);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(6, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task Stock_out_above_the_available_quantity_is_refused_and_changes_nothing()
    {
        var product = await _client.AddProductAsync(openingStock: 3);

        var response = await _client.MoveStockAsync(product.Id, "Out", 4);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Cannot take out 4. Only 3 in stock.", problem!.Detail);
        Assert.Equal(3, await _client.GetQuantityAsync(product.Id));
        Assert.Single(await GetHistoryAsync(product.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task A_movement_of_zero_or_less_is_refused(int quantity)
    {
        var product = await _client.AddProductAsync(openingStock: 10);

        var response = await _client.MoveStockAsync(product.Id, "In", quantity);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(10, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task A_movement_without_a_type_is_refused()
    {
        var product = await _client.AddProductAsync();

        var response = await _client.PostAsJsonAsync($"/products/{product.Id}/movements", new { quantity = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task Selling_all_the_stock_is_allowed()
    {
        var product = await _client.AddProductAsync(openingStock: 3);

        var response = await _client.MoveStockAsync(product.Id, "Out", 3);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0, await _client.GetQuantityAsync(product.Id));
    }

    [Fact]
    public async Task Sales_at_the_same_moment_cannot_oversell()
    {
        var product = await _client.AddProductAsync(openingStock: 10);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 30).Select(_ => _client.MoveStockAsync(product.Id, "Out", 1)));

        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(20, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, await _client.GetQuantityAsync(product.Id));
        Assert.Equal(10, (await GetHistoryAsync(product.Id)).Count(m => m.Type == MovementType.Out));
    }

    [Fact]
    public async Task History_is_newest_first_and_adds_up_to_the_quantity()
    {
        var product = await _client.AddProductAsync();
        await _client.MoveStockAsync(product.Id, "In", 20, "Delivery");
        await _client.MoveStockAsync(product.Id, "Out", 7, "Counter sale");

        var history = await GetHistoryAsync(product.Id);

        Assert.Equal(["Counter sale", "Delivery"], history.Select(m => m.Note));
        Assert.All(history, m => Assert.Equal(DateTimeKind.Utc, m.CreatedAt.Kind));
        Assert.Equal(
            await _client.GetQuantityAsync(product.Id),
            history.Sum(m => m.Type == MovementType.In ? m.Quantity : -m.Quantity));
    }

    [Fact]
    public async Task Movements_for_a_missing_product_return_404()
    {
        var post = await _client.MoveStockAsync(999, "In", 5);
        var get = await _client.GetAsync("/products/999/movements");

        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    private async Task<List<MovementResponse>> GetHistoryAsync(int productId) =>
        (await _client.GetFromJsonAsync<List<MovementResponse>>(
            $"/products/{productId}/movements", StockTrackApi.Json))!;
}
