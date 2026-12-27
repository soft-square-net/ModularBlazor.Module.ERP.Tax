using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class BoxesPageTests : TaxTestContext
{
    private IRenderedComponent<Boxes> Render()
    {
        var page = Render<Boxes>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-tax/boxes/HQ")));
        page.WaitForAssertion(() => page.FindAll("#rp-boxes tbody tr").Count.ShouldBe(1));
        return page;
    }

    [Fact]
    public void ItListsTheBoxesOfTheFirstCompanyAndOffersNoStarterWhileThereAreBoxes() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("tr[data-box='S-STD']").TextContent.ShouldContain("VAT14");
        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ", "BR"]);
        page.FindAll("#rp-starter").Count.ShouldBe(0);
    });

    [Fact]
    public void ACompanyWithoutBoxesOffersTheStandardLayout() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-tax/boxes/BR/starter"] = "[]";
        var page = Render();

        page.Find("#rp-company").Change("BR");
        page.WaitForAssertion(() => page.Find("#rp-empty"));
        page.Find("#rp-starter").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-tax/boxes/BR/starter")));
    });

    [Fact]
    public void TheNewBoxFormListsNoWithholdingCodeAndSendsTheChosenOnes() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-tax/boxes/HQ"] = """{ "id": 2, "companyCode": "HQ", "code": "S-ZERO", "nameEn": "Zero", "nameAr": "Zero", "side": "sales", "sortOrder": 20, "isActive": true, "taxCodes": [ "VAT0" ], "version": 0 }""";
        Api.Created.Add("/api/erp-tax/boxes/HQ");
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-box-form"));
        page.FindAll(".rp-b-code").Select(c => c.GetAttribute("data-code")).ShouldBe(["VAT14", "VAT0"]);
        page.Find("#rp-b-code").Change("S-ZERO");
        page.Find("#rp-b-name-en").Change("Zero");
        page.Find("#rp-b-order").Change("20");
        page.Find(".rp-b-code[data-code='VAT0']").Change(true);
        page.Find("#rp-box-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-tax/boxes/HQ"));
        var body = Api.Bodies["POST /api/erp-tax/boxes/HQ"];
        body.ShouldContain("\"code\":\"S-ZERO\"");
        body.ShouldContain("\"taxCodes\":[\"VAT0\"]");
        body.ShouldContain("\"side\":\"sales\"");
    });

    [Fact]
    public void EditingSendsTheVersionOfTheBoxAndDeletingCallsTheApi() => InCulture("en", () =>
    {
        Api.Answers["PUT /api/erp-tax/boxes/HQ/S-STD"] = """{ "id": 1, "companyCode": "HQ", "code": "S-STD", "nameEn": "Sales standard", "nameAr": "مبيعات", "side": "sales", "sortOrder": 10, "isActive": true, "taxCodes": [ "VAT14" ], "version": 4 }""";
        Api.Answers["DELETE /api/erp-tax/boxes/HQ/S-STD"] = "";
        var page = Render();

        page.Find(".rp-edit").Click();
        page.WaitForAssertion(() => page.Find("#rp-box-form"));
        page.Find("#rp-box-form").Submit();
        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-tax/boxes/HQ/S-STD"));
        Api.Bodies["PUT /api/erp-tax/boxes/HQ/S-STD"].ShouldContain("\"version\":3");

        page.Find(".rp-delete").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-tax/boxes/HQ/S-STD")));
    });
}
