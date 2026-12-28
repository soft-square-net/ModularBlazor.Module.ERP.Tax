namespace ModularBlazor.Module.ERP.Tax.UseCases;

/// <summary>The events this module reads. It publishes one: <see cref="ReturnFiled"/>.</summary>
public static class TaxEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>MasterData's tax codes (VAT, exempt, withholding, with their rates), to keep this module's copies.</summary>
    public const string TaxCodeChanged = "erp-masterdata.tax-code-changed.v1";

    /// <summary>A customer invoice or credit note was posted (its tax lines).</summary>
    public const string SalesPosted = "erp-finance.sales-posted.v1";

    /// <summary>The tax of a posted bill or debit note, or the withholding of a posted receipt or payment.</summary>
    public const string TaxPosted = "erp-finance.tax-posted.v1";

    /// <summary>The reclaimed input VAT of a booked expense claim or petty cash spend (Expenses).</summary>
    public const string ExpenseTaxPosted = "erp-expenses.tax-posted.v1";

    /// <summary>A journal entry was posted, a reversal too (the totals of the tax accounts).</summary>
    public const string JournalPosted = "erp-finance.journal-posted.v1";

    /// <summary>A VAT return was filed or amended (published by this module, for Reporting).</summary>
    public const string ReturnFiled = "erp-tax.return-filed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, TaxCodeChanged, SalesPosted, TaxPosted, ExpenseTaxPosted, JournalPosted];
}
