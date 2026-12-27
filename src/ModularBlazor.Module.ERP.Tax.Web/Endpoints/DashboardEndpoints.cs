using ModularBlazor.Module.ERP.Tax.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Tax.Web.Endpoints;

/// <summary>The dashboard of the module (counts of groups, members, accounts and mappings).</summary>
public static class DashboardEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/", GetAsync).RequirePermission(TaxPermissions.Read).WithName("Tax_GetDashboard");
    }

    private static async Task<Results<Ok<DashboardDto>, ProblemHttpResult>> GetAsync(ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDashboardQuery(), ct)).ToOkResult();
}
