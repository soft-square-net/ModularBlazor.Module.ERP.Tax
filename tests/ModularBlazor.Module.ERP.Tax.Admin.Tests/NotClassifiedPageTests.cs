using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class NotClassifiedPageTests : TaxTestContext
{
    private IRenderedComponent<NotClassified> Render()
    {
        var page = Render<NotClassified>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-tax/not-classified/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-count"));
        return page;
    }

    [Fact]
    public void InEnglishItListsTheLinesWithTheReasonOfEach() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-count").TextContent.ShouldContain("2 lines");
        page.Find("tr[data-doc='INV-2']").TextContent.ShouldContain("The line has no tax code");
        page.Find("tr[data-doc='B-9']").TextContent.ShouldContain("No box of the layout holds the tax code");
        page.Find("tr[data-doc='B-9']").TextContent.ShouldContain("Bill");
    });

    [Fact]
    public void InArabicTheReasonsAreTranslated() => InCulture("ar", () =>
    {
        var page = Render();

        page.Find("tr[data-doc='INV-2']").TextContent.ShouldContain("السطر بلا كود ضريبة");
        page.Markup.ShouldNotContain("The line has no tax code");
    });

    [Fact]
    public void ACompanyWithNothingSaysEveryLineHasAPlace() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-company").Change("BR");

        page.WaitForAssertion(() => page.Find("#rp-empty").TextContent.ShouldContain("Every tax line has a place in the return."));
    });

    [Fact]
    public void TheDatesAreSentWhenGiven() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-from").Change("2027-03-01");
        page.Find("#rp-filter").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-tax/not-classified/HQ")));
        page.WaitForAssertion(() => Api.Queries.ShouldContain(q => q.Contains("from=2027-03-01")));
    });
}
