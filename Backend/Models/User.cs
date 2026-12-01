namespace Backend.Models;

public sealed class User
{
    private string _email = null!;

    public Guid UserId { get; set; }

    public Guid EmployeeId { get; set; }

    public Guid RoleId { get; set; }

    public string Email
    {
        get => _email;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _email = value.Trim().ToLowerInvariant();
        }
    }

    public string PasswordHash { get; set; } = null!;

    public bool IsActive { get; set; }

    public Employee Employee { get; set; } = null!;

    public Role Role { get; set; } = null!;
}
