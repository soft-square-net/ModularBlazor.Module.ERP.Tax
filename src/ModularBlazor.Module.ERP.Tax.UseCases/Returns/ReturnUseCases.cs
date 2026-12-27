using System.Text.Json;
using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Returns;

/// <summary>
/// One period of a year in the list of returns. <c>Status</c> is <c>draft</c> (worked out from the documents now, nothing saved), <c>filed</c> or <c>amended</c> (the figures are those it was
/// filed with; <c>Revision</c> is the latest revision, 0 for a draft).
/// </summary>
public sealed record ReturnRowDto(
    int Year, int Period, DateOnly Start, DateOnly End, DateOnly DueDate, int Documents, decimal Output, decimal Input, decimal CarriedIn, decimal Payable, decimal CarriedOut, int NotClassified,
    string Status, int Revision);

public sealed record ReturnListDto(string CompanyCode, int Year, string Frequency, int DueDay, bool HasLayout, IReadOnlyList<ReturnRowDto> Rows);

/// <param name="Net">Net of the lines the box holds, credit and debit notes taken off.</param>
public sealed record ReturnBoxDto(string Code, string NameEn, string NameAr, string Side, decimal Net, decimal Tax, int Documents, int Lines);

/// <summary>The ledger's side of the check: what the tax accounts show for the months of the period and how it differs from the return (ledger less return). Null when no output or input VAT account is named.</summary>
public sealed record LedgerCheckDto(decimal OutputLedger, decimal InputLedger, decimal OutputDifference, decimal InputDifference);

/// <summary>What the documents give now, shown beside a filed return: <c>Differs</c> when a document posted or changed since the filing would change it (an amendment may be due).</summary>
public sealed record LiveFiguresDto(decimal Output, decimal Input, decimal Payable, decimal CarriedOut, bool Differs);

/// <summary>An amended revision less the first one.</summary>
public sealed record ReturnDifferenceDto(decimal Output, decimal Input, decimal Payable, decimal CarriedOut);

/// <param name="Status">draft, filed or amended. For a filed or amended return everything but <paramref name="Live"/> is as frozen at the filing.</param>
public sealed record ReturnDto(
    string CompanyCode, int Year, int Period, string Frequency, DateOnly Start, DateOnly End, DateOnly DueDate, bool HasLayout, IReadOnlyList<ReturnBoxDto> Boxes,
    decimal Output, decimal Input, decimal Result, decimal CarriedIn, decimal Payable, decimal CarriedOut, int Documents, int NotClassified, LedgerCheckDto? LedgerCheck,
    string Status, int Revision, string? Reference, DateTimeOffset? FiledAt, string? FiledBy, string? Reason, LiveFiguresDto? Live, ReturnDifferenceDto? Difference);

/// <summary>One tax line behind a box, with the sign the return takes it with (a credit note or debit note is negative).</summary>
public sealed record ReturnDocumentDto(
    string BoxCode, string Kind, string Number, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr, string? PartyTaxNumber, int LineNumber, string TaxCode, decimal Net, decimal Tax);

public sealed record ReturnDocumentsDto(string CompanyCode, int Year, int Period, string? BoxCode, int Total, bool Truncated, IReadOnlyList<ReturnDocumentDto> Items, int Revision);

/// <summary>The layout a return was filed with.</summary>
public sealed record FrozenBoxDto(string Code, string NameEn, string NameAr, string Side, IReadOnlyList<string> TaxCodes);

/// <summary>What is stored when a return is filed: its figures, the layout and every tax line behind it.</summary>
public sealed record FrozenReturnDto(ReturnDto Return, IReadOnlyList<FrozenBoxDto> Layout, IReadOnlyList<ReturnDocumentDto> Documents);

internal sealed record LoadedReturn(
    CompanyCopy Company, string Frequency, int DueDay, IReadOnlyList<ReturnBox> Boxes, IReadOnlyDictionary<string, string> KnownKinds, IReadOnlyList<TaxDocument> Documents,
    IReadOnlyDictionary<string, (string En, string Ar)> CodeNames, IReadOnlyList<FiledReturn> Filed)
{
    /// <summary>The latest revision of each filed period.</summary>
    public IReadOnlyDictionary<(int Year, int Number), FiledReturn> Latest =>
        Filed.GroupBy(f => (f.Year, f.Period)).ToDictionary(g => g.Key, g => g.OrderBy(f => f.Revision).Last());

    public IReadOnlyDictionary<(int Year, int Number), decimal> FrozenCarry => Latest.ToDictionary(p => p.Key, p => p.Value.CarriedOut);

    public IReadOnlyList<PeriodFigures> Chain(int year, int number) => VatReturnCalculator.Chain(Frequency, year, number, Documents, Boxes, KnownKinds, FrozenCarry);
}

