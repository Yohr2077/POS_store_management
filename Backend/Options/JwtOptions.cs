namespace Backend.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string Issuer = "BaoMart";
    public const string Audience = "BaoMart.Web";
    public const string TokenType = "Bearer";
    public const int AccessTokenLifetimeSeconds = 1800;
    public static readonly TimeSpan ClockSkew = TimeSpan.Zero;

    public string? SigningKey { get; set; }
}
