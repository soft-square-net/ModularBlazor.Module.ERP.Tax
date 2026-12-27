using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Ledger;

public sealed record ControlAccountDto(string CompanyCode, string Account, string Role);

public sealed record ControlAccountInput(string? Account, string? Role);

internal static class LedgerAccess
{
    public static async Task<Result<CompanyCopy>> CompanyAsync(CompanyDirectory companies, CompanyScopes scopes, string permission, string code, CancellationToken ct)
    {
        var found = await companies.FindAsync(code, ct);
        if (!found.IsSuccess) return found;
        return await scopes.HoldsAsync(permission, found.Value.Code, ct) ? found : Result<CompanyCopy>.Forbidden($"You have no access to the tax accounts of {found.Value.Code}.");
    }
}

public sealed record ListControlAccountsQuery(string Company) : IQuery<Result<IReadOnlyList<ControlAccountDto>>>;

public sealed class ListControlAccountsHandler(CompanyDirectory companies, CompanyScopes scopes, IReadRepository<ControlAccount> accounts)
    : IQueryHandler<ListControlAccountsQuery, Result<IReadOnlyList<ControlAccountDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ControlAccountDto>>> Handle(ListControlAccountsQuery query, CancellationToken ct)
    {
        var company = await LedgerAccess.CompanyAsync(companies, scopes, TaxPermissions.SettingsRead, query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<ControlAccountDto>>();
        return Result<IReadOnlyList<ControlAccountDto>>.Success(
            [.. (await accounts.ListAsync(new ControlAccountsSpec(company.Value.Code), ct)).Select(a => new ControlAccountDto(a.CompanyCode, a.Account, a.Role))]);
    }
}

/// <summary>Names a ledger account as a tax account, or changes its role when it already is one.</summary>
public sealed record SetControlAccountCommand(string Company, ControlAccountInput Input) : ICommand<Result<ControlAccountDto>>;

public sealed class SetControlAccountHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ControlAccount> accounts) : ICommandHandler<SetControlAccountCommand, Result<ControlAccountDto>>
{
    public async ValueTask<Result<ControlAccountDto>> Handle(SetControlAccountCommand command, CancellationToken ct)
    {
        var company = await LedgerAccess.CompanyAsync(companies, scopes, TaxPermissions.SettingsWrite, command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ControlAccountDto>();
        var made = ControlAccount.Create(company.Value.Code, command.Input.Account, command.Input.Role);
        if (await accounts.FirstOrDefaultAsync(new ControlAccountSpec(company.Value.Code, made.Account), ct) is { } held)
        {
            held.ChangeRole(made.Role);
            return new ControlAccountDto(held.CompanyCode, held.Account, held.Role);
        }
        await accounts.AddAsync(made, ct);
        return new ControlAccountDto(made.CompanyCode, made.Account, made.Role);
    }
}

public sealed record DeleteControlAccountCommand(string Company, string Account) : ICommand<Result>;

public sealed class DeleteControlAccountHandler(CompanyDirectory companies, CompanyScopes scopes, IRepository<ControlAccount> accounts) : ICommandHandler<DeleteControlAccountCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteControlAccountCommand command, CancellationToken ct)
    {
        var company = await LedgerAccess.CompanyAsync(companies, scopes, TaxPermissions.SettingsWrite, command.Company, ct);
        if (!company.IsSuccess) return company.Status == ResultStatus.NotFound ? Result.NotFound([.. company.Errors]) : Result.Forbidden([.. company.Errors]);
        if (await accounts.FirstOrDefaultAsync(new ControlAccountSpec(company.Value.Code, Rules.PartyCode(command.Account)), ct) is not { } held)
            return Result.NotFound($"{company.Value.Code} has no tax account {command.Account}.");
        await accounts.DeleteAsync(held, ct);
        return Result.Success();
    }
}

/// <summary>One month of a tax account: what was debited and credited to it.</summary>
public sealed record LedgerMonthDto(int Month, decimal Debit, decimal Credit);

public sealed record LedgerRowDto(string Account, string Role, IReadOnlyList<LedgerMonthDto> Months, decimal TotalDebit, decimal TotalCredit);

/// <summary>The totals of the company's tax accounts by month of a year, from the posted entries this module received. Twelve months for each account, January first.</summary>
public sealed record LedgerDto(string CompanyCode, int Year, IReadOnlyList<LedgerRowDto> Rows);

public sealed record LedgerQuery(string Company, int Year) : IQuery<Result<LedgerDto>>;

public sealed class LedgerHandler(CompanyDirectory companies, CompanyScopes scopes, IReadRepository<ControlAccount> accounts, IReadRepository<LedgerBalance> balances)
    : IQueryHandler<LedgerQuery, Result<LedgerDto>>
{
    public async ValueTask<Result<LedgerDto>> Handle(LedgerQuery query, CancellationToken ct)
    {
        if (query.Year is < 2000 or > 2100) return Result<LedgerDto>.Invalid(new ValidationError("The year is a four digit year."));
        var company = await LedgerAccess.CompanyAsync(companies, scopes, TaxPermissions.DocumentsRead, query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, LedgerDto>();
        var tax = await accounts.ListAsync(new ControlAccountsSpec(company.Value.Code), ct);
        var posted = (await balances.ListAsync(new LedgerOfYearSpec(company.Value.Code, query.Year), ct)).ToLookup(b => b.Account);
        var rows = tax.Select(a =>
        {
            var months = Enumerable.Range(1, 12).Select(m => posted[a.Account].FirstOrDefault(b => b.Month == m) is { } b ? new LedgerMonthDto(m, b.Debit, b.Credit) : new LedgerMonthDto(m, 0m, 0m)).ToList();
            return new LedgerRowDto(a.Account, a.Role, months, months.Sum(m => m.Debit), months.Sum(m => m.Credit));
        }).ToList();
        return new LedgerDto(company.Value.Code, query.Year, rows);
    }
}
