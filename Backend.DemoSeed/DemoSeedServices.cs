using Backend.Data;
using Backend.Models;
using Backend.Repositories;
using Backend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.DemoSeed;

public static class DemoSeedServices
{
    /// <summary>
    /// Registers the Backend repositories and services used to create the demo data (the same
    /// types as Backend/Program.cs), a <see cref="DemoClock"/> as the application TimeProvider,
    /// and the demo seeder. The database provider is chosen by the caller.
    /// </summary>
    public static IServiceCollection AddDemoSeed(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureDatabase)
    {
        ArgumentNullException.ThrowIfNull(configureDatabase);

        var clock = new DemoClock();
        services.AddSingleton(clock);
        services.AddSingleton<TimeProvider>(clock);
        services.AddDbContext<AppDbContext>(configureDatabase);
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IPurchasingRepository, PurchasingRepository>();
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        services.AddScoped<IPurchasingService, PurchasingService>();
        services.AddScoped<IReceivingService, ReceivingService>();
        services.AddScoped<ISalesRepository, SalesRepository>();
        services.AddScoped<ISalesService, SalesService>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<DemoDataSeeder>();
        return services;
    }
}
