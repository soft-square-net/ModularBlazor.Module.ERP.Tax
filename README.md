# ModularBlazor.Module.ERP.Tax

Tax returns for the ModularBlazor ERP: VAT returns per company and period, withholding summaries, filing and amending with a frozen snapshot. See `erp-architecture-plan.md` (phase 17) for the plan and its decisions.

**Status: T1 (module version 0.1.0).** The setup only: company and tax-code copies, how each company files, and the return layout (boxes). No tax figures, returns or filing yet (T2 to T6).

- **Copies:** companies (`erp-masterdata.company-changed.v1`) and tax codes (`erp-masterdata.tax-code-changed.v1`: code, names, kind vat, exempt or withholding, rate). Master data stays in MasterData; the copies are read-only here and a newer version replaces an older one.
- **Settings:** per company, the filing frequency (monthly or quarterly) and the due day (1 to 31; 31 means the end of the month). A company without saved settings shows monthly and 31 as the default. Saving takes the version read (the first save takes none).
- **Return layout:** per company, boxes on the sales or purchases side. A box has a code, names, an order and the tax codes it sums. Only vat and exempt codes go in boxes (withholding has its own summary in T4); a code is in at most one active box per side. *Start from the standard layout* makes standard, zero-rate and exempt boxes for each side from the known codes, once.
- **API** (`/api/erp-tax`): `dashboard`, `tax-codes`, `settings` (list, get, save per company), `boxes/{company}` (list, create, update with version, delete, `starter`).
- **Permissions:** `erp-tax.read` (dashboard), `.settings.read`, `.settings.write`, `.boxes.read`, `.boxes.write`. Company access follows the user's company scopes; a tenant-wide grant covers all companies.
- **Screens** (menu *Tax*): *Dashboard* (tiles are plain markup), *Tax settings* and *Return layout* (plain markup: rows with choices, numbers and checkboxes are forms, which MudTail has no component for; the page headers are MudTail's `PageHeader`). All texts are in Arabic and English, Arabic by default and right to left.
- **Limits in T1:** the migration is tested on PostgreSQL only; the SQL Server, MySQL and Oracle migrations are generated, not run.

## Plan

| Slice | Delivers |
| --- | --- |
| T0 **Done** | Finance 0.5.0: `tax-posted` event and replay |
| T1 **Built (local)** | This repo: copies, settings, return layout, permissions, dashboard counts |
| T2 | Copies of tax lines from `sales-posted` and `tax-posted`, tax control account totals from `journal-posted`, replay, the not-classified list |
| T3 | VAT return: boxes, carried forward, per-document listing, ledger difference, Returns screen |
| T4 | Withholding summaries, per-party lists, missing tax number list |
| T5 | Filing and amending with a reason, frozen snapshot, history, Excel, run event |
| T6 | Tax tile and replay in Reporting, Suite walk |

## Layout

Same layers as the other ERP modules: `Core` (company copy, tax code copy, settings, return box), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL), `Web` (Carter endpoints), `Client` (generated from `src/openapi/erp-tax.json`), `Admin` (Blazor WASM). See `docs/clean-architecture.md`.

Run the tests from the repo root: `dotnet run --project tests/ModularBlazor.Module.ERP.Tax.UnitTests` (and `.IntegrationTests`, needs Docker; `.Admin.Tests`).
