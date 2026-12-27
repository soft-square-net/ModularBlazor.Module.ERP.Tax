using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;
using ModularBlazor.Module.ERP.Tax.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Documents;

/// <summary>A tax line of a sales or purchase document that no box of the return can take, and why: <c>no-code</c> (the line has no tax code), <c>unknown-code</c> (MasterData has not told this module the code, or it is a withholding code) or <c>no-box</c> (the company has a layout and no active box of that side holds the code).</summary>
public sealed record NotClassifiedDto(
    string CompanyCode, string Kind, string Side, string Number, int LineNumber, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr,
    string? TaxCode, decimal Net, decimal Tax, string Reason);

public sealed record NotClassifiedListDto(string CompanyCode, int Total, bool Truncated, IReadOnlyList<NotClassifiedDto> Items);

/// <summary>The lines of a company's documents dated in a range (all dates when none is given) that the return cannot place. A filing is blocked while any is left.</summary>
public sealed record NotClassifiedQuery(string Company, DateOnly? From, DateOnly? To) : IQuery<Result<NotClassifiedListDto>>;

public sealed class NotClassifiedHandler(
    CompanyDirectory companies, CompanyScopes scopes, IReadRepository<TaxDocument> documents, IReadRepository<TaxCodeCopy> codes, IReadRepository<ReturnBox> boxes)
    : IQueryHandler<NotClassifiedQuery, Result<NotClassifiedListDto>>
{
    public const int Limit = 500;

    public async ValueTask<Result<NotClassifiedListDto>> Handle(NotClassifiedQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, NotClassifiedListDto>();
        if (!await scopes.HoldsAsync(TaxPermissions.DocumentsRead, company.Value.Code, ct))
            return Result<NotClassifiedListDto>.Forbidden($"You have no access to the tax documents of {company.Value.Code}.");
        if (query.From is { } f && query.To is { } t && f > t) return Result<NotClassifiedListDto>.Invalid(new ValidationError("The start date is after the end date."));

        var known = (await codes.ListAsync(new TaxCodesSpec(false), ct)).ToDictionary(c => c.Code, c => c.Kind);
        var layout = await boxes.ListAsync(new BoxesOfCompanySpec(company.Value.Code), ct);
        var active = layout.Where(b => b.IsActive).ToList();
        var docs = await documents.ListAsync(new TaxDocumentsSpec(company.Value.Code, query.From, query.To), ct);

        var found = new List<NotClassifiedDto>();
        foreach (var doc in docs.Where(d => d.Side is not null))
            foreach (var line in doc.Lines)
            {
                var reason = Reason(doc.Side!, line.TaxCode, known, active);
                if (reason is not null)
                    found.Add(new NotClassifiedDto(doc.CompanyCode, doc.Kind, doc.Side!, doc.Number, line.LineNumber, doc.Date, doc.PartyCode, doc.PartyNameEn, doc.PartyNameAr,
                        line.TaxCode, line.Net, line.Tax, reason));
            }
        return new NotClassifiedListDto(company.Value.Code, found.Count, found.Count > Limit, [.. found.Take(Limit)]);
    }

    private static string? Reason(string side, string? taxCode, Dictionary<string, string> known, List<ReturnBox> active)
    {
        if (taxCode is null) return "no-code";
        if (!known.TryGetValue(taxCode, out var kind) || kind == TaxCodeCopy.Withholding) return "unknown-code";
        return active.Count > 0 && !active.Any(b => b.Side == side && b.Has(taxCode)) ? "no-box" : null;
    }
}
