using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class FrozenCarry
{
    private static TaxDocument Doc(string kind, string number, DateOnly date, decimal tax) =>
        TaxDocument.Create("HQ", kind, number, date, "P1", null, null, "1", null, [new TaxDocumentLine(1, "VAT14", 14m, tax / 0.14m, tax)]);

    [Fact]
    public void AFiledPeriodPassesOnWhatItWasFiledWithNotWhatTheDocumentsNowSay()
    {
        ReturnBox[] boxes = [ReturnBox.Create("HQ", "S", "Sales", null, "sales", 1, ["VAT14"]), ReturnBox.Create("HQ", "P", "Purchases", null, "purchases", 2, ["VAT14"])];
        TaxDocument[] docs = [Doc("bill", "B1", new DateOnly(2027, 1, 5), 100m), Doc("invoice", "I1", new DateOnly(2027, 2, 5), 30m)];
        var kinds = new Dictionary<string, string> { ["VAT14"] = "Vat" };

        var live = VatReturnCalculator.Chain("monthly", 2027, 2, docs, boxes, kinds);
        var frozen = VatReturnCalculator.Chain("monthly", 2027, 2, docs, boxes, kinds, new Dictionary<(int, int), decimal> { [(2027, 1)] = 40m });

        live.Last().CarriedIn.ShouldBe(100m);
        (frozen.Last().CarriedIn, frozen.Last().Payable, frozen.Last().CarriedOut).ShouldBe((40m, 0m, 10m));
    }
}
