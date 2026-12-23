using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace StockTrack.Tests;

/// <summary>What protects the API once it is reachable from the internet.</summary>
public sealed class PublicExposureTests : IDisposable
{
    private readonly StockTrackApi _api = new();

    public void Dispose() => _api.Dispose();

    [Theory]
    [InlineData("localhost", HttpStatusCode.Unauthorized)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    public async Task Only_allowed_hosts_are_answered(string host, HttpStatusCode expected)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/products");
        request.Headers.Host = host;

        var response = await _api.CreateClient().SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(StockTrackApi.AllowedOrigin, true)]
    [InlineData("https://evil.example", false)]
    public async Task Only_allowed_origins_may_call_from_a_browser(string origin, bool allowed)
    {
        // The check a browser sends before a request with an Authorization header.
        var request = new HttpRequestMessage(HttpMethod.Options, "/products");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        var response = await _api.CreateClient().SendAsync(request);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins)
            && origins.Single() == origin);
    }

    [Fact]
    public async Task Responses_carry_security_headers_even_when_refused()
    {
        var response = await _api.CreateClient().GetAsync("/products");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.StartsWith("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public void Production_does_not_start_without_a_strong_signing_key(string key)
    {
        using var api = _api.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Jwt:Key", key);
        });

        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());
        Assert.Contains("Jwt:Key", error.Message);
    }
}
