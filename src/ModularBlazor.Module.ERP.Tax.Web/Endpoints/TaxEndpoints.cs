using ModularBlazor.Module.ERP.Tax.UseCases.Boxes;
using ModularBlazor.Module.ERP.Tax.UseCases.Settings;
using ModularBlazor.Module.ERP.Tax.UseCases.TaxCodes;

namespace ModularBlazor.Module.ERP.Tax.Web.Endpoints;

/// <summary>Each company's tax settings and VAT return layout, and the tax codes the layout is made from.</summary>
public static class TaxEndpoints
{
    public sealed record NewBox(BoxInput Input);
    public sealed record BoxEdit(int Version, BoxInput Input);
    public sealed record SaveSettings(SettingsInput Input);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/tax-codes", ListTaxCodesAsync).RequirePermission(TaxPermissions.SettingsRead).WithName("Tax_ListTaxCodes");

        group.MapGet("/settings", ListSettingsAsync).RequirePermission(TaxPermissions.SettingsRead).WithName("Tax_ListSettings");
        group.MapGet("/settings/{company}", GetSettingsAsync).RequirePermission(TaxPermissions.SettingsRead).WithName("Tax_GetSettings");
        group.MapPut("/settings/{company}", SaveSettingsAsync).RequirePermission(TaxPermissions.SettingsWrite).WithName("Tax_SaveSettings");

        group.MapGet("/boxes/{company}", ListBoxesAsync).RequirePermission(TaxPermissions.BoxesRead).WithName("Tax_ListBoxes");
        group.MapPost("/boxes/{company}", CreateBoxAsync).RequirePermission(TaxPermissions.BoxesWrite).WithName("Tax_CreateBox");
        group.MapPost("/boxes/{company}/starter", StartLayoutAsync).RequirePermission(TaxPermissions.BoxesWrite).WithName("Tax_StartLayout");
        group.MapPut("/boxes/{company}/{code}", UpdateBoxAsync).RequirePermission(TaxPermissions.BoxesWrite).WithName("Tax_UpdateBox");
        group.MapDelete("/boxes/{company}/{code}", DeleteBoxAsync).RequirePermission(TaxPermissions.BoxesWrite).WithName("Tax_DeleteBox");
    }

    /// <param name="activeOnly">Only tax codes that are switched on.</param>
    private static async Task<Results<Ok<IReadOnlyList<TaxCodeDto>>, ProblemHttpResult>> ListTaxCodesAsync(ISender sender, CancellationToken ct, bool activeOnly = false) =>
        (await sender.Send(new ListTaxCodesQuery(activeOnly), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<SettingsDto>>, ProblemHttpResult>> ListSettingsAsync(ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListSettingsQuery(), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> GetSettingsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> SaveSettingsAsync(string company, SaveSettings b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SaveSettingsCommand(company, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<BoxDto>>, ProblemHttpResult>> ListBoxesAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListBoxesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<BoxDto>, ProblemHttpResult>> CreateBoxAsync(string company, NewBox b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateBoxCommand(company, b.Input), ct)).ToCreatedResult(x => $"boxes/{x.CompanyCode}/{x.Code}");

    private static async Task<Results<Ok<IReadOnlyList<BoxDto>>, ProblemHttpResult>> StartLayoutAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new StartLayoutCommand(company), ct)).ToOkResult();

    private static async Task<Results<Ok<BoxDto>, ProblemHttpResult>> UpdateBoxAsync(string company, string code, BoxEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateBoxCommand(company, code, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteBoxAsync(string company, string code, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteBoxCommand(company, code), ct)).ToNoContentResult();
}
