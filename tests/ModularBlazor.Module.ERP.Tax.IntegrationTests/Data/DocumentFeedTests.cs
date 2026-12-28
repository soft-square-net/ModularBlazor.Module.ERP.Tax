using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.Infrastructure.Data;
using ModularBlazor.Module.ERP.Tax.UseCases;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;
using ModularBlazor.Module.ERP.Tax.UseCases.Documents;
using ModularBlazor.Module.ERP.Tax.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>Finance's posted events kept as copies, the lines the return cannot place, and the totals of the tax accounts, on a real PostgreSQL. Each test has a tenant of its own.</summary>
public sealed class DocumentFeedTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2027, 3, 10);

    private static IntegrationEnvelope Envelope<T>(string type, T data) =>
        new(Guid.NewGuid(), type, "feed", "test:" + Guid.NewGuid(), DateTimeOffset.UnixEpoch, "test", "erp-finance",
            System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    private static async Task SalesAsync(TaxDbContext c, SalesPosted e)
    {
        await new SalesPostedHandler(new EfRepository<TaxDocument>(c)).HandleAsync(Envelope(TaxEvents.SalesPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static async Task TaxAsync(TaxDbContext c, TaxPosted e)
    {
        await new TaxPostedHandler(new EfRepository<TaxDocument>(c)).HandleAsync(Envelope(TaxEvents.TaxPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static async Task JournalAsync(TaxDbContext c, JournalPosted e)
    {
        await new JournalPostedHandler(new EfRepository<PostedEntryMark>(c), new EfRepository<LedgerBalance>(c)).HandleAsync(Envelope(TaxEvents.JournalPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static SalesPosted Sale(string number, string? code, string kind = "invoice", DateOnly? date = null) =>
        new("hq", kind, number, date ?? Day, "c1", "JE-" + number, [new SalesPostedLine(1, code, 14m, 100m, 14m)], "Acme", "أكمي", "123");

    private static CompanyDirectory Directory(TaxDbContext c) => new(new EfRepository<CompanyCopy>(c), new CompanyCopyTests.NoCompanies());
    private static CompanyScopes Scopes(params string[] scopes) => new(new TestAccess(scopes.Length == 0 ? [AccessScope.Tenant] : scopes));

    private async Task<TaxDbContext> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(TaxCodeCopy.Create("VAT14", "VAT 14%", "ضريبة 14%", "Vat", 14m, true, 1));
        context.Add(TaxCodeCopy.Create("EXEMPT", "Exempt", "معفاة", "Exempt", 0m, true, 1));
        context.Add(TaxCodeCopy.Create("WHT5", "Withholding 5%", "خصم 5%", "Withholding", 5m, true, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static Task<Result<NotClassifiedListDto>> NotClassifiedAsync(TaxDbContext c, DateOnly? from = null, DateOnly? to = null, CompanyScopes? scopes = null) =>
        new NotClassifiedHandler(Directory(c), scopes ?? Scopes(), new EfRepository<TaxDocument>(c), new EfRepository<TaxCodeCopy>(c), new EfRepository<ReturnBox>(c))
            .Handle(new NotClassifiedQuery("HQ", from, to), Ct).AsTask();

    [Fact]
    public async Task ASalesEventMakesTheCopyWithItsLinesAndTheSameEventAgainChangesNothing()
    {
        await using var context = database.For("feed1");

        await SalesAsync(context, Sale("INV-1", "vat14"));
        await SalesAsync(context, Sale("INV-1", "other") with { Lines = [] });

        await using var read = database.For("feed1");
        var doc = await read.Documents.Include(d => d.Lines).SingleAsync(Ct);
        (doc.CompanyCode, doc.Kind, doc.Number, doc.Date, doc.PartyTaxNumber, doc.Side).ShouldBe(("HQ", "invoice", "INV-1", Day, "123", "sales"));
        doc.Lines.Select(l => (l.LineNumber, l.TaxCode, l.Rate, l.Net, l.Tax)).ShouldBe([(1, "VAT14", 14m, 100m, 14m)]);
    }

    [Fact]
    public async Task ATaxEventKeepsABillWithItsLinesAndAPaymentWithItsWithholding()
    {
        await using var context = database.For("feed2");

        await TaxAsync(context, new TaxPosted("HQ", "bill", "B-1", Day, "S1", "Supplier", null, "777", "JE-B1", [new TaxPostedLine(1, null, 0m, 50m, 0m), new TaxPostedLine(2, "VAT14", 14m, 100m, 14m)], null));
        await TaxAsync(context, new TaxPosted("HQ", "payment", "PAY-1", Day, "S1", "Supplier", null, "777", "JE-P1", [], new TaxPostedWithholding("wht5", 5m, 1000m, 50m)));

        await using var read = database.For("feed2");
        var docs = await read.Documents.Include(d => d.Lines).OrderBy(d => d.Number).ToListAsync(Ct);
        docs.Select(d => (d.Kind, d.Lines.Count, d.WithholdingCode, d.WithholdingAmount)).ShouldBe([("bill", 2, null, 0m), ("payment", 0, "WHT5", 50m)]);
    }

    private static async Task ExpenseAsync(TaxDbContext c, ExpenseTaxPosted e)
    {
        await new ExpenseTaxPostedHandler(new EfRepository<TaxDocument>(c)).HandleAsync(Envelope(TaxEvents.ExpenseTaxPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task AnExpenseTaxEventKeepsAPurchasesDocumentOnceWithTheRateWorkedOut()
    {
        await using var context = database.For("feedexp");
        var claim = new ExpenseTaxPosted("HQ", "expense-claim", "EX-000001", Day, "E-001", "EGP", "JE-9", 1,
            [new ExpenseTaxLine(1, "VAT14", "TRAVEL", "100-200", 100m, 14m), new ExpenseTaxLine(2, null, "FUEL", "100-200", 50m, 7m)]);

        await ExpenseAsync(context, claim);
        await ExpenseAsync(context, claim with { Replayed = true });   // a replay
        await ExpenseAsync(context, new ExpenseTaxPosted("HQ", "petty-cash", "CASH-1-0002", Day, "E-001", "EGP", "JE-10", 1,
            [new ExpenseTaxLine(1, "VAT14", "TRAVEL", "111", 100m, 14m), new ExpenseTaxLine(2, "VAT14", "TRAVEL", "222", 100m, 14m)]));
        await ExpenseAsync(context, new ExpenseTaxPosted("HQ", "journal", "X", Day, "E-001", "EGP", "JE-11", 1, [new ExpenseTaxLine(1, "VAT14", "TRAVEL", null, 1m, 0m)]));   // not a kind of this module

        await using var read = database.For("feedexp");
        var docs = await read.Documents.Include(d => d.Lines).OrderBy(d => d.Number).ToListAsync(Ct);
        docs.Select(d => (d.Kind, d.Number, d.Side, d.PartyCode, d.PartyTaxNumber, d.EntryNumber)).ToArray()
            .ShouldBe([("petty-cash", "CASH-1-0002", "purchases", "E-001", null, "JE-10"), ("expense-claim", "EX-000001", "purchases", "E-001", "100-200", "JE-9")]);
        docs[1].Lines.Select(l => (l.LineNumber, l.TaxCode, l.Rate, l.Net, l.Tax)).ToArray().ShouldBe([(1, "VAT14", 14m, 100m, 14m), (2, null, 14m, 50m, 7m)]);
    }

    [Fact]
    public async Task AJournalEventAddsToTheMonthTotalsOnceAndTwoLinesOfOneAccountAreSummed()
    {
        await using var context = database.For("feed3");
        var entry = new JournalPosted("HQ", "JE-1", Day, [new JournalPostedLine("2301", 0m, 14m), new JournalPostedLine("2301", 0m, 6m), new JournalPostedLine("1100", 120m, 0m)]);

        await JournalAsync(context, entry);
        await JournalAsync(context, entry);
        await JournalAsync(context, new JournalPosted("HQ", "JE-2", Day.AddDays(25), [new JournalPostedLine("2301", 5m, 0m)]));

        await using var read = database.For("feed3");
        var rows = await read.LedgerBalances.Where(b => b.Account == "2301").OrderBy(b => b.Month).ToListAsync(Ct);
        rows.Select(b => (b.Year, b.Month, b.Debit, b.Credit)).ShouldBe([(2027, 3, 0m, 20m), (2027, 4, 5m, 0m)]);
        (await read.PostedEntries.CountAsync(Ct)).ShouldBe(2);
    }

    [Fact]
    public async Task TheNotClassifiedListNamesTheReasonOfEachLine()
    {
        await using var context = await TenantAsync("nc1");
        await SalesAsync(context, Sale("INV-1", "vat14"));            // placed
        await SalesAsync(context, Sale("INV-2", null));               // no code
        await SalesAsync(context, Sale("INV-3", "zzz"));              // not known
        await SalesAsync(context, Sale("INV-4", "wht5"));             // a withholding code is not a box code
        await SalesAsync(context, Sale("INV-5", "exempt"));           // known, but no box holds it
        await TaxAsync(context, new TaxPosted("HQ", "payment", "PAY-1", Day, "S1", null, null, null, "JE-P", [], new TaxPostedWithholding("WHT5", 5m, 100m, 5m)));
        context.Add(ReturnBox.Create("HQ", "S-STD", "Standard", null, "sales", 10, ["VAT14"]));
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();

        var result = await NotClassifiedAsync(context);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.Select(i => (i.Number, i.Reason)).ShouldBe([("INV-2", "no-code"), ("INV-3", "unknown-code"), ("INV-4", "unknown-code"), ("INV-5", "no-box")]);
        (result.Value.Total, result.Value.Truncated).ShouldBe((4, false));
    }

    [Fact]
    public async Task WithoutALayoutOnlyMissingAndUnknownCodesAreListedAndTheDatesFilter()
    {
        await using var context = await TenantAsync("nc2");
        await SalesAsync(context, Sale("INV-1", "vat14"));
        await SalesAsync(context, Sale("INV-2", null, date: new DateOnly(2027, 2, 5)));
        await SalesAsync(context, Sale("INV-3", null, date: new DateOnly(2027, 3, 20)));

        (await NotClassifiedAsync(context)).Value.Items.Select(i => i.Number).ShouldBe(["INV-2", "INV-3"]);
        (await NotClassifiedAsync(context, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31))).Value.Items.Select(i => i.Number).ShouldBe(["INV-3"]);
        (await NotClassifiedAsync(context, new DateOnly(2027, 4, 1), new DateOnly(2027, 3, 1))).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task TheNotClassifiedListIsForTheCompaniesTheCallerMayOpen()
    {
        await using var context = await TenantAsync("nc3");

        (await NotClassifiedAsync(context, scopes: Scopes("company:BR"))).Status.ShouldBe(ResultStatus.Forbidden);
        (await NotClassifiedAsync(context, scopes: Scopes("company:HQ"))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ControlAccountsAreSetChangedDeletedAndTheLedgerShowsOnlyThem()
    {
        await using var context = await TenantAsync("led1");
        var set = new SetControlAccountHandler(Directory(context), Scopes(), new EfRepository<ControlAccount>(context));
        await JournalAsync(context, new JournalPosted("HQ", "JE-1", Day, [new JournalPostedLine("2301", 0m, 14m), new JournalPostedLine("1100", 114m, 0m)]));
        await JournalAsync(context, new JournalPosted("HQ", "JE-2", Day.AddMonths(1), [new JournalPostedLine("2301", 4m, 0m)]));

        (await set.Handle(new SetControlAccountCommand("HQ", new ControlAccountInput("2301", "output-vat")), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
        (await set.Handle(new SetControlAccountCommand("HQ", new ControlAccountInput("2301", "input-vat")), Ct)).Value.Role.ShouldBe("input-vat");
        await context.SaveChangesAsync(Ct);
        await Should.ThrowAsync<DomainException>(async () => await set.Handle(new SetControlAccountCommand("HQ", new ControlAccountInput("2302", "nonsense")), Ct));

        var ledger = await new LedgerHandler(Directory(context), Scopes(), new EfRepository<ControlAccount>(context), new EfRepository<LedgerBalance>(context)).Handle(new LedgerQuery("HQ", 2027), Ct);

        var row = ledger.Value.Rows.ShouldHaveSingleItem();
        (row.Account, row.Role, row.TotalDebit, row.TotalCredit, row.Months.Count).ShouldBe(("2301", "input-vat", 4m, 14m, 12));
        (row.Months[2].Credit, row.Months[3].Debit).ShouldBe((14m, 4m));

        var delete = new DeleteControlAccountHandler(Directory(context), Scopes(), new EfRepository<ControlAccount>(context));
        (await delete.Handle(new DeleteControlAccountCommand("HQ", "9999"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        (await delete.Handle(new DeleteControlAccountCommand("HQ", "2301"), Ct)).IsSuccess.ShouldBeTrue();
        await using var read = database.For("led1");
        (await read.ControlAccounts.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TaxAccountsAreWrittenOnlyByAWriterOfTheCompany()
    {
        await using var context = await TenantAsync("led2");
        var set = new SetControlAccountHandler(Directory(context), Scopes("company:BR"), new EfRepository<ControlAccount>(context));

        (await set.Handle(new SetControlAccountCommand("HQ", new ControlAccountInput("2301", "output-vat")), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
    }
}
