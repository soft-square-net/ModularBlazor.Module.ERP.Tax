using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.SharedKernel;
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

/// <summary>Filing and amending a VAT return: the frozen snapshot, the history, the carry forward between filed periods, the Excel file and the event, on a real PostgreSQL.</summary>
public sealed class FilingTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static TaxDocument Doc(string kind, string number, DateOnly date, decimal net, decimal tax) =>
        TaxDocument.Create("HQ", kind, number, date, "P1", "Party", "طرف", "555", "JE-" + number, [new TaxDocumentLine(1, "VAT14", 14m, net, tax)]);

    private async Task<TaxDbContext> TenantAsync(string tenant)
    {
        var c = database.For(tenant);
        c.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        c.Add(CompanyCopy.Create("BR", "Branch", "الفرع", "EGP", true, 1));
        c.Add(TaxCodeCopy.Create("VAT14", "VAT 14%", "ضريبة 14%", "Vat", 14m, true, 1));
        c.Add(ReturnBox.Create("HQ", "S-STD", "Standard sales", null, "sales", 10, ["VAT14"]));
        c.Add(ReturnBox.Create("HQ", "P-STD", "Standard purchases", null, "purchases", 10, ["VAT14"]));
        c.Add(Doc("invoice", "I1", new DateOnly(2027, 3, 5), 1000m, 140m));
        c.Add(Doc("bill", "B1", new DateOnly(2027, 3, 8), 500m, 70m));
        c.Add(Doc("bill", "B2", new DateOnly(2027, 4, 8), 2000m, 280m));   // April: more input than output, so 280 is carried forward
        await c.SaveChangesAsync(Ct);
        return c;
    }

    private sealed record Parts(ReturnLoader Loader, ReturnBuilder Builder, ReturnFiler Filer, GetReturnHandler Get, RecordingEvents Events);

    private static Parts Build(TaxDbContext c, RecordingEvents? events = null, string[]? scopes = null, string user = "ann")
    {
        events ??= new RecordingEvents();
        var access = new TestAccess(scopes ?? [AccessScope.Tenant]) { User = user };
        var loader = new ReturnLoader(new CompanyDirectory(new EfRepository<CompanyCopy>(c), new CompanyCopyTests.NoCompanies()), new CompanyScopes(access), new EfRepository<TaxSettings>(c),
            new EfRepository<ReturnBox>(c), new EfRepository<TaxDocument>(c), new EfRepository<TaxCodeCopy>(c), new EfRepository<FiledReturn>(c));
        var builder = new ReturnBuilder(new EfRepository<ControlAccount>(c), new EfRepository<LedgerBalance>(c));
        var filer = new ReturnFiler(loader, builder, new EfRepository<FiledReturn>(c), events, access, TimeProvider.System);
        return new Parts(loader, builder, filer, new GetReturnHandler(loader, builder, new EfRepository<FiledReturn>(c)), events);
    }

    [Fact]
    public async Task FilingFreezesTheReturnAndTellsReportingOnce()
    {
        await using var c = await TenantAsync("fil1");
        var p = Build(c);

        var r = await new FileReturnHandler(p.Filer).Handle(new FileReturnCommand("hq", 2027, 3, " AUTH-1 "), Ct);

        r.IsSuccess.ShouldBeTrue();
        (r.Value.Status, r.Value.Revision, r.Value.Reference, r.Value.FiledBy, r.Value.Output, r.Value.Input, r.Value.Payable).ShouldBe(("filed", 1, "AUTH-1", "ann", 140m, 70m, 70m));
        var sent = p.Events.Filed.ShouldHaveSingleItem();
        (sent.CompanyCode, sent.Year, sent.Period, sent.Revision, sent.Status, sent.Payable).ShouldBe(("HQ", 2027, 3, 1, "filed", 70m));
        p.Events.Sent.Single().Subject.ShouldBe("return-filed:HQ:2027:3:1");
    }

    [Fact]
    public async Task AFiledReturnIsReadBackAsFiledEvenWhenDocumentsChangeAndTheLiveFiguresShowTheDifference()
    {
        await using var c = await TenantAsync("fil2");
        var p = Build(c);
        await new FileReturnHandler(p.Filer).Handle(new FileReturnCommand("HQ", 2027, 3, "AUTH-1"), Ct);
        c.Add(Doc("invoice", "I9", new DateOnly(2027, 3, 25), 100m, 14m));   // posted late
        await c.SaveChangesAsync(Ct);

        var got = (await p.Get.Handle(new GetReturnQuery("HQ", 2027, 3), Ct)).Value;
        var lines = await new ReturnDocumentsHandler(p.Loader, new EfRepository<FiledReturn>(c)).Handle(new ReturnDocumentsQuery("HQ", 2027, 3, null), Ct);

        (got.Status, got.Output, got.Documents, got.Boxes.Single(b => b.Code == "S-STD").Documents).ShouldBe(("filed", 140m, 2, 1));
        got.Live.ShouldNotBeNull().ShouldSatisfyAllConditions(l => l.Differs.ShouldBeTrue(), l => l.Output.ShouldBe(154m));
        lines.Value.Items.Select(i => i.Number).ShouldBe(["I1", "B1"]);   // no I9: the lines are the filed ones
        lines.Value.Revision.ShouldBe(1);
    }

    [Fact]
    public async Task FilingTwiceAndAmendingWhatWasNeverFiledAreRefusedAndAnAmendmentNeedsAReasonAndAChange()
    {
        await using var c = await TenantAsync("fil3");
        var p = Build(c);
        var file = new FileReturnHandler(p.Filer);
        var amend = new AmendReturnHandler(p.Filer);

        (await amend.Handle(new AmendReturnCommand("HQ", 2027, 3, "A2", "late invoice"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await file.Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct)).IsSuccess.ShouldBeTrue();
        (await file.Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await amend.Handle(new AmendReturnCommand("HQ", 2027, 3, "A2", "nothing changed"), Ct)).Status.ShouldBe(ResultStatus.Invalid);

        c.Add(Doc("invoice", "I9", new DateOnly(2027, 3, 25), 100m, 14m));
        await c.SaveChangesAsync(Ct);
        await Should.ThrowAsync<DomainException>(async () => await amend.Handle(new AmendReturnCommand("HQ", 2027, 3, "A2", "  "), Ct));
        await Should.ThrowAsync<DomainException>(async () => await file.Handle(new FileReturnCommand("HQ", 2027, 4, " "), Ct));
    }

    [Fact]
    public async Task AnAmendmentIsANewRevisionWithItsReasonAndTheHistoryKeepsEveryOne()
    {
        await using var c = await TenantAsync("fil4");
        var p = Build(c);
        await new FileReturnHandler(p.Filer).Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct);
        c.Add(Doc("invoice", "I9", new DateOnly(2027, 3, 25), 100m, 14m));
        await c.SaveChangesAsync(Ct);

        var amended = await new AmendReturnHandler(Build(c, p.Events, user: "bob").Filer).Handle(new AmendReturnCommand("HQ", 2027, 3, "A2", "Late invoice I9"), Ct);

        amended.IsSuccess.ShouldBeTrue();
        (amended.Value.Status, amended.Value.Revision, amended.Value.Reason, amended.Value.Output, amended.Value.Live!.Differs).ShouldBe(("amended", 2, "Late invoice I9", 154m, false));
        (amended.Value.Difference!.Output, amended.Value.Difference.Payable).ShouldBe((14m, 14m));
        var history = (await new ReturnHistoryHandler(p.Loader).Handle(new ReturnHistoryQuery("HQ", 2027, 3), Ct)).Value;
        history.Revisions.Select(h => (h.Revision, h.Status, h.Reference, h.FiledBy, h.Output)).ShouldBe([(1, "filed", "A1", "ann", 140m), (2, "amended", "A2", "bob", 154m)]);
        (await p.Get.Handle(new GetReturnQuery("HQ", 2027, 3, 1), Ct)).Value.Output.ShouldBe(140m);   // the first revision as it was
        (await p.Get.Handle(new GetReturnQuery("HQ", 2027, 3, 7), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        p.Events.Filed.Select(f => (f.Revision, f.Status, f.Output)).ShouldBe([(1, "filed", 140m), (2, "amended", 154m)]);
    }

    [Fact]
    public async Task APeriodCannotBeFiledBeforeAnEarlierOneWithDocumentsAndAFiledPeriodPassesOnWhatItWasFiledWith()
    {
        await using var c = await TenantAsync("fil5");
        var p = Build(c);
        var file = new FileReturnHandler(p.Filer);

        (await file.Handle(new FileReturnCommand("HQ", 2027, 4, "A4"), Ct)).Status.ShouldBe(ResultStatus.Conflict);   // March has documents and is not filed
        (await file.Handle(new FileReturnCommand("HQ", 2027, 3, "A3"), Ct)).IsSuccess.ShouldBeTrue();
        var april = await file.Handle(new FileReturnCommand("HQ", 2027, 4, "A4"), Ct);
        april.Value.ShouldSatisfyAllConditions(a => a.CarriedOut.ShouldBe(280m), a => a.CarriedIn.ShouldBe(0m));   // March paid 70, nothing carried
        var list = (await new ListReturnsHandler(p.Loader).Handle(new ListReturnsQuery("HQ", 2027), Ct)).Value;
        list.Rows.Take(5).Select(r => (r.Period, r.Status, r.Revision)).ShouldBe([(1, "draft", 0), (2, "draft", 0), (3, "filed", 1), (4, "filed", 1), (5, "draft", 0)]);
        list.Rows[4].CarriedIn.ShouldBe(280m);

        // A late change in March does not move what April was filed with.
        c.Add(Doc("bill", "B3", new DateOnly(2027, 3, 29), 10000m, 1400m));
        await c.SaveChangesAsync(Ct);
        (await new ListReturnsHandler(Build(c).Loader).Handle(new ListReturnsQuery("HQ", 2027), Ct)).Value.Rows[4].CarriedIn.ShouldBe(280m);
    }

    [Fact]
    public async Task FilingNeedsALayoutAndTheRightToFileTheCompany()
    {
        await using var c = await TenantAsync("fil6");
        var other = Build(c, scopes: ["company:BR"]);

        (await new FileReturnHandler(other.Filer).Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await new FileReturnHandler(other.Filer).Handle(new FileReturnCommand("BR", 2027, 3, "A1"), Ct)).Status.ShouldBe(ResultStatus.Invalid);   // BR has no layout
        (await new FileReturnHandler(other.Filer).Handle(new FileReturnCommand("HQ", 2027, 13, "A1"), Ct)).Status.ShouldBeOneOf(ResultStatus.Forbidden, ResultStatus.Invalid);
    }

    [Fact]
    public async Task ExportGivesAWorkbookOfTheReturnAsFiledInEitherLanguage()
    {
        await using var c = await TenantAsync("fil7");
        var p = Build(c);
        var export = new ExportReturnHandler(p.Loader, p.Get, new ReturnDocumentsHandler(p.Loader, new EfRepository<FiledReturn>(c)));

        var draft = await export.Handle(new ExportReturnQuery("HQ", 2027, 3, null, false), Ct);
        await new FileReturnHandler(p.Filer).Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct);
        var filed = await export.Handle(new ExportReturnQuery("HQ", 2027, 3, null, true), Ct);

        draft.Value.FileName.ShouldBe("vat-HQ-2027-03-draft.xlsx");
        filed.Value.FileName.ShouldBe("vat-HQ-2027-03-r1.xlsx");
        filed.Value.Content.Take(2).ShouldBe([(byte)'P', (byte)'K']);   // a zip, as every .xlsx is
        (await export.Handle(new ExportReturnQuery("BR", 2027, 3, null, false), Ct)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ReplaySendsEveryRevisionAgainAsItWasSent()
    {
        await using var c = await TenantAsync("fil8");
        var p = Build(c);
        await new FileReturnHandler(p.Filer).Handle(new FileReturnCommand("HQ", 2027, 3, "A1"), Ct);
        c.Add(Doc("invoice", "I9", new DateOnly(2027, 3, 25), 100m, 14m));
        await c.SaveChangesAsync(Ct);
        await new AmendReturnHandler(p.Filer).Handle(new AmendReturnCommand("HQ", 2027, 3, "A2", "Late invoice"), Ct);
        var replayed = new RecordingEvents();

        var r = await new ReplayReturnsHandler(new EfRepository<FiledReturn>(c), replayed).Handle(new ReplayReturnsCommand(), Ct);

        r.Value.Returns.ShouldBe(2);
        replayed.Filed.ShouldBe(p.Events.Filed);   // the same events, versions included
        replayed.Sent.Select(s => s.Subject).ShouldBe(p.Events.Sent.Select(s => s.Subject));
    }
}
