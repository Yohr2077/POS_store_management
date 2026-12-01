using System.Security.Cryptography;
using Backend.Data;
using Backend.Models;
using Backend.Repositories;
using Backend.Seed;
using Backend.Seed.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

return await SeedApplication.RunAsync(args);

internal static class SeedApplication
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 0)
        {
            Console.Error.WriteLine("This command accepts no command-line arguments.");
            return 2;
        }

        var environmentName = ResolveEnvironmentName();
        if (environmentName is null)
        {
            Console.Error.WriteLine(
                "Set DOTNET_ENVIRONMENT or ASPNETCORE_ENVIRONMENT explicitly to Development, Staging, or Production.");
            return 2;
        }

        try
        {
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                Args = Array.Empty<string>(),
                EnvironmentName = environmentName
            });
            builder.Logging.ClearProviders();
            ConfigureApplicationConfiguration(builder.Configuration, environmentName);

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Console.Error.WriteLine(
                    "ConnectionStrings:DefaultConnection is not configured for the selected environment.");
                return 2;
            }

            var sqlConnection = new SqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(sqlConnection.DataSource)
                || string.IsNullOrWhiteSpace(sqlConnection.InitialCatalog))
            {
                Console.Error.WriteLine(
                    "The configured SQL Server connection must identify both a server and database.");
                return 2;
            }

            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(connectionString));
            builder.Services.AddScoped<IAccountSeedRepository, AccountSeedRepository>();
            builder.Services.AddScoped<IAccountSeedService, AccountSeedService>();
            builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

            using var host = builder.Build();
            await using var scope = host.Services.CreateAsyncScope();
            var runner = new AccountSeedCommandRunner(
                scope.ServiceProvider.GetRequiredService<IAccountSeedService>(),
                Console.In,
                Console.Out,
                Console.Error,
                HiddenPasswordReader.Read);

            return await runner.RunAsync(
                builder.Environment.EnvironmentName,
                sqlConnection.DataSource,
                sqlConnection.InitialCatalog);
        }
        catch (Exception exception) when (IsOperationalFailure(exception))
        {
            Console.Error.WriteLine(
                $"Seed command stopped ({exception.GetType().Name}). Exception details and connection data were not displayed. Verify the database state before retrying.");
            return 1;
        }
    }

    private static string? ResolveEnvironmentName()
    {
        var dotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var aspnetEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

        if (!string.IsNullOrWhiteSpace(dotnetEnvironment)
            && !string.IsNullOrWhiteSpace(aspnetEnvironment)
            && !dotnetEnvironment.Equals(aspnetEnvironment, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var environment = string.IsNullOrWhiteSpace(dotnetEnvironment)
            ? aspnetEnvironment
            : dotnetEnvironment;

        if (string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            return "Development";
        }

        if (string.Equals(environment, "Staging", StringComparison.OrdinalIgnoreCase))
        {
            return "Staging";
        }

        if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase))
        {
            return "Production";
        }

        return null;
    }

    private static void ConfigureApplicationConfiguration(
        IConfigurationManager configuration,
        string environmentName)
    {
        configuration.Sources.Clear();

        var configurationDirectory = FindConfigurationDirectory();
        if (configurationDirectory is not null)
        {
            configuration.AddJsonFile(
                Path.Combine(configurationDirectory, "appsettings.json"),
                optional: true,
                reloadOnChange: false);
            configuration.AddJsonFile(
                Path.Combine(configurationDirectory, $"appsettings.{environmentName}.json"),
                optional: true,
                reloadOnChange: false);
        }

        if (environmentName == "Development")
        {
            configuration.AddUserSecrets(typeof(SeedApplication).Assembly, optional: true);
        }

        configuration.AddEnvironmentVariables();
    }

    private static string? FindConfigurationDirectory()
    {
        string? fallbackDirectory = null;
        var startDirectories = new[]
        {
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        };

        foreach (var startDirectory in startDirectories)
        {
            var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));
            while (directory is not null)
            {
                var backendDirectory = Path.Combine(directory.FullName, "Backend");
                if (File.Exists(Path.Combine(backendDirectory, "appsettings.json")))
                {
                    return backendDirectory;
                }

                if (fallbackDirectory is null
                    && File.Exists(Path.Combine(directory.FullName, "appsettings.json")))
                {
                    fallbackDirectory = directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return fallbackDirectory;
    }

    private static bool IsOperationalFailure(Exception exception)
    {
        return exception is ArgumentException
            or CryptographicException
            or DbUpdateException
            or IOException
            or InvalidOperationException
            or OperationCanceledException
            or SqlException;
    }
}