internal static class ReturnJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

/// <summary>What every return query needs: the company (and the caller's right to read it), its settings, layout, tax codes, documents up to the end of a year, and what was filed.</summary>
public sealed class ReturnLoader(
    CompanyDirectory companies, CompanyScopes scopes, IReadRepository<TaxSettings> settings, IReadRepository<ReturnBox> boxes, IReadRepository<TaxDocument> documents,
    IReadRepository<TaxCodeCopy> codes, IReadRepository<FiledReturn> filed)
{
    internal async Task<Result<LoadedReturn>> LoadAsync(string companyCode, int year, CancellationToken ct, string permission = TaxPermissions.ReturnsRead)
    {
        if (year is < 2000 or > 2100) return Result<LoadedReturn>.Invalid(new ValidationError("The year is a four digit year."));
        var company = await companies.FindAsync(companyCode, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, LoadedReturn>();
        if (!await scopes.HoldsAsync(permission, company.Value.Code, ct))
            return Result<LoadedReturn>.Forbidden($"You have no access to the tax figures of {company.Value.Code}.");
        var setting = await settings.FirstOrDefaultAsync(new SettingsOfCompanySpec(company.Value.Code), ct);
        var layout = await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct);
        var all = await codes.ListAsync(new TaxCodesSpec(false), ct);
        var known = all.ToDictionary(c => c.Code, c => c.Kind);
        var docs = await documents.ListAsync(new TaxDocumentsSpec(company.Value.Code, null, new DateOnly(year, 12, 31)), ct);
        var done = await filed.ListAsync(new FiledReturnsOfCompanySpec(company.Value.Code, year), ct);
        return new LoadedReturn(company.Value, setting?.Frequency ?? TaxSettings.Monthly, setting?.DueDay ?? TaxSettings.DefaultDueDay, [.. layout], known, [.. docs],
            all.ToDictionary(c => c.Code, c => (c.NameEn, c.NameAr)), [.. done]);
    }
}

/// <summary>Works out a period's return from the documents as they are now.</summary>
public sealed class ReturnBuilder(IReadRepository<ControlAccount> accounts, IReadRepository<LedgerBalance> balances)
{
    internal async Task<ReturnDto> LiveAsync(LoadedReturn l, int year, int period, CancellationToken ct)
    {
        var p = l.Chain(year, period).Last(x => x.Year == year && x.Number == period);
        LedgerCheckDto? check = null;
        var tax = await accounts.ListAsync(new ControlAccountsSpec(l.Company.Code), ct);
        var output = tax.Where(a => a.Role == "output-vat").Select(a => a.Account).ToHashSet();
        var input = tax.Where(a => a.Role == "input-vat").Select(a => a.Account).ToHashSet();
        if (output.Count + input.Count > 0)
        {
            var posted = (await balances.ListAsync(new LedgerOfYearSpec(l.Company.Code, year), ct)).Where(b => b.Month >= p.Start.Month && b.Month <= p.End.Month).ToList();
            var outLedger = posted.Where(b => output.Contains(b.Account)).Sum(b => b.Credit - b.Debit);
            var inLedger = posted.Where(b => input.Contains(b.Account)).Sum(b => b.Debit - b.Credit);
            check = new LedgerCheckDto(outLedger, inLedger, outLedger - p.Output, inLedger - p.Input);
        }
        return new ReturnDto(l.Company.Code, p.Year, p.Number, l.Frequency, p.Start, p.End, Periods.DueDate(p.End, l.DueDay), l.Boxes.Any(b => b.IsActive),
            [.. p.Boxes.Select(f => new ReturnBoxDto(f.Box.Code, f.Box.NameEn, f.Box.NameAr, f.Box.Side, f.Net, f.Tax, f.Documents, f.Lines))],
            p.Output, p.Input, p.Result, p.CarriedIn, p.Payable, p.CarriedOut, p.Documents, p.NotClassified, check, "draft", 0, null, null, null, null, null, null);
    }

