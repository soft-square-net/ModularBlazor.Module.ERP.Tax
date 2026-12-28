namespace ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;

/// <summary>A tax line of a document, as Finance posted it: the tax code (null when none was set), the rate kept on the line, its net and its tax (always positive; the kind of the document says whether it adds or takes back).</summary>
public sealed class TaxDocumentLine
{
    private TaxDocumentLine() { } // EF Core

    public TaxDocumentLine(int lineNumber, string? taxCode, decimal rate, decimal net, decimal tax)
    {
        LineNumber = lineNumber;
        TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : Rules.PartyCode(taxCode);
        Rate = rate;
        Net = net;
        Tax = tax;
    }

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string? TaxCode { get; private set; }
    public decimal Rate { get; private set; }
    public decimal Net { get; private set; }
    public decimal Tax { get; private set; }
}

/// <summary>
/// This module's copy of what Finance posted for the tax return: an invoice or credit note (sales), a bill or debit note (purchases) with its tax lines, or a receipt or payment that withheld tax.
/// A posted document never changes, so a copy is made once and a second event for the same (company, kind, number) is ignored. Amounts are in the company's currency.
/// </summary>
public sealed class TaxDocument : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 2000;

    private readonly List<TaxDocumentLine> _lines = [];

    private TaxDocument() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Kind { get; private set; } = "";
    public string Number { get; private set; } = "";
    public DateOnly Date { get; private set; }
    public string PartyCode { get; private set; } = "";
    public string? PartyNameEn { get; private set; }
    public string? PartyNameAr { get; private set; }
    public string? PartyTaxNumber { get; private set; }
    public string? EntryNumber { get; private set; }
    public string? WithholdingCode { get; private set; }
    public decimal WithholdingRate { get; private set; }
    public decimal WithholdingBase { get; private set; }
    public decimal WithholdingAmount { get; private set; }
    public IReadOnlyList<TaxDocumentLine> Lines => _lines;

    /// <summary>"sales" for an invoice or credit note, "purchases" for a bill, debit note, expense claim or petty cash spend, null for a receipt or payment (their withholding has its own summary).</summary>
    public string? Side => Kind switch { "invoice" or "credit-note" => "sales", "bill" or "debit-note" or "expense-claim" or "petty-cash" => "purchases", _ => null };

    /// <summary>True for a credit note or debit note: its amounts take back.</summary>
    public bool TakesBack => Kind is "credit-note" or "debit-note";

    public bool HasWithholding => WithholdingCode is not null;

    public static TaxDocument Create(string companyCode, string kind, string number, DateOnly date, string partyCode, string? partyNameEn, string? partyNameAr,
        string? partyTaxNumber, string? entryNumber, IEnumerable<TaxDocumentLine> lines)
    {
        var no = number?.Trim() ?? "";
        if (no.Length == 0) throw new DomainException("A document has a number.");
        var all = lines.ToList();
        if (all.Count > MaxLines) throw new DomainException($"A document keeps at most {MaxLines} tax lines.");
        var doc = new TaxDocument
        {
            CompanyCode = Rules.PartyCode(companyCode),
            Kind = Rules.DocumentKind(kind),
            Number = no,
            Date = date,
            PartyCode = Rules.PartyCode(partyCode),
            PartyNameEn = Rules.Text(partyNameEn, Rules.NameMaxLength, "name"),
            PartyNameAr = Rules.Text(partyNameAr, Rules.NameMaxLength, "name"),
            PartyTaxNumber = Rules.Text(partyTaxNumber, TaxNumberMaxLength, "tax number"),
            EntryNumber = Rules.Text(entryNumber, 30, "entry number"),
        };
        doc._lines.AddRange(all);
        return doc;
    }

    public void Withhold(string code, decimal rate, decimal baseAmount, decimal amount)
    {
        WithholdingCode = Rules.PartyCode(code);
        WithholdingRate = rate;
        WithholdingBase = baseAmount;
        WithholdingAmount = amount;
    }

    public const int TaxNumberMaxLength = 40;
}

public sealed class TaxDocumentSpec : SingleResultSpecification<TaxDocument>
{
    public TaxDocumentSpec(string company, string kind, string number) => Query.Where(d => d.CompanyCode == company && d.Kind == kind && d.Number == number);
}

/// <summary>The documents of a company dated in a range, with their lines, oldest first.</summary>
public sealed class TaxDocumentsSpec : Specification<TaxDocument>
{
    public TaxDocumentsSpec(string company, DateOnly? from, DateOnly? to)
    {
        Query.Where(d => d.CompanyCode == company).Include(d => d.Lines).AsNoTracking();
        if (from is { } f) Query.Where(d => d.Date >= f);
        if (to is { } t) Query.Where(d => d.Date <= t);
        Query.OrderBy(d => d.Date).ThenBy(d => d.Kind).ThenBy(d => d.Number);
    }
}
