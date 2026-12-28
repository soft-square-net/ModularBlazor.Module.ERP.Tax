using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.Infrastructure.Data;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;
using ModularBlazor.Module.ERP.Tax.UseCases.Returns;
using ModularBlazor.Module.ERP.Tax.UseCases.Withholding;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>Withholding summaries, per-party lists and the missing tax number list from stored copies, on a real PostgreSQL. Each test has a tenant of its own.</summary>
public sealed class WithholdingTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static TaxDocument Withheld(string kind, string number, DateOnly date, string party, string? taxNumber, string code, decimal baseAmount, decimal amount)
    {
        var d = TaxDocument.Create("HQ", kind, number, date, party, "Party " + party, "طرف " + party, taxNumber, "JE-" + number, []);
        d.Withhold(code, 5m, baseAmount, amount);
        return d;
    }

    private async Task<TaxDbContext> TenantAsync(string tenant)
    {
        var c = database.For(tenant);
        c.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        c.Add(CompanyCopy.Create("BR", "Branch", "الفرع", "EGP", true, 1));
        c.Add(TaxCodeCopy.Create("WHT5", "Withholding 5%", "خصم 5%", "Withholding", 5m, true, 1));
        c.Add(Withheld("payment", "P1", new DateOnly(2027, 3, 5), "S1", "111", "WHT5", 1000m, 50m));
        c.Add(Withheld("payment", "P2", new DateOnly(2027, 3, 20), "S2", null, "WHT5", 2000m, 100m));
        c.Add(Withheld("receipt", "R1", new DateOnly(2027, 3, 7), "C1", "999", "WHT5", 800m, 40m));
        c.Add(Withheld("payment", "P3", new DateOnly(2027, 5, 7), "S1", "111", "WHT5", 100m, 5m));
        await c.SaveChangesAsync(Ct);
        return c;
    }

    private static CompanyScopes Scopes(params string[] scopes) => new(new TestAccess(scopes.Length == 0 ? [AccessScope.Tenant] : scopes));

    private static ReturnLoader Loader(TaxDbContext c, CompanyScopes? scopes = null) => new(new CompanyDirectory(new EfRepository<CompanyCopy>(c), new CompanyCopyTests.NoCompanies()),
        scopes ?? Scopes(), new EfRepository<TaxSettings>(c), new EfRepository<ReturnBox>(c), new EfRepository<TaxDocument>(c), new EfRepository<TaxCodeCopy>(c), new EfRepository<FiledReturn>(c));

    [Fact]
    public async Task ThePeriodSummaryShowsWhatWeOweAndWhatWeHoldWithTheCodeNames()
    {
        await using var c = await TenantAsync("wh1");

        var r = await new GetWithholdingHandler(Loader(c)).Handle(new GetWithholdingQuery("hq", 2027, 3), Ct);

        r.IsSuccess.ShouldBeTrue();
        r.Value.Payable.Select(x => (x.Code, x.NameEn, x.Documents, x.Base, x.Amount)).ShouldBe([("WHT5", "Withholding 5%", 2, 3000m, 150m)]);
        (r.Value.PayableTotal, r.Value.ReceivableTotal, r.Value.MissingTaxNumbers, r.Value.DueDate).ShouldBe((150m, 40m, 1, new DateOnly(2027, 4, 30)));
        r.Value.Receivable.Single().NameAr.ShouldBe("خصم 5%");
    }

    [Fact]
    public async Task ThePartyListIsPerDirectionAndFlagsAMissingTaxNumber()
    {
        await using var c = await TenantAsync("wh2");
        var handler = new WithholdingPartiesHandler(Loader(c));

        var payable = await handler.Handle(new WithholdingPartiesQuery("HQ", 2027, 3, "payable", null), Ct);
        var receivable = await handler.Handle(new WithholdingPartiesQuery("HQ", 2027, 3, "receivable", "wht5"), Ct);

        payable.Value.Parties.Select(p => (p.PartyCode, p.TaxNumber, p.MissingTaxNumber, p.Amount, p.Items.Count)).ShouldBe([("S1", "111", false, 50m, 1), ("S2", null, true, 100m, 1)]);
        payable.Value.Total.ShouldBe(150m);
        receivable.Value.Parties.Single().PartyCode.ShouldBe("C1");
        await Should.ThrowAsync<DomainException>(async () => await handler.Handle(new WithholdingPartiesQuery("HQ", 2027, 3, "sideways", null), Ct));
    }

    [Fact]
    public async Task TheMissingListAlsoHoldsExpensesWithoutASellerNumberAndTheExpenseDirectionShowsOnlyThem()
    {
        await using var c = await TenantAsync("wh9");
        c.Add(TaxDocument.Create("HQ", "expense-claim", "EX-000001", new DateOnly(2027, 3, 12), "E-001", null, null, null, "JE-X", [new TaxDocumentLine(1, "VAT14", 14m, 100m, 14m), new TaxDocumentLine(2, null, 14m, 50m, 7m)]));
        c.Add(TaxDocument.Create("HQ", "petty-cash", "CASH-1-0002", new DateOnly(2027, 3, 13), "E-001", null, null, "555", "JE-Y", [new TaxDocumentLine(1, "VAT14", 14m, 100m, 14m)]));
        await c.SaveChangesAsync(Ct);
        var missing = new MissingTaxNumbersHandler(Loader(c));

        var all = (await missing.Handle(new MissingTaxNumbersQuery("HQ", null, null, null), Ct)).Value;
        var only = (await missing.Handle(new MissingTaxNumbersQuery("HQ", null, null, "expense"), Ct)).Value;
        var withheld = (await missing.Handle(new MissingTaxNumbersQuery("HQ", null, null, "payable"), Ct)).Value;

        all.Items.Select(i => (i.Number, i.Direction)).ShouldBe([("EX-000001", "expense"), ("P2", "payable")]);
        only.Items.ShouldHaveSingleItem().ShouldBe(new MissingTaxNumberDto("expense", "EX-000001", new DateOnly(2027, 3, 12), "E-001", null, null, "VAT14", 150m, 21m));
        withheld.Items.Select(i => i.Number).ShouldBe(["P2"]);
    }

    [Fact]
    public async Task TheMissingListFiltersByDatesAndDirectionAndAPeriodOutOfRangeIsRefused()
    {
        await using var c = await TenantAsync("wh3");
        var missing = new MissingTaxNumbersHandler(Loader(c));

        (await missing.Handle(new MissingTaxNumbersQuery("HQ", null, null, null), Ct)).Value.Items.Select(i => (i.Number, i.Direction)).ShouldBe([("P2", "payable")]);
        (await missing.Handle(new MissingTaxNumbersQuery("HQ", new DateOnly(2027, 4, 1), null, "receivable"), Ct)).Value.Total.ShouldBe(0);
        (await missing.Handle(new MissingTaxNumbersQuery("HQ", new DateOnly(2027, 4, 1), new DateOnly(2027, 3, 1), null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await new GetWithholdingHandler(Loader(c)).Handle(new GetWithholdingQuery("HQ", 2027, 13), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task WithholdingIsForTheCompaniesTheCallerMayOpen()
    {
        await using var c = await TenantAsync("wh4");
        var other = Loader(c, Scopes("company:BR"));

        (await new GetWithholdingHandler(other).Handle(new GetWithholdingQuery("HQ", 2027, 3), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await new MissingTaxNumbersHandler(other).Handle(new MissingTaxNumbersQuery("HQ", null, null, null), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await new GetWithholdingHandler(other).Handle(new GetWithholdingQuery("BR", 2027, 3), Ct)).IsSuccess.ShouldBeTrue();
    }
}
