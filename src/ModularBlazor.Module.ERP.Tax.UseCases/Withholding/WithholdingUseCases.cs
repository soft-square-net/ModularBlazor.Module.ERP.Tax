using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Withholding;

/// <summary>One tax code of a period's withholding: what was withheld under it.</summary>
public sealed record WithholdingCodeDto(string Code, string NameEn, string NameAr, int Documents, decimal Base, decimal Amount);

/// <summary>
/// The withholding of a period (the same periods and due date as the VAT return). <c>Payable</c>: tax we withheld from suppliers when we paid them, which we owe the authority.
/// <c>Receivable</c>: tax customers withheld from us when they paid, a credit we hold. <paramref name="MissingTaxNumbers"/> counts the withholdings of the period whose party has no tax number.
/// </summary>
public sealed record WithholdingDto(
    string CompanyCode, int Year, int Period, string Frequency, DateOnly Start, DateOnly End, DateOnly DueDate,
    IReadOnlyList<WithholdingCodeDto> Payable, decimal PayableTotal, IReadOnlyList<WithholdingCodeDto> Receivable, decimal ReceivableTotal, int MissingTaxNumbers);

/// <summary>One document behind a party's withholding: the base the rate was applied to and the amount withheld.</summary>
public sealed record WithholdingItemDto(string Kind, string Number, DateOnly Date, decimal Rate, decimal Base, decimal Amount, string? EntryNumber);

public sealed record WithholdingPartyDto(
    string PartyCode, string? PartyNameEn, string? PartyNameAr, string? TaxNumber, bool MissingTaxNumber, string Code, int Documents, decimal Base, decimal Amount,
    IReadOnlyList<WithholdingItemDto> Items);

public sealed record WithholdingPartiesDto(string CompanyCode, int Year, int Period, string Direction, string? Code, IReadOnlyList<WithholdingPartyDto> Parties, decimal Total);

public sealed record MissingTaxNumberDto(
    string Direction, string Number, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr, string Code, decimal Base, decimal Amount);

public sealed record MissingTaxNumbersDto(string CompanyCode, int Total, bool Truncated, IReadOnlyList<MissingTaxNumberDto> Items);

internal static class WithholdingChecks
{
    public static string? BadPeriod(string frequency, int period) =>
        period < 1 || period > Periods.Count(frequency) ? $"The period is a number from 1 to {Periods.Count(frequency)}." : null;
}

/// <summary>What was withheld in a period, by tax code, both ways.</summary>
public sealed record GetWithholdingQuery(string Company, int Year, int Period) : IQuery<Result<WithholdingDto>>;

public sealed class GetWithholdingHandler(ReturnLoader loader) : IQueryHandler<GetWithholdingQuery, Result<WithholdingDto>>
{
    public async ValueTask<Result<WithholdingDto>> Handle(GetWithholdingQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct, TaxPermissions.WithholdingRead);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, WithholdingDto>();
        var l = loaded.Value;
        if (WithholdingChecks.BadPeriod(l.Frequency, query.Period) is { } bad) return Result<WithholdingDto>.Invalid(new ValidationError(bad));
        var (start, end) = Periods.Range(l.Frequency, query.Year, query.Period);

        WithholdingCodeDto Dto(CodeTotal t) =>
            new(t.Code, l.CodeNames.TryGetValue(t.Code, out var n) ? n.En : t.Code, l.CodeNames.TryGetValue(t.Code, out var m) ? m.Ar : t.Code, t.Documents, t.Base, t.Amount);
        var payable = WithholdingCalculator.ByCode(l.Documents, "payment", start, end).Select(Dto).ToList();
        var receivable = WithholdingCalculator.ByCode(l.Documents, "receipt", start, end).Select(Dto).ToList();
        var missing = WithholdingCalculator.MissingTaxNumber(l.Documents, null, start, end).Count;
        return new WithholdingDto(l.Company.Code, query.Year, query.Period, l.Frequency, start, end, Periods.DueDate(end, l.DueDay), payable, payable.Sum(c => c.Amount), receivable, receivable.Sum(c => c.Amount), missing);
    }
}

/// <summary>The per-party list of a period for one direction (and optionally one tax code), for the certificates.</summary>
public sealed record WithholdingPartiesQuery(string Company, int Year, int Period, string Direction, string? Code) : IQuery<Result<WithholdingPartiesDto>>;

