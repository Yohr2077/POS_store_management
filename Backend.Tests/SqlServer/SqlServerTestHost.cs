using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Backend.Controllers;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.ExceptionHandling;
using Backend.Models;
using Backend.Options;
using Backend.Repositories;
using Backend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.SqlServer;

/// <summary>
/// TestServer host wired like Program.cs but against the dedicated SQL Server test
/// database. Production services and repositories are used unchanged.
/// </summary>
internal sealed class SqlServerTestHost : IAsyncDisposable
{
    private readonly WebApplication application;

    private SqlServerTestHost(
        WebApplication application,
        string connectionString,
        ExceptionRecorder exceptions,
        FailingCommandInterceptor commandFailures)
    {
        this.application = application;
        ConnectionString = connectionString;
        Exceptions = exceptions;
        CommandFailures = commandFailures;
        Client = application.GetTestClient();
    }

    public HttpClient Client { get; }

    public string ConnectionString { get; }

    public ExceptionRecorder Exceptions { get; }

    public FailingCommandInterceptor CommandFailures { get; }

    /// <param name="maxBatchSize">
    /// Use 1 to send every SaveChanges statement as its own command, so a simulated
    /// failure can happen after earlier statements of the same transaction executed.
    /// </param>
    public static async Task<SqlServerTestHost> CreateAsync(int? maxBatchSize = null)
    {
        var connectionString = await SqlServerTestDatabase.GetConnectionStringAsync();
        var exceptions = new ExceptionRecorder();
        var commandFailures = new FailingCommandInterceptor();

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
            .AddApplicationPart(typeof(PurchasesController).Assembly);
        builder.Services.AddDbContext<AppDbContext>(options => options
            .UseSqlServer(connectionString, sql =>
            {
                if (maxBatchSize is int size)
                {
                    sql.MaxBatchSize(size);
                }
            })
            .AddInterceptors(commandFailures));
        builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
        builder.Services.AddScoped<ICategoryService, CategoryService>();
        builder.Services.AddScoped<IProductService, ProductService>();
        builder.Services.AddScoped<ISupplierService, SupplierService>();
        builder.Services.AddScoped<IPurchasingRepository, PurchasingRepository>();
        builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
        builder.Services.AddScoped<IPurchasingService, PurchasingService>();
        builder.Services.AddScoped<IReceivingService, ReceivingService>();
        builder.Services.AddScoped<IInventoryService, InventoryService>();
        builder.Services.AddScoped<ISalesRepository, SalesRepository>();
        builder.Services.AddScoped<ISalesService, SalesService>();
        builder.Services.AddSingleton(exceptions);
        // Registered first so it sees every unhandled exception, then defers to the
        // production handler.
        builder.Services.AddExceptionHandler<RecordingExceptionHandler>();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddJwtTokenServices();
        builder.Services.AddJwtBearerAuthentication();

        var application = builder.Build();
        application.UseExceptionHandler();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        await application.StartAsync();
        return new SqlServerTestHost(application, connectionString, exceptions, commandFailures);
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new AppDbContext(options);
    }

