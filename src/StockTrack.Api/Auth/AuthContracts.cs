using System.ComponentModel.DataAnnotations;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Auth;

public record LoginRequest(
    [Required, MaxLength(User.MaxUsernameLength)] string? Username,
    [Required, MaxLength(200)] string? Password);

public record LoginResponse(string AccessToken, string TokenType, DateTime ExpiresAt, UserRole Role);
