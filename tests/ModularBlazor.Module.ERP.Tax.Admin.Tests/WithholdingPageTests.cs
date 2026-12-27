using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class WithholdingPageTests : TaxTestContext
{
    private IRenderedComponent<Withholding> Show()
    {
        var page = Render<Withholding>();
        page.WaitForAssertion(() => page.FindAll("#rp-company option").Count.ShouldBeGreaterThan(0));
        page.Find("#rp-year").Change("2027");
        page.Find("#rp-period").Change("3");
        page.Find("#rp-filter").Submit();
        page.WaitForAssertion(() => page.Find("#rp-summary-card"));
        page.WaitForAssertion(() => page.Find("#rp-missing-card"));
        return page;
    }

    [Fact]
    public void ItShowsWhatWeOweWhatWeHoldAndTheMissingCount() => InCulture("en", () =>
    {
        var page = Show();

        page.Find("#rp-payable-total").TextContent.Trim().ShouldBe("150.00");
        page.Find("#rp-receivable-total").TextContent.Trim().ShouldBe("40.00");
        page.Find("#rp-missing-count").TextContent.Trim().ShouldBe("1");
        page.Find("#rp-payable tr[data-code='WHT5'] .rp-amount").TextContent.Trim().ShouldBe("150.00");
        page.Find("#rp-due").TextContent.Trim().ShouldBe("2027-04-30");
        Api.Calls.ShouldContain(("GET", "/api/erp-tax/withholding/HQ/2027/3"));
    });

    [Fact]
    public void ThePartyListFlagsThePartyWithoutATaxNumberAndListsItsDocuments() => InCulture("en", () =>
    {
        var page = Show();

        page.Find("tr[data-party='S2'] .rp-missing").TextContent.ShouldContain("Missing");
        page.FindAll("tr[data-party='S1'] .rp-missing").Count.ShouldBe(0);
        page.Find("#rp-parties-total").TextContent.Trim().ShouldBe("150.00");
        page.Find("#rp-items tr[data-doc='P1']").TextContent.ShouldContain("50.00");
        Api.Queries.ShouldContain(q => q.Contains("direction=payable"));
    });

    [Fact]
    public void TheDirectionIsSentAndTheMissingListHasItsLines() => InCulture("en", () =>
    {
        var page = Render<Withholding>();
        page.WaitForAssertion(() => page.FindAll("#rp-company option").Count.ShouldBeGreaterThan(0));
        page.Find("#rp-direction").Change("receivable");
        page.Find("#rp-year").Change("2027");
        page.Find("#rp-period").Change("3");
        page.Find("#rp-filter").Submit();
        page.WaitForAssertion(() => page.Find("#rp-missing"));

        Api.Queries.ShouldContain(q => q.Contains("direction=receivable"));
        page.Find("#rp-missing tr[data-doc='P2']").TextContent.ShouldContain("S2");
        Api.Queries.ShouldContain(q => q.Contains("from=2027-03-01") && q.Contains("to=2027-03-31"));
    });

    [Fact]
    public void InArabicTheSummaryIsInArabic() => InCulture("ar", () =>
    {
        var page = Show();

        page.Find("#rp-summary-card").TextContent.ShouldContain("خصمناها نحن");
        page.Find("#rp-summary-card").TextContent.ShouldNotContain("Withheld by us");
    });
}
