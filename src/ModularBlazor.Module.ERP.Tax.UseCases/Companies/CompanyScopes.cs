namespace ModularBlazor.Module.ERP.Tax.UseCases.Companies;

/// <summary>Which companies the caller holds a permission for: a grant can be tenant-wide or scoped to <c>company:CODE</c>.</summary>
public sealed class CompanyScopes(IAccessScopes access)
{
    public static string Scope(string companyCode) => $"company:{companyCode}";

    public Task<bool> HoldsAsync(string permission, string companyCode, CancellationToken ct) => access.HasPermissionAsync(permission, [Scope(companyCode)], ct);

    /// <summary>The companies among <paramref name="companies"/> the caller holds <paramref name="permission"/> for.</summary>
    public async Task<IReadOnlyList<string>> AllowedAsync(string permission, IEnumerable<string> companies, CancellationToken ct)
    {
        var allowed = new List<string>();
        foreach (var company in companies) if (await HoldsAsync(permission, company, ct)) allowed.Add(company);
        return allowed;
    }
}
