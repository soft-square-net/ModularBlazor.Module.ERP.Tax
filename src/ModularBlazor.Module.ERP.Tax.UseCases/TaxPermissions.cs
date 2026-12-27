namespace ModularBlazor.Module.ERP.Tax.UseCases;

public static class TaxPermissions
{
    public const string Read = "erp-tax.read";
    public const string SettingsRead = "erp-tax.settings.read";
    public const string SettingsWrite = "erp-tax.settings.write";
    public const string BoxesRead = "erp-tax.boxes.read";
    public const string BoxesWrite = "erp-tax.boxes.write";
    public const string DocumentsRead = "erp-tax.documents.read";
    public const string ReturnsRead = "erp-tax.returns.read";
    public const string WithholdingRead = "erp-tax.withholding.read";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the tax dashboard"),
        new(SettingsRead, "View a company's tax settings (how often it files and the due day) and the tax codes"),
        new(SettingsWrite, "Change a company's tax settings"),
        new(BoxesRead, "View a company's VAT return layout (its boxes and the tax codes in them)"),
        new(BoxesWrite, "Make, change and delete the boxes of a company's VAT return layout, and start from the standard layout"),
        new(DocumentsRead, "View the tax lines taken from posted documents, the list of lines that are not classified and the totals of the tax accounts"),
        new(ReturnsRead, "View a company's VAT return for a period: its boxes, what is payable or carried forward, the documents behind each box and the check against the ledger"),
        new(WithholdingRead, "View a company's withholding tax: what was withheld by code and period, the per-party lists for the certificates and the withholdings whose party has no tax number")
    ];
}
