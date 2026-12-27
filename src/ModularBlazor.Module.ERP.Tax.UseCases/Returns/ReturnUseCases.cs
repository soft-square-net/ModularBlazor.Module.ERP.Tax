using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Returns;

/// <summary>One period of a year in the list of returns. A return is worked out from the documents each time it is asked for (filing and freezing it is T5).</summary>
public sealed record ReturnRowDto(
    int Year, int Period, DateOnly Start, DateOnly End, DateOnly DueDate, int Documents, decimal Output, decimal Input, decimal CarriedIn, decimal Payable, decimal CarriedOut, int NotClassified);

public sealed record ReturnListDto(string CompanyCode, int Year, string Frequency, int DueDay, bool HasLayout, IReadOnlyList<ReturnRowDto> Rows);

/// <param name="Net">Net of the lines the box holds, credit and debit notes taken off.</param>
public sealed record ReturnBoxDto(string Code, string NameEn, string NameAr, string Side, decimal Net, decimal Tax, int Documents, int Lines);

/// <summary>The ledger's side of the check: what the tax accounts show for the months of the period and how it differs from the return (ledger less return). Null when no output or input VAT account is named.</summary>
public sealed record LedgerCheckDto(decimal OutputLedger, decimal InputLedger, decimal OutputDifference, decimal InputDifference);

public sealed record ReturnDto(
    string CompanyCode, int Year, int Period, string Frequency, DateOnly Start, DateOnly End, DateOnly DueDate, bool HasLayout, IReadOnlyList<ReturnBoxDto> Boxes,
    decimal Output, decimal Input, decimal Result, decimal CarriedIn, decimal Payable, decimal CarriedOut, int Documents, int NotClassified, LedgerCheckDto? LedgerCheck);

/// <summary>One tax line behind a box, with the sign the return takes it with (a credit note or debit note is negative).</summary>
public sealed record ReturnDocumentDto(
    string BoxCode, string Kind, string Number, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr, string? PartyTaxNumber, int LineNumber, string TaxCode, decimal Net, decimal Tax);

public sealed record ReturnDocumentsDto(string CompanyCode, int Year, int Period, string? BoxCode, int Total, bool Truncated, IReadOnlyList<ReturnDocumentDto> Items);

internal sealed record LoadedReturn(CompanyCopy Company, string Frequency, int DueDay, IReadOnlyList<ReturnBox> Boxes, IReadOnlyDictionary<string, string> KnownKinds, IReadOnlyList<TaxDocument> Documents,
    IReadOnlyDictionary<string, (string En, string Ar)> CodeNames);

/// <summary>What every return query needs: the company (and the caller's right to read its returns), its settings, layout, tax codes and documents up to the end of a year.</summary>
public sealed class ReturnLoader(
    CompanyDirectory companies, CompanyScopes scopes, IReadRepository<TaxSettings> settings, IReadRepository<ReturnBox> boxes, IReadRepository<TaxDocument> documents,
    IReadRepository<TaxCodeCopy> codes)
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
        return new LoadedReturn(company.Value, setting?.Frequency ?? TaxSettings.Monthly, setting?.DueDay ?? TaxSettings.DefaultDueDay, [.. layout], known, [.. docs], all.ToDictionary(c => c.Code, c => (c.NameEn, c.NameAr)));
    }
}

/// <summary>The returns of a company for a year: one row per period (twelve or four), each carrying forward into the next.</summary>
public sealed record ListReturnsQuery(string Company, int Year) : IQuery<Result<ReturnListDto>>;

public sealed class ListReturnsHandler(ReturnLoader loader) : IQueryHandler<ListReturnsQuery, Result<ReturnListDto>>
{
    public async ValueTask<Result<ReturnListDto>> Handle(ListReturnsQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnListDto>();
        var l = loaded.Value;
        var chain = VatReturnCalculator.Chain(l.Frequency, query.Year, Periods.Count(l.Frequency), l.Documents, l.Boxes, l.KnownKinds);
        var rows = chain.Where(p => p.Year == query.Year).Select(p => new ReturnRowDto(
            p.Year, p.Number, p.Start, p.End, Periods.DueDate(p.End, l.DueDay), p.Documents, p.Output, p.Input, p.CarriedIn, p.Payable, p.CarriedOut, p.NotClassified)).ToList();
        // A year before the company's first document has no chain row: show its periods empty.
        if (rows.Count < Periods.Count(l.Frequency))
            for (var n = 1; n <= Periods.Count(l.Frequency); n++)
                if (rows.All(r => r.Period != n))
                {
                    var (start, end) = Periods.Range(l.Frequency, query.Year, n);
                    rows.Add(new ReturnRowDto(query.Year, n, start, end, Periods.DueDate(end, l.DueDay), 0, 0, 0, 0, 0, 0, 0));
                }
        return new ReturnListDto(l.Company.Code, query.Year, l.Frequency, l.DueDay, l.Boxes.Any(b => b.IsActive), [.. rows.OrderBy(r => r.Period)]);
    }
}

