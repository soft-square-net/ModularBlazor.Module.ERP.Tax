namespace ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;

/// <summary>
/// How one company files its VAT return: how often (monthly or quarterly) and by which day of the following month it is due (31 means the end of the month, whatever its length).
/// A company without a row uses the defaults: monthly, due at the end of the following month.
/// </summary>
public sealed class TaxSettings : AggregateRoot<int>, ITenantOwned
{
    public const string Monthly = "monthly";
    public const string Quarterly = "quarterly";
    public const int DefaultDueDay = 31;

    private TaxSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Frequency { get; private set; } = Monthly;
    public int DueDay { get; private set; } = DefaultDueDay;
    public int Version { get; private set; }

    public static TaxSettings Create(string companyCode, string? frequency, int dueDay)
    {
        var settings = new TaxSettings { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength) };
        settings.Set(frequency, dueDay);
        return settings;
    }

    public void Change(string? frequency, int dueDay)
    {
        Set(frequency, dueDay);
        Version++;
    }

    private void Set(string? frequency, int dueDay) => (Frequency, DueDay) = (Rules.Frequency(frequency), Rules.DueDay(dueDay));
}

public sealed class SettingsOfCompanySpec : SingleResultSpecification<TaxSettings>
{
    public SettingsOfCompanySpec(string company) => Query.Where(s => s.CompanyCode == company);
}

public sealed class AllSettingsSpec : Specification<TaxSettings>
{
    public AllSettingsSpec() => Query.AsNoTracking();
}
