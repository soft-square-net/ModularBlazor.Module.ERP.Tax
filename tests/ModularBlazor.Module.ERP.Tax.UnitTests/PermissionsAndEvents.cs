using ModularBlazor.Module.ERP.Tax.UseCases;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        TaxPermissions.All.Select(p => p.Name).ShouldBe(
            ["erp-tax.read", "erp-tax.settings.read", "erp-tax.settings.write", "erp-tax.boxes.read", "erp-tax.boxes.write"]);
        TaxPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-tax."));
    }

    [Fact]
    public void TheCompanyAndTaxCodeEventsAreReadSoFar() =>
        TaxEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.tax-code-changed.v1"]);
}
