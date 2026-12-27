namespace ModularBlazor.Module.ERP.Tax.UseCases;

/// <summary>The events this module reads. It publishes none yet. T2 adds Finance's sales, tax and journal events.</summary>
public static class TaxEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>MasterData's tax codes (VAT, exempt, withholding, with their rates), to keep this module's copies.</summary>
    public const string TaxCodeChanged = "erp-masterdata.tax-code-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, TaxCodeChanged];
}