    /// <summary>Every tax line of the period that a box holds (all of them, for freezing; the page shows at most <see cref="ReturnDocumentsHandler.Limit"/>).</summary>
    internal static List<ReturnDocumentDto> Lines(LoadedReturn l, DateOnly start, DateOnly end, string? boxCode)
    {
        var boxes = l.Boxes.Where(b => b.IsActive && (boxCode is null || b.Code == boxCode)).ToList();
        var items = new List<ReturnDocumentDto>();
        foreach (var doc in l.Documents.Where(d => d.Side is not null && d.Date >= start && d.Date <= end))
            foreach (var line in doc.Lines.Where(x => x.TaxCode is not null))
                if (boxes.FirstOrDefault(b => b.Side == doc.Side && b.Has(line.TaxCode!)) is { } home)
                {
                    var sign = doc.TakesBack ? -1m : 1m;
                    items.Add(new ReturnDocumentDto(home.Code, doc.Kind, doc.Number, doc.Date, doc.PartyCode, doc.PartyNameEn, doc.PartyNameAr, doc.PartyTaxNumber, line.LineNumber, line.TaxCode!, sign * line.Net, sign * line.Tax));
                }
        return items;
    }

    /// <summary>The frozen part of a return: figures, layout and lines.</summary>
    internal static FrozenReturnDto Freeze(ReturnDto live, LoadedReturn l) => new(live,
        [.. l.Boxes.Where(b => b.IsActive).Select(b => new FrozenBoxDto(b.Code, b.NameEn, b.NameAr, b.Side, [.. b.Codes.Select(c => c.TaxCode).OrderBy(c => c, StringComparer.Ordinal)]))],
        Lines(l, live.Start, live.End, null));

    internal static ReturnDto Frozen(FiledReturn row, FrozenReturnDto frozen, ReturnDto live, FiledReturn first)
    {
        var f = frozen.Return;
        return f with
        {
            Status = row.Status, Revision = row.Revision, Reference = row.Reference, FiledAt = row.FiledAt, FiledBy = row.FiledBy, Reason = row.Reason,
            Live = new LiveFiguresDto(live.Output, live.Input, live.Payable, live.CarriedOut, (live.Output, live.Input, live.Payable, live.CarriedOut) != (row.Output, row.Input, row.Payable, row.CarriedOut)),
            Difference = row.Revision > 1 ? new ReturnDifferenceDto(row.Output - first.Output, row.Input - first.Input, row.Payable - first.Payable, row.CarriedOut - first.CarriedOut) : null,
        };
    }
}

/// <summary>The returns of a company for a year: one row per period (twelve or four), each carrying forward into the next. A filed period shows what it was filed with.</summary>
public sealed record ListReturnsQuery(string Company, int Year) : IQuery<Result<ReturnListDto>>;

public sealed class ListReturnsHandler(ReturnLoader loader) : IQueryHandler<ListReturnsQuery, Result<ReturnListDto>>
{
    public async ValueTask<Result<ReturnListDto>> Handle(ListReturnsQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnListDto>();
        var l = loaded.Value;
        var latest = l.Latest;
        var chain = l.Chain(query.Year, Periods.Count(l.Frequency));
        var rows = new List<ReturnRowDto>();
        for (var n = 1; n <= Periods.Count(l.Frequency); n++)
        {
            var (start, end) = Periods.Range(l.Frequency, query.Year, n);
            var due = Periods.DueDate(end, l.DueDay);
            if (latest.TryGetValue((query.Year, n), out var f))
                rows.Add(new ReturnRowDto(query.Year, n, start, end, due, f.Documents, f.Output, f.Input, f.CarriedIn, f.Payable, f.CarriedOut, 0, f.Status, f.Revision));
            else if (chain.FirstOrDefault(p => p.Year == query.Year && p.Number == n) is { } p)
                rows.Add(new ReturnRowDto(query.Year, n, start, end, due, p.Documents, p.Output, p.Input, p.CarriedIn, p.Payable, p.CarriedOut, p.NotClassified, "draft", 0));
            else
                // A period before the company's first document: empty.
                rows.Add(new ReturnRowDto(query.Year, n, start, end, due, 0, 0, 0, 0, 0, 0, 0, "draft", 0));
        }
        return new ReturnListDto(l.Company.Code, query.Year, l.Frequency, l.DueDay, l.Boxes.Any(b => b.IsActive), rows);
    }
}

