using Backend.Data;
using Backend.Models;
using Backend.Repositories;
using Backend.Seed;
using Backend.Seed.Services;
using Backend.Seeding;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Seeding;

public sealed class AccountSeedServiceTests
{
    static AccountSeedServiceTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task CreatesUserWithAdminRoleForExistingEmployeeAndCanonicalizesEmail()
    {
        await using var fixture = await SeedFixture.CreateAsync();
        var employeeId = Guid.NewGuid();
        fixture.DbContext.Employees.Add(new Employee { EmployeeId = employeeId });
        await fixture.DbContext.SaveChangesAsync();

        var password = CreateValidPassword();
        var result = await fixture.Service.CreateAsync(
            "  Store.Employee@Example.com ",
            password,
            employeeId,
            createEmployee: false);

        Assert.Equal(AccountSeedStatus.Created, result.Status);
        var user = await fixture.DbContext.Users.SingleAsync();
        Assert.Equal("store.employee@example.com", user.Email);
        Assert.Equal(employeeId, user.EmployeeId);
        Assert.Equal(fixture.AdminRoleId, user.RoleId);
        Assert.True(user.IsActive);
        Assert.NotEqual(password, user.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, password));
        var linkedEmployee = await fixture.DbContext.Employees
            .Include(employee => employee.User)
            .SingleAsync();
        Assert.Equal(user.UserId, linkedEmployee.User!.UserId);
        Assert.Equal(1, await fixture.DbContext.Roles.CountAsync());
    }

    [Fact]
    public async Task RejectsSeedWhenAdminRoleDoesNotExist()
    {
        await using var fixture = await SeedFixture.CreateAsync(includeAdminRole: false);

        var result = await fixture.Service.CreateAsync(
            "new.user@example.com",
            CreateValidPassword(),
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.AdminRoleNotFound, result.Status);
        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Users.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Roles.CountAsync());
    }

    [Fact]
    public async Task RejectsInactiveAdminRoleWithoutChangingItOrCreatingAccountData()
    {
        await using var fixture = await SeedFixture.CreateAsync(isAdminActive: false);

        var result = await fixture.Service.CreateAsync(
            "new.user@example.com",
            CreateValidPassword(),
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.AdminRoleInactive, result.Status);
        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Users.CountAsync());
        var role = await fixture.DbContext.Roles.SingleAsync();
        Assert.Equal(fixture.AdminRoleId, role.RoleId);
        Assert.False(role.IsActive);
        Assert.True(role.IsSystemRole);
    }

    [Fact]
    public async Task RejectsAdminRoleThatIsNotSystemRoleWithoutChangingItOrCreatingAccountData()
    {
        await using var fixture = await SeedFixture.CreateAsync(isAdminSystemRole: false);

        var result = await fixture.Service.CreateAsync(
            "new.user@example.com",
            CreateValidPassword(),
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.AdminRoleNotSystemRole, result.Status);
        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Users.CountAsync());
        var role = await fixture.DbContext.Roles.SingleAsync();
        Assert.Equal(fixture.AdminRoleId, role.RoleId);
        Assert.True(role.IsActive);
        Assert.False(role.IsSystemRole);
    }

    [Fact]
    public async Task CreatesEmployeeAndUserInOneTransactionAndDoesNotOutputSecrets()
    {
        await using var fixture = await SeedFixture.CreateAsync();
        var password = CreateValidPassword();
        var databaseName = "BaoMartSeedTests";
        var input = new StringReader(
            $"CREATE:{databaseName}{Environment.NewLine}New.Employee@Example.com{Environment.NewLine}N{Environment.NewLine}");
        var output = new StringWriter();
        var error = new StringWriter();
        var passwordInputs = new Queue<string>([password, password]);
        var runner = new AccountSeedCommandRunner(
            fixture.Service,
            input,
            output,
            error,
            () => passwordInputs.Dequeue());

        var exitCode = await runner.RunAsync("Development", "test-server", databaseName);

        Assert.Equal(0, exitCode);
        Assert.Equal(1, await fixture.DbContext.Employees.CountAsync());
        var user = await fixture.DbContext.Users.SingleAsync();
        var employee = await fixture.DbContext.Employees.SingleAsync();
        Assert.Equal(employee.EmployeeId, user.EmployeeId);
        Assert.True(user.IsActive);
        Assert.DoesNotContain(password, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(password, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(user.PasswordHash, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(user.PasswordHash, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsDuplicateEmailWithoutCreatingAnotherUser()
    {
        await using var fixture = await SeedFixture.CreateAsync();
        var firstEmployeeId = Guid.NewGuid();
        var password = CreateValidPassword();

        var firstResult = await fixture.Service.CreateAsync(
            "cashier@example.com",
            password,
            firstEmployeeId,
            createEmployee: true);
        var existingUser = await fixture.DbContext.Users.SingleAsync();
        var managerRoleId = Guid.NewGuid();
        fixture.DbContext.Roles.Add(new Role
        {
            RoleId = managerRoleId,
            RoleCode = "MANAGER",
            RoleName = "Manager",
            IsSystemRole = true,
            IsActive = true
        });
        existingUser.RoleId = managerRoleId;
        existingUser.IsActive = false;
        await fixture.DbContext.SaveChangesAsync();
        var existingPasswordHash = existingUser.PasswordHash;
        var existingEmail = existingUser.Email;
        var existingEmployeeId = existingUser.EmployeeId;
        var employeeCount = await fixture.DbContext.Employees.CountAsync();
        var newEmployeeId = Guid.NewGuid();

        var duplicateResult = await fixture.Service.CreateAsync(
            " CASHIER@example.com ",
            password,
            newEmployeeId,
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.Created, firstResult.Status);
        Assert.Equal(AccountSeedStatus.EmailAlreadyExists, duplicateResult.Status);
        Assert.Equal(1, await fixture.DbContext.Users.CountAsync());
        Assert.Equal(employeeCount, await fixture.DbContext.Employees.CountAsync());
        var unchangedUser = await fixture.DbContext.Users.SingleAsync();
        Assert.Equal(existingEmail, unchangedUser.Email);
        Assert.Equal(existingPasswordHash, unchangedUser.PasswordHash);
        Assert.False(unchangedUser.IsActive);
        Assert.Equal(managerRoleId, unchangedUser.RoleId);
        Assert.Equal(existingEmployeeId, unchangedUser.EmployeeId);
        Assert.Equal(2, await fixture.DbContext.Roles.CountAsync());
    }

    [Fact]
    public async Task RejectsEmployeeThatAlreadyHasAUser()
    {
        await using var fixture = await SeedFixture.CreateAsync();
        var employeeId = await fixture.AddEmployeeAsync();
        var password = CreateValidPassword();

        var firstResult = await fixture.Service.CreateAsync(
            "first.user@example.com",
            password,
            employeeId,
            createEmployee: false);
        var existingUser = await fixture.DbContext.Users.SingleAsync();
        var existingEmail = existingUser.Email;
        var existingPasswordHash = existingUser.PasswordHash;
        var existingRoleId = existingUser.RoleId;
        var result = await fixture.Service.CreateAsync(
            "second.user@example.com",
            password,
            employeeId,
            createEmployee: false);

        Assert.Equal(AccountSeedStatus.Created, firstResult.Status);
        Assert.Equal(AccountSeedStatus.EmployeeAlreadyHasUser, result.Status);
        Assert.Equal(1, await fixture.DbContext.Users.CountAsync());
        var unchangedUser = await fixture.DbContext.Users.SingleAsync();
        Assert.Equal(existingEmail, unchangedUser.Email);
        Assert.Equal(existingPasswordHash, unchangedUser.PasswordHash);
        Assert.True(unchangedUser.IsActive);
        Assert.Equal(existingRoleId, unchangedUser.RoleId);
        Assert.Equal(employeeId, unchangedUser.EmployeeId);
    }

    [Fact]
    public async Task RollsBackNewEmployeeWhenUserInsertFails()
    {
        await using var fixture = await SeedFixture.CreateAsync();
        var adminRole = await fixture.DbContext.Roles.AsNoTracking().SingleAsync();
        await fixture.DbContext.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER FailUserInsert BEFORE INSERT ON Users BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            fixture.Service.CreateAsync(
                "new.user@example.com",
                CreateValidPassword(),
                Guid.NewGuid(),
                createEmployee: true));

        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Users.CountAsync());
        var unchangedAdminRole = await fixture.DbContext.Roles.AsNoTracking().SingleAsync();
        Assert.Equal(adminRole.RoleId, unchangedAdminRole.RoleId);
        Assert.Equal(adminRole.RoleCode, unchangedAdminRole.RoleCode);
        Assert.Equal(adminRole.RoleName, unchangedAdminRole.RoleName);
        Assert.Equal(adminRole.IsSystemRole, unchangedAdminRole.IsSystemRole);
        Assert.Equal(adminRole.IsActive, unchangedAdminRole.IsActive);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(128)]
    public async Task AcceptsPasswordLengthBoundaries(int length)
    {
        await using var fixture = await SeedFixture.CreateAsync();

        var result = await fixture.Service.CreateAsync(
            "valid.user@example.com",
            new string('A', length),
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.Created, result.Status);
    }

    [Theory]
    [InlineData("AAAAAAAAAAAAAA")]
    [InlineData("short")]
    [InlineData("Password 12345!")]
    [InlineData("PasswordWithé123!")]
    public async Task RejectsPasswordsThatViolateAdr019(string password)
    {
        await using var fixture = await SeedFixture.CreateAsync();

        var result = await fixture.Service.CreateAsync(
            "valid.user@example.com",
            password,
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.InvalidPassword, result.Status);
        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
        Assert.Equal(0, await fixture.DbContext.Users.CountAsync());
    }

    [Fact]
    public async Task RejectsPasswordLongerThan128Characters()
    {
        await using var fixture = await SeedFixture.CreateAsync();

        var result = await fixture.Service.CreateAsync(
            "valid.user@example.com",
            new string('A', 129),
            Guid.NewGuid(),
            createEmployee: true);

        Assert.Equal(AccountSeedStatus.InvalidPassword, result.Status);
        Assert.Equal(0, await fixture.DbContext.Employees.CountAsync());
    }

    [Fact]
    public async Task RequiresExplicitTargetConfirmationBeforeCallingSeedService()
    {
        var seedService = new RecordingSeedService();
        var runner = new AccountSeedCommandRunner(
            seedService,
            new StringReader($"wrong{Environment.NewLine}"),
            new StringWriter(),
            new StringWriter(),
            () => throw new InvalidOperationException("Password reader should not be reached."));

        var exitCode = await runner.RunAsync("Development", "test-server", "test-database");

        Assert.Equal(2, exitCode);
        Assert.Equal(0, seedService.CallCount);
    }

    [Fact]
    public async Task ReportsDatabaseSchemaNotReadyWithoutExposingSensitiveData()
    {
        var seedService = new RecordingSeedService(AccountSeedStatus.DatabaseSchemaNotReady);
        var databaseName = "SeedSchemaNotReadyTests";
        var password = CreateValidPassword();
        var passwordInputs = new Queue<string>([password, password]);
        var output = new StringWriter();
        var error = new StringWriter();
        var runner = new AccountSeedCommandRunner(
            seedService,
            new StringReader(
                $"CREATE:{databaseName}{Environment.NewLine}new.user@example.com{Environment.NewLine}N{Environment.NewLine}"),
            output,
            error,
            () => passwordInputs.Dequeue());

        var exitCode = await runner.RunAsync("Development", "test-server", databaseName);

        Assert.Equal(1, exitCode);
        Assert.Equal(1, seedService.CallCount);
        Assert.Contains("apply the approved role migration", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(password, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(password, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BackendAssemblyDoesNotReferenceSeedCommandAssembly()
    {
        var backendReferences = typeof(AppDbContext).Assembly.GetReferencedAssemblies();
        var seedAssemblyName = typeof(AccountSeedCommandRunner).Assembly.GetName().Name;

        Assert.DoesNotContain(backendReferences, reference => reference.Name == seedAssemblyName);
    }

    private static string CreateValidPassword()
    {
        return $"TestOnly{Guid.NewGuid():N}!";
    }

    private sealed class SeedFixture(
        SqliteConnection connection,
        AppDbContext dbContext,
        AccountSeedService service) : IAsyncDisposable
    {
        public AppDbContext DbContext { get; } = dbContext;

        public AccountSeedService Service { get; } = service;

        public Guid AdminRoleId { get; private set; }

        public static async Task<SeedFixture> CreateAsync(
            bool includeAdminRole = true,
            bool isAdminActive = true,
            bool isAdminSystemRole = true)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            SqliteTestProvider.RegisterEmailCollation(connection);
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            var dbContext = new AppDbContext(options);
            await dbContext.Database.EnsureCreatedAsync();
            var adminRoleId = Guid.Empty;
            if (includeAdminRole)
            {
                adminRoleId = Guid.NewGuid();
                dbContext.Roles.Add(new Role
                {
                    RoleId = adminRoleId,
                    RoleCode = "ADMIN",
                    RoleName = "Admin",
                    IsSystemRole = isAdminSystemRole,
                    IsActive = isAdminActive
                });
                await dbContext.SaveChangesAsync();
            }

            var service = new AccountSeedService(
                new AccountSeedRepository(dbContext),
                new PasswordHasher<User>());

            return new SeedFixture(connection, dbContext, service)
            {
                AdminRoleId = adminRoleId
            };
        }

        public async Task<Guid> AddEmployeeAsync()
        {
            var employeeId = Guid.NewGuid();
            DbContext.Employees.Add(new Employee { EmployeeId = employeeId });
            await DbContext.SaveChangesAsync();
            return employeeId;
        }

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class RecordingSeedService(
        AccountSeedStatus status = AccountSeedStatus.Created) : IAccountSeedService
    {
        public int CallCount { get; private set; }

        public Task<AccountSeedResult> CreateAsync(
            string email,
            string password,
            Guid employeeId,
            bool createEmployee,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new AccountSeedResult(
                status,
                employeeId,
                status == AccountSeedStatus.Created ? Guid.NewGuid() : null));
        }
    }
}
