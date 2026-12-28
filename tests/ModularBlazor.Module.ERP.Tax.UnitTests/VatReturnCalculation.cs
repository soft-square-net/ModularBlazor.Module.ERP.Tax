using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class VatReturnCalculation
{
    private static readonly Dictionary<string, string> Known = new() { ["VAT14"] = "vat", ["EXEMPT"] = "exempt", ["WHT5"] = "withholding" };

    private static readonly ReturnBox[] Layout =
    [
        ReturnBox.Create("HQ", "S-STD", "Standard sales", null, "sales", 10, ["VAT14"]),
        ReturnBox.Create("HQ", "S-EX", "Exempt sales", null, "sales", 20, ["EXEMPT"]),
        ReturnBox.Create("HQ", "P-STD", "Standard purchases", null, "purchases", 10, ["VAT14"]),
    ];

    private static TaxDocument Doc(string kind, string number, DateOnly date, string? code, decimal net, decimal tax) =>
        TaxDocument.Create("HQ", kind, number, date, "P1", null, null, null, null, [new TaxDocumentLine(1, code, 14m, net, tax)]);

    [Theory]
    [InlineData("monthly", 3, 3)]
    [InlineData("monthly", 12, 12)]
    [InlineData("quarterly", 3, 1)]
    [InlineData("quarterly", 4, 2)]
    [InlineData("quarterly", 12, 4)]
    public void ADateFallsInTheMonthOrQuarter(string frequency, int month, int expected) =>
        Periods.Of(frequency, new DateOnly(2027, month, 15)).ShouldBe(expected);

    [Fact]
    public void ThePeriodRangeAndTheDueDateFollowTheFrequencyAndTheDueDay()
    {
        Periods.Range("quarterly", 2027, 4).ShouldBe((new DateOnly(2027, 10, 1), new DateOnly(2027, 12, 31)));
        Periods.Range("monthly", 2028, 2).End.ShouldBe(new DateOnly(2028, 2, 29));
        Periods.DueDate(new DateOnly(2027, 3, 31), 15).ShouldBe(new DateOnly(2027, 4, 15));
        Periods.DueDate(new DateOnly(2027, 1, 31), 31).ShouldBe(new DateOnly(2027, 2, 28));
        Periods.DueDate(new DateOnly(2027, 12, 31), 31).ShouldBe(new DateOnly(2028, 1, 31));
        Should.Throw<DomainException>(() => Periods.Range("quarterly", 2027, 5));
    }

    [Fact]
    public void ABoxSumsItsCodesAndCreditAndDebitNotesTakeBack()
    {
        var docs = new[]
        {
            Doc("invoice", "I1", new DateOnly(2027, 3, 5), "VAT14", 1000m, 140m),
            Doc("credit-note", "C1", new DateOnly(2027, 3, 20), "VAT14", 100m, 14m),
            Doc("invoice", "I2", new DateOnly(2027, 3, 21), "EXEMPT", 300m, 0m),
            Doc("bill", "B1", new DateOnly(2027, 3, 8), "VAT14", 500m, 70m),
            Doc("debit-note", "D1", new DateOnly(2027, 3, 9), "VAT14", 50m, 7m),
            Doc("invoice", "I3", new DateOnly(2027, 4, 1), "VAT14", 9999m, 999m),   // another period
        };

        var p = VatReturnCalculator.Figures("monthly", 2027, 3, docs, Layout, Known, 0m);

        p.Boxes.Select(b => (b.Box.Code, b.Net, b.Tax, b.Documents)).ShouldBe([("S-STD", 900m, 126m, 2), ("S-EX", 300m, 0m, 1), ("P-STD", 450m, 63m, 2)]);
        (p.Output, p.Input, p.Result, p.Payable, p.CarriedOut, p.Documents, p.NotClassified).ShouldBe((126m, 63m, 63m, 63m, 0m, 5, 0));
    }

    [Fact]
    public void AnExpenseClaimAndAPettyCashSpendAreInputTaxLikeABill()
    {
        var docs = new[]
        {
            Doc("bill", "B1", new DateOnly(2027, 3, 8), "VAT14", 500m, 70m),
            Doc("expense-claim", "EX-000001", new DateOnly(2027, 3, 9), "VAT14", 100m, 14m),
            Doc("petty-cash", "CASH-1-0002", new DateOnly(2027, 3, 10), "VAT14", 50m, 7m),
            Doc("expense-claim", "EX-000002", new DateOnly(2027, 3, 11), null, 80m, 11.2m),   // the category had no tax code
        };

        var p = VatReturnCalculator.Figures("monthly", 2027, 3, docs, Layout, Known, 0m);

        p.Boxes.Single(b => b.Box.Code == "P-STD").ShouldSatisfyAllConditions(b => b.Net.ShouldBe(650m), b => b.Tax.ShouldBe(91m), b => b.Documents.ShouldBe(3));
        (p.Input, p.NotClassified).ShouldBe((91m, 1));
    }

    [Fact]
    public void ExcessInputTaxIsCarriedForwardAndUsedByTheNextPeriods()
    {
        var docs = new[]
        {
            Doc("invoice", "I1", new DateOnly(2027, 3, 5), "VAT14", 1000m, 140m),
            Doc("bill", "B1", new DateOnly(2027, 3, 8), "VAT14", 500m, 70m),
            Doc("bill", "B2", new DateOnly(2027, 4, 8), "VAT14", 2000m, 280m),
            Doc("invoice", "I2", new DateOnly(2027, 5, 8), "VAT14", 1000m, 140m),
            Doc("invoice", "I3", new DateOnly(2027, 6, 8), "VAT14", 2000m, 280m),
        };

        var chain = VatReturnCalculator.Chain("monthly", 2027, 6, docs, Layout, Known);

        chain.Select(p => (p.Number, p.CarriedIn, p.Payable, p.CarriedOut)).ShouldBe(
            [(3, 0m, 70m, 0m), (4, 0m, 0m, 280m), (5, 280m, 0m, 140m), (6, 140m, 140m, 0m)]);
    }

    [Fact]
    public void AnEmptyPeriodBeforeAnyDocumentIsOnePeriodWithNothingCarried()
    {
        var chain = VatReturnCalculator.Chain("quarterly", 2027, 2, [], Layout, Known);

        var only = chain.ShouldHaveSingleItem();
        (only.Year, only.Number, only.Output, only.Payable, only.CarriedOut).ShouldBe((2027, 2, 0m, 0m, 0m));
    }

    [Fact]
    public void LinesTheLayoutCannotPlaceAreCountedAndWithoutALayoutEveryFigureIsZero()
    {
        var day = new DateOnly(2027, 3, 5);
        var docs = new[]
        {
            Doc("invoice", "I1", day, "VAT14", 100m, 14m),
            Doc("invoice", "I2", day, null, 100m, 0m),      // no code
            Doc("invoice", "I3", day, "NOPE", 100m, 0m),    // unknown
            Doc("bill", "B1", day, "EXEMPT", 100m, 0m),     // no purchases box holds it
        };

        VatReturnCalculator.Figures("monthly", 2027, 3, docs, Layout, Known, 0m).NotClassified.ShouldBe(3);
        var none = VatReturnCalculator.Figures("monthly", 2027, 3, docs, [], Known, 0m);
        (none.Output, none.Payable, none.Boxes.Count).ShouldBe((0m, 0m, 0));
    }

    [Fact]
    public void InactiveBoxesAreLeftOutAndReceiptsAndPaymentsDoNotCount()
    {
        var off = ReturnBox.Create("HQ", "S-OLD", "Old", null, "sales", 5, ["VAT14"]);
        off.Edit("Old", "قديم", "sales", 5, ["VAT14"], false);
        var pay = TaxDocument.Create("HQ", "payment", "P1", new DateOnly(2027, 3, 5), "S1", null, null, null, null, []);
        pay.Withhold("WHT5", 5m, 100m, 5m);

        var p = VatReturnCalculator.Chain("monthly", 2027, 3, [pay], [off, .. Layout], Known).Single();

        p.Boxes.Select(b => b.Box.Code).ShouldBe(["S-STD", "S-EX", "P-STD"]);
        p.Documents.ShouldBe(0);
    }
}
