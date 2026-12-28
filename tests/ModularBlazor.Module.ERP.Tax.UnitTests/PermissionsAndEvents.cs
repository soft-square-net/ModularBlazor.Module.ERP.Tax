using ModularBlazor.Module.ERP.Tax.UseCases;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        TaxPermissions.All.Select(p => p.Name).ShouldBe(
            ["erp-tax.read", "erp-tax.settings.read", "erp-tax.settings.write", "erp-tax.boxes.read", "erp-tax.boxes.write", "erp-tax.documents.read", "erp-tax.returns.read", "erp-tax.withholding.read", "erp-tax.returns.file", "erp-tax.returns.amend", "erp-tax.returns.export", "erp-tax.replay"]);
        TaxPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-tax."));
    }

    [Fact]
    public void TheCompanyTaxCodeAndFinanceEventsAreRead() =>
        TaxEvents.Subscriptions.ShouldBe([
            "erp-masterdata.company-changed.v1", "erp-masterdata.tax-code-changed.v1",
            "erp-finance.sales-posted.v1", "erp-finance.tax-posted.v1", "erp-expenses.tax-posted.v1", "erp-finance.journal-posted.v1"
        ]);
}
