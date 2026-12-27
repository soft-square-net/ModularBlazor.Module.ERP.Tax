using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Boxes;

public sealed record BoxDto(int Id, string CompanyCode, string Code, string NameEn, string NameAr, string Side, int SortOrder, bool IsActive, IReadOnlyList<string> TaxCodes, int Version);

/// <param name="Code">Only when making a box; it never changes.</param>
public sealed record BoxInput(string? Code, string? NameEn, string? NameAr, string? Side, int SortOrder, IReadOnlyList<string>? TaxCodes, bool IsActive);

internal static class BoxDtos
{
    public static BoxDto Of(ReturnBox b) =>
        new(b.Id, b.CompanyCode, b.Code, b.NameEn, b.NameAr, b.Side, b.SortOrder, b.IsActive, [.. b.Codes.Select(c => c.TaxCode).OrderBy(c => c, StringComparer.Ordinal)], b.Version);

    /// <summary>The company, found and readable or writable by the caller for <paramref name="permission"/>.</summary>
    public static async Task<Result<CompanyCopy>> CompanyAsync(CompanyDirectory companies, CompanyScopes scopes, string permission, string code, CancellationToken ct)
    {
        var found = await companies.FindAsync(code, ct);
        if (!found.IsSuccess) return found;
        return await scopes.HoldsAsync(permission, found.Value.Code, ct) ? found : Result<CompanyCopy>.Forbidden($"You have no access to the tax layout of {found.Value.Code}.");
    }

    /// <summary>The tax codes of a box must be known VAT or exempt codes, switched on, and not already in another active box of the same side.</summary>
    public static async Task<string?> CheckCodesAsync(IReadRepository<TaxCodeCopy> codes, IEnumerable<ReturnBox> others, string side, string? boxCode, IEnumerable<string> wanted, bool active, CancellationToken ct)
    {
        foreach (var code in wanted.Select(Rules.PartyCode).Where(c => c.Length > 0).Distinct())
        {
            var copy = await codes.FirstOrDefaultAsync(new TaxCodeByCodeSpec(code), ct);
            if (copy is null) return $"There is no tax code {code}.";
            if (copy.Kind == TaxCodeCopy.Withholding) return $"{code} is a withholding code; withholding has its own summary, not a box.";
            if (active && !copy.IsActive) return $"The tax code {code} is switched off.";
            if (active && others.FirstOrDefault(b => b.IsActive && b.Side == side && b.Code != boxCode && b.Has(code)) is { } clash)
                return $"{code} is already in the box {clash.Code} on the {side} side.";
        }
        return null;
    }
}

public sealed record ListBoxesQuery(string Company) : IQuery<Result<IReadOnlyList<BoxDto>>>;

public sealed class ListBoxesHandler(CompanyDirectory companies, CompanyScopes scopes, IReadRepository<ReturnBox> boxes) : IQueryHandler<ListBoxesQuery, Result<IReadOnlyList<BoxDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BoxDto>>> Handle(ListBoxesQuery query, CancellationToken ct)
    {
        var company = await BoxDtos.CompanyAsync(companies, scopes, TaxPermissions.BoxesRead, query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<BoxDto>>();
        return Result<IReadOnlyList<BoxDto>>.Success([.. (await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct)).Select(BoxDtos.Of)]);
    }
}

public sealed record CreateBoxCommand(string Company, BoxInput Input) : ICommand<Result<BoxDto>>;

public sealed class CreateBoxHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ReturnBox> boxes, IReadRepository<TaxCodeCopy> codes) : ICommandHandler<CreateBoxCommand, Result<BoxDto>>
{
    public async ValueTask<Result<BoxDto>> Handle(CreateBoxCommand command, CancellationToken ct)
    {
        var company = await BoxDtos.CompanyAsync(companies, scopes, TaxPermissions.BoxesWrite, command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BoxDto>();
        var input = command.Input;
        var code = Rules.Code(input.Code);
        if (await boxes.FirstOrDefaultAsync(new BoxByCodeSpec(company.Value.Code, code), ct) is not null) return Result<BoxDto>.Conflict($"There is already a box {code} in {company.Value.Code}.");
        var box = ReturnBox.Create(company.Value.Code, code, input.NameEn, input.NameAr, input.Side, input.SortOrder, input.TaxCodes ?? []);
        var others = await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct);
        if (await BoxDtos.CheckCodesAsync(codes, others, box.Side, code, box.Codes.Select(c => c.TaxCode), true, ct) is { } refused) return Result<BoxDto>.Invalid(new ValidationError(refused));
        await boxes.AddAsync(box, ct);
        return BoxDtos.Of(box);
    }
}

public sealed record UpdateBoxCommand(string Company, string Code, int Version, BoxInput Input) : ICommand<Result<BoxDto>>;

