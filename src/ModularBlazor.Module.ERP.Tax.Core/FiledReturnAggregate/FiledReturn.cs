namespace ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;

/// <summary>The figures, layout and documents of a return as they were when it was filed, as JSON. Kept apart from <see cref="FiledReturn"/> so lists of returns do not read it.</summary>
public sealed class ReturnSnapshot
{
    private ReturnSnapshot() { } // EF Core

    public ReturnSnapshot(string json) => Json = json;

    public int Id { get; private set; }
    public int FiledReturnId { get; private set; }
    public string Json { get; private set; } = "";
}

/// <summary>
/// One filed revision of a company's VAT return for a period. The first revision is <c>filed</c>; each change after it is a new revision, <c>amended</c>, with its reason. Nothing is ever
/// changed or deleted, so the history of a return is its list of revisions. The totals are kept on the row; everything else (boxes, layout, documents) is in the frozen <see cref="Snapshot"/>.
/// </summary>
public sealed class FiledReturn : AggregateRoot<int>, ITenantOwned
{
    public const string Filed = "filed";
    public const string Amended = "amended";
    public const int ReferenceMaxLength = 60;
    public const int ReasonMaxLength = 1000;

    private FiledReturn() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public int Period { get; private set; }
    public int Revision { get; private set; }
    public string Status { get; private set; } = Filed;
    public string Reference { get; private set; } = "";
    public string? Reason { get; private set; }
    public DateTimeOffset FiledAt { get; private set; }
    public string FiledBy { get; private set; } = "";
    public decimal Output { get; private set; }
    public decimal Input { get; private set; }
    public decimal CarriedIn { get; private set; }
    public decimal Payable { get; private set; }
    public decimal CarriedOut { get; private set; }
    public int Documents { get; private set; }
    public ReturnSnapshot? Snapshot { get; private set; }

    /// <summary>The reference the authority gave is needed; an amendment needs its reason too.</summary>
    public static FiledReturn Create(
        string companyCode, int year, int period, int revision, string? reference, string? reason, DateTimeOffset filedAt, string filedBy,
        decimal output, decimal input, decimal carriedIn, decimal payable, decimal carriedOut, int documents, string snapshotJson)
    {
        if (revision < 1) throw new DomainException("A revision is 1 or more.");
        var reasonText = Rules.Text(reason, ReasonMaxLength, "reason");
        if (revision > 1 && reasonText is null) throw new DomainException("An amendment needs its reason.");
        return new FiledReturn
        {
            CompanyCode = Rules.PartyCode(companyCode),
            Year = year,
            Period = period,
            Revision = revision,
            Status = revision == 1 ? Filed : Amended,
            Reference = Rules.Text(reference, ReferenceMaxLength, "reference") ?? throw new DomainException("The reference the authority gave the filing is needed."),
            Reason = reasonText,
            FiledAt = filedAt,
            FiledBy = Rules.Text(filedBy, 100, "user") ?? "unknown",
            Output = output,
            Input = input,
            CarriedIn = carriedIn,
            Payable = payable,
            CarriedOut = carriedOut,
            Documents = documents,
            Snapshot = new ReturnSnapshot(snapshotJson),
        };
    }

    /// <summary>True when a return with these totals would change nothing from this revision.</summary>
    public bool SameFigures(decimal output, decimal input, decimal carriedIn, decimal payable, decimal carriedOut, int documents) =>
        (Output, Input, CarriedIn, Payable, CarriedOut, Documents) == (output, input, carriedIn, payable, carriedOut, documents);
}

/// <summary>All revisions of a company's returns up to a year, without their snapshots, oldest first.</summary>
public sealed class FiledReturnsOfCompanySpec : Specification<FiledReturn>
{
    public FiledReturnsOfCompanySpec(string company, int upToYear) =>
        Query.Where(r => r.CompanyCode == company && r.Year <= upToYear).OrderBy(r => r.Year).ThenBy(r => r.Period).ThenBy(r => r.Revision).AsNoTracking();
}

/// <summary>A revision with its snapshot: the given one, else (when <paramref name="revision"/> is null) the latest.</summary>
public sealed class FiledRevisionSpec : Specification<FiledReturn>
{
    public FiledRevisionSpec(string company, int year, int period, int? revision)
    {
        Query.Where(r => r.CompanyCode == company && r.Year == year && r.Period == period).Include(r => r.Snapshot).AsNoTracking();
        if (revision is { } n) Query.Where(r => r.Revision == n);
        else Query.OrderByDescending(r => r.Revision);
    }
}

/// <summary>Every revision of every company's returns with its snapshot, for sending the events again.</summary>
public sealed class AllFiledReturnsSpec : Specification<FiledReturn>
{
    public AllFiledReturnsSpec() => Query.Include(r => r.Snapshot).OrderBy(r => r.CompanyCode).ThenBy(r => r.Year).ThenBy(r => r.Period).ThenBy(r => r.Revision).AsNoTracking();
}
