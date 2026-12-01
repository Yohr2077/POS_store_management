namespace Backend.DTOs.Auth;

/// <summary>Login response contract defined by ADR-015.</summary>
public sealed class LoginResponseDto
{
    public required string AccessToken { get; init; }

    public required string TokenType { get; init; } = "Bearer";

    /// <summary>Token lifetime in seconds.</summary>
    public required int ExpiresIn { get; init; }

    public required AuthUserDto User { get; init; }
}
