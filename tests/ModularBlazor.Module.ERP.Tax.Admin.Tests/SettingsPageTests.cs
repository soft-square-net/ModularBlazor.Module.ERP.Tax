using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class SettingsPageTests : TaxTestContext
{
    private IRenderedComponent<Settings> Render()
    {
        var page = Render<Settings>();
        page.WaitForAssertion(() => page.FindAll("#rp-settings tbody tr").Count.ShouldBe(2));
        return page;
    }

    [Fact]
    public void ItListsTheCompaniesWithTheirFrequencyAndDueDayAndTheTaxCodes() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("tr[data-company='BR'] .rp-frequency").GetAttribute("value").ShouldBe("quarterly");
        page.Find("tr[data-company='BR'] .rp-dueday").GetAttribute("value").ShouldBe("15");
        page.FindAll("tr[data-company='HQ'] .rp-default").Count.ShouldBe(1);
        page.FindAll("#rp-codes tbody tr").Select(r => r.GetAttribute("data-code")).ShouldBe(["VAT14", "VAT0", "WHT5"]);
    });

    [Fact]
    public void SavingSendsTheFrequencyTheDueDayAndTheVersionButNoVersionForADefault() => InCulture("en", () =>
    {
        Api.Answers["PUT /api/erp-tax/settings/HQ"] = """{ "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "frequency": "quarterly", "dueDay": 20, "isDefault": false, "version": 0 }""";
        Api.Answers["PUT /api/erp-tax/settings/BR"] = """{ "companyCode": "BR", "nameEn": "Branch", "nameAr": "الفرع", "frequency": "quarterly", "dueDay": 15, "isDefault": false, "version": 3 }""";
        var page = Render();

        page.Find("tr[data-company='HQ'] .rp-frequency").Change("quarterly");
        page.Find("tr[data-company='HQ'] .rp-dueday").Change("20");
        page.Find("tr[data-company='HQ'] .rp-save").Click();
        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-tax/settings/HQ"));
        var hq = Api.Bodies["PUT /api/erp-tax/settings/HQ"];
        hq.ShouldContain("\"frequency\":\"quarterly\"");
        hq.ShouldContain("\"dueDay\":20");
        hq.ShouldNotContain("\"version\":0");

        page.Find("tr[data-company='BR'] .rp-save").Click();
        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-tax/settings/BR"));
        Api.Bodies["PUT /api/erp-tax/settings/BR"].ShouldContain("\"version\":2");
    });
}
