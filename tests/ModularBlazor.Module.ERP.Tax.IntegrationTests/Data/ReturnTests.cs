using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.Infrastructure.Data;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>The VAT return worked out from stored copies, its list, its documents and the check against the ledger, on a real PostgreSQL. Each test has a tenant of its own.</summary>
public sealed class ReturnTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static TaxDocument Doc(string kind, string number, DateOnly date, string? code, decimal net, decimal tax) =>
        TaxDocument.Create("HQ", kind, number, date, "P1", "Party", "طرف", "555", "JE-" + number, [new TaxDocumentLine(1, code, 14m, net, tax)]);

    private async Task<TaxDbContext> TenantAsync(string tenant)
    {
        var c = database.For(tenant);
        c.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        c.Add(CompanyCopy.Create("BR", "Branch", "الفرع", "EGP", true, 1));
        c.Add(TaxCodeCopy.Create("VAT14", "VAT 14%", "ضريبة 14%", "Vat", 14m, true, 1));
        c.Add(TaxCodeCopy.Create("EXEMPT", "Exempt", "معفاة", "Exempt", 0m, true, 1));
        c.Add(ReturnBox.Create("HQ", "S-STD", "Standard sales", null, "sales", 10, ["VAT14"]));
        c.Add(ReturnBox.Create("HQ", "P-STD", "Standard purchases", null, "purchases", 10, ["VAT14"]));
        c.Add(Doc("invoice", "I1", new DateOnly(2027, 3, 5), "VAT14", 1000m, 140m));
        c.Add(Doc("credit-note", "C1", new DateOnly(2027, 3, 20), "VAT14", 100m, 14m));
        c.Add(Doc("bill", "B1", new DateOnly(2027, 3, 8), "VAT14", 500m, 70m));
        c.Add(Doc("bill", "B2", new DateOnly(2027, 4, 8), "VAT14", 2000m, 280m));
        c.Add(Doc("invoice", "I2", new DateOnly(2027, 4, 9), "EXEMPT", 300m, 0m));
        await c.SaveChangesAsync(Ct);
        return c;
    }

    private static CompanyScopes Scopes(params string[] scopes) => new(new TestAccess(scopes.Length == 0 ? [AccessScope.Tenant] : scopes));

    private static ReturnLoader Loader(TaxDbContext c, CompanyScopes? scopes = null) => new(new CompanyDirectory(new EfRepository<CompanyCopy>(c), new CompanyCopyTests.NoCompanies()),
        scopes ?? Scopes(), new EfRepository<TaxSettings>(c), new EfRepository<ReturnBox>(c), new EfRepository<TaxDocument>(c), new EfRepository<TaxCodeCopy>(c), new EfRepository<FiledReturn>(c));

    [Fact]
    public async Task TheListHasOneRowPerMonthWithTheCarryForwardChained()
    {
        await using var c = await TenantAsync("ret1");

        var list = await new ListReturnsHandler(Loader(c)).Handle(new ListReturnsQuery("hq", 2027), Ct);

        list.IsSuccess.ShouldBeTrue();
        (list.Value.Frequency, list.Value.DueDay, list.Value.HasLayout, list.Value.Rows.Count).ShouldBe(("monthly", 31, true, 12));
        list.Value.Rows[2].ShouldSatisfyAllConditions(r => r.Output.ShouldBe(126m), r => r.Input.ShouldBe(70m), r => r.Payable.ShouldBe(56m), r => r.DueDate.ShouldBe(new DateOnly(2027, 4, 30)));
        list.Value.Rows[3].ShouldSatisfyAllConditions(r => r.Payable.ShouldBe(0m), r => r.CarriedOut.ShouldBe(280m), r => r.NotClassified.ShouldBe(1)); // the exempt invoice: no box holds EXEMPT
        list.Value.Rows[4].CarriedIn.ShouldBe(280m);
        list.Value.Rows[0].Documents.ShouldBe(0);
    }

    [Fact]
    public async Task ACompanysSettingsDecideQuartersAndDueDayAndAYearBeforeTheFirstDocumentIsEmpty()
    {
        await using var c = await TenantAsync("ret2");
        c.Add(TaxSettings.Create("HQ", "quarterly", 15));
        await c.SaveChangesAsync(Ct);

        var list = await new ListReturnsHandler(Loader(c)).Handle(new ListReturnsQuery("HQ", 2027), Ct);
        var before = await new ListReturnsHandler(Loader(c)).Handle(new ListReturnsQuery("HQ", 2026), Ct);

        list.Value.Rows.Select(r => (r.Period, r.Output, r.Input, r.Payable, r.CarriedOut, r.DueDate)).ShouldBe(
        [
            (1, 126m, 70m, 56m, 0m, new DateOnly(2027, 4, 15)),
            (2, 0m, 280m, 0m, 280m, new DateOnly(2027, 7, 15)),
            (3, 0m, 0m, 0m, 280m, new DateOnly(2027, 10, 15)),
            (4, 0m, 0m, 0m, 280m, new DateOnly(2028, 1, 15)),
        ]);
        before.Value.Rows.Count.ShouldBe(4);
        before.Value.Rows.ShouldAllBe(r => r.Documents == 0 && r.Payable == 0m);
    }

    [Fact]
    public async Task TheReturnShowsItsBoxesTotalsAndTheLedgerDifference()
    {
        await using var c = await TenantAsync("ret3");
        c.Add(ControlAccount.Create("HQ", "2301", "output-vat"));
        c.Add(ControlAccount.Create("HQ", "1301", "input-vat"));
        c.Add(LedgerBalance.Create("HQ", "2301", 2027, 3, 14m, 150m));   // credit less debit = 136, the return says 126
        c.Add(LedgerBalance.Create("HQ", "1301", 2027, 3, 70m, 0m));
        c.Add(LedgerBalance.Create("HQ", "2301", 2027, 4, 0m, 999m));    // another month
        await c.SaveChangesAsync(Ct);

        var r = await new GetReturnHandler(Loader(c), new ReturnBuilder(new EfRepository<ControlAccount>(c), new EfRepository<LedgerBalance>(c)), new EfRepository<FiledReturn>(c)).Handle(new GetReturnQuery("HQ", 2027, 3), Ct);

        r.IsSuccess.ShouldBeTrue();
        r.Value.Boxes.Select(b => (b.Code, b.Net, b.Tax, b.Documents)).ShouldBe([("S-STD", 900m, 126m, 2), ("P-STD", 500m, 70m, 1)]);
        (r.Value.Output, r.Value.Input, r.Value.Result, r.Value.Payable, r.Value.CarriedOut).ShouldBe((126m, 70m, 56m, 56m, 0m));
        (r.Value.Start, r.Value.End, r.Value.DueDate).ShouldBe((new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 30)));
        r.Value.LedgerCheck.ShouldNotBeNull().ShouldSatisfyAllConditions(
            k => k.OutputLedger.ShouldBe(136m), k => k.OutputDifference.ShouldBe(10m), k => k.InputLedger.ShouldBe(70m), k => k.InputDifference.ShouldBe(0m));
    }

    [Fact]
    public async Task WithoutVatAccountsThereIsNoLedgerCheckAndABadPeriodOrYearIsRefused()
    {
        await using var c = await TenantAsync("ret4");
        var handler = new GetReturnHandler(Loader(c), new ReturnBuilder(new EfRepository<ControlAccount>(c), new EfRepository<LedgerBalance>(c)), new EfRepository<FiledReturn>(c));

        (await handler.Handle(new GetReturnQuery("HQ", 2027, 4), Ct)).Value.LedgerCheck.ShouldBeNull();
        (await handler.Handle(new GetReturnQuery("HQ", 2027, 13), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await handler.Handle(new GetReturnQuery("HQ", 1999, 1), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await handler.Handle(new GetReturnQuery("ZZ", 2027, 1), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task TheDocumentsBehindAReturnCarryTheirSignAndCanBeFilteredByBox()
    {
        await using var c = await TenantAsync("ret5");
        var handler = new ReturnDocumentsHandler(Loader(c), new EfRepository<FiledReturn>(c));

        var all = await handler.Handle(new ReturnDocumentsQuery("HQ", 2027, 3, null), Ct);
        var sales = await handler.Handle(new ReturnDocumentsQuery("HQ", 2027, 3, "s-std"), Ct);

        all.Value.Items.Select(i => (i.BoxCode, i.Number, i.Net, i.Tax)).ShouldBe([("S-STD", "I1", 1000m, 140m), ("P-STD", "B1", 500m, 70m), ("S-STD", "C1", -100m, -14m)]);
        sales.Value.Items.Select(i => i.Number).ShouldBe(["I1", "C1"]);
        sales.Value.Items[0].PartyTaxNumber.ShouldBe("555");
        (await handler.Handle(new ReturnDocumentsQuery("HQ", 2027, 3, "NOPE"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnsAreReadOnlyForTheCompaniesTheCallerMayOpen()
    {
        await using var c = await TenantAsync("ret6");
        var other = Loader(c, Scopes("company:BR"));

        (await new ListReturnsHandler(other).Handle(new ListReturnsQuery("HQ", 2027), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await new ReturnDocumentsHandler(other, new EfRepository<FiledReturn>(c)).Handle(new ReturnDocumentsQuery("HQ", 2027, 3, null), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await new ListReturnsHandler(other).Handle(new ListReturnsQuery("BR", 2027), Ct)).IsSuccess.ShouldBeTrue();
    }
}
