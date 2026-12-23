using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockTrack.Api.Auth;
using StockTrack.Api.Domain;

namespace StockTrack.Tests;

public sealed class AccessTests : IAsyncLifetime
{
    private const string Product = """{ "name": "Tea", "sku": "TEA-1" }""";
    private const string Update = """{ "name": "Tea", "reorderLevel": 1 }""";
    private const string Movement = """{ "type": "In", "quantity": 1 }""";

    private readonly StockTrackApi _api = new();

    public async Task InitializeAsync() =>
        await (await _api.CreateClientAsync(StockTrackApi.Editor)).AddProductAsync();

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Theory]
    [InlineData("GET", "/products", null, HttpStatusCode.OK)]
    [InlineData("GET", "/products/1", null, HttpStatusCode.OK)]
    [InlineData("GET", "/products/low-stock", null, HttpStatusCode.OK)]
    [InlineData("GET", "/products/1/movements", null, HttpStatusCode.OK)]
    [InlineData("POST", "/products", Product, HttpStatusCode.Created)]
    [InlineData("PUT", "/products/1", Update, HttpStatusCode.OK)]
    [InlineData("POST", "/products/1/movements", Movement, HttpStatusCode.Created)]
    public async Task Viewers_read_editors_also_change_and_everyone_else_is_refused(
        string method, string path, string? body, HttpStatusCode success)
    {
        var anonymous = await SendAsync(_api.CreateClient(), method, path, body);
        var viewer = await SendAsync(await _api.CreateClientAsync(StockTrackApi.Viewer), method, path, body);
        var editor = await SendAsync(await _api.CreateClientAsync(StockTrackApi.Editor), method, path, body);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(method == "GET" ? success : HttpStatusCode.Forbidden, viewer.StatusCode);
        Assert.Equal(success, editor.StatusCode);
    }

    [Theory]
    [InlineData(StockTrackApi.Editor, "not-the-right-password")]
    [InlineData("nobody", StockTrackApi.Password)]
    public async Task A_wrong_login_is_refused_without_saying_which_part_was_wrong(string username, string password)
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/auth/login", new { username, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("The username or password is wrong.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Too_many_logins_in_a_minute_are_refused()
    {
        var client = _api.CreateClient();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 11; i++)
        {
            var response = await client.PostAsJsonAsync("/auth/login", new { username = "nobody", password = "guess" });
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task A_token_the_api_did_not_issue_is_refused()
    {
        // The control: a token built here with the right values works, so the others
        // are refused for the one thing that differs.
        Assert.Equal(HttpStatusCode.OK, await UseTokenAsync(CreateToken()));

        Assert.Equal(HttpStatusCode.Unauthorized, await UseTokenAsync(CreateToken(key: "someone-elses-key-that-is-long-enough")));
        Assert.Equal(HttpStatusCode.Unauthorized, await UseTokenAsync(CreateToken(audience: "AnotherApp")));
        Assert.Equal(HttpStatusCode.Unauthorized, await UseTokenAsync(CreateToken(issuer: "AnotherApp")));
        Assert.Equal(HttpStatusCode.Unauthorized, await UseTokenAsync(CreateToken(expiresInMinutes: -5)));
        Assert.Equal(HttpStatusCode.Unauthorized, await UseTokenAsync(CreateToken(key: null)));
    }

    private async Task<HttpStatusCode> UseTokenAsync(string token)
    {
        var client = _api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return (await client.GetAsync("/products")).StatusCode;
    }

    private static string CreateToken(
        string? key = StockTrackApi.JwtKey,
        string issuer = "StockTrack",
        string audience = "StockTrack",
        int expiresInMinutes = 5) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddMinutes(-10),
            Expires = DateTime.UtcNow.AddMinutes(expiresInMinutes),
            Claims = new Dictionary<string, object> { [TokenService.RoleClaim] = nameof(UserRole.Editor) },

            // No key makes an unsigned token ("alg": "none").
            SigningCredentials = key is null
                ? null
                : new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)
        });

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, string? body) =>
        client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json")
        });
}
