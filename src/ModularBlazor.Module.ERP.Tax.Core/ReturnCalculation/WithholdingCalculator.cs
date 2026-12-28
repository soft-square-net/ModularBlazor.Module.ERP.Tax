using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;

namespace ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

/// <summary>What was withheld under one tax code in a period: how many documents, the amount the rate was applied to and the amount withheld.</summary>
public sealed record CodeTotal(string Code, int Documents, decimal Base, decimal Amount);

/// <summary>What was withheld from or by one party under one tax code in a period, with the documents behind it (for the certificate). The party's names and tax number are those of its latest document that has them.</summary>
public sealed record PartyTotal(string PartyCode, string? NameEn, string? NameAr, string? TaxNumber, string Code, int Documents, decimal Base, decimal Amount, IReadOnlyList<TaxDocument> Items);

/// <summary>
/// The withholding summaries. A <c>payment</c> that withheld is tax we withheld from a supplier and owe the authority (direction <see cref="Payable"/>); a <c>receipt</c> that withheld is tax
/// a customer withheld from us, a credit we hold (<see cref="Receivable"/>). Pure: it reads what it is given.
/// </summary>
public static class WithholdingCalculator
{
    public const string Payable = "payable";
    public const string Receivable = "receivable";

    /// <summary>The document kind of a direction: "payment" for payable, "receipt" for receivable. Refused otherwise.</summary>
    public static string KindOf(string? direction) => (direction ?? "").Trim().ToLowerInvariant() switch
    {
        Payable => "payment",
        Receivable => "receipt",
        _ => throw new DomainException("A withholding is payable (we withheld it) or receivable (a customer withheld it from us).")
    };

    public static string DirectionOf(string kind) => kind == "payment" ? Payable : Receivable;

    private static IEnumerable<TaxDocument> Withheld(IEnumerable<TaxDocument> docs, string kind, DateOnly? start, DateOnly? end) =>
        docs.Where(d => d.Kind == kind && d.HasWithholding && (start is null || d.Date >= start) && (end is null || d.Date <= end));

    public static IReadOnlyList<CodeTotal> ByCode(IEnumerable<TaxDocument> docs, string kind, DateOnly start, DateOnly end) =>
        [.. Withheld(docs, kind, start, end).GroupBy(d => d.WithholdingCode!).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CodeTotal(g.Key, g.Count(), g.Sum(d => d.WithholdingBase), g.Sum(d => d.WithholdingAmount)))];

    public static IReadOnlyList<PartyTotal> ByParty(IEnumerable<TaxDocument> docs, string kind, DateOnly start, DateOnly end, string? code)
    {
        var wanted = string.IsNullOrWhiteSpace(code) ? null : Rules.PartyCode(code);
        return [.. Withheld(docs, kind, start, end).Where(d => wanted is null || d.WithholdingCode == wanted)
            .GroupBy(d => (d.PartyCode, Code: d.WithholdingCode!)).OrderBy(g => g.Key.PartyCode, StringComparer.Ordinal).ThenBy(g => g.Key.Code, StringComparer.Ordinal)
            .Select(g =>
            {
                var latest = g.OrderByDescending(d => d.Date).ThenByDescending(d => d.Number, StringComparer.Ordinal).ToList();
                return new PartyTotal(g.Key.PartyCode, latest.Select(d => d.PartyNameEn).FirstOrDefault(n => n is not null), latest.Select(d => d.PartyNameAr).FirstOrDefault(n => n is not null),
                    latest.Select(d => d.PartyTaxNumber).FirstOrDefault(n => n is not null), g.Key.Code, g.Count(), g.Sum(d => d.WithholdingBase), g.Sum(d => d.WithholdingAmount),
                    [.. g.OrderBy(d => d.Date).ThenBy(d => d.Number, StringComparer.Ordinal)]);
            })];
    }

    public const string Expense = "expense";

    /// <summary>The expense claims and petty cash spends with reclaimed VAT whose seller has no tax number (the authority wants the seller's number for input tax). A document whose lines name different sellers has none, so it is listed.</summary>
    public static IReadOnlyList<TaxDocument> MissingExpenseTaxNumber(IEnumerable<TaxDocument> docs, DateOnly? from, DateOnly? to) =>
        [.. docs.Where(d => d.Kind is "expense-claim" or "petty-cash" && d.Lines.Sum(l => l.Tax) > 0 && (from is null || d.Date >= from) && (to is null || d.Date <= to)
                && string.IsNullOrWhiteSpace(d.PartyTaxNumber)).OrderBy(d => d.Date).ThenBy(d => d.Number, StringComparer.Ordinal)];

    /// <summary>The withholding documents (either direction when <paramref name="kind"/> is null) whose party has no tax number: the authority's certificate cannot be made for them.</summary>
    public static IReadOnlyList<TaxDocument> MissingTaxNumber(IEnumerable<TaxDocument> docs, string? kind, DateOnly? from, DateOnly? to) =>
        [.. docs.Where(d => d.HasWithholding && d.Kind is "payment" or "receipt" && (kind is null || d.Kind == kind) && (from is null || d.Date >= from) && (to is null || d.Date <= to)
                && string.IsNullOrWhiteSpace(d.PartyTaxNumber)).OrderBy(d => d.Date).ThenBy(d => d.Number, StringComparer.Ordinal)];
}
