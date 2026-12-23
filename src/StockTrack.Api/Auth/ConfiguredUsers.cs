using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Data;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Auth;

/// <summary>One entry of the "Users" setting.</summary>
public class ConfiguredUser
{
    public string Username { get; set; } = "";

    public string Password { get; set; } = "";

    public UserRole? Role { get; set; }
}

public static class ConfiguredUsers
{
    public const int MinPasswordLength = 12;

    /// <summary>
    /// Adds the users in the "Users" setting that do not exist yet. Existing users are left alone.
    /// Only a hash of each password is saved.
    /// </summary>
    public static async Task AddMissingAsync(
        StockDbContext db, IPasswordHasher<User> hasher, IEnumerable<ConfiguredUser> configured)
    {
        foreach (var entry in configured)
        {
            var username = User.NormalizeUsername(entry.Username);

            if (username.Length is 0 or > User.MaxUsernameLength
                || entry.Password.Length < MinPasswordLength
                || entry.Role is not { } role)
            {
                throw new InvalidOperationException(
                    $"User '{username}' in the Users setting needs a username of up to {User.MaxUsernameLength} "
                    + $"characters, a password of at least {MinPasswordLength} and a role (Editor or Viewer).");
            }

            if (await db.Users.AnyAsync(u => u.Username == username))
            {
                continue;
            }

            var user = new User { Username = username, Role = role };
            user.PasswordHash = hasher.HashPassword(user, entry.Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }
    }
}
