using Ardalis.Specification;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Tax.UnitTests;

public sealed class DashboardQuery
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private static GetDashboardHandler Handler(IEnumerable<CompanyCopy> companies, IEnumerable<TaxCodeCopy> codes, IEnumerable<ReturnBox> boxes)
    {
        var c = Substitute.For<IReadRepository<CompanyCopy>>();
        c.ListAsync(Arg.Any<ISpecification<CompanyCopy>>(), Arg.Any<CancellationToken>()).Returns([.. companies]);
        var t = Substitute.For<IReadRepository<TaxCodeCopy>>();
        t.ListAsync(Arg.Any<ISpecification<TaxCodeCopy>>(), Arg.Any<CancellationToken>()).Returns([.. codes]);
        var b = Substitute.For<IReadRepository<ReturnBox>>();
        b.ListAsync(Arg.Any<ISpecification<ReturnBox>>(), Arg.Any<CancellationToken>()).Returns([.. boxes]);
        return new GetDashboardHandler(c, t, b, new Clock());
    }

    [Fact]
    public async Task NothingMadeGivesFiveTilesAtZero()
    {
        var result = await Handler([], [], []).Handle(new GetDashboardQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Tiles.Select(t => (t.Code, t.Value)).ShouldBe([("companies", "0"), ("tax-codes", "0"), ("withholding", "0"), ("layouts", "0"), ("no-layout", "0")]);
        result.Value.GeneratedAt.ShouldBe(new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task ItCountsCompaniesWithAndWithoutALayoutAndTheKindsOfTaxCode()
    {
        var companies = new[] { CompanyCopy.Create("HQ", "A", "أ", "EGP", true, 1), CompanyCopy.Create("BR", "B", "ب", "EGP", true, 1) };
        var codes = new[]
        {
            TaxCodeCopy.Create("VAT14", "v", "v", "Vat", 14m, true, 1), TaxCodeCopy.Create("EX", "e", "e", "Exempt", 0m, true, 1), TaxCodeCopy.Create("WHT5", "w", "w", "Withholding", 5m, true, 1)
        };
        var boxes = new[] { ReturnBox.Create("HQ", "S-STD", "Standard", null, "sales", 10, ["VAT14"]) };

        var result = await Handler(companies, codes, boxes).Handle(new GetDashboardQuery(), CancellationToken.None);

        result.Value.Tiles.Select(t => (t.Code, t.Value)).ShouldBe([("companies", "2"), ("tax-codes", "2"), ("withholding", "1"), ("layouts", "1"), ("no-layout", "1")]);
    }
}
