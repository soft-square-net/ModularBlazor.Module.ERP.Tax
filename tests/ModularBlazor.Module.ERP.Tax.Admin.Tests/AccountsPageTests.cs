using ModularBlazor.Module.ERP.Tax.Admin.Pages;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

public sealed class AccountsPageTests : TaxTestContext
{
    private IRenderedComponent<Accounts> Render()
    {
        var page = Render<Accounts>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-tax/ledger/HQ")));
        page.WaitForAssertion(() => page.FindAll("#rp-accounts tbody tr").Count.ShouldBe(1));
        return page;
    }

    [Fact]
    public void ItListsTheTaxAccountsAndTheirMonthlyTotals() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-accounts tr[data-account='2301']").TextContent.ShouldContain("Output VAT");
        var row = page.Find("#rp-ledger tr[data-account='2301']");
        row.QuerySelector(".rp-total-debit")!.TextContent.Trim().ShouldBe("4.00");
        row.QuerySelector(".rp-total-credit")!.TextContent.Trim().ShouldBe("14.00");
        row.QuerySelector(".rp-total-balance")!.TextContent.Trim().ShouldBe("10.00");
    });

    [Fact]
    public void SavingSendsTheAccountAndTheRole() => InCulture("en", () =>
    {
        Api.Answers["PUT /api/erp-tax/control-accounts/HQ"] = """{ "companyCode": "HQ", "account": "1301", "role": "input-vat" }""";
        var page = Render();

        page.Find("#rp-a-account").Change("1301");
        page.Find("#rp-a-role").Change("input-vat");
        page.Find("#rp-account-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-tax/control-accounts/HQ"));
        var body = Api.Bodies["PUT /api/erp-tax/control-accounts/HQ"];
        body.ShouldContain("\"account\":\"1301\"");
        body.ShouldContain("\"role\":\"input-vat\"");
    });

    [Fact]
    public void DeletingCallsTheApiAndACompanyWithoutAccountsShowsTheEmptyText() => InCulture("en", () =>
    {
        Api.Answers["DELETE /api/erp-tax/control-accounts/HQ/2301"] = "";
        var page = Render();

        page.Find(".rp-delete").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-tax/control-accounts/HQ/2301")));
        page.Find("#rp-company").Change("BR");
        page.WaitForAssertion(() => page.Find("#rp-empty").TextContent.ShouldContain("No tax accounts yet."));
    });
}
