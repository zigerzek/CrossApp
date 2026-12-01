using Core;
using Core.Abstractions;
using Core.Configuration;
using Core.Storage;

namespace Api.Infrastructure;

/// <summary>Розділ "Catalog" в appsettings.json Api.</summary>
public sealed class CatalogApiOptions
{
    /// <summary>Memory — сховище в пам'яті (типово); File — JSON-файл із лаб. 9.</summary>
    public string Provider { get; init; } = "Memory";

    /// <summary>Заповнити порожнє сховище демонстраційним каталогом (18 товарів).</summary>
    public bool SeedSampleData { get; init; } = true;
}

public static class CatalogStoreRegistration
{
    /// <summary>
    /// Реєструє ICatalogStore як Singleton: дані живуть увесь час роботи застосунку.
    /// Обгортка SynchronizedCatalogStore робить сховище потокобезпечним для паралельних запитів.
    /// На тижні 11 тут з'явиться EF Core (Scoped DbContext) — маршрути й DTO не зміняться.
    /// </summary>
    public static IServiceCollection AddCatalogStore(this IServiceCollection services, IConfiguration configuration)
    {
        CatalogApiOptions catalog = configuration.GetSection("Catalog").Get<CatalogApiOptions>() ?? new();
        StorageOptions storage = configuration.GetSection("Storage").Get<StorageOptions>() ?? new();

        services.AddSingleton<ICatalogStore>(_ =>
        {
            ICatalogStore inner = catalog.Provider.Equals("File", StringComparison.OrdinalIgnoreCase)
                ? new FileCatalogStore(storage.ResolveFullPath(AppContext.BaseDirectory))
                : catalog.Provider.Equals("Memory", StringComparison.OrdinalIgnoreCase)
                    ? new InMemoryCatalogStore()
                    : throw new InvalidOperationException(
                        $"Catalog:Provider має бути Memory або File, а не '{catalog.Provider}'.");

            if (catalog.SeedSampleData && inner.List().Count == 0)
                foreach (var item in SampleData.Goods())
                    inner.Add(item);

            return new SynchronizedCatalogStore(inner);
        });
        return services;
    }
}
