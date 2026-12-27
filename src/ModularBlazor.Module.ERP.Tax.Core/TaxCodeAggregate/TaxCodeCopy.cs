namespace ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

/// <summary>What Tax keeps of a MasterData tax code (VAT, exempt or withholding, with its rate). MasterData owns it; this copy follows its events.</summary>
public sealed class TaxCodeCopy : AggregateRoot<int>, ITenantOwned
{
    public const string Vat = "vat";
    public const string Exempt = "exempt";
    public const string Withholding = "withholding";

    private TaxCodeCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>"vat", "exempt" or "withholding".</summary>
    public string Kind { get; private set; } = Vat;

    /// <summary>A percentage.</summary>
    public decimal Rate { get; private set; }

    public bool IsActive { get; private set; }
    public int SourceVersion { get; private set; }

    public static TaxCodeCopy Create(string code, string nameEn, string nameAr, string kind, decimal rate, bool isActive, int version)
    {
        var copy = new TaxCodeCopy { Code = Rules.PartyCode(code), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, kind, rate, isActive, version);
        return copy;
    }

    /// <summary>Events can arrive out of order: an older or repeated version changes nothing.</summary>
    public bool Apply(string nameEn, string nameAr, string kind, decimal rate, bool isActive, int version)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, Kind, Rate, IsActive, SourceVersion) = (nameEn ?? "", nameAr ?? "", Rules.Kind(kind), rate, isActive, version);
        return true;
    }
}

public sealed class TaxCodeByCodeSpec : SingleResultSpecification<TaxCodeCopy>
{
    public TaxCodeByCodeSpec(string code) => Query.Where(c => c.Code == code);
}

public sealed class TaxCodesSpec : Specification<TaxCodeCopy>
{
    public TaxCodesSpec(bool activeOnly = false)
    {
        Query.Where(c => !activeOnly || c.IsActive).OrderBy(c => c.Code).AsNoTracking();
    }
}
