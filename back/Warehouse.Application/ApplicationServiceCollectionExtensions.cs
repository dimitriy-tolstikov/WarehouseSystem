using Microsoft.Extensions.DependencyInjection;
using Warehouse.Application.Services;
using Warehouse.Application.Services.Base;
using Warehouse.Contracts.Application;

namespace Warehouse.Application;

/// <summary>
/// Методы расширения для регистрации прикладных сервисов
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Добавить бизнес-сервисы приложения
    /// </summary>
    public static IServiceCollection AddWarehouseApplication(this IServiceCollection services)
    {
        // Кэш в памяти (используется DashboardService для сводки, TTL ~30 сек)
        services.AddMemoryCache();

        // Универсальные CRUD-сервисы
        services.AddScoped(typeof(ICrudService<>), typeof(CrudService<>));
        services.AddScoped(typeof(IArchiveCrudService<>), typeof(ArchiveCrudService<>));

        // Специализированные сервисы
        services.AddScoped<IncomeService>();
        services.AddScoped<ShipmentService>();
        services.AddScoped<IBalanceService, BalanceService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuthService, AuthService>();

        // Гейт оплаты billing (IHttpClientFactory): Billing:BaseUrl / Billing:ServiceToken,
        // в проде — env Billing__BaseUrl / Billing__ServiceToken
        services.AddHttpClient();
        services.AddScoped<IBillingGate, BillingGate>();

        // Прокси picker'ов CRM/billing для UI (тот же IHttpClientFactory, X-Service-Token)
        services.AddScoped<IntegrationPickerProxyService>();

        return services;
    }
}
