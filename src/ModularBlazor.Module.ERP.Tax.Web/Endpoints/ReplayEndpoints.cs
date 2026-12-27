using ModularBlazor.Module.ERP.Tax.UseCases.Returns;

namespace ModularBlazor.Module.ERP.Tax.Web.Endpoints;

/// <summary>Sends the return-filed events again for a module that joined later (Reporting).</summary>
public static class ReplayEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapPost("/", ReplayAsync).RequirePermission(TaxPermissions.Replay).WithName("Tax_Replay");
    }

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayReturnsCommand(), ct)).ToOkResult();
}