/// <summary>One return: its boxes, the totals and what is payable or carried forward, and the check against the ledger's tax accounts.</summary>
public sealed record GetReturnQuery(string Company, int Year, int Period) : IQuery<Result<ReturnDto>>;

public sealed class GetReturnHandler(ReturnLoader loader, IReadRepository<ControlAccount> accounts, IReadRepository<LedgerBalance> balances) : IQueryHandler<GetReturnQuery, Result<ReturnDto>>
{
    public async ValueTask<Result<ReturnDto>> Handle(GetReturnQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnDto>();
        var l = loaded.Value;
        if (query.Period < 1 || query.Period > Periods.Count(l.Frequency))
            return Result<ReturnDto>.Invalid(new ValidationError($"The period is a number from 1 to {Periods.Count(l.Frequency)}."));
        var p = VatReturnCalculator.Chain(l.Frequency, query.Year, query.Period, l.Documents, l.Boxes, l.KnownKinds).Last(x => x.Year == query.Year && x.Number == query.Period);

        LedgerCheckDto? check = null;
        var tax = await accounts.ListAsync(new ControlAccountsSpec(l.Company.Code), ct);
        var output = tax.Where(a => a.Role == "output-vat").Select(a => a.Account).ToHashSet();
        var input = tax.Where(a => a.Role == "input-vat").Select(a => a.Account).ToHashSet();
        if (output.Count + input.Count > 0)
        {
            var posted = (await balances.ListAsync(new LedgerOfYearSpec(l.Company.Code, query.Year), ct)).Where(b => b.Month >= p.Start.Month && b.Month <= p.End.Month).ToList();
            var outLedger = posted.Where(b => output.Contains(b.Account)).Sum(b => b.Credit - b.Debit);
            var inLedger = posted.Where(b => input.Contains(b.Account)).Sum(b => b.Debit - b.Credit);
            check = new LedgerCheckDto(outLedger, inLedger, outLedger - p.Output, inLedger - p.Input);
        }
        return new ReturnDto(l.Company.Code, p.Year, p.Number, l.Frequency, p.Start, p.End, Periods.DueDate(p.End, l.DueDay), l.Boxes.Any(b => b.IsActive),
            [.. p.Boxes.Select(f => new ReturnBoxDto(f.Box.Code, f.Box.NameEn, f.Box.NameAr, f.Box.Side, f.Net, f.Tax, f.Documents, f.Lines))],
            p.Output, p.Input, p.Result, p.CarriedIn, p.Payable, p.CarriedOut, p.Documents, p.NotClassified, check);
    }
}

/// <summary>The tax lines behind a return (optionally one box), so every figure can be traced to its documents.</summary>
public sealed record ReturnDocumentsQuery(string Company, int Year, int Period, string? Box) : IQuery<Result<ReturnDocumentsDto>>;

public sealed class ReturnDocumentsHandler(ReturnLoader loader) : IQueryHandler<ReturnDocumentsQuery, Result<ReturnDocumentsDto>>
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
        var boxes = l.Boxes.Where(b => b.IsActive && (box is null || b.Code == box)).ToList();
        if (box is not null && boxes.Count == 0) return Result<ReturnDocumentsDto>.NotFound($"There is no active box {box} in {l.Company.Code}.");

        var items = new List<ReturnDocumentDto>();
        foreach (var doc in l.Documents.Where(d => d.Side is not null && d.Date >= start && d.Date <= end))
            foreach (var line in doc.Lines.Where(x => x.TaxCode is not null))
                if (boxes.FirstOrDefault(b => b.Side == doc.Side && b.Has(line.TaxCode!)) is { } home)
                {
                    var sign = doc.TakesBack ? -1m : 1m;
                    items.Add(new ReturnDocumentDto(home.Code, doc.Kind, doc.Number, doc.Date, doc.PartyCode, doc.PartyNameEn, doc.PartyNameAr, doc.PartyTaxNumber, line.LineNumber, line.TaxCode!, sign * line.Net, sign * line.Tax));
                }
        return new ReturnDocumentsDto(l.Company.Code, query.Year, query.Period, box, items.Count, items.Count > Limit, [.. items.Take(Limit)]);
    }
}
