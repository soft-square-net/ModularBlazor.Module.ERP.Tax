using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class TaxRules
{
    [Fact]
    public void ATaxCodeCopyKeepsItsKindAndRateAndTakesOnlyANewerVersion()
    {
        var c = TaxCodeCopy.Create("vat14", "VAT 14%", "ضريبة 14%", "Vat", 14m, true, 2);

        (c.Code, c.Kind, c.Rate, c.IsActive, c.SourceVersion).ShouldBe(("VAT14", "vat", 14m, true, 2));
        c.Apply("Old", "قديم", "Exempt", 0m, false, 2).ShouldBeFalse();
        c.Apply("Old", "قديم", "Exempt", 0m, false, 1).ShouldBeFalse();
        c.Apply("VAT 15%", "ضريبة 15%", "Vat", 15m, true, 3).ShouldBeTrue();
        (c.NameEn, c.Rate, c.SourceVersion).ShouldBe(("VAT 15%", 15m, 3));
    }

    [Fact]
    public void ATaxCodeKindIsVatExemptOrWithholding()
    {
        Should.Throw<DomainException>(() => TaxCodeCopy.Create("X", "x", "x", "Stamp", 1m, true, 1));
        TaxCodeCopy.Create("W5", "w", "w", "Withholding", 5m, true, 1).Kind.ShouldBe("withholding");
    }

    [Fact]
    public void SettingsStartAsGivenAndChangeWithAVersion()
    {
        var s = TaxSettings.Create("hq", "Quarterly", 15);

        (s.CompanyCode, s.Frequency, s.DueDay, s.Version).ShouldBe(("HQ", "quarterly", 15, 0));
        s.Change("monthly", 31);
        (s.Frequency, s.DueDay, s.Version).ShouldBe(("monthly", 31, 1));
    }

    [Theory]
    [InlineData("weekly", 15)]
    [InlineData("monthly", 0)]
    [InlineData("monthly", 32)]
    public void ABadFrequencyOrDueDayIsRefused(string frequency, int day) =>
        Should.Throw<DomainException>(() => TaxSettings.Create("HQ", frequency, day));

    [Fact]
    public void ABoxKeepsItsTaxCodesOnceEachInCapitalsAndKnowsThem()
    {
        var box = ReturnBox.Create("hq", "s-std", "Standard", null, "Sales", 10, ["vat14", "VAT14", " vat5 ", ""]);

        (box.CompanyCode, box.Code, box.NameAr, box.Side, box.IsActive).ShouldBe(("HQ", "S-STD", "Standard", "sales", true));
        box.Codes.Select(c => c.TaxCode).ShouldBe(["VAT14", "VAT5"]);
        box.Has("VAT5").ShouldBeTrue();
        box.Has("EXEMPT").ShouldBeFalse();
    }

    [Fact]
    public void EditingABoxKeepsItsCodeAndRaisesTheVersion()
    {
        var box = ReturnBox.Create("HQ", "S-STD", "Standard", "قياسي", "sales", 10, ["VAT14"]);

        box.Edit("Standard rate", "السعر العادي", "purchases", 20, ["VAT5"], false);

        (box.Code, box.Side, box.SortOrder, box.IsActive, box.Version).ShouldBe(("S-STD", "purchases", 20, false, 1));
        box.Codes.Select(c => c.TaxCode).ShouldBe(["VAT5"]);
    }

    [Fact]
    public void ABoxNeedsASideAValidOrderAndAName()
    {
        Should.Throw<DomainException>(() => ReturnBox.Create("HQ", "B", "x", "x", "other", 1, []));
        Should.Throw<DomainException>(() => ReturnBox.Create("HQ", "B", "x", "x", "sales", 10000, []));
        Should.Throw<DomainException>(() => ReturnBox.Create("HQ", "B", "", "", "sales", 1, []));
        Should.Throw<DomainException>(() => ReturnBox.Create("HQ", "B 1", "x", "x", "sales", 1, []));
    }
}
