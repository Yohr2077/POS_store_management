# BaoMart Backend

ASP.NET Core Web API with Entity Framework Core and SQL Server.

## Local database connection

The connection string is intentionally not stored in `appsettings*.json`.
For local development, provide it through .NET User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1432;Database=BaoMart;User Id=<sql-user>;Password=<sql-password>;Encrypt=True;TrustServerCertificate=True;"
```

Replace the placeholders locally. Do not commit credentials.
Alternatively, set the `ConnectionStrings__DefaultConnection` environment
variable to the full connection string.

The application does not create the database or run migrations automatically.
