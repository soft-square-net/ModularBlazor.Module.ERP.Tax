using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.Infrastructure.Data;
using ModularBlazor.Module.ERP.Tax.UseCases;
using ModularBlazor.Module.ERP.Tax.UseCases.Boxes;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;
using ModularBlazor.Module.ERP.Tax.UseCases.Dashboard;
using ModularBlazor.Module.ERP.Tax.UseCases.Settings;
using ModularBlazor.Module.ERP.Tax.UseCases.TaxCodes;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>Tax codes, settings and the return layout on a real PostgreSQL built by the module's migrations. Each test uses a tenant of its own.</summary>
public sealed class TaxSetupTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private async Task<TaxDbContext> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(CompanyCopy.Create("BR", "Branch", "الفرع", "EGP", true, 1));
        context.Add(TaxCodeCopy.Create("VAT14", "VAT 14%", "ضريبة 14%", "Vat", 14m, true, 1));
        context.Add(TaxCodeCopy.Create("VAT0", "Zero rated", "صفر", "Vat", 0m, true, 1));
        context.Add(TaxCodeCopy.Create("EXEMPT", "Exempt", "معفاة", "Exempt", 0m, true, 1));
        context.Add(TaxCodeCopy.Create("WHT5", "Withholding 5%", "خصم 5%", "Withholding", 5m, true, 1));
        context.Add(TaxCodeCopy.Create("OLD", "Old rate", "قديم", "Vat", 10m, false, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CompanyDirectory Directory(TaxDbContext c) => new(new EfRepository<CompanyCopy>(c), new CompanyCopyTests.NoCompanies());
    private static CompanyScopes Scopes(params string[] scopes) => new(new TestAccess(scopes.Length == 0 ? [AccessScope.Tenant] : scopes));

    private static Task<Result<SettingsDto>> SaveAsync(TaxDbContext c, string company, string frequency, int day, int? version, CompanyScopes? scopes = null) =>
        new SaveSettingsHandler(Directory(c), new EfRepository<TaxSettings>(c), scopes ?? Scopes()).Handle(new SaveSettingsCommand(company, new SettingsInput(frequency, day, version)), Ct).AsTask();

    private static Task<Result<BoxDto>> CreateBoxAsync(TaxDbContext c, string company, BoxInput input, CompanyScopes? scopes = null) =>
        new CreateBoxHandler(Directory(c), scopes ?? Scopes(), new EfRepository<ReturnBox>(c), new EfRepository<TaxCodeCopy>(c)).Handle(new CreateBoxCommand(company, input), Ct).AsTask();

    private static BoxInput Box(string? code, string side = "sales", params string[] codes) => new(code, code + " box", null, side, 10, codes, true);

    private static IntegrationEnvelope Envelope(TaxCodeChanged code) =>
        new(Guid.NewGuid(), TaxEvents.TaxCodeChanged, "code", "tax-code:" + code.Code, DateTimeOffset.UnixEpoch, "test", "erp-masterdata",
            System.Text.Json.JsonSerializer.SerializeToElement(code, IntegrationEnvelope.JsonOptions));

    private static async Task HearAsync(TaxDbContext context, TaxCodeChanged code)
    {
        await new TaxCodeChangedHandler(new EfRepository<TaxCodeCopy>(context)).HandleAsync(Envelope(code), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task ATaxCodeEventMakesTheCopyAndALaterOneReplacesItButAnOlderOneDoesNot()
    {
        await using var context = database.For("code1");

        await HearAsync(context, new TaxCodeChanged("vat14", "VAT 14%", "ضريبة", "Vat", 14m, true, 2));
        await HearAsync(context, new TaxCodeChanged("VAT14", "VAT 15%", "ضريبة", "Vat", 15m, true, 3));
        await HearAsync(context, new TaxCodeChanged("VAT14", "Old", "قديم", "Vat", 1m, false, 1));

        await using var read = database.For("code1");
        var copy = await read.TaxCodes.SingleAsync(Ct);
        (copy.Code, copy.NameEn, copy.Rate, copy.IsActive, copy.SourceVersion).ShouldBe(("VAT14", "VAT 15%", 15m, true, 3));
    }

    [Fact]
    public async Task SettingsDefaultToMonthlyAndTheFirstSaveTakesNoVersion()
    {
        await using var context = await TenantAsync("set1");
        var list = await new ListSettingsHandler(new EfRepository<CompanyCopy>(context), new EfRepository<TaxSettings>(context), Scopes()).Handle(new ListSettingsQuery(), Ct);
        list.Value.Select(s => (s.CompanyCode, s.Frequency, s.DueDay, s.IsDefault)).ShouldBe([("BR", "monthly", 31, true), ("HQ", "monthly", 31, true)], ignoreOrder: true);

        var first = await SaveAsync(context, "hq", "quarterly", 15, null);

        first.IsSuccess.ShouldBeTrue();
        (first.Value.Frequency, first.Value.DueDay, first.Value.IsDefault, first.Value.Version).ShouldBe(("quarterly", 15, false, 0));
    }

    [Fact]
    public async Task ALaterSaveNeedsTheVersionReadAndABadValueIsRefused()
    {
        await using var context = await TenantAsync("set2");
        await SaveAsync(context, "HQ", "monthly", 20, null);
        context.ChangeTracker.Clear();

        (await SaveAsync(context, "HQ", "quarterly", 10, null)).IsSuccess.ShouldBeFalse();
        context.ChangeTracker.Clear();
        var saved = await SaveAsync(context, "HQ", "quarterly", 10, 0);
        saved.IsSuccess.ShouldBeTrue();
        saved.Value.Version.ShouldBe(1);
        context.ChangeTracker.Clear();
        await Should.ThrowAsync<DomainException>(async () => await SaveAsync(context, "HQ", "weekly", 10, 1));
    }

    [Fact]
    public async Task SettingsAreSeenAndChangedOnlyForTheCompaniesTheCallerMayOpen()
    {
        await using var context = await TenantAsync("set3");
        var onlyHq = Scopes("company:HQ");

        var list = await new ListSettingsHandler(new EfRepository<CompanyCopy>(context), new EfRepository<TaxSettings>(context), onlyHq).Handle(new ListSettingsQuery(), Ct);
        list.Value.Select(s => s.CompanyCode).ShouldBe(["HQ"]);
        (await SaveAsync(context, "BR", "monthly", 10, null, onlyHq)).Status.ShouldBe(ResultStatus.Forbidden);
        (await SaveAsync(context, "HQ", "monthly", 10, null, onlyHq)).IsSuccess.ShouldBeTrue();
        (await SaveAsync(context, "ZZ", "monthly", 10, null)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ABoxHoldsKnownVatOrExemptCodesAndTheSameCodeCannotBeInTwoBoxesOfASide()
    {
        await using var context = await TenantAsync("box1");

        var made = await CreateBoxAsync(context, "HQ", Box("S-STD", "sales", "vat14"));
        made.IsSuccess.ShouldBeTrue();
        made.Value.CompanyCode.ShouldBe("HQ");
        made.Value.TaxCodes.ShouldBe(["VAT14"]);

        (await CreateBoxAsync(context, "HQ", Box("S-STD", "sales"))).IsSuccess.ShouldBeFalse();
        (await CreateBoxAsync(context, "HQ", Box("S-2", "sales", "VAT14"))).IsSuccess.ShouldBeFalse();
        (await CreateBoxAsync(context, "HQ", Box("P-STD", "purchases", "VAT14"))).IsSuccess.ShouldBeTrue();      // the other side is free
        (await CreateBoxAsync(context, "HQ", Box("S-W", "sales", "WHT5"))).IsSuccess.ShouldBeFalse();            // withholding has its own summary
        (await CreateBoxAsync(context, "HQ", Box("S-X", "sales", "NOPE"))).IsSuccess.ShouldBeFalse();
        (await CreateBoxAsync(context, "HQ", Box("S-O", "sales", "OLD"))).IsSuccess.ShouldBeFalse();             // switched off
        (await CreateBoxAsync(context, "BR", Box("S-STD", "sales", "VAT14"))).IsSuccess.ShouldBeTrue();          // another company has its own layout
    }

    [Fact]
    public async Task UpdatingABoxNeedsItsVersionAndCannotTakeACodeOfAnotherBox()
    {
        await using var context = await TenantAsync("box2");
        await CreateBoxAsync(context, "HQ", Box("S-STD", "sales", "VAT14"));
        await CreateBoxAsync(context, "HQ", Box("S-ZERO", "sales", "VAT0"));
        context.ChangeTracker.Clear();
        var update = new UpdateBoxHandler(Directory(context), Scopes(), new EfRepository<ReturnBox>(context), new EfRepository<TaxCodeCopy>(context));

        (await update.Handle(new UpdateBoxCommand("HQ", "S-ZERO", 5, Box(null, "sales", "VAT0")), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await update.Handle(new UpdateBoxCommand("HQ", "S-ZERO", 0, Box(null, "sales", "VAT14")), Ct)).IsSuccess.ShouldBeFalse();
        context.ChangeTracker.Clear();
        var moved = await update.Handle(new UpdateBoxCommand("HQ", "S-ZERO", 0, new(null, "Zero", null, "sales", 20, ["VAT0", "EXEMPT"], true)), Ct);

        moved.IsSuccess.ShouldBeTrue();
        moved.Value.TaxCodes.OrderBy(c => c, StringComparer.Ordinal).ShouldBe(["EXEMPT", "VAT0"]);
        (moved.Value.Version, moved.Value.SortOrder).ShouldBe((1, 20));
        (await update.Handle(new UpdateBoxCommand("HQ", "NOPE", 0, Box(null, "sales")), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ABoxCanBeDeletedOnlyByAWriterOfThatCompany()
    {
        await using var context = await TenantAsync("box3");
        await CreateBoxAsync(context, "HQ", Box("S-STD", "sales", "VAT14"));
        context.ChangeTracker.Clear();
        var forBr = new DeleteBoxHandler(Directory(context), Scopes("company:BR"), new EfRepository<ReturnBox>(context));
        var forHq = new DeleteBoxHandler(Directory(context), Scopes("company:HQ"), new EfRepository<ReturnBox>(context));

        (await forBr.Handle(new DeleteBoxCommand("HQ", "S-STD"), Ct)).Status.ShouldBe(ResultStatus.Forbidden);
        (await forHq.Handle(new DeleteBoxCommand("HQ", "NOPE"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        (await forHq.Handle(new DeleteBoxCommand("HQ", "S-STD"), Ct)).IsSuccess.ShouldBeTrue();

        await using var read = database.For("box3");
        (await read.Boxes.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TheStandardLayoutPlacesTheKnownCodesOnBothSidesAndIsMadeOnce()
    {
        await using var context = await TenantAsync("box4");
        var start = new StartLayoutHandler(Directory(context), Scopes(), new EfRepository<ReturnBox>(context), new EfRepository<TaxCodeCopy>(context));

        var made = await start.Handle(new StartLayoutCommand("HQ"), Ct);

        made.IsSuccess.ShouldBeTrue();
        made.Value.Select(b => (b.Code, string.Join("+", b.TaxCodes))).ShouldBe(
        [
            ("S-STD", "VAT14"), ("S-ZERO", "VAT0"), ("S-EXEMPT", "EXEMPT"), ("P-STD", "VAT14"), ("P-ZERO", "VAT0"), ("P-EXEMPT", "EXEMPT")
        ], ignoreOrder: true);
        context.ChangeTracker.Clear();
        (await start.Handle(new StartLayoutCommand("HQ"), Ct)).IsSuccess.ShouldBeFalse();
        await using var read = database.For("box4");
        (await new ListBoxesHandler(Directory(read), Scopes(), new EfRepository<ReturnBox>(read)).Handle(new ListBoxesQuery("HQ"), Ct)).Value.Count.ShouldBe(6);
    }

    [Fact]
    public async Task TheDashboardCountsCompaniesCodesAndLayouts()
    {
        await using var context = await TenantAsync("dash1");
        await CreateBoxAsync(context, "HQ", Box("S-STD", "sales", "VAT14"));
        await using var read = database.For("dash1");

        var result = await new GetDashboardHandler(new EfRepository<CompanyCopy>(read), new EfRepository<TaxCodeCopy>(read), new EfRepository<ReturnBox>(read), new Clock()).Handle(new GetDashboardQuery(), Ct);

        result.Value.Tiles.Select(t => (t.Code, t.Value)).ShouldBe([("companies", "2"), ("tax-codes", "3"), ("withholding", "1"), ("layouts", "1"), ("no-layout", "1")]);
    }

    [Fact]
    public async Task TenantsDoNotSeeEachOthersTaxCodes()
    {
        await using (await TenantAsync("code-a")) { }
        await using var b = database.For("code-b");
        (await b.TaxCodes.CountAsync(Ct)).ShouldBe(0);
    }
}
