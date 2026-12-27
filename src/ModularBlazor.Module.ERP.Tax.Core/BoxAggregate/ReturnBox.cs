namespace ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;

/// <summary>A tax code placed in a box. Owned by the <see cref="ReturnBox"/>.</summary>
public sealed class BoxTaxCode
{
    private BoxTaxCode() { } // EF Core

    public BoxTaxCode(string taxCode) => TaxCode = taxCode;

    public int Id { get; private set; }
    public string TaxCode { get; private set; } = "";
}

/// <summary>
/// One line of a company's VAT return layout: a code, English and Arabic names, the side it is on (sales or purchases) and the tax codes whose documents are summed into it.
/// A tax code is in at most one active box per side of a company. The layout is the company's own; the accountant sets it from the authority's form.
/// </summary>
public sealed class ReturnBox : AggregateRoot<int>, ITenantOwned
{
    public const string Sales = "sales";
    public const string Purchases = "purchases";
    public const int MaxCodes = 50;

    private readonly List<BoxTaxCode> _codes = [];

    private ReturnBox() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string Side { get; private set; } = Sales;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    public int Version { get; private set; }
    public IReadOnlyList<BoxTaxCode> Codes => _codes;

    public static ReturnBox Create(string companyCode, string code, string? nameEn, string? nameAr, string? side, int sortOrder, IEnumerable<string> taxCodes)
    {
        var box = new ReturnBox { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code) };
        box.Set(nameEn, nameAr, side, sortOrder, taxCodes);
        return box;
    }

    /// <summary>Changes the names, side, order and tax codes. The code never changes.</summary>
    public void Edit(string? nameEn, string? nameAr, string? side, int sortOrder, IEnumerable<string> taxCodes, bool isActive)
    {
        Set(nameEn, nameAr, side, sortOrder, taxCodes);
        IsActive = isActive;
        Version++;
    }

    public bool Has(string taxCode) => _codes.Any(c => c.TaxCode == taxCode);

    private void Set(string? nameEn, string? nameAr, string? side, int sortOrder, IEnumerable<string> taxCodes)
    {
        (NameEn, NameAr) = Rules.Names(nameEn, nameAr);
        Side = Rules.Side(side);
        SortOrder = sortOrder is >= 0 and <= 9999 ? sortOrder : throw new DomainException("The order of a box is a number from 0 to 9999.");
        var list = taxCodes.Select(Rules.PartyCode).Where(c => c.Length > 0).Distinct().ToList();
        if (list.Count > MaxCodes) throw new DomainException($"A box holds at most {MaxCodes} tax codes.");
        if (list.Any(c => c.Length > Rules.PartyCodeMaxLength)) throw new DomainException($"A tax code is at most {Rules.PartyCodeMaxLength} characters.");
        _codes.Clear();
        _codes.AddRange(list.Select(c => new BoxTaxCode(c)));
    }
}

public sealed class BoxesOfCompanySpec : Specification<ReturnBox>
{
    public BoxesOfCompanySpec(string company, bool noTracking = true)
    {
        Query.Where(b => b.CompanyCode == company).Include(b => b.Codes).OrderBy(b => b.Side).ThenBy(b => b.SortOrder).ThenBy(b => b.Code);
        if (noTracking) Query.AsNoTracking();
    }
}

public sealed class BoxByCodeSpec : SingleResultSpecification<ReturnBox>
{
    public BoxByCodeSpec(string company, string code) => Query.Where(b => b.CompanyCode == company && b.Code == code).Include(b => b.Codes);
}

public sealed class AllBoxesSpec : Specification<ReturnBox>
{
    public AllBoxesSpec() => Query.Where(b => b.IsActive).AsNoTracking();
}
