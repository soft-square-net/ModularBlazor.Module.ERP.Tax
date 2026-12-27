using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Settings;

/// <param name="IsDefault">True when the company has none saved yet and these are the defaults (monthly, due at the end of the following month).</param>
public sealed record SettingsDto(string CompanyCode, string? NameEn, string? NameAr, string Frequency, int DueDay, bool IsDefault, int Version);

/// <param name="Version">The version being changed; null the first time (nothing is saved yet).</param>
public sealed record SettingsInput(string? Frequency, int DueDay, int? Version);

internal static class SettingsDtos
{
    public static SettingsDto Of(CompanyCopy company, TaxSettings? s) =>
        new(company.Code, company.NameEn, company.NameAr, s?.Frequency ?? TaxSettings.Monthly, s?.DueDay ?? TaxSettings.DefaultDueDay, s is null, s?.Version ?? 0);
}

public sealed record ListSettingsQuery : IQuery<Result<IReadOnlyList<SettingsDto>>>;

/// <summary>Every active company the caller may read the settings of, each with its saved settings or the defaults.</summary>
public sealed class ListSettingsHandler(IReadRepository<CompanyCopy> companies, IReadRepository<TaxSettings> settings, CompanyScopes scopes)
    : IQueryHandler<ListSettingsQuery, Result<IReadOnlyList<SettingsDto>>>
{
    public async ValueTask<Result<IReadOnlyList<SettingsDto>>> Handle(ListSettingsQuery query, CancellationToken ct)
    {
        var all = (await companies.ListAsync(new ActiveCompaniesSpec(), ct)).ToList();
        var allowed = (await scopes.AllowedAsync(TaxPermissions.SettingsRead, all.Select(c => c.Code), ct)).ToHashSet();
        var saved = (await settings.ListAsync(new AllSettingsSpec(), ct)).ToDictionary(s => s.CompanyCode);
        return Result<IReadOnlyList<SettingsDto>>.Success([.. all.Where(c => allowed.Contains(c.Code)).Select(c => SettingsDtos.Of(c, saved.GetValueOrDefault(c.Code)))]);
    }
}

public sealed record GetSettingsQuery(string Company) : IQuery<Result<SettingsDto>>;

public sealed class GetSettingsHandler(CompanyDirectory companies, IReadRepository<TaxSettings> settings, CompanyScopes scopes) : IQueryHandler<GetSettingsQuery, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(GetSettingsQuery query, CancellationToken ct)
    {
        var found = await companies.FindAsync(query.Company, ct);
        if (!found.IsSuccess) return found.As<CompanyCopy, SettingsDto>();
        if (!await scopes.HoldsAsync(TaxPermissions.SettingsRead, found.Value.Code, ct)) return Result<SettingsDto>.Forbidden($"You may not read the tax settings of {found.Value.Code}.");
        return SettingsDtos.Of(found.Value, await settings.FirstOrDefaultAsync(new SettingsOfCompanySpec(found.Value.Code), ct));
    }
}

public sealed record SaveSettingsCommand(string Company, SettingsInput Input) : ICommand<Result<SettingsDto>>;

/// <summary>Saves how a company files: the first time with no version, after that with the version read.</summary>
public sealed class SaveSettingsHandler(CompanyDirectory companies, IRepository<TaxSettings> settings, CompanyScopes scopes) : ICommandHandler<SaveSettingsCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(SaveSettingsCommand command, CancellationToken ct)
    {
        var found = await companies.FindAsync(command.Company, ct);
        if (!found.IsSuccess) return found.As<CompanyCopy, SettingsDto>();
        var company = found.Value;
        if (!await scopes.HoldsAsync(TaxPermissions.SettingsWrite, company.Code, ct)) return Result<SettingsDto>.Forbidden($"You may not change the tax settings of {company.Code}.");
        var input = command.Input;
        var held = await settings.FirstOrDefaultAsync(new SettingsOfCompanySpec(company.Code), ct);
        if (held is null)
        {
            if (input.Version is > 0) return Result<SettingsDto>.Conflict($"The tax settings of {company.Code} are not saved yet; send them without a version.");
            var fresh = TaxSettings.Create(company.Code, input.Frequency, input.DueDay);
            await settings.AddAsync(fresh, ct);
            return SettingsDtos.Of(company, fresh);
        }
        if (input.Version != held.Version) return Result<SettingsDto>.Conflict(Stale.Message($"The tax settings of {company.Code}"));
        held.Change(input.Frequency, input.DueDay);
        await settings.UpdateAsync(held, ct);
        return SettingsDtos.Of(company, held);
    }
}
