using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class DocumentRules
{
    private static readonly DateOnly Day = new(2027, 3, 10);

    [Theory]
    [InlineData("invoice", "sales", false)]
    [InlineData("credit-note", "sales", true)]
    [InlineData("bill", "purchases", false)]
    [InlineData("debit-note", "purchases", true)]
    [InlineData("expense-claim", "purchases", false)]
    [InlineData("petty-cash", "purchases", false)]
    public void TheKindDecidesTheSideAndWhetherItTakesBack(string kind, string side, bool takesBack)
    {
        var d = TaxDocument.Create("hq", kind, " 100 ", Day, "c1", "Acme", "أكمي", "123-456", "JE-1", [new TaxDocumentLine(1, "vat14", 14m, 100m, 14m)]);

        (d.CompanyCode, d.Number, d.PartyCode, d.Side, d.TakesBack, d.HasWithholding).ShouldBe(("HQ", "100", "C1", side, takesBack, false));
        d.Lines.Single().TaxCode.ShouldBe("VAT14");
    }

    [Fact]
    public void ALineWithoutACodeKeepsNone()
    {
        var d = TaxDocument.Create("HQ", "bill", "B1", Day, "S1", null, null, null, null, [new TaxDocumentLine(1, "  ", 0m, 50m, 0m)]);

        d.Lines.Single().TaxCode.ShouldBeNull();
    }

    [Fact]
    public void AReceiptOrPaymentHasNoSideAndKeepsItsWithholding()
    {
        var d = TaxDocument.Create("HQ", "payment", "P1", Day, "S1", "Supplier", null, "99", "JE-2", []);
        d.Withhold("wht5", 5m, 1000m, 50m);

        (d.Side, d.HasWithholding, d.WithholdingCode, d.WithholdingBase, d.WithholdingAmount).ShouldBe((null, true, "WHT5", 1000m, 50m));
    }

    [Fact]
    public void ABadKindOrNoNumberIsRefused()
    {
        Should.Throw<DomainException>(() => TaxDocument.Create("HQ", "memo", "1", Day, "C1", null, null, null, null, []));
        Should.Throw<DomainException>(() => TaxDocument.Create("HQ", "invoice", " ", Day, "C1", null, null, null, null, []));
    }

    [Fact]
    public void ALedgerBalanceAddsAndAControlAccountTakesOneOfFourRoles()
    {
        var b = LedgerBalance.Create("hq", "2301", 2027, 3, 10m, 0m);
        b.Add(5m, 20m);
        (b.CompanyCode, b.Debit, b.Credit).ShouldBe(("HQ", 15m, 20m));

        var a = ControlAccount.Create("HQ", "2301", "Output-VAT");
        a.Role.ShouldBe("output-vat");
        a.ChangeRole("input-vat");
        a.Role.ShouldBe("input-vat");
        Should.Throw<DomainException>(() => a.ChangeRole("other"));
        Should.Throw<DomainException>(() => ControlAccount.Create("HQ", " ", "input-vat"));
    }
}
