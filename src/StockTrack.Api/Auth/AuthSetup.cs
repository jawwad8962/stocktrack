using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Auth;

public static class AuthSetup
{
    /// <summary>Policy for every endpoint that changes something.</summary>
    public const string CanEdit = "CanEdit";

    public const string LoginRateLimit = "Login";

    public static void AddStockTrackAuth(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<JwtOptions>()
            .BindConfiguration("Jwt")
            .PostConfigure(jwt =>
            {
                // Lets a fresh clone run without setup. Tokens stop working when the API restarts.
                if (builder.Environment.IsDevelopment() && jwt.Key.Length == 0)
                {
                    jwt.Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(JwtOptions.MinKeyBytes));
                }
            })
            .Validate(
                jwt => Encoding.UTF8.GetByteCount(jwt.Key) >= JwtOptions.MinKeyBytes,
                $"Set Jwt:Key to a random secret of at least {JwtOptions.MinKeyBytes} characters.")
            .Validate(jwt => jwt.LifetimeMinutes > 0, "Jwt:LifetimeMinutes must be above 0.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.SigningKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = TokenService.RoleClaim
                };
            });

        services.AddAuthorizationBuilder()
            // An endpoint that says nothing about access needs a signed-in user, so a new one
            // cannot be left open by mistake.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(CanEdit, policy => policy.RequireRole(nameof(UserRole.Editor)));

        // Slows down password guessing.
        var attemptsPerMinute = builder.Configuration.GetValue("LoginAttemptsPerMinute", 10);
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = attemptsPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
        });

        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<TokenService>();
    }
}
