using ModularBlazor.Module.ERP.Tax.UseCases.Boxes;
using ModularBlazor.Module.ERP.Tax.UseCases.Documents;
using ModularBlazor.Module.ERP.Tax.UseCases.Ledger;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;
using ModularBlazor.Module.ERP.Tax.UseCases.Withholding;
using ModularBlazor.Module.ERP.Tax.UseCases.Settings;
using ModularBlazor.Module.ERP.Tax.UseCases.TaxCodes;

namespace ModularBlazor.Module.ERP.Tax.Web.Endpoints;

/// <summary>Each company's tax settings and VAT return layout, and the tax codes the layout is made from.</summary>
public static class TaxEndpoints
{
    public sealed record NewBox(BoxInput Input);
    public sealed record BoxEdit(int Version, BoxInput Input);
    public sealed record SaveSettings(SettingsInput Input);
    public sealed record SaveControlAccount(ControlAccountInput Input);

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

        group.MapGet("/control-accounts/{company}", ListControlAccountsAsync).RequirePermission(TaxPermissions.SettingsRead).WithName("Tax_ListControlAccounts");
        group.MapPut("/control-accounts/{company}", SetControlAccountAsync).RequirePermission(TaxPermissions.SettingsWrite).WithName("Tax_SetControlAccount");
        group.MapDelete("/control-accounts/{company}/{account}", DeleteControlAccountAsync).RequirePermission(TaxPermissions.SettingsWrite).WithName("Tax_DeleteControlAccount");
        group.MapGet("/ledger/{company}", LedgerAsync).RequirePermission(TaxPermissions.DocumentsRead).WithName("Tax_GetLedger");
        group.MapGet("/returns/{company}", ListReturnsAsync).RequirePermission(TaxPermissions.ReturnsRead).WithName("Tax_ListReturns");
        group.MapGet("/returns/{company}/{year:int}/{period:int}", GetReturnAsync).RequirePermission(TaxPermissions.ReturnsRead).WithName("Tax_GetReturn");
        group.MapPost("/returns/{company}/{year:int}/{period:int}/file", FileReturnAsync).RequirePermission(TaxPermissions.ReturnsFile).WithName("Tax_FileReturn");
        group.MapPost("/returns/{company}/{year:int}/{period:int}/amend", AmendReturnAsync).RequirePermission(TaxPermissions.ReturnsAmend).WithName("Tax_AmendReturn");
        group.MapGet("/returns/{company}/{year:int}/{period:int}/history", ReturnHistoryAsync).RequirePermission(TaxPermissions.ReturnsRead).WithName("Tax_ReturnHistory");
        group.MapGet("/returns/{company}/{year:int}/{period:int}/export", ExportReturnAsync).RequirePermission(TaxPermissions.ReturnsExport).WithName("Tax_ExportReturn");
        group.MapGet("/returns/{company}/{year:int}/{period:int}/documents", ReturnDocumentsAsync).RequirePermission(TaxPermissions.ReturnsRead).WithName("Tax_ListReturnDocuments");
        group.MapGet("/withholding/{company}/{year:int}/{period:int}", GetWithholdingAsync).RequirePermission(TaxPermissions.WithholdingRead).WithName("Tax_GetWithholding");
        group.MapGet("/withholding/{company}/{year:int}/{period:int}/parties", WithholdingPartiesAsync).RequirePermission(TaxPermissions.WithholdingRead).WithName("Tax_ListWithholdingParties");
        group.MapGet("/withholding/{company}/missing-tax-numbers", MissingTaxNumbersAsync).RequirePermission(TaxPermissions.WithholdingRead).WithName("Tax_ListMissingTaxNumbers");
        group.MapGet("/not-classified/{company}", NotClassifiedAsync).RequirePermission(TaxPermissions.DocumentsRead).WithName("Tax_ListNotClassified");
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

