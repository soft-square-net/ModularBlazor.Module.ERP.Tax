using System.Text.Json;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

namespace ModularBlazor.Module.ERP.Tax.UseCases.Returns;

/// <summary>
/// <c>erp-tax.return-filed.v1</c>: a VAT return was filed (<c>Status</c> filed, revision 1) or amended (status amended, revision 2 and up), with its totals in the company's currency.
/// Totals only, nothing per box or document. <c>Version</c> is the moment of the filing (UTC ticks), so a receiver ignores an older or repeated send.
/// </summary>
public sealed record ReturnFiled(string CompanyCode, int Year, int Period, string Frequency, DateOnly Start, DateOnly End, int Revision, string Status, decimal Output, decimal Input, decimal Payable, decimal CarriedOut, long Version);

/// <param name="Reference">What the authority gave the filing (its receipt or submission number).</param>
public sealed record FilingInput(string Reference);

/// <param name="Reason">Why the filed return is changed. Needed.</param>
public sealed record AmendInput(string Reference, string Reason);

/// <summary>One revision in a return's history.</summary>
public sealed record RevisionDto(int Revision, string Status, string Reference, string? Reason, DateTimeOffset FiledAt, string FiledBy, decimal Output, decimal Input, decimal Payable, decimal CarriedOut, int Documents);

public sealed record ReturnHistoryDto(string CompanyCode, int Year, int Period, IReadOnlyList<RevisionDto> Revisions);

/// <summary>Files or amends a return: freezes the figures, layout and tax lines as a new revision and tells Reporting.</summary>
public sealed class ReturnFiler(ReturnLoader loader, ReturnBuilder builder, IRepository<FiledReturn> filed, IIntegrationEvents events, IAccessScopes access, TimeProvider clock)
{
    internal async Task<Result<ReturnDto>> FileAsync(string company, int year, int period, string reference, string? reason, bool amend, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(company, year, ct, amend ? TaxPermissions.ReturnsAmend : TaxPermissions.ReturnsFile);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnDto>();
        var l = loaded.Value;
        if (period < 1 || period > Periods.Count(l.Frequency))
            return Result<ReturnDto>.Invalid(new ValidationError($"The period is a number from 1 to {Periods.Count(l.Frequency)}."));
        if (!l.Boxes.Any(b => b.IsActive)) return Result<ReturnDto>.Invalid(new ValidationError("The company has no return layout yet: set up its boxes before filing."));

        var revisions = l.Filed.Where(f => f.Year == year && f.Period == period).OrderBy(f => f.Revision).ToList();
        if (!amend && revisions.Count > 0) return Result<ReturnDto>.Conflict($"The return of {year} period {period} is already filed (revision {revisions[^1].Revision}): amend it instead.");
        if (amend && revisions.Count == 0) return Result<ReturnDto>.Conflict("The return was not filed yet: file it first.");

        // What this period brings in must be what the earlier period was filed with.
        var chain = l.Chain(year, period);
        var current = chain.Last(x => x.Year == year && x.Number == period);
        var earlier = chain.Where(x => (x.Year, x.Number) != (year, period) && x.Documents > 0 && !l.Latest.ContainsKey((x.Year, x.Number))).OrderBy(x => x.Year).ThenBy(x => x.Number).FirstOrDefault();
        if (earlier is not null) return Result<ReturnDto>.Conflict($"File the earlier period first: {earlier.Year} period {earlier.Number} has documents and is not filed.");

        var live = await builder.LiveAsync(l, year, period, ct);
        if (amend && revisions[^1].SameFigures(live.Output, live.Input, live.CarriedIn, live.Payable, live.CarriedOut, live.Documents))
            return Result<ReturnDto>.Invalid(new ValidationError("The documents give the same figures as the last revision: there is nothing to amend."));

        var at = clock.GetUtcNow();
        var now = new DateTimeOffset(at.UtcTicks / 10 * 10, TimeSpan.Zero);   // the database keeps microseconds: the same moment read back is the event's version, so a replay repeats it exactly
        var snapshot = JsonSerializer.Serialize(ReturnBuilder.Freeze(live, l), ReturnJson.Options);
        var row = FiledReturn.Create(l.Company.Code, year, period, revisions.Count + 1, reference, reason, now, access.UserId ?? "unknown",
            live.Output, live.Input, live.CarriedIn, live.Payable, live.CarriedOut, live.Documents, snapshot);
        events.Publish(TaxEvents.ReturnFiled, new ReturnFiled(l.Company.Code, year, period, l.Frequency, live.Start, live.End, row.Revision, row.Status, row.Output, row.Input, row.Payable, row.CarriedOut, now.UtcTicks),
            $"return-filed:{l.Company.Code}:{year}:{period}:{row.Revision}");   // before the save, which writes the event with the change
        await filed.AddAsync(row, ct);
        return ReturnBuilder.Frozen(row, JsonSerializer.Deserialize<FrozenReturnDto>(snapshot, ReturnJson.Options)!, live, revisions.Count > 0 ? revisions[0] : row);
    }
}

