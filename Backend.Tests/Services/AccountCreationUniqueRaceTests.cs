using System.Reflection;
using Backend.Authorization;
using Backend.Data;
using Backend.DTOs.Accounts;
using Backend.Models;
using Backend.Repositories;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Backend.Tests.Services;

/// <summary>
/// A concurrent POST /accounts can pass every pre-check and still lose the race at the unique
/// indexes on SQL Server. These tests run the real AccountManagementService on an in-memory SQLite
/// database (never BaoMart) and make SaveChanges fail with the SQL Server error the losing request
/// would get, to check how the unique violation is reported.
/// </summary>
public sealed class AccountCreationUniqueRaceTests : IAsyncLifetime
{
    private const string Password = "Valid.Test.Password123!";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ThrowOnSaveInterceptor _interceptor = new();
    private Guid _employeeId;

    public async Task InitializeAsync()
    {
        SqliteTestProvider.Initialize();
        await _connection.OpenAsync();
        SqliteTestProvider.RegisterEmailCollation(_connection);
        await using var db = CreateContext();
        await db.Database.EnsureCreatedAsync();
        db.Roles.Add(new Role
        {
            RoleId = Guid.NewGuid(),
            RoleCode = RoleAuthorizationPolicies.CashierRole,
            RoleName = RoleAuthorizationPolicies.CashierRole,
            IsSystemRole = true,
            IsActive = true
        });
        _employeeId = Guid.NewGuid();
        db.Employees.Add(new Employee { EmployeeId = _employeeId, FullName = "Race Candidate", IsActive = true });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    public static TheoryData<int, string, ManagementError> UniqueViolations => new()
    {
        {
            2601,
            "Cannot insert duplicate key row in object 'dbo.Users' with unique index 'IX_Users_EmployeeId'. The duplicate key value is (6f1c2d4e-0000-0000-0000-000000000001).",
            ManagementError.EmployeeAlreadyHasAccount
        },
        {
            2627,
            "Violation of UNIQUE KEY constraint 'IX_Users_EmployeeId'. Cannot insert duplicate key in object 'dbo.Users'. The duplicate key value is (6f1c2d4e-0000-0000-0000-000000000001).",
            ManagementError.EmployeeAlreadyHasAccount
        },
        {
            2601,
            "Cannot insert duplicate key row in object 'dbo.Users' with unique index 'IX_Users_Email'. The duplicate key value is (race@example.com).",
            ManagementError.Conflict
        },
        {
            // The duplicate key value (an email) mentions the other index; only the index name counts.
            2601,
            "Cannot insert duplicate key row in object 'dbo.Users' with unique index 'IX_Users_Email'. The duplicate key value is (x'IX_Users_EmployeeId'@example.com).",
            ManagementError.Conflict
        },
        {
            // Unidentifiable (e.g. localized) message: keep the previous email conflict.
            2601,
            "Không thể chèn dòng khóa trùng lặp.",
            ManagementError.Conflict
        }
    };

    [Theory]
    [MemberData(nameof(UniqueViolations))]
    public async Task UniqueViolationOnInsertIsReportedByTheViolatedIndex(
        int sqlErrorNumber,
        string sqlErrorMessage,
        ManagementError expected)
    {
        _interceptor.Next = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            CreateSqlException(sqlErrorNumber, sqlErrorMessage));

        await using var db = CreateContext();
        var service = new AccountManagementService(
            db,
            new EmployeeAccountRepository(db),
            new PasswordHasher<User>());
        var result = await service.CreateAsync(
            new CreateAccountRequest
            {
                EmployeeId = _employeeId,
                Email = "race@example.com",
                Password = Password,
                RoleCode = RoleAuthorizationPolicies.CashierRole
            },
            CancellationToken.None);

        Assert.Equal(expected, result.Error);
        Assert.Null(result.Value);
        Assert.True(_interceptor.Fired);
        await using var check = CreateContext();
        Assert.False(await check.Users.AnyAsync());
    }

    [Fact]
    public async Task NonUniqueDatabaseErrorsAreNotMappedToAConflict()
    {
        _interceptor.Next = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            CreateSqlException(547, "The INSERT statement conflicted with the FOREIGN KEY constraint 'FK_Users_Roles_RoleId'."));

        await using var db = CreateContext();
        var service = new AccountManagementService(
            db,
            new EmployeeAccountRepository(db),
            new PasswordHasher<User>());

        await Assert.ThrowsAsync<DbUpdateException>(() => service.CreateAsync(
            new CreateAccountRequest
            {
                EmployeeId = _employeeId,
                Email = "race@example.com",
                Password = Password,
                RoleCode = RoleAuthorizationPolicies.CashierRole
            },
            CancellationToken.None));
        await using var check = CreateContext();
        Assert.False(await check.Users.AnyAsync());
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(_interceptor)
            .Options;
        return new AppDbContext(options);
    }

    /// <summary>
    /// Builds a SqlException through SqlClient's non-public factory (no public constructor exists),
    /// the same shape SQL Server returns for a failed INSERT.
    /// </summary>
    private static SqlException CreateSqlException(int number, string message)
    {
        const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
        var errorConstructor = typeof(SqlError).GetConstructors(instance)
            .OrderByDescending(constructor => constructor.GetParameters().Length)
            .First();
        var arguments = errorConstructor.GetParameters()
            .Select(parameter => parameter.Name switch
            {
                "infoNumber" => (object?)number,
                "errorMessage" => message,
                "server" => "test",
                "procedure" => string.Empty,
                _ => parameter.ParameterType.IsValueType
                    ? Activator.CreateInstance(parameter.ParameterType)
                    : null
            })
            .ToArray();
        var error = (SqlError)errorConstructor.Invoke(arguments);

        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        typeof(SqlErrorCollection).GetMethod("Add", instance)!.Invoke(errors, [error]);

        var factory = typeof(SqlException)
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .First(method => method.Name == "CreateException"
                && method.GetParameters().Select(parameter => parameter.ParameterType)
                    .SequenceEqual([typeof(SqlErrorCollection), typeof(string)]));
        var exception = (SqlException)factory.Invoke(null, [errors, "16.00.0000"])!;
        Assert.Equal(number, exception.Number);
        return exception;
    }

    /// <summary>Fails the next SaveChanges with the given exception, before anything is written.</summary>
    private sealed class ThrowOnSaveInterceptor : SaveChangesInterceptor
    {
        public Exception? Next { get; set; }

        public bool Fired { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Next is { } exception)
            {
                Next = null;
                Fired = true;
                throw exception;
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
