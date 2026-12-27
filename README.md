# ModularBlazor.Module.ERP.Tax

Tax returns for the ModularBlazor ERP: VAT returns per company and period, withholding summaries, filing and amending with a frozen snapshot. See `erp-architecture-plan.md` (phase 17) for the plan and its decisions.

**Status: T4 (module version 0.4.0).** The setup (T1), the feed from Finance (T2), the VAT return for a period (T3) and the withholding summaries (T4). Filing and amending are not here yet (T5).

- **Copies:** companies (`erp-masterdata.company-changed.v1`) and tax codes (`erp-masterdata.tax-code-changed.v1`: code, names, kind vat, exempt or withholding, rate). Master data stays in MasterData; the copies are read-only here and a newer version replaces an older one.
- **Posted documents (T2):** from `erp-finance.sales-posted.v1` (invoices and credit notes), `erp-finance.tax-posted.v1` (bills and debit notes with their tax lines; receipts and payments that withheld, with code, rate, base and amount) and `erp-finance.journal-posted.v1`. A posted document never changes, so a copy is made once and the same event again (Finance's admin replay: kinds `sales-posted`, `tax-posted`, `journal-posted`) changes nothing. Amounts are in the company's base currency. A document that arrives before its company or tax code is kept; the copies of those are only looked up when a list is asked for.
- **Tax accounts:** the accountant names, per company, the ledger accounts that hold output VAT, input VAT, withholding we owe and withholding we hold (Finance does not publish its posting rules, so they are named here). The module keeps the debit and credit of every account by month, from `journal-posted`, and shows those of the tax accounts by year; T3 compares them with the return.
- **Not classified:** a tax line of a sales or purchase document is listed with a reason when it has no tax code (`no-code`), its code is unknown here or is a withholding code (`unknown-code`), or the company has a return layout and no active box of that side holds the code (`no-box`). Optional date range, at most 500 lines per call. T3 will refuse filing while any is left.
- **VAT return (T3):** worked out from the stored copies each time it is asked for, nothing is saved yet (filing and freezing is T5). The period is monthly or quarterly by the company's setting and a document belongs to the period of its own date. Each active box of the layout sums the net and tax of the lines whose tax code it holds, taking credit notes and debit notes off. Output tax is the sales boxes, input tax the purchases boxes. Output less input less what was carried in is *payable* when positive; when negative nothing is payable and the excess is *carried forward* into the next period (the chain starts at the company's first document; before T5 nothing filed overrides it). The due date is the due day of the month after the period (31 = its last day).
- **Ledger check:** for the months of the period, credit less debit of the accounts named output VAT and debit less credit of those named input VAT, set against the return. The difference is shown, never forced (documents go by their date, entries by theirs). Without such accounts the check is left out.
- **Documents behind a box:** each tax line of the period with its signed net and tax, party and tax number, optionally for one box (at most 1000 lines per call).
- **Withholding (T4):** from the withholding of receipts and payments, in the same periods as the VAT return. *Payable* (direction `payable`): tax we withheld from suppliers when we paid them, owed to the authority. *Receivable*: tax customers withheld from us, a credit we hold. Per period and tax code: documents, base and amount withheld. A per-party list (party, tax number, code, totals, and the documents behind it) is the data for the certificates. A withholding whose party has no tax number is flagged and listed in the *missing tax number* list (optionally by date range and direction), because its certificate cannot be made. Nothing here is posted or sent.
- **Settings:** per company, the filing frequency (monthly or quarterly) and the due day (1 to 31; 31 means the end of the month). A company without saved settings shows monthly and 31 as the default. Saving takes the version read (the first save takes none).
- **Return layout:** per company, boxes on the sales or purchases side. A box has a code, names, an order and the tax codes it sums. Only vat and exempt codes go in boxes (withholding has its own summary in T4); a code is in at most one active box per side. *Start from the standard layout* makes standard, zero-rate and exempt boxes for each side from the known codes, once.
- **API** (`/api/erp-tax`): `dashboard`, `tax-codes`, `settings` (list, get, save per company), `boxes/{company}` (list, create, update with version, delete, `starter`), `control-accounts/{company}` (list, set, delete), `ledger/{company}?year=`, `not-classified/{company}?from=&to=`, `returns/{company}?year=` (the periods of a year), `returns/{company}/{year}/{period}` and `returns/{company}/{year}/{period}/documents?box=`, `withholding/{company}/{year}/{period}`, `withholding/{company}/{year}/{period}/parties?direction=&code=`, `withholding/{company}/missing-tax-numbers?from=&to=&direction=`.
- **Permissions:** `erp-tax.read` (dashboard), `.settings.read`, `.settings.write`, `.boxes.read`, `.boxes.write`, `.documents.read` (tax lines, the not-classified list and the ledger totals), `.returns.read` (the VAT return, its documents and the ledger check), `.withholding.read` (the withholding summaries, per-party lists and missing tax numbers). Company access follows the user's company scopes; a tenant-wide grant covers all companies.
- **Screens** (menu *Tax*): *Dashboard* (tiles are plain markup), *Tax settings*, *Return layout*, *Tax accounts*, *Not classified*, *VAT returns* and *Withholding tax* (the list of periods is MudTail's data table; everything else is plain markup: rows with choices, numbers and checkboxes are forms, which MudTail has no component for; the page headers are MudTail's `PageHeader`). All texts are in Arabic and English, Arabic by default and right to left.
- **Limits in T1:** the migration is tested on PostgreSQL only; the SQL Server, MySQL and Oracle migrations are generated, not run.

## Plan

| Slice | Delivers |
| --- | --- |
| T0 **Done** | Finance 0.5.0: `tax-posted` event and replay |
| T1 **Done** | This repo: copies, settings, return layout, permissions, dashboard counts |
| T2 **Done** | Copies of tax lines from `sales-posted` and `tax-posted`, tax account totals from `journal-posted`, replay-safe handlers, the not-classified list |
| T3 **Done** | VAT return: boxes, carried forward, per-document listing, ledger difference, Returns screen |
| T4 **Built (local)** | Withholding summaries, per-party lists, missing tax number list |
| T5 | Filing and amending with a reason, frozen snapshot, history, Excel, run event |
| T6 | Tax tile and replay in Reporting, Suite walk |

## Layout

Same layers as the other ERP modules: `Core` (company copy, tax code copy, settings, return box, tax document, ledger balance, tax account), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL), `Web` (Carter endpoints), `Client` (generated from `src/openapi/erp-tax.json`), `Admin` (Blazor WASM). See `docs/clean-architecture.md`.

Run the tests from the repo root: `dotnet run --project tests/ModularBlazor.Module.ERP.Tax.UnitTests` (and `.IntegrationTests`, needs Docker; `.Admin.Tests`).