public sealed class UpdateBoxHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ReturnBox> boxes, IReadRepository<TaxCodeCopy> codes) : ICommandHandler<UpdateBoxCommand, Result<BoxDto>>
{
    public async ValueTask<Result<BoxDto>> Handle(UpdateBoxCommand command, CancellationToken ct)
    {
        var company = await BoxDtos.CompanyAsync(companies, scopes, TaxPermissions.BoxesWrite, command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BoxDto>();
        var code = Rules.Code(command.Code);
        var box = await boxes.FirstOrDefaultAsync(new BoxByCodeSpec(company.Value.Code, code), ct);
        if (box is null) return Result<BoxDto>.NotFound($"There is no box {command.Code} in {company.Value.Code}.");
        if (box.Version != command.Version) return Result<BoxDto>.Conflict(Stale.Message($"The box {code}"));
        var input = command.Input;
        var others = await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct);
        var side = Rules.Side(input.Side);
        if (await BoxDtos.CheckCodesAsync(codes, others, side, code, input.TaxCodes ?? [], input.IsActive, ct) is { } refused) return Result<BoxDto>.Invalid(new ValidationError(refused));
        box.Edit(input.NameEn, input.NameAr, input.Side, input.SortOrder, input.TaxCodes ?? [], input.IsActive);
        await boxes.UpdateAsync(box, ct);
        return BoxDtos.Of(box);
    }
}

public sealed record DeleteBoxCommand(string Company, string Code) : ICommand<Result>;

/// <summary>Deletes a box. Once a return has been filed (T5) a box a return used is switched off instead.</summary>
public sealed class DeleteBoxHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ReturnBox> boxes) : ICommandHandler<DeleteBoxCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteBoxCommand command, CancellationToken ct)
    {
        var company = await BoxDtos.CompanyAsync(companies, scopes, TaxPermissions.BoxesWrite, command.Company, ct);
        if (!company.IsSuccess) return company.Status == ResultStatus.NotFound ? Result.NotFound([.. company.Errors]) : Result.Forbidden([.. company.Errors]);
        var box = await boxes.FirstOrDefaultAsync(new BoxByCodeSpec(company.Value.Code, Rules.Code(command.Code)), ct);
        if (box is null) return Result.NotFound($"There is no box {command.Code} in {company.Value.Code}.");
        await boxes.DeleteAsync(box, ct);
        return Result.Success();
    }
}

public sealed record StartLayoutCommand(string Company) : ICommand<Result<IReadOnlyList<BoxDto>>>;

/// <summary>
/// Makes the standard layout of an empty company: on each side a box for the standard rate, one for zero-rated and one for exempt, with the company's known VAT codes placed by their rate
/// and kind. The accountant then adjusts it to the authority's form. A company that already has boxes is refused.
/// </summary>
public sealed class StartLayoutHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ReturnBox> boxes, IReadRepository<TaxCodeCopy> codes)
    : ICommandHandler<StartLayoutCommand, Result<IReadOnlyList<BoxDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BoxDto>>> Handle(StartLayoutCommand command, CancellationToken ct)
    {
        var company = await BoxDtos.CompanyAsync(companies, scopes, TaxPermissions.BoxesWrite, command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<BoxDto>>();
        if ((await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct)).Count > 0)
            return Result<IReadOnlyList<BoxDto>>.Conflict($"{company.Value.Code} already has a layout; change its boxes instead.");
        var active = (await codes.ListAsync(new TaxCodesSpec(true), ct)).Where(c => c.Kind != TaxCodeCopy.Withholding).ToList();
        string[] Standard() => [.. active.Where(c => c.Kind == TaxCodeCopy.Vat && c.Rate > 0).Select(c => c.Code)];
        string[] Zero() => [.. active.Where(c => c.Kind == TaxCodeCopy.Vat && c.Rate == 0).Select(c => c.Code)];
        string[] Exempt() => [.. active.Where(c => c.Kind == TaxCodeCopy.Exempt).Select(c => c.Code)];
        var made = new List<ReturnBox>();
        foreach (var (side, prefix, en, ar) in new[] { ("sales", "S", "Sales", "المبيعات"), ("purchases", "P", "Purchases", "المشتريات") })
        {
            made.Add(ReturnBox.Create(company.Value.Code, prefix + "-STD", $"{en} at the standard rate", $"{ar} بالسعر العادي", side, 10, Standard()));
            made.Add(ReturnBox.Create(company.Value.Code, prefix + "-ZERO", $"{en} at zero rate", $"{ar} بسعر الصفر", side, 20, Zero()));
            made.Add(ReturnBox.Create(company.Value.Code, prefix + "-EXEMPT", $"{en} exempt", $"{ar} المعفاة", side, 30, Exempt()));
        }
        foreach (var box in made) await boxes.AddAsync(box, ct);
        return Result<IReadOnlyList<BoxDto>>.Success([.. made.Select(BoxDtos.Of)]);
    }
}