public sealed record FileReturnCommand(string Company, int Year, int Period, string Reference) : ICommand<Result<ReturnDto>>;

public sealed class FileReturnHandler(ReturnFiler filer) : ICommandHandler<FileReturnCommand, Result<ReturnDto>>
{
    public ValueTask<Result<ReturnDto>> Handle(FileReturnCommand command, CancellationToken ct) => new(filer.FileAsync(command.Company, command.Year, command.Period, command.Reference, null, false, ct));
}

public sealed record AmendReturnCommand(string Company, int Year, int Period, string Reference, string Reason) : ICommand<Result<ReturnDto>>;

public sealed class AmendReturnHandler(ReturnFiler filer) : ICommandHandler<AmendReturnCommand, Result<ReturnDto>>
{
    public ValueTask<Result<ReturnDto>> Handle(AmendReturnCommand command, CancellationToken ct) => new(filer.FileAsync(command.Company, command.Year, command.Period, command.Reference, command.Reason, true, ct));
}

/// <summary>Every revision of a return, oldest first.</summary>
public sealed record ReturnHistoryQuery(string Company, int Year, int Period) : IQuery<Result<ReturnHistoryDto>>;

public sealed class ReturnHistoryHandler(ReturnLoader loader) : IQueryHandler<ReturnHistoryQuery, Result<ReturnHistoryDto>>
{
    public async ValueTask<Result<ReturnHistoryDto>> Handle(ReturnHistoryQuery query, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(query.Company, query.Year, ct);
        if (!loaded.IsSuccess) return loaded.As<LoadedReturn, ReturnHistoryDto>();
        var l = loaded.Value;
        return new ReturnHistoryDto(l.Company.Code, query.Year, query.Period,
            [.. l.Filed.Where(f => f.Year == query.Year && f.Period == query.Period).OrderBy(f => f.Revision)
                .Select(f => new RevisionDto(f.Revision, f.Status, f.Reference, f.Reason, f.FiledAt, f.FiledBy, f.Output, f.Input, f.Payable, f.CarriedOut, f.Documents))]);
    }
}

public sealed record ExportDto(string FileName, byte[] Content);