public sealed class WithholdingPartiesHandler(ReturnLoader loader) : IQueryHandler<WithholdingPartiesQuery, Result<WithholdingPartiesDto>>
{
    public async ValueTask<Result<WithholdingPartiesDto>> Handle(WithholdingPartiesQuery query, CancellationToken ct)
    {
        var kind = WithholdingCalculator.KindOf(query.Direction);
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct, TaxPermissions.WithholdingRead);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, WithholdingPartiesDto>();
        var l = loaded.Value;
        if (WithholdingChecks.BadPeriod(l.Frequency, query.Period) is { } bad) return Result<WithholdingPartiesDto>.Invalid(new ValidationError(bad));
        var (start, end) = Periods.Range(l.Frequency, query.Year, query.Period);
        var parties = WithholdingCalculator.ByParty(l.Documents, kind, start, end, query.Code).Select(p => new WithholdingPartyDto(
            p.PartyCode, p.NameEn, p.NameAr, p.TaxNumber, string.IsNullOrWhiteSpace(p.TaxNumber), p.Code, p.Documents, p.Base, p.Amount,
            [.. p.Items.Select(d => new WithholdingItemDto(d.Kind, d.Number, d.Date, d.WithholdingRate, d.WithholdingBase, d.WithholdingAmount, d.EntryNumber))])).ToList();
        return new WithholdingPartiesDto(l.Company.Code, query.Year, query.Period, WithholdingCalculator.DirectionOf(kind), string.IsNullOrWhiteSpace(query.Code) ? null : Rules.PartyCode(query.Code), parties, parties.Sum(p => p.Amount));
    }
}

/// <summary>The withholdings whose party has no tax number, optionally in a date range and for one direction. They block the certificates until the party's number is known.</summary>
public sealed record MissingTaxNumbersQuery(string Company, DateOnly? From, DateOnly? To, string? Direction) : IQuery<Result<MissingTaxNumbersDto>>;

public sealed class MissingTaxNumbersHandler(ReturnLoader loader) : IQueryHandler<MissingTaxNumbersQuery, Result<MissingTaxNumbersDto>>
{
    public const int Limit = 500;

    public async ValueTask<Result<MissingTaxNumbersDto>> Handle(MissingTaxNumbersQuery query, CancellationToken ct)
    {
        if (query.From is { } f && query.To is { } t && f > t) return Result<MissingTaxNumbersDto>.Invalid(new ValidationError("The start date is after the end date."));
        var onlyExpenses = string.Equals(query.Direction?.Trim(), WithholdingCalculator.Expense, StringComparison.OrdinalIgnoreCase);
        var kind = string.IsNullOrWhiteSpace(query.Direction) || onlyExpenses ? null : WithholdingCalculator.KindOf(query.Direction);
        var loaded = await loader.LoadAsync(query.Company, 2100, ct, TaxPermissions.WithholdingRead);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, MissingTaxNumbersDto>();
        var withheld = onlyExpenses ? [] : WithholdingCalculator.MissingTaxNumber(loaded.Value.Documents, kind, query.From, query.To);
        var spent = kind is null ? WithholdingCalculator.MissingExpenseTaxNumber(loaded.Value.Documents, query.From, query.To) : [];
        var found = withheld.Concat(spent).OrderBy(d => d.Date).ThenBy(d => d.Number, StringComparer.Ordinal).ToList();
        return new MissingTaxNumbersDto(loaded.Value.Company.Code, found.Count, found.Count > Limit,
            [.. found.Take(Limit).Select(d => d.HasWithholding
                ? new MissingTaxNumberDto(WithholdingCalculator.DirectionOf(d.Kind), d.Number, d.Date, d.PartyCode, d.PartyNameEn, d.PartyNameAr, d.WithholdingCode!, d.WithholdingBase, d.WithholdingAmount)
                : new MissingTaxNumberDto(WithholdingCalculator.Expense, d.Number, d.Date, d.PartyCode, d.PartyNameEn, d.PartyNameAr, d.Lines.Select(l => l.TaxCode).FirstOrDefault(c => c is not null) ?? "-", d.Lines.Sum(l => l.Net), d.Lines.Sum(l => l.Tax)))]);
    }
}
