using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Dashboard;

/// <summary>One figure on the dashboard.</summary>
public sealed record DashboardTileDto(string Code, string TitleEn, string TitleAr, string Value, string? DrillTo);

/// <summary>The dashboard of the module. Counts only; the figures of a return arrive with T3.</summary>
public sealed record DashboardDto(DateTimeOffset GeneratedAt, IReadOnlyList<DashboardTileDto> Tiles);

public sealed record GetDashboardQuery : IQuery<Result<DashboardDto>>;

public sealed class GetDashboardHandler(IReadRepository<CompanyCopy> companies, IReadRepository<TaxCodeCopy> codes, IReadRepository<ReturnBox> boxes, TimeProvider clock)
    : IQueryHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public async ValueTask<Result<DashboardDto>> Handle(GetDashboardQuery query, CancellationToken ct)
    {
        var active = await companies.ListAsync(new ActiveCompaniesSpec(), ct);
        var withLayout = (await boxes.ListAsync(new AllBoxesSpec(), ct)).Select(b => b.CompanyCode).Distinct().ToHashSet();
        var activeCodes = (await codes.ListAsync(new TaxCodesSpec(true), ct)).Where(c => c.Kind != TaxCodeCopy.Withholding).Count();
        var withholding = (await codes.ListAsync(new TaxCodesSpec(true), ct)).Count(c => c.Kind == TaxCodeCopy.Withholding);
        string N(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new DashboardDto(clock.GetUtcNow(),
        [
            new("companies", "Companies", "الشركات", N(active.Count), "erp-tax/settings"),
            new("tax-codes", "VAT and exempt tax codes", "أكواد ضريبة القيمة المضافة والمعفاة", N(activeCodes), "erp-tax/settings"),
            new("withholding", "Withholding tax codes", "أكواد ضريبة الخصم والإضافة", N(withholding), "erp-tax/settings"),
            new("layouts", "Companies with a return layout", "شركات لها تخطيط للإقرار", N(active.Count(c => withLayout.Contains(c.Code))), "erp-tax/boxes"),
            new("no-layout", "Companies without a return layout", "شركات بلا تخطيط للإقرار", N(active.Count(c => !withLayout.Contains(c.Code))), "erp-tax/boxes")
        ]);
    }
}
