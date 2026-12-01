namespace Backend.Services;

public sealed record AccessTokenResult(
    string AccessToken,
    string TokenType,
    int ExpiresIn);
