using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Tax.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class TaxTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected TaxTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The query string of each call (with its leading ?), in order.</summary>
    public List<string> Queries { get; } = [];

    /// <summary>The paths a POST creates something at: answered 201, as the API does.</summary>
    public HashSet<string> Created { get; } = [];

    /// <summary>The body of each call that had one, by "METHOD path".</summary>
    public Dictionary<string, string> Bodies { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-tax/dashboard"] = """
            { "generatedAt": "2027-03-15T09:00:00+00:00", "tiles": [
              { "code": "companies", "titleEn": "Companies", "titleAr": "الشركات", "value": "2", "drillTo": "erp-tax/settings" },
              { "code": "layouts", "titleEn": "Companies with a layout", "titleAr": "شركات لها تخطيط", "value": "1", "drillTo": "erp-tax/boxes" } ] }
            """,
        ["/api/erp-tax/settings"] = """
            [ { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "frequency": "monthly", "dueDay": 31, "isDefault": true, "version": 0 },
              { "companyCode": "BR", "nameEn": "Branch", "nameAr": "الفرع", "frequency": "quarterly", "dueDay": 15, "isDefault": false, "version": 2 } ]
            """,
        ["/api/erp-tax/tax-codes"] = """
            [ { "code": "VAT14", "nameEn": "VAT 14%", "nameAr": "ضريبة 14%", "kind": "vat", "rate": 14, "isActive": true },
              { "code": "VAT0", "nameEn": "Zero rated", "nameAr": "صفر", "kind": "vat", "rate": 0, "isActive": true },
              { "code": "WHT5", "nameEn": "Withholding 5%", "nameAr": "خصم 5%", "kind": "withholding", "rate": 5, "isActive": true } ]
            """,
        ["/api/erp-tax/boxes/HQ"] = """
            [ { "id": 1, "companyCode": "HQ", "code": "S-STD", "nameEn": "Sales standard", "nameAr": "مبيعات", "side": "sales", "sortOrder": 10, "isActive": true, "taxCodes": [ "VAT14" ], "version": 3 } ]
            """,
        ["/api/erp-tax/boxes/BR"] = "[]",
        ["/api/erp-tax/control-accounts/HQ"] = """
            [ { "companyCode": "HQ", "account": "2301", "role": "output-vat" } ]
            """,
        ["/api/erp-tax/control-accounts/BR"] = "[]",
        ["/api/erp-tax/ledger/HQ"] = """
            { "companyCode": "HQ", "year": 2027, "rows": [ { "account": "2301", "role": "output-vat", "totalDebit": 4, "totalCredit": 14,
              "months": [ { "month": 1, "debit": 0, "credit": 0 }, { "month": 2, "debit": 0, "credit": 0 }, { "month": 3, "debit": 0, "credit": 14 }, { "month": 4, "debit": 4, "credit": 0 },
                          { "month": 5, "debit": 0, "credit": 0 }, { "month": 6, "debit": 0, "credit": 0 }, { "month": 7, "debit": 0, "credit": 0 }, { "month": 8, "debit": 0, "credit": 0 },
                          { "month": 9, "debit": 0, "credit": 0 }, { "month": 10, "debit": 0, "credit": 0 }, { "month": 11, "debit": 0, "credit": 0 }, { "month": 12, "debit": 0, "credit": 0 } ] } ] }
            """,
        ["/api/erp-tax/ledger/BR"] = """{ "companyCode": "BR", "year": 2027, "rows": [] }""",
        ["/api/erp-tax/not-classified/HQ"] = """
            { "companyCode": "HQ", "total": 2, "truncated": false, "items": [
              { "companyCode": "HQ", "kind": "invoice", "side": "sales", "number": "INV-2", "lineNumber": 1, "date": "2027-03-10", "partyCode": "C1", "partyNameEn": "Acme", "partyNameAr": "أكمي",
                "taxCode": null, "net": 100, "tax": 0, "reason": "no-code" },
              { "companyCode": "HQ", "kind": "bill", "side": "purchases", "number": "B-9", "lineNumber": 2, "date": "2027-03-11", "partyCode": "S1", "partyNameEn": null, "partyNameAr": null,
                "taxCode": "EXEMPT", "net": 50, "tax": 0, "reason": "no-box" } ] }
            """,
        ["/api/erp-tax/returns/HQ"] = """
            { "companyCode": "HQ", "year": 2027, "frequency": "monthly", "dueDay": 31, "hasLayout": true, "rows": [
              { "year": 2027, "period": 3, "start": "2027-03-01", "end": "2027-03-31", "dueDate": "2027-04-30", "documents": 4, "output": 126, "input": 70, "carriedIn": 0, "payable": 56, "carriedOut": 0, "notClassified": 1 } ] }
            """,
        ["/api/erp-tax/returns/BR"] = """{ "companyCode": "BR", "year": 2027, "frequency": "monthly", "dueDay": 31, "hasLayout": false, "rows": [] }""",
        ["/api/erp-tax/returns/HQ/2027/3"] = """
            { "companyCode": "HQ", "year": 2027, "period": 3, "frequency": "monthly", "start": "2027-03-01", "end": "2027-03-31", "dueDate": "2027-04-30", "hasLayout": true,
              "boxes": [ { "code": "S-STD", "nameEn": "Standard sales", "nameAr": "مبيعات", "side": "sales", "net": 900, "tax": 126, "documents": 2, "lines": 2 },
                         { "code": "P-STD", "nameEn": "Standard purchases", "nameAr": "مشتريات", "side": "purchases", "net": 500, "tax": 70, "documents": 1, "lines": 1 } ],
              "output": 126, "input": 70, "result": 56, "carriedIn": 0, "payable": 56, "carriedOut": 0, "documents": 4, "notClassified": 1,
              "ledgerCheck": { "outputLedger": 136, "inputLedger": 70, "outputDifference": 10, "inputDifference": 0 },
              "status": "draft", "revision": 0, "reference": null, "filedAt": null, "filedBy": null, "reason": null, "live": null, "difference": null }
            """,
        ["POST /api/erp-tax/returns/HQ/2027/3/file"] = """
            { "companyCode": "HQ", "year": 2027, "period": 3, "frequency": "monthly", "start": "2027-03-01", "end": "2027-03-30", "dueDate": "2027-04-30", "hasLayout": true,
              "boxes": [ { "code": "S-STD", "nameEn": "Standard sales", "nameAr": "مبيعات", "side": "sales", "net": 900, "tax": 126, "documents": 2, "lines": 2 } ],
              "output": 126, "input": 70, "result": 56, "carriedIn": 0, "payable": 56, "carriedOut": 0, "documents": 4, "notClassified": 0, "ledgerCheck": null,
              "status": "filed", "revision": 1, "reference": "A-77", "filedAt": "2027-04-02T10:00:00+00:00", "filedBy": "ann", "reason": null,
              "live": { "output": 140, "input": 70, "payable": 70, "carriedOut": 0, "differs": false }, "difference": null }
            """,
        ["/api/erp-tax/returns/HQ/2027/4"] = """
            { "companyCode": "HQ", "year": 2027, "period": 4, "frequency": "monthly", "start": "2027-04-01", "end": "2027-04-30", "dueDate": "2027-05-30", "hasLayout": true,
              "boxes": [ { "code": "S-STD", "nameEn": "Standard sales", "nameAr": "مبيعات", "side": "sales", "net": 900, "tax": 126, "documents": 2, "lines": 2 } ],
              "output": 126, "input": 70, "result": 56, "carriedIn": 0, "payable": 56, "carriedOut": 0, "documents": 4, "notClassified": 0, "ledgerCheck": null,
              "status": "amended", "revision": 2, "reference": "A-77", "filedAt": "2027-04-02T10:00:00+00:00", "filedBy": "ann", "reason": "Late invoice I9",
              "live": { "output": 140, "input": 70, "payable": 70, "carriedOut": 0, "differs": true }, "difference": { "output": 14, "input": 0, "payable": 14, "carriedOut": 0 } }
            """,
        ["POST /api/erp-tax/returns/HQ/2027/4/amend"] = """
            { "companyCode": "HQ", "year": 2027, "period": 4, "frequency": "monthly", "start": "2027-04-01", "end": "2027-04-30", "dueDate": "2027-05-30", "hasLayout": true,
              "boxes": [ { "code": "S-STD", "nameEn": "Standard sales", "nameAr": "مبيعات", "side": "sales", "net": 900, "tax": 126, "documents": 2, "lines": 2 } ],
              "output": 126, "input": 70, "result": 56, "carriedIn": 0, "payable": 56, "carriedOut": 0, "documents": 4, "notClassified": 0, "ledgerCheck": null,
              "status": "amended", "revision": 2, "reference": "A-77", "filedAt": "2027-04-02T10:00:00+00:00", "filedBy": "ann", "reason": "Late invoice I9",
              "live": { "output": 140, "input": 70, "payable": 70, "carriedOut": 0, "differs": true }, "difference": { "output": 14, "input": 0, "payable": 14, "carriedOut": 0 } }
            """,
        ["/api/erp-tax/returns/HQ/2027/4/history"] = """
            { "companyCode": "HQ", "year": 2027, "period": 4, "revisions": [
              { "revision": 1, "status": "filed", "reference": "A-70", "reason": null, "filedAt": "2027-04-02T10:00:00+00:00", "filedBy": "ann", "output": 126, "input": 70, "payable": 56, "carriedOut": 0, "documents": 4 },
              { "revision": 2, "status": "amended", "reference": "A-77", "reason": "Late invoice I9", "filedAt": "2027-04-20T10:00:00+00:00", "filedBy": "bob", "output": 140, "input": 70, "payable": 70, "carriedOut": 0, "documents": 5 } ] }
            """,
        ["/api/erp-tax/returns/HQ/2027/4/export"] = """
            { "fileName": "vat-HQ-2027-04-r2.xlsx", "content": "UEs=" }
            """,
        ["/api/erp-tax/returns/HQ/2027/3/documents"] = """
            { "companyCode": "HQ", "year": 2027, "period": 3, "boxCode": null, "total": 1, "truncated": false, "items": [
              { "boxCode": "S-STD", "kind": "credit-note", "number": "C1", "date": "2027-03-20", "partyCode": "P1", "partyNameEn": "Party", "partyNameAr": "طرف", "partyTaxNumber": "555",
                "lineNumber": 1, "taxCode": "VAT14", "net": -100, "tax": -14 } ] }
            """,
        ["/api/erp-tax/withholding/HQ/2027/3"] = """
            { "companyCode": "HQ", "year": 2027, "period": 3, "frequency": "monthly", "start": "2027-03-01", "end": "2027-03-31", "dueDate": "2027-04-30",
              "payable": [ { "code": "WHT5", "nameEn": "Withholding 5%", "nameAr": "خصم 5%", "documents": 2, "base": 3000, "amount": 150 } ], "payableTotal": 150,
              "receivable": [ { "code": "WHT5", "nameEn": "Withholding 5%", "nameAr": "خصم 5%", "documents": 1, "base": 800, "amount": 40 } ], "receivableTotal": 40, "missingTaxNumbers": 1 }
            """,
        ["/api/erp-tax/withholding/HQ/2027/3/parties"] = """
            { "companyCode": "HQ", "year": 2027, "period": 3, "direction": "payable", "code": null, "total": 150, "parties": [
              { "partyCode": "S1", "partyNameEn": "Supplier One", "partyNameAr": "المورد", "taxNumber": "111", "missingTaxNumber": false, "code": "WHT5", "documents": 1, "base": 1000, "amount": 50,
                "items": [ { "kind": "payment", "number": "P1", "date": "2027-03-05", "rate": 5, "base": 1000, "amount": 50, "entryNumber": "JE-1" } ] },
              { "partyCode": "S2", "partyNameEn": null, "partyNameAr": null, "taxNumber": null, "missingTaxNumber": true, "code": "WHT5", "documents": 1, "base": 2000, "amount": 100,
                "items": [ { "kind": "payment", "number": "P2", "date": "2027-03-20", "rate": 5, "base": 2000, "amount": 100, "entryNumber": "JE-2" } ] } ] }
            """,
        ["/api/erp-tax/withholding/HQ/missing-tax-numbers"] = """
            { "companyCode": "HQ", "total": 1, "truncated": false, "items": [
              { "direction": "payable", "number": "P2", "date": "2027-03-20", "partyCode": "S2", "partyNameEn": null, "partyNameAr": null, "code": "WHT5", "base": 2000, "amount": 100 } ] }
            """,
        ["/api/erp-tax/not-classified/BR"] = """{ "companyCode": "BR", "total": 0, "truncated": false, "items": [] }""",
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        Queries.Add(request.RequestUri.Query);
        if (request.Content is { } content) Bodies[$"{request.Method.Method} {path}"] = await content.ReadAsStringAsync(cancellationToken);
        var json = Answers.TryGetValue($"{request.Method.Method} {path}", out var specific) ? specific : Answers.GetValueOrDefault(path);
        return json is not null
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && Created.Contains(path) ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
