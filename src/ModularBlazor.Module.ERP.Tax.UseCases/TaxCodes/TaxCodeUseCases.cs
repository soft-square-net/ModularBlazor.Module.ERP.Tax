using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

namespace ModularBlazor.Module.ERP.Tax.UseCases.TaxCodes;

public sealed record TaxCodeDto(string Code, string NameEn, string NameAr, string Kind, decimal Rate, bool IsActive);

public sealed record ListTaxCodesQuery(bool ActiveOnly) : IQuery<Result<IReadOnlyList<TaxCodeDto>>>;

/// <summary>The tax codes MasterData sent: what a box can hold. Tax codes belong to the tenant, not to a company.</summary>
public sealed class ListTaxCodesHandler(IReadRepository<TaxCodeCopy> codes) : IQueryHandler<ListTaxCodesQuery, Result<IReadOnlyList<TaxCodeDto>>>
{
    public async ValueTask<Result<IReadOnlyList<TaxCodeDto>>> Handle(ListTaxCodesQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<TaxCodeDto>>.Success([.. (await codes.ListAsync(new TaxCodesSpec(query.ActiveOnly), ct)).Select(c => new TaxCodeDto(c.Code, c.NameEn, c.NameAr, c.Kind, c.Rate, c.IsActive))]);
}

/// <summary>This module's copy of <c>erp-masterdata.tax-code-changed.v1</c>. <c>Kind</c> is "Vat", "Exempt" or "Withholding".</summary>
public sealed record TaxCodeChanged(string Code, string NameEn, string NameAr, string Kind, decimal Rate, bool IsActive, int Version);

/// <summary>Keeps one copy of each tax code; a newer version replaces it. The platform saves with the inbox row, so this changes tracked rows and adds new ones, and never saves.</summary>
public sealed class TaxCodeChangedHandler(IRepository<TaxCodeCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<TaxCodeChanged>();
        var code = Core.Rules.PartyCode(e.Code);
        if (code.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new TaxCodeByCodeSpec(code), ct) is { } held) held.Apply(e.NameEn, e.NameAr, e.Kind, e.Rate, e.IsActive, e.Version);
        else await copies.AddAsync(TaxCodeCopy.Create(code, e.NameEn, e.NameAr, e.Kind, e.Rate, e.IsActive, e.Version), ct);
    }
}
