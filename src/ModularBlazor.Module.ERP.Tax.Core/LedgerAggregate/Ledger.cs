namespace ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;

/// <summary>The total debit and credit posted to one account in one month of a company, from Finance's posted entries. Kept for every account, so a tax account named later has its history.</summary>
public sealed class LedgerBalance : AggregateRoot<int>, ITenantOwned
{
    private LedgerBalance() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Account { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }

    public static LedgerBalance Create(string company, string account, int year, int month, decimal debit, decimal credit) =>
        new() { CompanyCode = Rules.PartyCode(company), Account = Rules.PartyCode(account), Year = year, Month = month, Debit = debit, Credit = credit };

    public void Add(decimal debit, decimal credit)
    {
        Debit += debit;
        Credit += credit;
    }
}

/// <summary>Marks an entry whose lines were added to the totals, so the same entry sent again (a replay) is not added twice.</summary>
public sealed class PostedEntryMark : AggregateRoot<int>, ITenantOwned
{
    private PostedEntryMark() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";

    public static PostedEntryMark Create(string company, string number) => new() { CompanyCode = Rules.PartyCode(company), Number = number.Trim() };
}

/// <summary>A ledger account of a company that holds tax, and which tax: output VAT, input VAT, withholding we owe or withholding we hold as a credit. Set by the accountant.</summary>
public sealed class ControlAccount : AggregateRoot<int>, ITenantOwned
{
    private ControlAccount() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Account { get; private set; } = "";
    public string Role { get; private set; } = "";

    public static ControlAccount Create(string company, string account, string? role)
    {
        var code = Rules.PartyCode(account);
        if (code.Length == 0 || code.Length > Rules.PartyCodeMaxLength) throw new DomainException($"An account code is 1 to {Rules.PartyCodeMaxLength} characters.");
        return new ControlAccount { CompanyCode = Rules.PartyCode(company), Account = code, Role = Rules.AccountRole(role) };
    }

    public void ChangeRole(string? role) => Role = Rules.AccountRole(role);
}

public sealed class LedgerBalanceSpec : SingleResultSpecification<LedgerBalance>
{
    public LedgerBalanceSpec(string company, string account, int year, int month) =>
        Query.Where(b => b.CompanyCode == company && b.Account == account && b.Year == year && b.Month == month);
}

public sealed class LedgerOfYearSpec : Specification<LedgerBalance>
{
    public LedgerOfYearSpec(string company, int year) => Query.Where(b => b.CompanyCode == company && b.Year == year).AsNoTracking();
}

public sealed class PostedEntryMarkSpec : SingleResultSpecification<PostedEntryMark>
{
    public PostedEntryMarkSpec(string company, string number) => Query.Where(m => m.CompanyCode == company && m.Number == number);
}

public sealed class ControlAccountsSpec : Specification<ControlAccount>
{
    public ControlAccountsSpec(string company, bool noTracking = true)
    {
        Query.Where(a => a.CompanyCode == company).OrderBy(a => a.Account);
        if (noTracking) Query.AsNoTracking();
    }
}

public sealed class ControlAccountSpec : SingleResultSpecification<ControlAccount>
{
    public ControlAccountSpec(string company, string account) => Query.Where(a => a.CompanyCode == company && a.Account == account);
}
