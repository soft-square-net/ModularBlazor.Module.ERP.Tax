using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Documents;

// This module's copies of Finance's posted events: only the members it uses (the events carry more). The platform saves with the inbox row, so the handlers change
// tracked rows and never save; a new row goes through the repository, inside the same transaction. A posted document never changes, so one already held is ignored:
// a replay (Finance's admin replay, kinds sales-posted, tax-posted and journal-posted) can be sent as often as needed.

/// <summary>A line of a posted sales document (the members used).</summary>
public sealed record SalesPostedLine(int LineNumber, string? TaxCode, decimal TaxRate, decimal Net, decimal Tax);

/// <summary><c>erp-finance.sales-posted.v1</c>: an invoice or credit note.</summary>
public sealed record SalesPosted(
    string CompanyCode, string Kind, string Number, DateOnly Date, string PartyCode, string EntryNumber, IReadOnlyList<SalesPostedLine>? Lines = null,
    string? PartyNameEn = null, string? PartyNameAr = null, string? PartyTaxNumber = null);

/// <summary>A tax line of a posted bill or debit note.</summary>
public sealed record TaxPostedLine(int LineNumber, string? TaxCode, decimal Rate, decimal Net, decimal Tax);

public sealed record TaxPostedWithholding(string Code, decimal Rate, decimal Base, decimal Amount);

/// <summary><c>erp-finance.tax-posted.v1</c>: the tax lines of a bill or debit note, or the withholding of a receipt or payment.</summary>
public sealed record TaxPosted(
    string CompanyCode, string Kind, string Number, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr, string? PartyTaxNumber,
    string EntryNumber, IReadOnlyList<TaxPostedLine>? Lines, TaxPostedWithholding? Withholding);

/// <summary>A line of an expense's reclaimed VAT: the category's tax code (null when none was set), the seller's tax number (null when unknown), the net and the tax.</summary>
public sealed record ExpenseTaxLine(int LineNumber, string? TaxCode, string? CategoryCode, string? VendorTaxNumber, decimal Net, decimal Tax);

/// <summary><c>erp-expenses.tax-posted.v1</c>: the reclaimed input VAT of a booked claim ("expense-claim") or petty cash spend ("petty-cash"). The payee is the employee.</summary>
public sealed record ExpenseTaxPosted(string CompanyCode, string Kind, string Number, DateOnly Date, string PayeeCode, string Currency, string EntryNumber, int Version,
    IReadOnlyList<ExpenseTaxLine>? Lines, bool? Replayed = null);

public sealed record JournalPostedLine(string Account, decimal Debit, decimal Credit);

/// <summary><c>erp-finance.journal-posted.v1</c>: a posted entry, a reversal too (its own number, the sides swapped).</summary>
public sealed record JournalPosted(string CompanyCode, string Number, DateOnly Date, IReadOnlyList<JournalPostedLine>? Lines = null);

internal static class DocumentCopies
{
    /// <summary>Makes the copy unless one is held for the (company, kind, number). Returns false when it was held or the event names no company or number.</summary>
    public static async Task<bool> AddAsync(IRepository<TaxDocument> documents, string company, string kind, string number, Func<TaxDocument> make, CancellationToken ct)
    {
        var c = Rules.PartyCode(company);
        if (c.Length == 0 || string.IsNullOrWhiteSpace(number)) return false;
        if (await documents.AnyAsync(new TaxDocumentSpec(c, Rules.DocumentKind(kind), number.Trim()), ct)) return false;
        await documents.AddAsync(make(), ct);
        return true;
    }
}

