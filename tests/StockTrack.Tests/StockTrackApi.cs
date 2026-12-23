using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using StockTrack.Api.Auth;
using StockTrack.Api.Products;

namespace StockTrack.Tests;

/// <summary>
/// Runs the real API against its own temporary SQLite file, so tests cover routing, validation,
/// SQL and constraints, and never share data.
/// </summary>
public sealed class StockTrackApi : WebApplicationFactory<Program>
{
    public const string Editor = "editor";
    public const string Viewer = "viewer";
    public const string Password = "only-for-these-tests";
    public const string JwtKey = "a-signing-key-only-used-by-the-tests";
    public const string AllowedOrigin = "https://shop.example";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"stocktrack-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:StockTrack", $"Data Source={_databasePath};Pooling=False");
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.UseSetting("Users:0:Username", Editor);
        builder.UseSetting("Users:0:Password", Password);
        builder.UseSetting("Users:0:Role", "Editor");
        builder.UseSetting("Users:1:Username", Viewer);
        builder.UseSetting("Users:1:Password", Password);
        builder.UseSetting("Users:1:Role", "Viewer");
    }

    /// <summary>A client that has signed in the way a real one would.</summary>
    public async Task<HttpClient> CreateClientAsync(string username)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/auth/login", new { username, password = Password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        File.Delete(_databasePath);
    }
}

public static class StockTrackClientExtensions
{
    public static async Task<ProductResponse> AddProductAsync(
        this HttpClient client, string sku = "TEA-500", int reorderLevel = 0, int openingStock = 0)
    {
        var response = await client.PostAsJsonAsync("/products", new { name = $"Product {sku}", sku, reorderLevel });
        response.EnsureSuccessStatusCode();
        var product = (await response.Content.ReadFromJsonAsync<ProductResponse>())!;

        if (openingStock > 0)
        {
            (await client.MoveStockAsync(product.Id, "In", openingStock)).EnsureSuccessStatusCode();
        }

        return product;
    }

    public static Task<HttpResponseMessage> MoveStockAsync(
        this HttpClient client, int productId, string type, int quantity, string? note = null) =>
        client.PostAsJsonAsync($"/products/{productId}/movements", new { type, quantity, note });

    public static async Task<int> GetQuantityAsync(this HttpClient client, int productId) =>
        (await client.GetFromJsonAsync<ProductResponse>($"/products/{productId}"))!.Quantity;
}
