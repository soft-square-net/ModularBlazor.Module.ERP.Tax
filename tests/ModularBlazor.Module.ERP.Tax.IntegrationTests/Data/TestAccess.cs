using soft.square.net.WebApi.Contracts.Security;

namespace ModularBlazor.Module.ERP.Tax.IntegrationTests.Data;

/// <summary>An access check for tests: the user holds every permission for the given scopes (<see cref="AccessScope.Tenant"/> for all companies).</summary>
internal sealed class TestAccess(params string[] scopes) : IAccessScopes
{
    public string User { get; init; } = "ann";
    public string? UserId => User;
    public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(scopes.Length > 0);
    public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) =>
        Task.FromResult(scopes.Contains(AccessScope.Tenant) || resourceScopes.Any(scopes.Contains));
    public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>(scopes);
    public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
    public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
}
