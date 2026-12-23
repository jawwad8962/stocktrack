using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Data;
using StockTrack.Api.Domain;
using StockTrack.Api.Errors;

namespace StockTrack.Api.Auth;

public static class AuthEndpoints
{
    // Checked when the username is unknown, so that answer takes as long as a wrong password
    // and the response time does not reveal which usernames exist.
    private static readonly User Nobody = new() { Username = "", Role = UserRole.Viewer };
    private static readonly string NobodyHash = new PasswordHasher<User>().HashPassword(Nobody, Guid.NewGuid().ToString());

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", Login)
            .WithTags("Sign in")
            .WithSummary("Sign in and get an access token")
            .AllowAnonymous()
            .RequireRateLimiting(AuthSetup.LoginRateLimit)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> Login(
        LoginRequest request,
        StockDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokens,
        CancellationToken cancellationToken)
    {
        // Validation has already refused a request without a username or password.
        var username = User.NormalizeUsername(request.Username!);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Username == username, cancellationToken);

        var check = hasher.VerifyHashedPassword(user ?? Nobody, user?.PasswordHash ?? NobodyHash, request.Password!);

        return user is null || check == PasswordVerificationResult.Failed
            ? Problems.WrongLogin()
            : TypedResults.Ok(tokens.CreateToken(user));
    }
}
