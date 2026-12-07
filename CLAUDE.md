# CLAUDE.md: StockPilot project context

Read this file first. It tells any AI coding agent (or new developer) what this project is, how it is built, and what rules to follow.

## What this is
StockPilot is a multi-tenant SaaS inventory and billing app for Indian businesses (kirana, medical, garments, wholesale). Target: one product that suits both a small local shop and a large multi-counter store.
Owner's constraints: **C# + ASP.NET Core MVC for everything**, near-zero hosting cost, **must keep billing without internet**, clean professional UI that does not look AI-generated or like a Bootstrap template.

## Status (update this section when you change things)
- Milestone 1 (MVP foundation) is written: auth, dashboard, products, stock adjust, offline-capable POS, sales list, invoice.
- **The code has NOT been compiled yet.** It was written without a .NET SDK available. First task for any agent with a shell: run `dotnet build`, fix every error and warning, then run the app and click through each screen.
- No automated tests yet.

## Stack
- .NET 10 (LTS), ASP.NET Core MVC with Razor views, C# with nullable enabled
- EF Core + SQLite for development (`App_Data/stockpilot.db`). Planned production DB: SQL Server or PostgreSQL
- Cookie authentication with `PasswordHasher<T>` (not full ASP.NET Identity yet)
- No CSS framework and no CDN. Hand-written `wwwroot/css/site.css`. System font stack. Inline SVG icons (`Services/Icons.cs`). Everything must load offline.
- Vanilla JavaScript only (no npm, no bundler)

## Folder map
```
Controllers/   Account, Dashboard, Products, Stock, Billing, Sales (MVC), Sync (JSON API for offline)
Models/        Entities.cs (EF entities), ViewModels.cs (view models + sync payloads)
Data/          AppDbContext (tenant query filters, auto TenantId stamping)
Services/      TenantProvider (reads tenant from claims), Fmt (₹ and IST formatting), Icons
Views/         Razor views; Shared/_Layout (app), Shared/_Auth (sign in/register)
wwwroot/js/    offline.js (IndexedDB, outbox, sync), pos.js (billing screen)
wwwroot/sw.js  service worker (app shell + page fallback)
docs/          DFD.md, BUILD_LOG.md
```

## Architecture rules (do not break these)
1. **Multi-tenancy.** Every business table implements `ITenantEntity` and has a global query filter on `TenantId`. `AppDbContext.SaveChanges` stamps `TenantId` on new rows. Never query without the filter except for `AppUser` (login) and `Tenant`. Never accept `TenantId` from a request body.
2. **Stock only changes through a `StockMovement` row.** Quantity is signed. Product edit must never change `Stock` directly (use Stock/Adjust, sales sync, or opening stock).
3. **Prices are GST-inclusive** (MRP style). Tax is derived: `line * rate / (100 + rate)`. Do not add tax on top.
4. **Offline sync is idempotent.** Each bill has a client-generated `ClientId` (GUID); the server has a unique index on `(TenantId, ClientId)` and returns `duplicate` for repeats. Keep this property when changing `SyncController`.
5. **Offline bills are never rejected for low stock.** The sale already happened at the counter. Stock may go negative and is flagged on the dashboard.
6. Invoice numbers are assigned by the server at sync time (`INV-00001`). A bill made offline has no number until it syncs. Known gap, see roadmap.
7. Roles: Owner, Manager, Cashier. Cashier can bill and view sales/products. Only Owner/Manager can create/edit products and adjust stock.
8. The fallback authorization policy requires login everywhere. Use `[AllowAnonymous]` only for login/register.
9. Dates are stored in UTC and shown in IST via `Fmt`.
10. Never inject user text with `innerHTML` in JS. Use `textContent` / `createElement`.

## SQLite limitations to remember
EF Core's SQLite provider cannot `SUM`, `ORDER BY` or compare `decimal` in SQL. Quantities are `int`, and money totals are summed in memory (see `DashboardController`). When moving to SQL Server/PostgreSQL these can become SQL aggregates. Fractional quantities (kg, litre) need a decimal quantity design first.

## UI design system
- Palette: ink `#14202B` (sidebar), canvas `#EEF1F3`, card `#FFFFFF`, line `#DCE2E7`, text `#18242E`, muted `#62717E`, ledger green `#1E7A5C` (primary), gold `#A8730A` (low stock/offline), red `#B3261E`.
- Tone: dense, calm, business software. Sentence case, plain verbs, no all-caps labels, no gradients, no decorative shadows, radius 5px controls / 8px panels. Numbers use tabular figures and Indian grouping (₹1,23,456.00).
- Specific button labels ("Save changes", "Add product"). Errors say what is wrong and how to fix it.
- Keep keyboard focus visible. Layout must work at 360px width.

## Commands
```bash
dotnet restore
dotnet build
dotnet run              # http://localhost:5080
dotnet watch run        # hot reload
```
Offline testing: Chrome DevTools > Network > Offline, after opening Billing once online.

## Roadmap (next, in order)
1. Compile, fix, smoke test. Add EF Core migrations (replace `EnsureCreated`).
2. Suppliers and purchase orders / goods received (stock in with supplier invoice).
3. Staff management screen (invite Cashier/Manager), change password.
4. Customer ledger (udhaar), payments, receipts.
5. Offline invoice number series per device (reserve ranges) for GST continuity.
6. Batch and expiry tracking; decimal quantities; barcode label printing; camera barcode scan.
7. Reports (profit, GST summary) with Excel/PDF export.
8. WhatsApp bill sharing (`wa.me` link first, WhatsApp Business API later).
9. Move to SQL Server/PostgreSQL, add automated tests, deploy.

## Working agreement for agents
- Make small, reviewable changes. Update `docs/BUILD_LOG.md` and the Status section above after each milestone.
- Keep the offline path working. After touching billing, `Sync`, `offline.js` or `sw.js`, re-test the offline flow.
- Do not add npm, Bootstrap, jQuery or CDN links without asking the owner.
- Explain trade-offs in Hinglish or English; the owner writes in Hinglish.
