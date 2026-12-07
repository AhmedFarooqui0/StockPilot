# StockPilot

Inventory and billing app for Indian shops, from small kirana stores to large multi-counter retailers.
Built with C# and ASP.NET Core MVC. Designed to keep billing even when the internet is down.

## Run it (VS Code)

1. Install the **.NET 10 SDK** (https://dotnet.microsoft.com/download) and **VS Code**.
2. In VS Code install the **C# Dev Kit** extension (it also installs the C# extension).
3. Open this folder (`File > Open Folder`).
4. Terminal:
   ```bash
   dotnet restore
   dotnet run
   ```
   or press **F5** (uses `.vscode/launch.json`). The app opens at http://localhost:5080
5. Click **Create your shop account**, keep "Add sample products" ticked, and open **Billing**.

The SQLite database is created automatically in `App_Data/`. Delete that folder to start fresh.

## Try offline billing

1. Open **Billing** once while online (this downloads the product list to your browser).
2. In Chrome DevTools open **Network** and set throttling to **Offline** (or turn off Wi-Fi).
3. Make a bill. The status pill turns amber and shows "1 to sync".
4. Go back online. The bill syncs within a few seconds and appears under **Sales**.

Service workers need `http://localhost` or HTTPS. Plain `http://` on a LAN IP will not enable offline mode.

## Docs

- `CLAUDE.md`: context for AI coding agents (read this first)
- `docs/DFD.md`: data flow diagrams explained
- `docs/BUILD_LOG.md`: what has been built, decisions, known gaps
