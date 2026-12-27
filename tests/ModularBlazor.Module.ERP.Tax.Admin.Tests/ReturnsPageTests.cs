using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class ReturnsPageTests : TaxTestContext
{
    private IRenderedComponent<Returns> Render()
    {
        var page = Render<Returns>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-tax/returns/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-count").TextContent.ShouldMatch("1"));
        return page;
    }

    private IRenderedComponent<Returns> OpenMarch()
    {
        var page = Render();
        page.Find("#rp-year").Change("2027");
        page.Find("#rp-period").Change("3");
        page.Find("#rp-open").Click();
        page.WaitForAssertion(() => page.Find("#rp-return-card"));
        return page;
    }

    [Fact]
    public void OpeningAPeriodShowsItsBoxesTotalsAndTheLedgerCheck() => InCulture("en", () =>
    {
        var page = OpenMarch();

        page.Find("tr[data-box='S-STD'] .rp-box-tax").TextContent.Trim().ShouldBe("126.00");
        page.Find("#rp-output").TextContent.Trim().ShouldBe("126.00");
        page.Find("#rp-input").TextContent.Trim().ShouldBe("70.00");
        page.Find("#rp-payable").TextContent.Trim().ShouldBe("56.00");
        page.Find("#rp-due").TextContent.Trim().ShouldBe("2027-04-30");
        page.Find("#rp-not-classified").TextContent.ShouldContain("1");
        page.Find("tr[data-check='output'] .rp-diff").TextContent.Trim().ShouldBe("10.00");
        Api.Calls.ShouldContain(("GET", "/api/erp-tax/returns/HQ/2027/3"));
    });

    [Fact]
    public void ABoxShowsItsDocumentsWithTheirSign() => InCulture("en", () =>
    {
        var page = OpenMarch();

        page.Find("tr[data-box='S-STD'] .rp-box-docs").Click();

        page.WaitForAssertion(() => page.Find("#rp-docs"));
        Api.Queries.ShouldContain(q => q.Contains("box=S-STD"));
        page.Find("tr[data-doc='C1']").TextContent.ShouldContain("-100.00");
        page.Find("tr[data-doc='C1']").TextContent.ShouldContain("555");
    });

    [Fact]
    public void ACompanyWithoutALayoutIsToldSo() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-company").Change("BR");

        page.WaitForAssertion(() => page.Find("#rp-no-layout").TextContent.ShouldContain("no return layout"));
    });

    [Fact]
    public void WithoutVatAccountsTheCheckExplainsWhy() => InCulture("en", () =>
    {
        Api.Answers["/api/erp-tax/returns/HQ/2027/3"] = Api.Answers["/api/erp-tax/returns/HQ/2027/3"].Replace("\"ledgerCheck\": { \"outputLedger\": 136, \"inputLedger\": 70, \"outputDifference\": 10, \"inputDifference\": 0 }", "\"ledgerCheck\": null");
        var page = OpenMarch();

        page.FindAll("#rp-ledger-check").Count.ShouldBe(0);
        page.Find("#rp-no-accounts").TextContent.ShouldContain("No output or input VAT account");
    });

    [Fact]
    public void InArabicTheTotalsAreLabelledInArabic() => InCulture("ar", () =>
    {
        var page = OpenMarch();

        page.Find("#rp-totals").TextContent.ShouldContain("ضريبة المخرجات");
        page.Find("#rp-totals").TextContent.ShouldNotContain("Output tax");
    });
}
