# StockPilot

StockPilot is an offline-first retail Point-of-Sale (POS) and inventory management web application built with **ASP.NET Core MVC** and **SQLite**. 

It was built to solve a common problem in local Indian retail shops: unstable internet connections shouldn't stop billing at the counter, and shop owners should still be able to check stock, daily sales, and customer credit (*Udhaar Khata*) from their phone.

---

## Key Features

- **Offline-First POS Billing:** Uses browser **IndexedDB** and a **Service Worker** (`sw.js`) to cache the product catalog locally. Cashiers can keep generating bills even when the internet drops, and queued invoices sync automatically once the connection returns.
- **Inventory & Stock Tracking:** Track product stock levels, purchase/selling prices, low-stock alerts, and automatic stock deductions on every sale.
- **Udhaar Khata (Customer Credit Ledger):** Maintain customer credit balances, record partial/full payments, and track pending dues directly alongside regular cash/UPI sales.
- **GST-Ready Invoicing:** Supports Indian currency (`₹`), tax calculations, and clean printable/mobile-friendly receipts.
- **Multi-Tenant Shop Isolation:** Multiple shops can run on the same deployment using Entity Framework Core global query filters (`TenantId`), keeping each store's inventory, bills, and customers completely isolated.
- **Role-Based Access:** Separate permissions for **Owners** (full reports, settings, staff management) and **Managers/Cashiers** (billing and day-to-day operations).
- **Installable PWA:** Works as a full-screen mobile/tablet app via Chrome's *Add to Home Screen* without needing a separate native build.

---

## Tech Stack

- **Backend:** C#, ASP.NET Core MVC (.NET)
- **Database & ORM:** SQLite, Entity Framework Core (Code-First Migrations)
- **Frontend:** Razor Views, HTML5, CSS3, Vanilla JavaScript
- **Offline Storage & Sync:** IndexedDB, Service Workers (PWA)
- **Deployment:** Self-contained Windows executable (`win-x64`) + Cloudflare Tunnel for secure remote mobile access without router port forwarding

---

## How Offline Sync Works

1. When a user logs in and opens the POS screen, product data is cached in the browser's **IndexedDB**.
2. During an outage, new invoices are saved locally in an offline queue with client-side validation.
3. Once connectivity is restored, a background sync routine pushes queued bills to a CSRF-protected ASP.NET Core API endpoint, updates stock counts in SQLite, and clears the local queue.

---

## Running Locally

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/download) (8.0 or later)

### Steps

1. Clone the repository
   bash
   git clone [https://github.com/YOUR-USERNAME/StockPilot.git](https://github.com/YOUR-USERNAME/StockPilot.git)
   cd StockPilot

2.Restore dependencies and run
dotnet restore
dotnet run 

3.StockPilot/
├── Controllers/       # MVC & API controllers (POS, Inventory, Khata, Auth, Sync)
├── Data/              # AppDbContext, EF Core migrations, multi-tenant query filters
├── Models/            # Entities and ViewModels
├── Views/             # Razor UI templates
├── wwwroot/
│   ├── js/            # Offline IndexedDB caching, billing logic, and sync scripts
│   └── sw.js          # Service Worker for offline asset caching
└── Program.cs         # App configuration, cookie auth, and SQLite setup

4.screen shots
<img width="1882" height="909" alt="image" src="https://github.com/user-attachments/assets/10087faa-0e49-4adc-b60d-2141b4d8e2da" />
<img width="1908" height="880" alt="image" src="https://github.com/user-attachments/assets/7eddb797-cb0e-4a3c-9aae-d58ee449454e" />
<img width="1882" height="879" alt="image" src="https://github.com/user-attachments/assets/36dcad05-fcf3-424e-9d84-8bd113c0af8f" />
<img width="1898" height="900" alt="image" src="https://github.com/user-attachments/assets/6c1dd681-bee2-4085-ac04-452fdf12c1f8" />
<img width="1906" height="901" alt="image" src="https://github.com/user-attachments/assets/4590172e-b54a-4119-84a8-fd47d79e50f0" />
<img width="1902" height="925" alt="image" src="https://github.com/user-attachments/assets/d86eb344-71fc-43f6-95b3-d3d4675d5766" />
<img width="1893" height="900" alt="image" src="https://github.com/user-attachments/assets/a2a9b06b-abc9-44fa-bf9e-437e68366274" />
<img width="1903" height="893" alt="image" src="https://github.com/user-attachments/assets/9f4aefcb-42a0-4ffd-9386-637a9a39dd57" />





