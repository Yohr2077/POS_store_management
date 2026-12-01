namespace Backend.Models;

public sealed class Role
{
    public Guid RoleId { get; set; }

    public string RoleCode { get; set; } = null!;

    public string RoleName { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsSystemRole { get; set; }

    public bool IsActive { get; set; }

    public ICollection<User> Users { get; set; } = new List<User>();
}
