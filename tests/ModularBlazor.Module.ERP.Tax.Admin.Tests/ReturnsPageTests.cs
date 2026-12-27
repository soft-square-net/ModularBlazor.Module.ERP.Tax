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

    private IRenderedComponent<Returns> OpenPeriod(int period)
    {
        var page = Render();
        page.Find("#rp-year").Change("2027");
        page.Find("#rp-period").Change(period.ToString());
        page.Find("#rp-open").Click();
        page.WaitForAssertion(() => page.Find("#rp-return-card"));
        return page;
    }

    [Fact]
    public void ADraftIsFiledWithTheAuthorityReference() => InCulture("en", () =>
    {
        var page = OpenMarch();
        page.Find("#rp-status").TextContent.ShouldContain("Draft");
        page.Find("#rp-file").HasAttribute("disabled").ShouldBeTrue();
        page.FindAll("#rp-amend").Count.ShouldBe(0);

        page.Find("#rp-reference").Input("A-70");
        Api.Answers["/api/erp-tax/returns/HQ/2027/3"] = Api.Answers["POST /api/erp-tax/returns/HQ/2027/3/file"];   // what the server gives once it is filed
        page.Find("#rp-file").Click();

        page.WaitForAssertion(() => page.Find("#rp-status").TextContent.ShouldContain("Filed"));
        Api.Bodies["POST /api/erp-tax/returns/HQ/2027/3/file"].ShouldContain("A-70");
        page.Find("#rp-reference-shown").TextContent.ShouldContain("A-77");
    });

    [Fact]
    public void AnAmendedReturnShowsItsReasonTheLiveDifferenceAndTheHistory() => InCulture("en", () =>
    {
        var page = OpenPeriod(4);

        page.Find("#rp-status").TextContent.ShouldContain("Amended");
        page.Find("#rp-reason-shown").TextContent.ShouldContain("Late invoice I9");
        page.Find("#rp-live-differs").TextContent.ShouldContain("140.00");
        page.Find("#rp-difference").TextContent.ShouldContain("14.00");
        page.WaitForAssertion(() => page.FindAll("#rp-history tr[data-revision]").Count.ShouldBe(2));
        page.Find("#rp-history tr[data-revision='2']").TextContent.ShouldContain("bob");
    });

    [Fact]
    public void AnAmendmentNeedsAReasonAndIsSentWithIt() => InCulture("en", () =>
    {
        var page = OpenPeriod(4);
        page.Find("#rp-reference").Input("A-77");
        page.Find("#rp-amend").HasAttribute("disabled").ShouldBeTrue();

        page.Find("#rp-reason").Input("Late invoice I9");
        page.Find("#rp-amend").Click();

        page.WaitForAssertion(() => Api.Bodies.ContainsKey("POST /api/erp-tax/returns/HQ/2027/4/amend").ShouldBeTrue());
        Api.Bodies["POST /api/erp-tax/returns/HQ/2027/4/amend"].ShouldContain("Late invoice I9");
    });

    [Fact]
    public void AnEarlierRevisionCanBeShownAndExportedAsFiled() => InCulture("en", () =>
    {
        var page = OpenPeriod(4);
        page.WaitForAssertion(() => page.FindAll("#rp-history tr[data-revision]").Count.ShouldBe(2));

        page.Find("#rp-history tr[data-revision='1'] .rp-show-revision").Click();
        page.WaitForAssertion(() => Api.Queries.ShouldContain(q => q.Contains("revision=1")));
        page.FindAll("#rp-amend").Count.ShouldBe(0);   // an old revision is not amended

        page.Find("#rp-export").Click();
        page.WaitForAssertion(() => page.Find("#rp-download").GetAttribute("download").ShouldBe("vat-HQ-2027-04-r2.xlsx"));
        Api.Queries.ShouldContain(q => q.Contains("revision=1") && q.Contains("arabic=false"));
    });
}
