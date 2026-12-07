# Data flow diagrams

## Level 0 (context)
One system, four external parties.

| External entity | Sends to StockPilot | Receives from StockPilot |
|---|---|---|
| Owner / Manager | Business setup, products, prices, users, stock adjustments | Dashboard, low-stock alerts, reports |
| Cashier / Staff | Bills, quick stock checks | Product list, invoices |
| Supplier (planned) | Goods, supplier invoices | Purchase orders |
| Customer | Order, payment | Invoice |

## Level 1 (processes and data stores)
| Process | Input | Output | Stores |
|---|---|---|---|
| 1 Authentication | Email, password | Session cookie with tenant, role | D1 Users, D2 Tenants |
| 2 Product management | Product details | Product list | D3 Products |
| 3 Stock management | Adjustment (qty, reason) | New stock, movement row | D3 Products, D4 Stock movements |
| 4 Billing (POS) | Cart, payment mode, discount | Sale, invoice | D5 Sales, D6 Sale items |
| 5 Offline sync | Queued bills (ClientId) | Invoice number, status per bill | D5, D6, D3, D4 |
| 6 Dashboard and reports | Date window | KPIs, charts, lists | reads D3, D5 |
| 7 Purchases (planned) | Supplier invoice | Stock in | D7 Suppliers, D8 Purchases |

Key rules: a sale decreases stock and writes a `StockMovement(-qty, "Sale")`. A manual adjustment writes a movement too. Stock never changes without a movement row.

## Level 2: Billing and offline sync
1. Billing page loads products from `/api/sync/products` and copies them into IndexedDB.
2. Cashier builds a cart. Totals are computed on the device (price includes GST).
3. Complete sale creates a bill with a new `clientId`.
4. If online, POST `/api/sync/sales` (after fetching a fresh CSRF token). Server returns `ok` with an invoice number.
5. If the request fails or the device is offline, the bill is stored in the IndexedDB `outbox`, local stock is reduced, status pill shows "N to sync".
6. On the `online` event, on page load and every 30 s, `SP.flush()` posts all outbox bills.
7. Server checks `(TenantId, ClientId)`. Known id: returns `duplicate` (safe retry). New: validates, assigns invoice number, writes Sale + SaleItems + StockMovements in one transaction.
8. Client deletes synced bills from the outbox. Rejected bills stay flagged "need review".