/// <summary>Keeps the tax lines of a posted invoice or credit note.</summary>
public sealed class SalesPostedHandler(IRepository<TaxDocument> documents) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<SalesPosted>();
        await DocumentCopies.AddAsync(documents, e.CompanyCode, e.Kind, e.Number, () => TaxDocument.Create(e.CompanyCode, e.Kind, e.Number, e.Date, e.PartyCode,
            e.PartyNameEn, e.PartyNameAr, e.PartyTaxNumber, e.EntryNumber,
            (e.Lines ?? []).OrderBy(l => l.LineNumber).Select(l => new TaxDocumentLine(l.LineNumber, l.TaxCode, l.TaxRate, l.Net, l.Tax))), ct);
    }
}

/// <summary>Keeps the tax lines of a posted bill or debit note, and the withholding of a receipt or payment.</summary>
public sealed class TaxPostedHandler(IRepository<TaxDocument> documents) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<TaxPosted>();
        await DocumentCopies.AddAsync(documents, e.CompanyCode, e.Kind, e.Number, () =>
        {
            var doc = TaxDocument.Create(e.CompanyCode, e.Kind, e.Number, e.Date, e.PartyCode, e.PartyNameEn, e.PartyNameAr, e.PartyTaxNumber, e.EntryNumber,
                (e.Lines ?? []).OrderBy(l => l.LineNumber).Select(l => new TaxDocumentLine(l.LineNumber, l.TaxCode, l.Rate, l.Net, l.Tax)));
            if (e.Withholding is { } w) doc.Withhold(w.Code, w.Rate, w.Base, w.Amount);
            return doc;
        }, ct);
    }
}

/// <summary>
/// Keeps the input VAT of a booked expense claim or petty cash spend as a purchases document: each line is a tax line (the rate is worked out from the net and the tax, as Expenses sends
/// none). The document's tax number is the seller's when every line that has one agrees, else none. A document already held is ignored, so a replay is harmless.
/// </summary>
public sealed class ExpenseTaxPostedHandler(IRepository<TaxDocument> documents) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<ExpenseTaxPosted>();
        if (e.Kind is not ("expense-claim" or "petty-cash")) return;
        var lines = (e.Lines ?? []).OrderBy(l => l.LineNumber).ToList();
        var numbers = lines.Select(l => l.VendorTaxNumber?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
        await DocumentCopies.AddAsync(documents, e.CompanyCode, e.Kind, e.Number, () => TaxDocument.Create(e.CompanyCode, e.Kind, e.Number, e.Date, e.PayeeCode, null, null,
            numbers.Count == 1 ? numbers[0] : null, e.EntryNumber,
            lines.Select(l => new TaxDocumentLine(l.LineNumber, l.TaxCode, l.Net == 0 ? 0m : Math.Round(l.Tax / l.Net * 100m, 2), l.Net, l.Tax))), ct);
    }
}

/// <summary>Adds an entry's debit and credit to the totals of each account it touches in the month of its date, once per (company, entry number).</summary>
public sealed class JournalPostedHandler(IRepository<PostedEntryMark> marks, IRepository<LedgerBalance> balances) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<JournalPosted>();
        var company = Rules.PartyCode(e.CompanyCode);
        var number = (e.Number ?? "").Trim();
        if (company.Length == 0 || number.Length == 0) return;
        if (await marks.AnyAsync(new PostedEntryMarkSpec(company, number), ct)) return;

        // One total per account first: two lines of one account in one entry must not each look for a row that is not saved yet.
        var perAccount = (e.Lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Account))
            .GroupBy(l => Rules.PartyCode(l.Account)).Select(g => (Account: g.Key, Debit: g.Sum(l => l.Debit), Credit: g.Sum(l => l.Credit))).ToList();
        foreach (var (account, debit, credit) in perAccount)
        {
            if (await balances.FirstOrDefaultAsync(new LedgerBalanceSpec(company, account, e.Date.Year, e.Date.Month), ct) is { } balance) balance.Add(debit, credit);
            else await balances.AddAsync(LedgerBalance.Create(company, account, e.Date.Year, e.Date.Month, debit, credit), ct);
        }
        await marks.AddAsync(PostedEntryMark.Create(company, number), ct);
    }
}