    public async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var db = CreateDbContext();
        return await read(db);
    }

    public HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        string accessToken,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string accessToken,
        object? body = null)
    {
        using var request = CreateRequest(method, path, accessToken, body);
        return await Client.SendAsync(request);
    }

    public async Task<Guid> CreateCategoryAsync(bool requiresExpiryDate = false)
    {
        await using var db = CreateDbContext();
        var category = new Category
        {
            CategoryId = Guid.NewGuid(),
            Name = $"SqlTest-Category-{Guid.NewGuid():N}",
            IsActive = true,
            RequiresExpiryDate = requiresExpiryDate
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category.CategoryId;
    }

    public async Task<Guid> CreateSupplierAsync()
    {
        await using var db = CreateDbContext();
        var supplier = new Supplier
        {
            SupplierId = Guid.NewGuid(),
            Name = $"SqlTest-Supplier-{Guid.NewGuid():N}",
            IsActive = true
        };
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();
        return supplier.SupplierId;
    }

    public async Task<Guid> CreateProductAsync(Guid categoryId)
    {
        await using var db = CreateDbContext();
        var product = new Product
        {
            ProductId = Guid.NewGuid(),
            CategoryId = categoryId,
            Sku = $"SQLT-{Guid.NewGuid():N}",
            Name = "SQL Server test product",
            SellingPrice = 10m,
            UnitName = "piece",
            IsActive = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product.ProductId;
    }

    public async Task<TestUser> AddUserAsync(string roleCode)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = await db.Roles.SingleAsync(item => item.RoleCode == roleCode);
        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            FullName = $"SqlTest {roleCode}",
            IsActive = true
        };
        var user = new User
        {
            UserId = Guid.NewGuid(),
            EmployeeId = employee.EmployeeId,
            RoleId = role.RoleId,
            Email = $"sqltest-{Guid.NewGuid():N}@example.com",
            IsActive = true,
            Role = role
        };
        user.PasswordHash = new PasswordHasher<User>()
            .HashPassword(user, "sql-server-integration-test");
        db.Employees.Add(employee);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var tokens = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
        return new TestUser(user.UserId, tokens.CreateAccessToken(user).AccessToken);
    }

    public async Task<(Guid PurchaseId, Guid PurchaseLineId)> CreatePurchaseAsync(
        string accessToken,
        Guid supplierId,
        Guid productId,
        decimal quantity)
    {
        using var response = await SendAsync(
            HttpMethod.Post,
            "/api/v1/purchases",
            accessToken,
            new
            {
                supplierId,
                lines = new[] { new { productId, orderedQuantity = quantity, unitCost = 1m } }
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (
            json.RootElement.GetProperty("purchaseId").GetGuid(),
            json.RootElement.GetProperty("lines")[0].GetProperty("purchaseLineId").GetGuid());
    }

    public Task<HttpResponseMessage> CreateDraftAsync(
        string accessToken,
        Guid purchaseId,
        Guid purchaseLineId,
        decimal quantity,
        string lotCode,
        DateOnly? expiryDate)
    {
        return SendAsync(
            HttpMethod.Post,
            $"/api/v1/purchases/{purchaseId}/receiving",
            accessToken,
            new
            {
                lines = new[]
                {
                    new
                    {
                        purchaseLineId,
                        actualReceivedQuantity = quantity,
                        lotCode,
                        expiryDate
                    }
                }
            });
    }

    public Task<HttpResponseMessage> ConfirmAsync(string accessToken, Guid receivingId)
    {
        return SendAsync(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            accessToken);
    }

    public async Task<Guid> CreateDraftAndGetIdAsync(
        string accessToken,
        Guid purchaseId,
        Guid purchaseLineId,
        decimal quantity,
        string lotCode,
        DateOnly? expiryDate)
    {
        using var response = await CreateDraftAsync(
            accessToken, purchaseId, purchaseLineId, quantity, lotCode, expiryDate);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("receivingId").GetGuid();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await application.DisposeAsync();
    }
}

internal sealed record TestUser(Guid UserId, string AccessToken);

/// <summary>Collects unhandled request exceptions so tests can report SQL error numbers.</summary>
internal sealed class ExceptionRecorder
{
    private readonly ConcurrentQueue<Exception> exceptions = new();

    public void Add(Exception exception) => exceptions.Enqueue(exception);

    public IReadOnlyList<Exception> All => exceptions.ToArray();

    /// <summary>SQL Server error numbers found anywhere in the recorded exception chains.</summary>
    public IReadOnlyList<int> SqlErrorNumbers() =>
        exceptions.SelectMany(SqlErrorNumbersOf).ToArray();

    public static IEnumerable<int> SqlErrorNumbersOf(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return sql.Errors.Cast<SqlError>().Select(error => error.Number).ToArray();
            }
        }

        return [];
    }

    public string Describe() => string.Join(
        Environment.NewLine,
        exceptions.Select(exception =>
            $"{exception.GetType().Name}: SQL [{string.Join(",", SqlErrorNumbersOf(exception))}] "
            + exception.GetBaseException().Message));
}

internal sealed class RecordingExceptionHandler(ExceptionRecorder recorder) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        recorder.Add(exception);
        return ValueTask.FromResult(false);
    }
}

/// <summary>
/// Throws on the first command whose text contains <see cref="TargetSql"/>, while
/// recording the write commands that already ran. Inactive while TargetSql is null.
/// </summary>
internal sealed class FailingCommandInterceptor : DbCommandInterceptor
{
    private readonly ConcurrentQueue<string> executedWrites = new();

    public string? TargetSql { get; private set; }

    public IReadOnlyList<string> ExecutedWritesBeforeFailure => executedWrites.ToArray();

    public void FailOn(string sqlFragment)
    {
        executedWrites.Clear();
        TargetSql = sqlFragment;
    }

    public void Disable() => TargetSql = null;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Inspect(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Inspect(command);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void Inspect(DbCommand command)
    {
        if (TargetSql is not { } target)
        {
            return;
        }

        var text = command.CommandText;
        if (text.Contains(target, StringComparison.Ordinal))
        {
            TargetSql = null;
            throw new SimulatedDatabaseFailureException(target);
        }

        if (text.Contains("INSERT INTO [", StringComparison.Ordinal)
            || text.Contains("UPDATE [", StringComparison.Ordinal))
        {
            executedWrites.Enqueue(text);
        }
    }
}

internal sealed class SimulatedDatabaseFailureException(string target)
    : Exception($"Simulated failure on '{target}'.");
