namespace Backend.Models;

public sealed class Employee
{
    public Guid EmployeeId { get; set; }

    public string? FullName { get; set; }

    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; } = true;

    public User? User { get; set; }
}
