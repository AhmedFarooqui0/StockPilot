# Build log

## Milestone 1: MVP foundation (Dec 2026)

### Done
| Area | What exists |
|---|---|
| Project | ASP.NET Core MVC (.NET 10), EF Core + SQLite, VS Code launch/tasks config |
| Auth | Register shop (creates tenant + owner), sign in/out, cookie session (14 days sliding), roles Owner/Manager/Cashier |
| Multi-tenant | `TenantId` on all business tables, global query filters, automatic stamping |
| Dashboard | Sales today, stock value, active products, low-stock list, 7-day bar chart, recent bills |
| Products | List with search and low-stock filter, add, edit, active flag, GST rate, reorder level |
| Stock | Adjust stock (in/out with reason), full movement history per product, opening stock logged |
| Billing (POS) | Product search, barcode/SKU Enter-to-add, cart, discount, payment mode, customer name, F9 to complete |
| Offline | Service worker (app shell + page fallback), IndexedDB product cache, outbox queue, auto-sync, idempotent server endpoint, status pill |
| Sales | Sales list, printable GST-inclusive invoice |
| UI | Hand-written CSS, no frameworks, responsive down to phone width, inline SVG icons |
| Docs | README, CLAUDE.md, DFD.md, this log |

### Decisions
- MVC with Razor views throughout (owner's requirement). The only JSON endpoints are `/api/sync/*` for offline.
- PWA instead of a store app: no Play Store fee, installable, camera available for barcode later.
- SQLite for dev (zero setup). Quantities are `int` because of SQLite decimal limits.
- Prices are GST-inclusive; tax is derived.
- Offline bills accepted even if stock goes negative; invoice number assigned at sync.
- No CDN or web fonts, so the app loads fully offline.

### Known gaps
- **Not compiled yet** (no SDK in the authoring environment). Expect small build errors on first `dotnet build`.
- `EnsureCreated` is used, not migrations.
- Offline invoice numbering is provisional; GST needs gap-free series (roadmap item).
- No staff management UI, no password reset, no suppliers/purchases yet.
- Cached pages remain on the device until sign-out; shared counters should sign out each shift.
- No automated tests.
- Dashboard aggregates in memory (fine for thousands of rows, not millions).

### Next
See roadmap in `CLAUDE.md`.
