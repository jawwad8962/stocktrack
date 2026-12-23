using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace StockTrack.Api.Auth;

public class JwtOptions
{
    public const int MinKeyBytes = 32;

    /// <summary>Signs the tokens. Anyone who has it can sign in as anyone, so it is never in the repo.</summary>
    public string Key { get; set; } = "";

    public string Issuer { get; set; } = "StockTrack";

    public string Audience { get; set; } = "StockTrack";

    public int LifetimeMinutes { get; set; } = 60;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}
