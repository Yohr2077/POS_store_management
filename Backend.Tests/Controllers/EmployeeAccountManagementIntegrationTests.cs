using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Backend.Authorization;
using Backend.Controllers;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.DTOs.Employees;
using Backend.ExceptionHandling;
using Backend.Models;
using Backend.Options;
using Backend.Repositories;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

public sealed class EmployeeAccountManagementIntegrationTests
{
    private const string TestPassword = "Valid.Test.Password123!";

    static EmployeeAccountManagementIntegrationTests()
    {
        SqliteTestProvider.Initialize();
    }






    [Fact]
    public async Task LastActiveAdminCannotBeDisabledOrDemoted()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        using var disableRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/accounts/{admin.UserId}/status",
            admin.AccessToken,
            new { isActive = false });
        using var disableResponse = await host.Client.SendAsync(disableRequest);
        Assert.Equal(HttpStatusCode.Conflict, disableResponse.StatusCode);

        using var demoteRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/accounts/{admin.UserId}/role",
            admin.AccessToken,
            new { roleCode = RoleAuthorizationPolicies.ManagerRole });
        using var demoteResponse = await host.Client.SendAsync(demoteRequest);
        Assert.Equal(HttpStatusCode.Conflict, demoteResponse.StatusCode);
        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync(
            user => user.IsActive
                && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole)));
    }

    [Fact]
    public async Task ActiveAdminCanBeChangedWhenAnotherAdminRemains()
    {
        await using var host = await TestHost.CreateAsync();
        var firstAdmin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var secondAdmin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var thirdAdmin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        using var demoteRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/accounts/{firstAdmin.UserId}/role",
            secondAdmin.AccessToken,
            new { roleCode = RoleAuthorizationPolicies.ManagerRole });
        using var demoteResponse = await host.Client.SendAsync(demoteRequest);
        Assert.Equal(HttpStatusCode.OK, demoteResponse.StatusCode);

        using var disableRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/accounts/{secondAdmin.UserId}/status",
            thirdAdmin.AccessToken,
            new { isActive = false });
        using var disableResponse = await host.Client.SendAsync(disableRequest);
        Assert.Equal(HttpStatusCode.OK, disableResponse.StatusCode);
        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync(
            user => user.IsActive
                && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole)));
    }

    [Fact]
    public async Task AccountEmailAndPasswordChangesValidateAndCanonicalize()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var other = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);

        using var emailRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/accounts/{cashier.UserId}/email",
            admin.AccessToken,
            new { email = "  New.Cashier@Example.COM " });
        using var emailResponse = await host.Client.SendAsync(emailRequest);
        Assert.Equal(HttpStatusCode.OK, emailResponse.StatusCode);
        Assert.Equal(
            "new.cashier@example.com",
            await host.ReadAsync(db => db.Users
                .Where(user => user.UserId == cashier.UserId)
                .Select(user => user.Email)
                .SingleAsync()));

        using var duplicateEmailRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/accounts/{cashier.UserId}/email",
            admin.AccessToken,
            new { email = other.Email });
        using var duplicateEmailResponse = await host.Client.SendAsync(duplicateEmailRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateEmailResponse.StatusCode);

        using var accountRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/accounts/{cashier.UserId}",
            admin.AccessToken);
        using var accountResponse = await host.Client.SendAsync(accountRequest);
        Assert.Equal(HttpStatusCode.OK, accountResponse.StatusCode);
        var accountResponseBody = await accountResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", accountResponseBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TestPassword, accountResponseBody, StringComparison.Ordinal);

        using var invalidPasswordRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/accounts/{cashier.UserId}/password-reset",
            admin.AccessToken,
            new { password = "short" });
        using var invalidPasswordResponse = await host.Client.SendAsync(invalidPasswordRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPasswordResponse.StatusCode);

        using var selfResetRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/accounts/{admin.UserId}/password-reset",
            admin.AccessToken,
            new { password = TestPassword });
        using var selfResetResponse = await host.Client.SendAsync(selfResetRequest);
        Assert.Equal(HttpStatusCode.BadRequest, selfResetResponse.StatusCode);

        using var resetRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/accounts/{cashier.UserId}/password-reset",
            admin.AccessToken,
            new { password = "Reset.Password.For.User123!" });
        using var resetResponse = await host.Client.SendAsync(resetRequest);
        Assert.Equal(HttpStatusCode.NoContent, resetResponse.StatusCode);

        var passwordIsValid = await host.ReadAsync(async db =>
        {
            var user = await db.Users.SingleAsync(item => item.UserId == cashier.UserId);
            return new PasswordHasher<User>().VerifyHashedPassword(
                user,
                user.PasswordHash,
                "Reset.Password.For.User123!") != PasswordVerificationResult.Failed;
        });
        Assert.True(passwordIsValid);
    }


    [Fact]
    public async Task ConcurrentAdminDeactivationsDoNotLeaveZeroActiveAdmins()
    {
        await using var host = await TestHost.CreateAsync();
        var firstAdmin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var secondAdmin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        using var firstRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/accounts/{secondAdmin.UserId}/status",
            firstAdmin.AccessToken,
            new { isActive = false });
        using var secondRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/accounts/{firstAdmin.UserId}/status",
            secondAdmin.AccessToken,
            new { isActive = false });

        var responses = await Task.WhenAll(
            host.Client.SendAsync(firstRequest),
            host.Client.SendAsync(secondRequest));
        try
        {
            Assert.All(
                responses,
                response => Assert.Contains(
                    response.StatusCode,
                    new[]
                    {
                        HttpStatusCode.OK,
                        HttpStatusCode.Conflict,
                        HttpStatusCode.InternalServerError
                    }));
            Assert.True(await host.ReadAsync(db => db.Users.CountAsync(
                user => user.IsActive
                    && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole)) >= 1);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }




    [Theory]
    [InlineData(RoleAuthorizationPolicies.AdminRole)]
    [InlineData(RoleAuthorizationPolicies.ManagerRole)]
    [InlineData(RoleAuthorizationPolicies.CashierRole)]
    [InlineData(RoleAuthorizationPolicies.WarehouseStaffRole)]
    public async Task AuthMeReturnsOwnEmailAndRoleForEveryRole(string roleCode)
    {
        await using var host = await TestHost.CreateAsync();
        var user = await host.AddUserAsync(roleCode);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/v1/auth/me", user.AccessToken);
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TestPassword, body, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(user.Email, json.RootElement.GetProperty("email").GetString());
        Assert.Equal(roleCode, json.RootElement.GetProperty("roleCode").GetString());
        Assert.Equal(2, json.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public async Task AuthMeRequiresAuthentication()
    {
        await using var host = await TestHost.CreateAsync();

        using var response = await host.Client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AuthMeIgnoresClientSuppliedUserIdAndReturnsOnlyTheCaller()
    {
        await using var host = await TestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        foreach (var path in new[]
        {
            $"/api/v1/auth/me?userId={admin.UserId:D}",
            $"/api/v1/auth/me?id={admin.UserId:D}&sub={admin.UserId:D}"
        })
        {
            using var request = host.CreateRequest(HttpMethod.Get, path, cashier.AccessToken);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(cashier.Email, json.RootElement.GetProperty("email").GetString());
            Assert.Equal(
                RoleAuthorizationPolicies.CashierRole,
                json.RootElement.GetProperty("roleCode").GetString());
        }

        using var otherPathRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/auth/me/{admin.UserId:D}",
            cashier.AccessToken);
        using var otherPathResponse = await host.Client.SendAsync(otherPathRequest);
        Assert.Equal(HttpStatusCode.NotFound, otherPathResponse.StatusCode);
    }

    [Fact]
    public async Task AuthMeReadsTheCurrentRoleFromTheDatabaseNotTheToken()
    {
        await using var host = await TestHost.CreateAsync();
        var user = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        await host.SetUserRoleAsync(user.UserId, RoleAuthorizationPolicies.ManagerRole);

        // The token was issued while the user was CASHIER and carries no role claim.
        using var request = host.CreateRequest(HttpMethod.Get, "/api/v1/auth/me", user.AccessToken);
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            RoleAuthorizationPolicies.ManagerRole,
            json.RootElement.GetProperty("roleCode").GetString());
    }

    [Fact]
    public async Task AuthMeReturnsUnauthorizedForMissingOrInactiveUsers()
    {
        await using var host = await TestHost.CreateAsync();
        var missingUserToken = await host.CreateTokenForUnsavedUserAsync();
        var inactive = await host.AddUserAsync(
            RoleAuthorizationPolicies.CashierRole,
            isActive: false);

        foreach (var token in new[] { missingUserToken, inactive.AccessToken })
        {
            using var request = host.CreateRequest(HttpMethod.Get, "/api/v1/auth/me", token);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("roleCode", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(inactive.Email, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---------- Employee management (MANAGER only; no account data) ----------

    [Fact]
    public async Task ManagerCreatesEmployeeProfileWithoutCreatingAUser()
    {
        await using var host = await TestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        using var request = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/employees",
            manager.AccessToken,
            new
            {
                fullName = "New Employee",
                phoneNumber = "123456",
                // Fields that no longer belong to this endpoint must be ignored.
                email = "ignored@example.com",
                password = TestPassword,
                roleCode = RoleAuthorizationPolicies.AdminRole
            });

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var employeeId = root.GetProperty("employeeId").GetGuid();
        Assert.Equal("New Employee", root.GetProperty("fullName").GetString());
        Assert.Equal("123456", root.GetProperty("phoneNumber").GetString());
        Assert.True(root.GetProperty("isActive").GetBoolean());
        Assert.False(root.GetProperty("hasAccount").GetBoolean());
        foreach (var hidden in new[] { "userId", "email", "roleCode", "passwordHash" })
        {
            Assert.False(root.TryGetProperty(hidden, out _), hidden);
        }

        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync()));
        Assert.Equal(2, await host.ReadAsync(db => db.Employees.CountAsync()));
        Assert.False(await host.ReadAsync(db => db.Users.AnyAsync(user => user.EmployeeId == employeeId)));
        Assert.False(await host.ReadAsync(db => db.Users.AnyAsync(user => user.Email == "ignored@example.com")));
    }

    [Fact]
    public async Task ManagerListsEmployeesWithHasAccountOnlyAndKeepsPagination()
    {
        await using var host = await TestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var profileOnly = await host.AddEmployeeAsync("Profile Only");
        var expectedHasAccount = new Dictionary<Guid, bool>
        {
            [manager.EmployeeId] = true,
            [cashier.EmployeeId] = true,
            [profileOnly] = false
        };

        var seen = new List<Guid>();
        foreach (var page in new[] { 1, 2 })
        {
            using var request = host.CreateRequest(
                HttpMethod.Get,
                $"/api/v1/employees?page={page}&pageSize=2",
                manager.AccessToken);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(manager.Email, body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(cashier.Email, body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);

            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            Assert.Equal(page, root.GetProperty("page").GetInt32());
            Assert.Equal(2, root.GetProperty("pageSize").GetInt32());
            Assert.Equal(3, root.GetProperty("totalItems").GetInt32());
            Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
            var items = root.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal(page == 1 ? 2 : 1, items.Length);
            foreach (var item in items)
            {
                var employeeId = item.GetProperty("employeeId").GetGuid();
                Assert.Equal(expectedHasAccount[employeeId], item.GetProperty("hasAccount").GetBoolean());
                foreach (var hidden in new[] { "userId", "email", "roleCode" })
                {
                    Assert.False(item.TryGetProperty(hidden, out _), hidden);
                }

                seen.Add(employeeId);
            }
        }

        Assert.Equal(3, seen.Distinct().Count());
    }

    [Fact]
    public async Task ManagerEditsProfileAndCannotUseAnyAccountEndpoint()
    {
        await using var host = await TestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var employee = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);

        using var updateRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/employees/{employee.EmployeeId}",
            manager.AccessToken,
            new
            {
                fullName = "Updated Name",
                phoneNumber = "555",
                email = "attacker@example.com",
                roleCode = RoleAuthorizationPolicies.AdminRole,
                isActive = false
            });
        using var updateResponse = await host.Client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var accountCalls = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/accounts", null),
            (HttpMethod.Post, "/api/v1/accounts", new { employeeId = employee.EmployeeId, email = "x@example.com", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole }),
            (HttpMethod.Get, $"/api/v1/accounts/{employee.UserId}", null),
            (HttpMethod.Put, $"/api/v1/accounts/{employee.UserId}/email", new { email = "x@example.com" }),
            (HttpMethod.Put, $"/api/v1/accounts/{employee.UserId}/role", new { roleCode = RoleAuthorizationPolicies.AdminRole }),
            (HttpMethod.Patch, $"/api/v1/accounts/{employee.UserId}/status", new { isActive = false }),
            (HttpMethod.Post, $"/api/v1/accounts/{employee.UserId}/password-reset", new { password = TestPassword })
        };
        foreach (var call in accountCalls)
        {
            using var request = host.CreateRequest(call.Method, call.Path, manager.AccessToken, call.Body);
            using var response = await host.Client.SendAsync(request);
            Assert.True(HttpStatusCode.Forbidden == response.StatusCode, $"{call.Method} {call.Path} -> {response.StatusCode}");
        }

        var updated = await host.ReadAsync(db => db.Users
            .Include(user => user.Employee)
            .Include(user => user.Role)
            .SingleAsync(user => user.UserId == employee.UserId));
        Assert.Equal("Updated Name", updated.Employee.FullName);
        Assert.Equal("555", updated.Employee.PhoneNumber);
        Assert.Equal(employee.Email, updated.Email);
        Assert.Equal(RoleAuthorizationPolicies.CashierRole, updated.Role.RoleCode);
        Assert.True(updated.IsActive);
        Assert.True(updated.Employee.IsActive);
        Assert.Equal(2, await host.ReadAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task AdminIsForbiddenFromEveryEmployeeEndpoint()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);

        var calls = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/employees", null),
            (HttpMethod.Get, $"/api/v1/employees/{cashier.EmployeeId}", null),
            (HttpMethod.Post, "/api/v1/employees", new { fullName = "Not Allowed", phoneNumber = (string?)null }),
            (HttpMethod.Put, $"/api/v1/employees/{cashier.EmployeeId}", new { fullName = "Not Allowed", phoneNumber = (string?)null }),
            (HttpMethod.Patch, $"/api/v1/employees/{cashier.EmployeeId}/status", new { isActive = false })
        };
        foreach (var call in calls)
        {
            using var request = host.CreateRequest(call.Method, call.Path, admin.AccessToken, call.Body);
            using var response = await host.Client.SendAsync(request);
            Assert.True(HttpStatusCode.Forbidden == response.StatusCode, $"{call.Method} {call.Path} -> {response.StatusCode}");
        }

        var unchanged = await host.ReadAsync(db => db.Employees.SingleAsync(e => e.EmployeeId == cashier.EmployeeId));
        Assert.Equal($"{RoleAuthorizationPolicies.CashierRole} Employee", unchanged.FullName);
        Assert.True(unchanged.IsActive);
        Assert.Equal(2, await host.ReadAsync(db => db.Employees.CountAsync()));
    }

    [Fact]
    public async Task EmployeeEndpointsUseExpectedStatusesForOtherRolesAndMissingEmployees()
    {
        await using var host = await TestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var warehouseStaff = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);

        using var anonymousResponse = await host.Client.GetAsync("/api/v1/employees");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        using var anonymousAccounts = await host.Client.GetAsync("/api/v1/accounts");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAccounts.StatusCode);

        foreach (var user in new[] { cashier, warehouseStaff })
        {
            foreach (var path in new[] { "/api/v1/employees", "/api/v1/accounts" })
            {
                using var request = host.CreateRequest(HttpMethod.Get, path, user.AccessToken);
                using var response = await host.Client.SendAsync(request);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/v1/employees/{Guid.NewGuid():D}", null),
            (HttpMethod.Put, $"/api/v1/employees/{Guid.NewGuid():D}", new { fullName = "X", phoneNumber = (string?)null }),
            (HttpMethod.Patch, $"/api/v1/employees/{Guid.NewGuid():D}/status", new { isActive = false })
        })
        {
            using var request = host.CreateRequest(method, path, manager.AccessToken, body);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    // ---------- Independent Employee / User status ----------

    [Fact]
    public async Task ManagerLockingAnEmployeeChangesOnlyEmployeeIsActive()
    {
        await using var host = await TestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        // Locking the employee of the only ADMIN is allowed: it never disables the login account.
        foreach (var target in new[] { cashier, admin })
        {
            using var request = host.CreateRequest(
                HttpMethod.Patch,
                $"/api/v1/employees/{target.EmployeeId}/status",
                manager.AccessToken,
                new { isActive = false });
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.False(json.RootElement.GetProperty("isActive").GetBoolean());
            Assert.True(json.RootElement.GetProperty("hasAccount").GetBoolean());

            var stored = await host.ReadAsync(db => db.Users
                .Include(user => user.Employee)
                .SingleAsync(user => user.UserId == target.UserId));
            Assert.False(stored.Employee.IsActive);
            Assert.True(stored.IsActive);
        }

        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync(
            user => user.IsActive && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole)));
    }

    [Fact]
    public async Task AdminLockingAnAccountChangesOnlyUserIsActive()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);

        foreach (var isActive in new[] { false, true })
        {
            using var request = host.CreateRequest(
                HttpMethod.Patch,
                $"/api/v1/accounts/{cashier.UserId}/status",
                admin.AccessToken,
                new { isActive });
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var stored = await host.ReadAsync(db => db.Users
                .Include(user => user.Employee)
                .SingleAsync(user => user.UserId == cashier.UserId));
            Assert.Equal(isActive, stored.IsActive);
            Assert.True(stored.Employee.IsActive);
        }
    }

    [Fact]
    public async Task ActiveUserCanStillSignInWhenTheEmployeeIsInactive()
    {
        await using var host = await TestHost.CreateAsync();
        var cashier = await host.AddUserAsync(
            RoleAuthorizationPolicies.CashierRole,
            isActive: true,
            employeeIsActive: false);
        var lockedUser = await host.AddUserAsync(
            RoleAuthorizationPolicies.CashierRole,
            isActive: false,
            employeeIsActive: true);

        using var loginRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/auth/login",
            accessToken: null,
            new { email = cashier.Email, password = TestPassword });
        using var loginResponse = await host.Client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var lockedRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/auth/login",
            accessToken: null,
            new { email = lockedUser.Email, password = TestPassword });
        using var lockedResponse = await host.Client.SendAsync(lockedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedResponse.StatusCode);
    }

    // ---------- Account management (ADMIN only) ----------

    [Fact]
    public async Task AdminListsAccountsWithPaginationAndNoCredentials()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        await host.AddEmployeeAsync("No Account Yet");
        var expected = new[] { admin, cashier, manager }.ToDictionary(user => user.UserId);
        var expectedRoles = new Dictionary<Guid, string>
        {
            [admin.UserId] = RoleAuthorizationPolicies.AdminRole,
            [cashier.UserId] = RoleAuthorizationPolicies.CashierRole,
            [manager.UserId] = RoleAuthorizationPolicies.ManagerRole
        };

        var seen = new List<Guid>();
        foreach (var page in new[] { 1, 2 })
        {
            using var request = host.CreateRequest(
                HttpMethod.Get,
                $"/api/v1/accounts?page={page}&pageSize=2",
                admin.AccessToken);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestPassword, body, StringComparison.Ordinal);
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            Assert.Equal(page, root.GetProperty("page").GetInt32());
            Assert.Equal(2, root.GetProperty("pageSize").GetInt32());
            Assert.Equal(3, root.GetProperty("totalItems").GetInt32());
            Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
            var items = root.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal(page == 1 ? 2 : 1, items.Length);
            foreach (var item in items)
            {
                var userId = item.GetProperty("userId").GetGuid();
                var user = expected[userId];
                Assert.Equal(user.EmployeeId, item.GetProperty("employeeId").GetGuid());
                Assert.Equal(user.Email, item.GetProperty("email").GetString());
                Assert.Equal(expectedRoles[userId], item.GetProperty("roleCode").GetString());
                Assert.True(item.GetProperty("isActive").GetBoolean());
                Assert.Equal($"{expectedRoles[userId]} Employee", item.GetProperty("fullName").GetString());
                seen.Add(userId);
            }
        }

        Assert.Equal(3, seen.Distinct().Count());
    }

    [Fact]
    public async Task AdminCreatesAccountForAnExistingEmployeeWithoutAccount()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var employeeId = await host.AddEmployeeAsync("Needs Account");

        using var request = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/accounts",
            admin.AccessToken,
            new
            {
                employeeId,
                email = "  NEW.Account@Example.COM ",
                password = TestPassword,
                roleCode = RoleAuthorizationPolicies.CashierRole
            });
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TestPassword, body, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var userId = root.GetProperty("userId").GetGuid();
        Assert.Equal(employeeId, root.GetProperty("employeeId").GetGuid());
        Assert.Equal("new.account@example.com", root.GetProperty("email").GetString());
        Assert.Equal(RoleAuthorizationPolicies.CashierRole, root.GetProperty("roleCode").GetString());
        Assert.Equal("Needs Account", root.GetProperty("fullName").GetString());
        Assert.True(root.GetProperty("isActive").GetBoolean());
        Assert.EndsWith($"/api/v1/accounts/{userId:D}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        var created = await host.ReadAsync(db => db.Users
            .Include(user => user.Employee)
            .Include(user => user.Role)
            .SingleAsync(user => user.UserId == userId));
        Assert.Equal(employeeId, created.EmployeeId);
        Assert.Equal("new.account@example.com", created.Email);
        Assert.Equal(RoleAuthorizationPolicies.CashierRole, created.Role.RoleCode);
        Assert.True(created.Employee.IsActive);
        Assert.NotEqual(PasswordVerificationResult.Failed, new PasswordHasher<User>()
            .VerifyHashedPassword(created, created.PasswordHash, TestPassword));
        Assert.Equal(2, await host.ReadAsync(db => db.Users.CountAsync()));
        Assert.Equal(2, await host.ReadAsync(db => db.Employees.CountAsync()));

        // The account's role is read from the database on every request.
        await host.SetUserRoleAsync(userId, RoleAuthorizationPolicies.ManagerRole);
        using var getRequest = host.CreateRequest(HttpMethod.Get, $"/api/v1/accounts/{userId}", admin.AccessToken);
        using var getResponse = await host.Client.SendAsync(getRequest);
        using var getJson = JsonDocument.Parse(await getResponse.Content.ReadAsStringAsync());
        Assert.Equal(RoleAuthorizationPolicies.ManagerRole, getJson.RootElement.GetProperty("roleCode").GetString());
    }

    [Fact]
    public async Task CreateAccountRejectsMissingInactiveOrAlreadyLinkedEmployees()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var linked = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var inactiveEmployee = await host.AddEmployeeAsync("Inactive", isActive: false);

        var cases = new (Guid EmployeeId, HttpStatusCode Status, string Title)[]
        {
            (Guid.NewGuid(), HttpStatusCode.NotFound, "Employee not found."),
            (Guid.Empty, HttpStatusCode.BadRequest, "EmployeeId must identify an employee."),
            (inactiveEmployee, HttpStatusCode.Conflict, "The employee is inactive."),
            (linked.EmployeeId, HttpStatusCode.Conflict, "The employee already has an account.")
        };
        foreach (var (employeeId, status, title) in cases)
        {
            using var request = host.CreateRequest(
                HttpMethod.Post,
                "/api/v1/accounts",
                admin.AccessToken,
                new
                {
                    employeeId,
                    email = $"{Guid.NewGuid():N}@example.com",
                    password = TestPassword,
                    roleCode = RoleAuthorizationPolicies.CashierRole
                });
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(title, json.RootElement.GetProperty("title").GetString());
        }

        // Without an employeeId the request is rejected by validation: no User without Employee.
        using var noEmployeeRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/accounts",
            admin.AccessToken,
            new { email = "orphan@example.com", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole });
        using var noEmployeeResponse = await host.Client.SendAsync(noEmployeeRequest);
        Assert.Equal(HttpStatusCode.BadRequest, noEmployeeResponse.StatusCode);

        Assert.Equal(2, await host.ReadAsync(db => db.Users.CountAsync()));
        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync(user => user.EmployeeId == linked.EmployeeId)));
        Assert.False(await host.ReadAsync(db => db.Users.AnyAsync(user => user.EmployeeId == inactiveEmployee)));
    }

    [Fact]
    public async Task CreateAccountRejectsDuplicateEmailInvalidRoleAndInvalidPassword()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var employeeId = await host.AddEmployeeAsync("Candidate");

        var cases = new (object Body, HttpStatusCode Status)[]
        {
            (new { employeeId, email = $" {cashier.Email.ToUpperInvariant()} ", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole }, HttpStatusCode.Conflict),
            (new { employeeId, email = "valid@example.com", password = TestPassword, roleCode = "ROOT" }, HttpStatusCode.BadRequest),
            (new { employeeId, email = "valid@example.com", password = "short", roleCode = RoleAuthorizationPolicies.CashierRole }, HttpStatusCode.BadRequest),
            (new { employeeId, email = "not-an-email", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole }, HttpStatusCode.BadRequest)
        };
        foreach (var (body, status) in cases)
        {
            using var request = host.CreateRequest(HttpMethod.Post, "/api/v1/accounts", admin.AccessToken, body);
            using var response = await host.Client.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
        }

        await host.UpdateRoleAsync(RoleAuthorizationPolicies.WarehouseStaffRole, isActive: false);
        using var inactiveRoleRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/accounts",
            admin.AccessToken,
            new { employeeId, email = "valid@example.com", password = TestPassword, roleCode = RoleAuthorizationPolicies.WarehouseStaffRole });
        using var inactiveRoleResponse = await host.Client.SendAsync(inactiveRoleRequest);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveRoleResponse.StatusCode);

        Assert.Equal(2, await host.ReadAsync(db => db.Users.CountAsync()));
        Assert.False(await host.ReadAsync(db => db.Users.AnyAsync(user => user.EmployeeId == employeeId)));
    }

    [Fact]
    public async Task FailedUserInsertRollsBackAccountCreation()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var employeeId = await host.AddEmployeeAsync("Rollback Candidate");
        await host.ExecuteSqlAsync(
            """
            CREATE TRIGGER FailUserInsert
            BEFORE INSERT ON Users
            BEGIN
                SELECT RAISE(ABORT, 'injected user insert failure');
            END;
            """);

        using var request = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/accounts",
            admin.AccessToken,
            new { employeeId, email = "rollback@example.com", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole });
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, await host.ReadAsync(db => db.Users.CountAsync()));
        Assert.False(await host.ReadAsync(db => db.Users.AnyAsync(user => user.EmployeeId == employeeId)));
        var employee = await host.ReadAsync(db => db.Employees.SingleAsync(e => e.EmployeeId == employeeId));
        Assert.Equal("Rollback Candidate", employee.FullName);
        Assert.True(employee.IsActive);
    }

    [Fact]
    public async Task AdminListsOnlyActiveEmployeesWithoutAccountAndOnlyPickerFields()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        // A locked User still links its (active) Employee; an active User with a locked Employee too.
        await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole, isActive: false, employeeIsActive: true);
        await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole, isActive: true, employeeIsActive: false);
        await host.AddEmployeeAsync("Inactive Without Account", isActive: false);
        var binh = await host.AddEmployeeAsync("Binh Available");
        var an = await host.AddEmployeeAsync("An Available", phoneNumber: "0901234567");
        var employeesBefore = await host.ReadAsync(db => db.Employees.CountAsync());
        var usersBefore = await host.ReadAsync(db => db.Users.CountAsync());

        using var request = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/accounts/available-employees",
            admin.AccessToken);
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(100, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, root.GetProperty("totalItems").GetInt32());
        Assert.Equal(1, root.GetProperty("totalPages").GetInt32());
        var items = root.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal([an, binh], items.Select(item => item.GetProperty("employeeId").GetGuid()));
        Assert.Equal("An Available", items[0].GetProperty("fullName").GetString());
        Assert.Equal("0901234567", items[0].GetProperty("phoneNumber").GetString());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("phoneNumber").ValueKind);
        foreach (var item in items)
        {
            Assert.Equal(
                ["employeeId", "fullName", "phoneNumber"],
                item.EnumerateObject().Select(property => property.Name));
        }

        foreach (var forbidden in new[] { "userId", "email", "roleCode", "isActive", "hasAccount", "passwordHash" })
        {
            Assert.DoesNotContain($"\"{forbidden}\"", body, StringComparison.OrdinalIgnoreCase);
        }

        // Read-only: nothing was created or changed.
        Assert.Equal(employeesBefore, await host.ReadAsync(db => db.Employees.CountAsync()));
        Assert.Equal(usersBefore, await host.ReadAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task AvailableEmployeesArePagedValidatedAndDropOutOnceLinked()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var first = await host.AddEmployeeAsync("A First");
        var second = await host.AddEmployeeAsync("B Second");
        var third = await host.AddEmployeeAsync("C Third");

        using var pageRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/accounts/available-employees?page=2&pageSize=2",
            admin.AccessToken);
        using var pageResponse = await host.Client.SendAsync(pageRequest);
        Assert.Equal(HttpStatusCode.OK, pageResponse.StatusCode);
        using (var json = JsonDocument.Parse(await pageResponse.Content.ReadAsStringAsync()))
        {
            var root = json.RootElement;
            Assert.Equal(2, root.GetProperty("page").GetInt32());
            Assert.Equal(2, root.GetProperty("pageSize").GetInt32());
            Assert.Equal(3, root.GetProperty("totalItems").GetInt32());
            Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
            Assert.Equal(
                [third],
                root.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("employeeId").GetGuid()));
        }

        foreach (var query in new[] { "page=0", "pageSize=0", "pageSize=101" })
        {
            using var invalidRequest = host.CreateRequest(
                HttpMethod.Get,
                $"/api/v1/accounts/available-employees?{query}",
                admin.AccessToken);
            using var invalidResponse = await host.Client.SendAsync(invalidRequest);
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        }

        // Creating an account (in-memory SQLite test database) removes the employee from the list.
        using var createRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/accounts",
            admin.AccessToken,
            new { employeeId = second, email = "second@example.com", password = TestPassword, roleCode = RoleAuthorizationPolicies.CashierRole });
        using var createResponse = await host.Client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        using var listRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/accounts/available-employees",
            admin.AccessToken);
        using var listResponse = await host.Client.SendAsync(listRequest);
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            [first, third],
            listJson.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("employeeId").GetGuid()));
    }

    [Theory]
    [InlineData(RoleAuthorizationPolicies.ManagerRole)]
    [InlineData(RoleAuthorizationPolicies.CashierRole)]
    [InlineData(RoleAuthorizationPolicies.WarehouseStaffRole)]
    public async Task AvailableEmployeesAreForbiddenForEveryNonAdminRole(string roleCode)
    {
        await using var host = await TestHost.CreateAsync();
        var user = await host.AddUserAsync(roleCode);
        await host.AddEmployeeAsync("Available");

        using var request = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/accounts/available-employees",
            user.AccessToken);
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("Available", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AvailableEmployeesRequireAuthenticationAndAdminStillCannotListEmployees()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);

        using var anonymousResponse = await host.Client.GetAsync("/api/v1/accounts/available-employees");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var employeesRequest = host.CreateRequest(HttpMethod.Get, "/api/v1/employees", admin.AccessToken);
        using var employeesResponse = await host.Client.SendAsync(employeesRequest);
        Assert.Equal(HttpStatusCode.Forbidden, employeesResponse.StatusCode);
    }

    private sealed record TestUser(
        Guid UserId,
        Guid EmployeeId,
        string Email,
        string AccessToken);

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly WebApplication _application;
        private readonly SqliteConnection _databaseKeeper;
        private readonly HttpClient _client;

        private TestHost(
            WebApplication application,
            SqliteConnection databaseKeeper,
            HttpClient client)
        {
            _application = application;
            _databaseKeeper = databaseKeeper;
            _client = client;
        }

        public HttpClient Client => _client;

        public static async Task<TestHost> CreateAsync()
        {
            var databaseName = $"employee-management-{Guid.NewGuid():N}";
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databaseName,
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = 10
            }.ToString();
            var databaseKeeper = new SqliteConnection(connectionString);
            await databaseKeeper.OpenAsync();
            SqliteTestProvider.RegisterEmailCollation(databaseKeeper);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Development"
            });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{JwtOptions.SectionName}:SigningKey"] =
                    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            });
            builder.Services.AddControllers()
                .AddApplicationPart(typeof(EmployeesController).Assembly);
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(connectionString)
                    .AddInterceptors(new EmailCollationInterceptor()));
            builder.Services.AddScoped<IEmployeeAccountRepository, EmployeeAccountRepository>();
            builder.Services.AddScoped<IEmployeeManagementService, EmployeeManagementService>();
            builder.Services.AddScoped<IAccountManagementService, AccountManagementService>();
            builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
            builder.Services.AddExceptionHandler<ApiExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddJwtTokenServices();
            builder.Services.AddJwtBearerAuthentication();

            var application = builder.Build();
            await using (var scope = application.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                dbContext.Roles.AddRange(
                    CreateRole(RoleAuthorizationPolicies.AdminRole),
                    CreateRole(RoleAuthorizationPolicies.ManagerRole),
                    CreateRole(RoleAuthorizationPolicies.CashierRole),
                    CreateRole(RoleAuthorizationPolicies.WarehouseStaffRole));
                await dbContext.SaveChangesAsync();
            }

            application.UseExceptionHandler();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapControllers();
            await application.StartAsync();

            return new TestHost(
                application,
                databaseKeeper,
                application.GetTestClient());
        }

        public HttpRequestMessage CreateRequest(
            HttpMethod method,
            string path,
            string? accessToken,
            object? body = null)
        {
            var request = new HttpRequestMessage(method, path);
            if (accessToken is not null)
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", accessToken);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return request;
        }

        /// <summary>Adds an Employee plus its User; the Employee status can differ from the User's.</summary>
        public async Task<TestUser> AddUserAsync(
            string roleCode,
            bool isActive = true,
            bool? employeeIsActive = null)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await dbContext.Roles.SingleAsync(item => item.RoleCode == roleCode);
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = $"{roleCode} Employee",
                IsActive = employeeIsActive ?? isActive
            };
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = role.RoleId,
                Email = $"{Guid.NewGuid():N}@example.com",
                IsActive = isActive,
                Role = role
            };
            user.PasswordHash = new PasswordHasher<User>()
                .HashPassword(user, TestPassword);
            dbContext.Employees.Add(employee);
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();

            var tokenService = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
            return new TestUser(
                user.UserId,
                employee.EmployeeId,
                user.Email,
                tokenService.CreateAccessToken(user).AccessToken);
        }

        /// <summary>Adds an Employee profile without any User.</summary>
        public async Task<Guid> AddEmployeeAsync(
            string fullName,
            bool isActive = true,
            string? phoneNumber = null)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = fullName,
                PhoneNumber = phoneNumber,
                IsActive = isActive
            };
            dbContext.Employees.Add(employee);
            await dbContext.SaveChangesAsync();
            return employee.EmployeeId;
        }

        public async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> query)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await query(dbContext);
        }

        public async Task ExecuteSqlAsync(string sql)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.ExecuteSqlRawAsync(sql);
        }

        /// <summary>Changes a user's role directly in the database, bypassing the API.</summary>
        public async Task SetUserRoleAsync(Guid userId, string roleCode)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await dbContext.Roles.SingleAsync(item => item.RoleCode == roleCode);
            var user = await dbContext.Users.SingleAsync(item => item.UserId == userId);
            user.RoleId = role.RoleId;
            await dbContext.SaveChangesAsync();
        }

        /// <summary>A validly signed token whose subject does not exist in the database.</summary>
        public async Task<string> CreateTokenForUnsavedUserAsync()
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var tokenService = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = Guid.NewGuid(),
                RoleId = Guid.NewGuid(),
                Email = $"{Guid.NewGuid():N}@example.com",
                PasswordHash = "not-used",
                IsActive = true
            };
            return tokenService.CreateAccessToken(user).AccessToken;
        }

        public async Task UpdateRoleAsync(string roleCode, bool isActive)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await dbContext.Roles.SingleAsync(item => item.RoleCode == roleCode);
            role.IsActive = isActive;
            await dbContext.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _application.StopAsync();
            await _application.DisposeAsync();
            await _databaseKeeper.DisposeAsync();
        }

        private static Role CreateRole(string roleCode)
        {
            return new Role
            {
                RoleId = Guid.NewGuid(),
                RoleCode = roleCode,
                RoleName = roleCode,
                IsSystemRole = true,
                IsActive = true
            };
        }
    }

    private sealed class EmailCollationInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionOpened(
            DbConnection connection,
            ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                SqliteTestProvider.RegisterEmailCollation(sqliteConnection);
            }
        }

        public override Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                SqliteTestProvider.RegisterEmailCollation(sqliteConnection);
            }

            return Task.CompletedTask;
        }
    }
}
