using Backend.Seed.Services;
using Backend.Seeding;

namespace Backend.Seed;

public sealed class AccountSeedCommandRunner(
    IAccountSeedService accountSeedService,
    TextReader input,
    TextWriter output,
    TextWriter error,
    Func<string> readHiddenPassword)
{
    public async Task<int> RunAsync(
        string environment,
        string server,
        string database,
        CancellationToken cancellationToken = default)
    {
        output.WriteLine($"Environment: {environment}");
        output.WriteLine($"SQL Server: {server}");
        output.WriteLine($"Database: {database}");

        var expectedConfirmation = environment.Equals(
            "Production",
            StringComparison.OrdinalIgnoreCase)
            ? $"CREATE PRODUCTION:{database}"
            : $"CREATE:{database}";
        output.WriteLine($"Type exactly '{expectedConfirmation}' to continue:");

        if (!string.Equals(
                input.ReadLine(),
                expectedConfirmation,
                StringComparison.Ordinal))
        {
            error.WriteLine("Confirmation did not match. No seed operation was started.");
            return 2;
        }

        output.WriteLine("Email:");
        var email = input.ReadLine();
        if (email is null)
        {
            error.WriteLine("Email input was not provided.");
            return 2;
        }

        output.WriteLine("Use an existing EmployeeId or create a new Employee? [E/N]");
        var employeeChoice = input.ReadLine();
        var createEmployee = string.Equals(employeeChoice, "N", StringComparison.OrdinalIgnoreCase);
        Guid employeeId;

        if (createEmployee)
        {
            employeeId = Guid.NewGuid();
            output.WriteLine($"New EmployeeId: {employeeId:D}");
        }
        else if (string.Equals(employeeChoice, "E", StringComparison.OrdinalIgnoreCase))
        {
            output.WriteLine("EmployeeId GUID:");
            var employeeIdInput = input.ReadLine();
            if (!Guid.TryParse(employeeIdInput, out employeeId) || employeeId == Guid.Empty)
            {
                error.WriteLine("EmployeeId must be a non-empty GUID.");
                return 2;
            }
        }
        else
        {
            error.WriteLine("Choose E for an existing Employee or N to create one.");
            return 2;
        }

        output.WriteLine("Password (input is hidden):");
        var password = readHiddenPassword();
        output.WriteLine("Confirm password (input is hidden):");
        var passwordConfirmation = readHiddenPassword();
        if (!string.Equals(password, passwordConfirmation, StringComparison.Ordinal))
        {
            error.WriteLine("Password confirmation did not match.");
            return 2;
        }

        var result = await accountSeedService.CreateAsync(
            email,
            password,
            employeeId,
            createEmployee,
            cancellationToken);

        return WriteResult(result);
    }

    private int WriteResult(AccountSeedResult result)
    {
        switch (result.Status)
        {
            case AccountSeedStatus.Created:
                output.WriteLine($"Account created. EmployeeId: {result.EmployeeId:D}; UserId: {result.UserId:D}");
                return 0;
            case AccountSeedStatus.InvalidEmail:
                error.WriteLine("Email is invalid or exceeds 254 characters.");
                break;
            case AccountSeedStatus.InvalidPassword:
                error.WriteLine("Password must meet ADR-019 requirements.");
                break;
            case AccountSeedStatus.InvalidEmployeeId:
                error.WriteLine("EmployeeId must be a non-empty GUID.");
                break;
            case AccountSeedStatus.AdminRoleNotFound:
                error.WriteLine(
                    "The required ADMIN role was not found. Apply the approved role migration or verify role data. No data was changed.");
                break;
            case AccountSeedStatus.AdminRoleInactive:
                error.WriteLine(
                    "The ADMIN role is inactive. Verify role data before seeding. No data was changed.");
                break;
            case AccountSeedStatus.AdminRoleNotSystemRole:
                error.WriteLine(
                    "The ADMIN role is not marked as a system role. Verify role data before seeding. No data was changed.");
                break;
            case AccountSeedStatus.EmailAlreadyExists:
                error.WriteLine("A User with this Email already exists. Existing data was not changed.");
                break;
            case AccountSeedStatus.EmployeeNotFound:
                error.WriteLine("The selected Employee does not exist. No data was changed.");
                break;
            case AccountSeedStatus.EmployeeAlreadyExists:
                error.WriteLine("The selected new EmployeeId already exists. No data was changed.");
                break;
            case AccountSeedStatus.EmployeeAlreadyHasUser:
                error.WriteLine("The selected Employee already has a User. Existing data was not changed.");
                break;
            case AccountSeedStatus.DatabaseSchemaNotReady:
                error.WriteLine(
                    "Required User/Role schema or indexes are missing. No data was changed; apply the approved role migration before seeding.");
                break;
            default:
                error.WriteLine("Seed operation returned an unsupported result.");
                break;
        }

        return 1;
    }
}