    private static async Task<Results<Ok<IReadOnlyList<ControlAccountDto>>, ProblemHttpResult>> ListControlAccountsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListControlAccountsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<ControlAccountDto>, ProblemHttpResult>> SetControlAccountAsync(string company, SaveControlAccount b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SetControlAccountCommand(company, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteControlAccountAsync(string company, string account, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteControlAccountCommand(company, account), ct)).ToNoContentResult();

    /// <param name="year">The year of the totals.</param>
    private static async Task<Results<Ok<LedgerDto>, ProblemHttpResult>> LedgerAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new LedgerQuery(company, year), ct)).ToOkResult();

    /// <param name="from">First document date (optional).</param>
    /// <param name="to">Last document date (optional).</param>
    private static async Task<Results<Ok<NotClassifiedListDto>, ProblemHttpResult>> NotClassifiedAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null) =>
        (await sender.Send(new NotClassifiedQuery(company, from, to), ct)).ToOkResult();

    /// <param name="year">The year whose periods are listed.</param>
    private static async Task<Results<Ok<ReturnListDto>, ProblemHttpResult>> ListReturnsAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListReturnsQuery(company, year), ct)).ToOkResult();

    /// <param name="revision">A filed revision (the latest when left out).</param>
    private static async Task<Results<Ok<ReturnDto>, ProblemHttpResult>> GetReturnAsync(string company, int year, int period, ISender sender, CancellationToken ct, int? revision = null) =>
        (await sender.Send(new GetReturnQuery(company, year, period, revision), ct)).ToOkResult();

    private static async Task<Results<Ok<ReturnDto>, ProblemHttpResult>> FileReturnAsync(string company, int year, int period, FilingInput b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new FileReturnCommand(company, year, period, b.Reference), ct)).ToOkResult();

    private static async Task<Results<Ok<ReturnDto>, ProblemHttpResult>> AmendReturnAsync(string company, int year, int period, AmendInput b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new AmendReturnCommand(company, year, period, b.Reference, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<ReturnHistoryDto>, ProblemHttpResult>> ReturnHistoryAsync(string company, int year, int period, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReturnHistoryQuery(company, year, period), ct)).ToOkResult();

    /// <param name="revision">A filed revision (the latest when left out).</param>
    /// <param name="arabic">Headings in Arabic, right to left.</param>
    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportReturnAsync(string company, int year, int period, ISender sender, CancellationToken ct, int? revision = null, bool arabic = false) =>
        (await sender.Send(new ExportReturnQuery(company, year, period, revision, arabic), ct)).ToOkResult();

    /// <param name="box">Only the lines of this box (optional).</param>
    private static async Task<Results<Ok<ReturnDocumentsDto>, ProblemHttpResult>> ReturnDocumentsAsync(string company, int year, int period, ISender sender, CancellationToken ct, string? box = null, int? revision = null) =>
        (await sender.Send(new ReturnDocumentsQuery(company, year, period, box, revision), ct)).ToOkResult();

    private static async Task<Results<Ok<WithholdingDto>, ProblemHttpResult>> GetWithholdingAsync(string company, int year, int period, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetWithholdingQuery(company, year, period), ct)).ToOkResult();

    /// <param name="direction">"payable" (we withheld it from suppliers) or "receivable" (customers withheld it from us).</param>
    /// <param name="code">Only this withholding tax code (optional).</param>
    private static async Task<Results<Ok<WithholdingPartiesDto>, ProblemHttpResult>> WithholdingPartiesAsync(string company, int year, int period, string direction, ISender sender, CancellationToken ct, string? code = null) =>
        (await sender.Send(new WithholdingPartiesQuery(company, year, period, direction, code), ct)).ToOkResult();

    /// <param name="from">First document date (optional).</param>
    /// <param name="to">Last document date (optional).</param>
    /// <param name="direction">"payable", "receivable" or "expense" (expense claims and petty cash spends whose seller has no tax number); all of them when left out.</param>
    private static async Task<Results<Ok<MissingTaxNumbersDto>, ProblemHttpResult>> MissingTaxNumbersAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, string? direction = null) =>
        (await sender.Send(new MissingTaxNumbersQuery(company, from, to, direction), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteBoxAsync(string company, string code, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteBoxCommand(company, code), ct)).ToNoContentResult();
}
