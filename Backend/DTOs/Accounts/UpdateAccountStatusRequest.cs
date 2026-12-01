namespace Backend.DTOs.Accounts;

/// <summary>Payload for enabling or disabling an account and its employee.</summary>
public sealed record UpdateAccountStatusRequest
{
    public required bool IsActive { get; init; }
}
