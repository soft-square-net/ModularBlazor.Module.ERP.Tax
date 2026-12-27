using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-tax.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Tax", Layout = "default", RoutePrefixes = new[] { "erp-tax" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Tax.Client" }, Styles = new[] { "erp-tax.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("tax", "Tax", Icon = "chart-bar", Order = 60)]
[assembly: MenuLink("erp-tax-dashboard", "Dashboard", "erp-tax/dashboard", Parent = "tax", Order = 0)]
[assembly: MenuLink("erp-tax-settings", "Tax settings", "erp-tax/settings", Parent = "tax", Order = 1)]
[assembly: MenuLink("erp-tax-boxes", "Return layout", "erp-tax/boxes", Parent = "tax", Order = 2)]
[assembly: MenuLink("erp-tax-accounts", "Tax accounts", "erp-tax/accounts", Parent = "tax", Order = 3)]
[assembly: MenuLink("erp-tax-not-classified", "Not classified", "erp-tax/not-classified", Parent = "tax", Order = 4)]
[assembly: MenuLink("erp-tax-returns", "VAT returns", "erp-tax/returns", Parent = "tax", Order = 5)]
[assembly: MenuLink("erp-tax-withholding", "Withholding tax", "erp-tax/withholding", Parent = "tax", Order = 6)]
