using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

public class ProductsController : Controller
{
    private const string EditRoles = Roles.Owner + "," + Roles.Manager;
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public ProductsController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    public async Task<IActionResult> Index(string? q, bool low = false)
    {
        var query = _db.Products.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(p => p.Name.Contains(q) || (p.Sku != null && p.Sku.Contains(q)) || p.Barcode == q);
        }
        if (low) query = query.Where(p => p.Stock <= p.ReorderLevel);

        ViewBag.Q = q;
        ViewBag.Low = low;
        return View(await query.OrderBy(p => p.Name).Take(500).ToListAsync());
    }

    [Authorize(Roles = EditRoles), HttpGet]
    public IActionResult Create() => View("Edit", new Product());

    [Authorize(Roles = EditRoles), HttpPost]
    public async Task<IActionResult> Create(
        [Bind("Name,Sku,Barcode,Unit,Category,BatchNo,ExpiryDate,Variant,CostPrice,SellPrice,GstRate,Stock,ReorderLevel,IsActive")] Product p)
    {
        Normalize(p);
        if (p.Stock < 0) ModelState.AddModelError(nameof(p.Stock), "Opening stock cannot be negative.");
        if (await SkuTaken(p.Sku, 0)) ModelState.AddModelError(nameof(p.Sku), "Another product already uses this SKU.");
        if (!ModelState.IsValid) return View("Edit", p);

        _db.Products.Add(p);
        await _db.SaveChangesAsync();

        if (p.Stock > 0)
        {
            _db.StockMovements.Add(new StockMovement
            {
                ProductId = p.Id,
                Quantity = p.Stock,
                Reason = "Opening stock",
                CreatedBy = _tp.UserName
            });
            await _db.SaveChangesAsync();
        }
        TempData["Msg"] = $"{p.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = EditRoles), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.Products.FindAsync(id);
        return p == null ? NotFound() : View(p);
    }

    [Authorize(Roles = EditRoles), HttpPost]
    public async Task<IActionResult> Edit(int id, IFormCollection _)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null) return NotFound();

        var ok = await TryUpdateModelAsync(p, "",
            x => x.Name, x => x.Sku, x => x.Barcode, x => x.Unit, x => x.Category,
            x => x.BatchNo, x => x.ExpiryDate, x => x.Variant,
            x => x.CostPrice, x => x.SellPrice, x => x.GstRate, x => x.ReorderLevel, x => x.IsActive);

        Normalize(p);
        if (await SkuTaken(p.Sku, p.Id)) { ModelState.AddModelError(nameof(p.Sku), "Another product already uses this SKU."); ok = false; }
        if (!ok || !ModelState.IsValid) return View(p);

        p.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Msg"] = $"{p.Name} updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = EditRoles), HttpGet]
    public IActionResult Import() => View();

    [Authorize(Roles = EditRoles), HttpGet]
    public IActionResult SampleCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Name,Sku,Barcode,Unit,Category,CostPrice,SellPrice,GstRate,Stock,ReorderLevel");
        sb.AppendLine("\"TMT Steel Bar 12mm\",\"TMT-12\",\"8901001001\",\"kg\",\"Steel\",52.00,58.00,18,500,50");
        sb.AppendLine("\"Portland Cement 50kg\",\"CEM-50\",\"8901001002\",\"bag\",\"Cement\",340.00,385.00,28,120,20");
        sb.AppendLine("\"Binding Wire Roll\",\"BW-01\",\"8901001003\",\"kg\",\"Hardware\",65.00,78.00,18,80,15");
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", "StockPilot-Products-Template.csv");
    }

    [Authorize(Roles = EditRoles), HttpPost]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Msg"] = "Please select a CSV file to upload.";
            return View();
        }

        var existingSkus = new HashSet<string>(
            await _db.Products.AsNoTracking().Where(p => p.Sku != null).Select(p => p.Sku!).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        int lineNo = 0, added = 0, skipped = 0;
        var addedList = new List<Product>();

        while (await reader.ReadLineAsync() is { } line)
        {
            lineNo++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = ParseCsvLine(line);
            if (lineNo == 1 && cols.Count > 0 && cols[0].Equals("Name", StringComparison.OrdinalIgnoreCase))
                continue;

            var name = cols.Count > 0 ? cols[0].Trim() : "";
            if (string.IsNullOrWhiteSpace(name)) { skipped++; continue; }

            var sku = cols.Count > 1 && !string.IsNullOrWhiteSpace(cols[1]) ? cols[1].Trim() : null;
            if (sku != null && existingSkus.Contains(sku)) { skipped++; continue; }

            decimal.TryParse(cols.Count > 5 ? cols[5] : "0", NumberStyles.Any, CultureInfo.InvariantCulture, out var cost);
            decimal.TryParse(cols.Count > 6 ? cols[6] : "0", NumberStyles.Any, CultureInfo.InvariantCulture, out var sell);
            decimal.TryParse(cols.Count > 7 ? cols[7] : "0", NumberStyles.Any, CultureInfo.InvariantCulture, out var gst);
            int.TryParse(cols.Count > 8 ? cols[8] : "0", NumberStyles.Any, CultureInfo.InvariantCulture, out var stock);
            int.TryParse(cols.Count > 9 ? cols[9] : "5", NumberStyles.Any, CultureInfo.InvariantCulture, out var reorder);

            var p = new Product
            {
                Name = name,
                Sku = sku,
                Barcode = cols.Count > 2 && !string.IsNullOrWhiteSpace(cols[2]) ? cols[2].Trim() : null,
                Unit = cols.Count > 3 && !string.IsNullOrWhiteSpace(cols[3]) ? cols[3].Trim() : "pcs",
                Category = cols.Count > 4 && !string.IsNullOrWhiteSpace(cols[4]) ? cols[4].Trim() : null,
                CostPrice = Math.Max(0, cost),
                SellPrice = Math.Max(0, sell),
                GstRate = Math.Clamp(gst, 0, 28),
                Stock = Math.Max(0, stock),
                ReorderLevel = Math.Max(0, reorder),
                IsActive = true
            };

            _db.Products.Add(p);
            addedList.Add(p);
            if (sku != null) existingSkus.Add(sku);
            added++;
        }

        if (added > 0)
        {
            await _db.SaveChangesAsync();
            foreach (var p in addedList.Where(x => x.Stock > 0))
            {
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = p.Id,
                    Quantity = p.Stock,
                    Reason = "CSV Import",
                    CreatedBy = _tp.UserName
                });
            }
            await _db.SaveChangesAsync();
        }

        TempData["Msg"] = $"Import complete: {added} products added{(skipped > 0 ? $", {skipped} skipped" : "")}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Barcodes(int? id, int copies = 12)
    {
        ViewBag.Biz = await _db.Tenants.AsNoTracking().FirstAsync(t => t.Id == _tp.TenantId);
        ViewBag.Copies = Math.Clamp(copies, 1, 100);

        if (id.HasValue)
        {
            var single = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id.Value);
            if (single == null) return NotFound();
            ViewBag.SingleMode = true;
            return View(new List<Product> { single });
        }

        ViewBag.SingleMode = false;
        var all = await _db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).Take(100).ToListAsync();
        return View(all);
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }

    private static void Normalize(Product p)
    {
        p.Name = p.Name?.Trim() ?? "";
        p.Sku = string.IsNullOrWhiteSpace(p.Sku) ? null : p.Sku.Trim();
        p.Barcode = string.IsNullOrWhiteSpace(p.Barcode) ? null : p.Barcode.Trim();
        p.Unit = string.IsNullOrWhiteSpace(p.Unit) ? "pcs" : p.Unit.Trim();
        p.BatchNo = string.IsNullOrWhiteSpace(p.BatchNo) ? null : p.BatchNo.Trim();
        p.Variant = string.IsNullOrWhiteSpace(p.Variant) ? null : p.Variant.Trim();
    }

    private Task<bool> SkuTaken(string? sku, int exceptId) =>
        sku == null ? Task.FromResult(false) : _db.Products.AnyAsync(x => x.Sku == sku && x.Id != exceptId);
}