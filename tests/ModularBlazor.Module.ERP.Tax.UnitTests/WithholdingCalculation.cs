using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class WithholdingCalculation
{
    private static TaxDocument Withheld(string kind, string number, DateOnly date, string party, string? taxNumber, string code, decimal baseAmount, decimal amount, string? nameEn = null)
    {
        var d = TaxDocument.Create("HQ", kind, number, date, party, nameEn, null, taxNumber, "JE-" + number, []);
        d.Withhold(code, 5m, baseAmount, amount);
        return d;
    }

    private static readonly DateOnly Start = new(2027, 3, 1);
    private static readonly DateOnly End = new(2027, 3, 31);

    private static readonly TaxDocument[] Docs =
    [
        Withheld("payment", "P1", new DateOnly(2027, 3, 5), "S1", "111", "WHT5", 1000m, 50m, "Supplier One"),
        Withheld("payment", "P2", new DateOnly(2027, 3, 20), "S1", "111", "WHT5", 2000m, 100m),
        Withheld("payment", "P3", new DateOnly(2027, 3, 21), "S2", null, "WHT1", 500m, 5m),
        Withheld("payment", "P4", new DateOnly(2027, 4, 2), "S1", "111", "WHT5", 9999m, 999m),     // another period
        Withheld("receipt", "R1", new DateOnly(2027, 3, 7), "C1", " ", "WHT5", 800m, 40m),
        TaxDocument.Create("HQ", "payment", "P5", new DateOnly(2027, 3, 9), "S3", null, null, "333", null, []),   // paid, nothing withheld
        TaxDocument.Create("HQ", "invoice", "I1", new DateOnly(2027, 3, 9), "C1", null, null, null, null, [new TaxDocumentLine(1, "VAT14", 14m, 100m, 14m)]),
    ];

    [Fact]
    public void ADirectionIsPayableOrReceivable()
    {
        WithholdingCalculator.KindOf(" Payable ").ShouldBe("payment");
        WithholdingCalculator.KindOf("receivable").ShouldBe("receipt");
        WithholdingCalculator.DirectionOf("receipt").ShouldBe("receivable");
        Should.Throw<DomainException>(() => WithholdingCalculator.KindOf("both"));
    }

    [Fact]
    public void ThePeriodSummaryIsPerCodeAndSeparatesWhatWeWithheldFromWhatWasWithheldFromUs()
    {
        WithholdingCalculator.ByCode(Docs, "payment", Start, End).Select(t => (t.Code, t.Documents, t.Base, t.Amount)).ShouldBe([("WHT1", 1, 500m, 5m), ("WHT5", 2, 3000m, 150m)]);
        WithholdingCalculator.ByCode(Docs, "receipt", Start, End).Select(t => (t.Code, t.Documents, t.Amount)).ShouldBe([("WHT5", 1, 40m)]);
        WithholdingCalculator.ByCode(Docs, "receipt", new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 31)).ShouldBeEmpty();
    }

    [Fact]
    public void ThePartyListGroupsByPartyAndCodeAndCanBeFilteredByCode()
    {
        var parties = WithholdingCalculator.ByParty(Docs, "payment", Start, End, null);

        parties.Select(p => (p.PartyCode, p.Code, p.Documents, p.Amount, p.TaxNumber)).ShouldBe([("S1", "WHT5", 2, 150m, "111"), ("S2", "WHT1", 1, 5m, null)]);
        parties[0].NameEn.ShouldBe("Supplier One");
        parties[0].Items.Select(d => d.Number).ShouldBe(["P1", "P2"]);
        WithholdingCalculator.ByParty(Docs, "payment", Start, End, "wht1").Select(p => p.PartyCode).ShouldBe(["S2"]);
    }

    [Fact]
    public void ExpensesWithVatAndNoSellerTaxNumberAreListedAndTheOthersAreNot()
    {
        TaxDocument Spend(string kind, string number, string? seller, decimal tax) =>
            TaxDocument.Create("HQ", kind, number, new DateOnly(2027, 3, 12), "E-001", null, null, seller, null, [new TaxDocumentLine(1, "VAT14", 14m, 100m, tax)]);
        TaxDocument[] docs = [Spend("expense-claim", "EX-1", null, 14m), Spend("expense-claim", "EX-2", "123", 14m), Spend("petty-cash", "CASH-1-0002", " ", 14m), Spend("expense-claim", "EX-3", null, 0m), .. Docs];

        WithholdingCalculator.MissingExpenseTaxNumber(docs, null, null).Select(d => d.Number).ShouldBe(["CASH-1-0002", "EX-1"]);
        WithholdingCalculator.MissingExpenseTaxNumber(docs, new DateOnly(2027, 4, 1), null).ShouldBeEmpty();
    }

    [Fact]
    public void WithholdingsWithoutAPartyTaxNumberAreListedByDate()
    {
        WithholdingCalculator.MissingTaxNumber(Docs, null, null, null).Select(d => d.Number).ShouldBe(["R1", "P3"]);
        WithholdingCalculator.MissingTaxNumber(Docs, "payment", null, null).Select(d => d.Number).ShouldBe(["P3"]);
        WithholdingCalculator.MissingTaxNumber(Docs, null, new DateOnly(2027, 3, 10), End).Select(d => d.Number).ShouldBe(["P3"]);
    }
}