/// <summary>One return: its boxes, the totals and what is payable or carried forward, and the check against the ledger's tax accounts. A filed return comes back as it was filed (the latest revision, or <paramref name="Revision"/>).</summary>
public sealed record GetReturnQuery(string Company, int Year, int Period, int? Revision = null) : IQuery<Result<ReturnDto>>;

public sealed class GetReturnHandler(ReturnLoader loader, ReturnBuilder builder, IReadRepository<FiledReturn> filed) : IQueryHandler<GetReturnQuery, Result<ReturnDto>>
{
    public async ValueTask<Result<ReturnDto>> Handle(GetReturnQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnDto>();
        var l = loaded.Value;
        if (query.Period < 1 || query.Period > Periods.Count(l.Frequency))
            return Result<ReturnDto>.Invalid(new ValidationError($"The period is a number from 1 to {Periods.Count(l.Frequency)}."));
        var live = await builder.LiveAsync(l, query.Year, query.Period, ct);
        var revisions = l.Filed.Where(f => f.Year == query.Year && f.Period == query.Period).OrderBy(f => f.Revision).ToList();
        if (revisions.Count == 0) return query.Revision is null ? live : Result<ReturnDto>.NotFound($"The return was not filed, so it has no revision {query.Revision}.");
        var wanted = query.Revision is { } r ? revisions.FirstOrDefault(x => x.Revision == r) : revisions[^1];
        if (wanted is null) return Result<ReturnDto>.NotFound($"The return has no revision {query.Revision}.");
        var row = await filed.FirstOrDefaultAsync(new FiledRevisionSpec(l.Company.Code, query.Year, query.Period, wanted.Revision), ct);
        var frozen = JsonSerializer.Deserialize<FrozenReturnDto>(row!.Snapshot!.Json, ReturnJson.Options)!;
        return ReturnBuilder.Frozen(wanted, frozen, live, revisions[0]);
    }
}

/// <summary>The tax lines behind a return (optionally one box), so every figure can be traced to its documents. A filed return gives the lines it was filed with.</summary>
public sealed record ReturnDocumentsQuery(string Company, int Year, int Period, string? Box, int? Revision = null) : IQuery<Result<ReturnDocumentsDto>>;

public sealed class ReturnDocumentsHandler(ReturnLoader loader, IReadRepository<FiledReturn> filed) : IQueryHandler<ReturnDocumentsQuery, Result<ReturnDocumentsDto>>
{
    public const int Limit = 1000;

    public async ValueTask<Result<ReturnDocumentsDto>> Handle(ReturnDocumentsQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnDocumentsDto>();
        var l = loaded.Value;
        if (query.Period < 1 || query.Period > Periods.Count(l.Frequency))
            return Result<ReturnDocumentsDto>.Invalid(new ValidationError($"The period is a number from 1 to {Periods.Count(l.Frequency)}."));
        var (start, end) = Periods.Range(l.Frequency, query.Year, query.Period);
        var box = string.IsNullOrWhiteSpace(query.Box) ? null : Rules.PartyCode(query.Box);

        var revisions = l.Filed.Where(f => f.Year == query.Year && f.Period == query.Period).OrderBy(f => f.Revision).ToList();
        List<ReturnDocumentDto> items;
        var revision = 0;
        if (query.Revision is not null && revisions.All(x => x.Revision != query.Revision)) return Result<ReturnDocumentsDto>.NotFound($"The return has no revision {query.Revision}.");
        if (revisions.Count > 0)
        {
            revision = query.Revision ?? revisions[^1].Revision;
            var row = await filed.FirstOrDefaultAsync(new FiledRevisionSpec(l.Company.Code, query.Year, query.Period, revision), ct);
            var frozen = JsonSerializer.Deserialize<FrozenReturnDto>(row!.Snapshot!.Json, ReturnJson.Options)!;
            if (box is not null && frozen.Layout.All(b => b.Code != box)) return Result<ReturnDocumentsDto>.NotFound($"There was no box {box} in the return as filed.");
            items = [.. frozen.Documents.Where(d => box is null || d.BoxCode == box)];
        }
        else
        {
            if (box is not null && !l.Boxes.Any(b => b.IsActive && b.Code == box)) return Result<ReturnDocumentsDto>.NotFound($"There is no active box {box} in {l.Company.Code}.");
            items = ReturnBuilder.Lines(l, start, end, box);
        }
        return new ReturnDocumentsDto(l.Company.Code, query.Year, query.Period, box, items.Count, items.Count > Limit, [.. items.Take(Limit)], revision);
    }
}
