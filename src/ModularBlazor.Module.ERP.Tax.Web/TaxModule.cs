using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Tax.Web.Configurations;

namespace ModularBlazor.Module.ERP.Tax.Web;

public sealed class TaxModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-tax", "Tax", "0.6.0", "erp-tax")
    {
        Description = "ERP tax returns: each company's VAT return settings (how often it files and the due day), its return layout (boxes made of tax codes) and the tax codes from MasterData. T1: the module, settings and layout. T2: the feed from Finance. T3: the VAT return for a period. T4: withholding summaries. T5: file and amend a return with a frozen snapshot, history, Excel, and the return-filed event for Reporting. T6: replay of the return events.",
        DefaultSettings = new Dictionary<string, string?> { ["Tax:ApiBaseUrl"] = "" },
        Permissions = TaxPermissions.All,
        Subscriptions = TaxEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