/// <summary>The return (as filed, when it was) as an Excel workbook, in English or Arabic (right to left): the figures, the boxes and the tax lines behind them.</summary>
public sealed record ExportReturnQuery(string Company, int Year, int Period, int? Revision, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportReturnHandler(ReturnLoader loader, GetReturnHandler returns, ReturnDocumentsHandler lines) : IQueryHandler<ExportReturnQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportReturnQuery query, CancellationToken ct)
    {
        var allowed = await loader.LoadAsync(query.Company, query.Year, ct, TaxPermissions.ReturnsExport);
        if (!allowed.IsSuccess) return allowed.As<LoadedReturn, ExportDto>();
        var r = await returns.Handle(new GetReturnQuery(query.Company, query.Year, query.Period, query.Revision), ct);
        if (!r.IsSuccess) return r.As<ReturnDto, ExportDto>();
        var d = await lines.Handle(new ReturnDocumentsQuery(query.Company, query.Year, query.Period, null, query.Revision), ct);
        if (!d.IsSuccess) return d.As<ReturnDocumentsDto, ExportDto>();
        var suffix = r.Value.Status == "draft" ? "-draft" : $"-r{r.Value.Revision}";
        return new ExportDto($"vat-{r.Value.CompanyCode}-{r.Value.Year}-{r.Value.Period:00}{suffix}.xlsx", WorkbookWriter.Write(Sheets(r.Value, d.Value, query.Arabic), query.Arabic));
    }

    public static IReadOnlyList<Sheet> Sheets(ReturnDto r, ReturnDocumentsDto d, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        string Name(string en, string? ar) => arabic && !string.IsNullOrWhiteSpace(ar) ? ar : en;
        var head = new List<SheetRow>
        {
            new([T("VAT return", "إقرار ضريبة القيمة المضافة")], true),
            new([T("Company", "الشركة"), r.CompanyCode]),
            new([T("Period", "الفترة"), $"{r.Year}-{r.Period:00}", r.Start, r.End]),
            new([T("Due date", "تاريخ الاستحقاق"), r.DueDate]),
            new([T("Status", "الحالة"), r.Status == "draft" ? T("Draft", "مسودة") : r.Status == "filed" ? T("Filed", "مقدم") : T("Amended", "معدل"), r.Revision]),
        };
        if (r.Reference is not null) head.Add(new([T("Authority reference", "مرجع المصلحة"), r.Reference]));
        if (r.FiledAt is { } at) head.Add(new([T("Filed at", "تاريخ التقديم"), at.ToString("yyyy-MM-dd HH:mm"), r.FiledBy]));
        if (r.Reason is not null) head.Add(new([T("Reason", "السبب"), r.Reason]));
        head.Add(new([]));
        head.Add(new([T("Output tax", "ضريبة المخرجات"), r.Output]));
        head.Add(new([T("Input tax", "ضريبة المدخلات"), r.Input]));
        head.Add(new([T("Result", "الصافي"), r.Result]));
        head.Add(new([T("Carried in", "مرحّل من قبل"), r.CarriedIn]));
        head.Add(new([T("Payable", "المستحق السداد"), r.Payable], true));
        head.Add(new([T("Carried forward", "مرحّل للفترة التالية"), r.CarriedOut], true));
        var boxes = new List<SheetRow> { new([T("Box", "الخانة"), T("Name", "الاسم"), T("Side", "الجانب"), T("Net", "الصافي"), T("Tax", "الضريبة"), T("Documents", "المستندات")], true) };
        boxes.AddRange(r.Boxes.Select(b => new SheetRow([b.Code, Name(b.NameEn, b.NameAr), b.Side, b.Net, b.Tax, b.Documents])));
        var lines = new List<SheetRow> { new([T("Box", "الخانة"), T("Kind", "النوع"), T("Number", "الرقم"), T("Date", "التاريخ"), T("Party", "الطرف"), T("Tax number", "الرقم الضريبي"), T("Tax code", "كود الضريبة"), T("Net", "الصافي"), T("Tax", "الضريبة")], true) };
        lines.AddRange(d.Items.Select(i => new SheetRow([i.BoxCode, i.Kind, i.Number, i.Date, Name(i.PartyNameEn ?? i.PartyCode, i.PartyNameAr), i.PartyTaxNumber, i.TaxCode, i.Net, i.Tax])));
        if (d.Truncated) lines.Add(new([T($"Only the first {d.Items.Count} of {d.Total} lines are listed.", $"عرض أول {d.Items.Count} سطر من {d.Total}.")]));
        return [new(T("Return", "الإقرار"), head), new(T("Boxes", "الخانات"), boxes), new(T("Lines", "السطور"), lines)];
    }
}

public sealed record ReplayDto(int Returns);

public sealed record ReplayReturnsCommand : ICommand<Result<ReplayDto>>;

/// <summary>
/// Sends the return-filed event again for every filed or amended revision, as it was (the same version, the moment of the filing), for a module that joined after the returns were filed
/// (Reporting). The platform keeps sent events for seven days only, so the events are built from what this module stores. A receiver keeps the newest revision of a period.
/// </summary>
public sealed class ReplayReturnsHandler(IReadRepository<FiledReturn> filed, IIntegrationEvents events) : ICommandHandler<ReplayReturnsCommand, Result<ReplayDto>>
{
    public async ValueTask<Result<ReplayDto>> Handle(ReplayReturnsCommand command, CancellationToken ct)
    {
        var count = 0;
        foreach (var row in await filed.ListAsync(new AllFiledReturnsSpec(), ct))
        {
            var frozen = JsonSerializer.Deserialize<FrozenReturnDto>(row.Snapshot!.Json, ReturnJson.Options)!.Return;
            events.Publish(TaxEvents.ReturnFiled, new ReturnFiled(row.CompanyCode, row.Year, row.Period, frozen.Frequency, frozen.Start, frozen.End, row.Revision, row.Status, row.Output, row.Input, row.Payable, row.CarriedOut, row.FiledAt.UtcTicks),
                $"return-filed:{row.CompanyCode}:{row.Year}:{row.Period}:{row.Revision}");
            count++;
        }
        return new ReplayDto(count);
    }
}
