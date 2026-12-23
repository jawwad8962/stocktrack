namespace StockTrack.Api.Domain;

public enum UserRole
{
    /// <summary>Can look at products and stock, but change nothing.</summary>
    Viewer,

    /// <summary>Can also add and update products and record stock movements.</summary>
    Editor
}

public class User
{
    public const int MaxUsernameLength = 50;

    public int Id { get; init; }

    public required string Username { get; init; }

    public string PasswordHash { get; set; } = "";

    public required UserRole Role { get; init; }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();
}
