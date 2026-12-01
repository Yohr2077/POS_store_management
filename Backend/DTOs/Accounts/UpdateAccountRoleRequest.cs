using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Accounts;

/// <summary>Payload for assigning one of the four fixed system roles.</summary>
public sealed record UpdateAccountRoleRequest
{
    [Required]
    public required string RoleCode { get; init; }
}
