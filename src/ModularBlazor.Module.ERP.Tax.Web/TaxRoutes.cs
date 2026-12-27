using Carter;
using ModularBlazor.Module.ERP.Tax.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Tax.Web;

public sealed class TaxRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own routes (module code, unloads with it). One tag keeps one typed client (TaxClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("Tax").AddEndpointFilter<TaxProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Tax").AddEndpointFilter<TaxProblemsFilter>());
        TaxEndpoints.Map(app.MapGroup("/").WithTags("Tax").AddEndpointFilter<TaxProblemsFilter>());
    }
}
