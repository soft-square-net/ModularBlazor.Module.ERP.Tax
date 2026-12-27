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
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is { } content) Bodies[$"{request.Method.Method} {path}"] = await content.ReadAsStringAsync(cancellationToken);
        var json = Answers.TryGetValue($"{request.Method.Method} {path}", out var specific) ? specific : Answers.GetValueOrDefault(path);
        return json is not null
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && Created.Contains(path) ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
