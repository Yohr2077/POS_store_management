using System.Text.RegularExpressions;
using Backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Backend.DemoSeed;

/// <summary>
/// Optional first step for the Docker demo stack (compose.demo.yaml): with an administrator
/// connection to the demo SQL Server it creates the demo database, applies every migration and
/// creates the runtime login (same permissions as BaoMartApp on the real server:
/// db_datareader + db_datawriter, DENY INSERT/UPDATE/DELETE on dbo.__EFMigrationsHistory).
/// Every statement is idempotent, so the step can run again on an existing demo database.
/// Only database names accepted by <see cref="DemoSeedGuard"/> are ever created or migrated.
/// </summary>
public static partial class DemoDatabasePreparer
{
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex LoginNamePattern();

    public static async Task PrepareAsync(
        string adminConnectionString,
        SqlConnectionStringBuilder application,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        var admin = new SqlConnectionStringBuilder(adminConnectionString);
        var databaseName = application.InitialCatalog;
        var login = application.UserID;
        if (!DemoSeedGuard.IsDemoDatabaseName(databaseName))
        {
            throw new DemoSeedException($"Database '{databaseName}' is not a demo database.");
        }

        if (!string.Equals(admin.DataSource, application.DataSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new DemoSeedException("The administrator and application connections must use the same server.");
        }

        if (application.IntegratedSecurity
            || !LoginNamePattern().IsMatch(login)
            || string.Equals(login, "sa", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(application.Password)
            || application.Password.Length > 128)
        {
            throw new DemoSeedException("The application connection must use a SQL login other than sa, with a password of at most 128 characters.");
        }

        admin.InitialCatalog = "master";
        await using (var connection = new SqlConnection(admin.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await ExecuteAsync(
                connection,
                """
                DECLARE @sql nvarchar(max);
                IF DB_ID(@database) IS NULL
                BEGIN
                    SET @sql = N'CREATE DATABASE ' + QUOTENAME(@database);
                    EXEC sys.sp_executesql @sql;
                END;
                IF SUSER_ID(@login) IS NULL
                    SET @sql = N'CREATE LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + QUOTENAME(@password, N'''')
                        + N', DEFAULT_DATABASE = ' + QUOTENAME(@database) + N', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF';
                ELSE
                    SET @sql = N'ALTER LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + QUOTENAME(@password, N'''')
                        + N', DEFAULT_DATABASE = ' + QUOTENAME(@database);
                EXEC sys.sp_executesql @sql;
                """,
                databaseName,
                login,
                application.Password,
                cancellationToken);
        }

        log($"Database {databaseName} and login {login} are present.");

        admin.InitialCatalog = databaseName;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(admin.ConnectionString).Options;
        await using (var db = new AppDbContext(options))
        {
            var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
            if (pending.Length > 0)
            {
                log($"Applying {pending.Length} migration(s)...");
                await db.Database.MigrateAsync(cancellationToken);
            }
        }

        await using (var connection = new SqlConnection(admin.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await ExecuteAsync(
                connection,
                """
                DECLARE @sql nvarchar(max);
                IF DATABASE_PRINCIPAL_ID(@login) IS NULL
                BEGIN
                    SET @sql = N'CREATE USER ' + QUOTENAME(@login) + N' FOR LOGIN ' + QUOTENAME(@login) + N' WITH DEFAULT_SCHEMA = [dbo]';
                    EXEC sys.sp_executesql @sql;
                END;
                SET @sql = N'ALTER ROLE [db_datareader] ADD MEMBER ' + QUOTENAME(@login) + N'; '
                    + N'ALTER ROLE [db_datawriter] ADD MEMBER ' + QUOTENAME(@login) + N'; '
                    + N'DENY INSERT, UPDATE, DELETE ON [dbo].[__EFMigrationsHistory] TO ' + QUOTENAME(@login) + N';';
                EXEC sys.sp_executesql @sql;
                """,
                databaseName,
                login,
                password: null,
                cancellationToken);
        }

        log($"User {login}: db_datareader, db_datawriter; DENY INSERT/UPDATE/DELETE on __EFMigrationsHistory.");
    }

    private static async Task ExecuteAsync(
        SqlConnection connection,
        string sql,
        string database,
        string login,
        string? password,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(new SqlParameter("@database", System.Data.SqlDbType.NVarChar, 128) { Value = database });
        command.Parameters.Add(new SqlParameter("@login", System.Data.SqlDbType.NVarChar, 128) { Value = login });
        command.Parameters.Add(new SqlParameter("@password", System.Data.SqlDbType.NVarChar, 128) { Value = (object?)password ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
