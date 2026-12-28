using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Tax.Infrastructure;
using ModularBlazor.Module.ERP.Tax.UseCases;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;
using ModularBlazor.Module.ERP.Tax.UseCases.Documents;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;
using ModularBlazor.Module.ERP.Tax.UseCases.TaxCodes;

namespace ModularBlazor.Module.ERP.Tax.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<TaxOptions>(settings.GetSection("Tax"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.AddScoped<CompanyScopes>();
        services.AddScoped<ReturnLoader>();
        services.AddScoped<ReturnBuilder>();
        services.AddScoped<ReturnFiler>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(TaxEvents.CompanyChanged);
        services.AddIntegrationHandler<TaxCodeChangedHandler>(TaxEvents.TaxCodeChanged);

        services.AddIntegrationHandler<SalesPostedHandler>(TaxEvents.SalesPosted);
        services.AddIntegrationHandler<TaxPostedHandler>(TaxEvents.TaxPosted);
        services.AddIntegrationHandler<ExpenseTaxPostedHandler>(TaxEvents.ExpenseTaxPosted);
        services.AddIntegrationHandler<JournalPostedHandler>(TaxEvents.JournalPosted);

        services.AddMediatorSourceGen();
        return services;
    }
}
