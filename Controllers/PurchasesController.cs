using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Manager)]
public class PurchasesController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public PurchasesController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    public async Task<IActionResult> Index()
    {
        var list = await _db.Purchases
            .Include(p => p.Supplier)
            .AsNoTracking()
            .OrderByDescending(p => p.PurchaseDate)
            .ThenByDescending(p => p.Id)
            .Take(200)
            .ToListAsync();
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Suppliers = await _db.Suppliers.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
        ViewBag.Products = await _db.Products.Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        int supplierId,
        string? supplierInvoiceNo,
        DateOnly purchaseDate,
        string paymentStatus,
        string? notes,
        int[] productId,
        int[] qty,
        decimal[] unitCost)
    {
        var supplier = await _db.Suppliers.FindAsync(supplierId);
        if (supplier == null)
            ModelState.AddModelError("", "Please select a valid supplier.");

        var validLines = new List<(Product product, int qty, decimal cost)>();
        if (productId != null && qty != null && unitCost != null)
        {
            var len = Math.Min(productId.Length, Math.Min(qty.Length, unitCost.Length));
            var ids = productId.Take(len).Distinct().ToList();
            var prodMap = await _db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

            for (int i = 0; i < len; i++)
            {
                if (qty[i] > 0 && prodMap.TryGetValue(productId[i], out var prod))
                {
                    validLines.Add((prod, qty[i], Math.Max(0, unitCost[i])));
                }
            }
        }

        if (validLines.Count == 0)
            ModelState.AddModelError("", "Add at least one product with quantity greater than 0.");

        if (!ModelState.IsValid)
        {
            ViewBag.Suppliers = await _db.Suppliers.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
            ViewBag.Products = await _db.Products.Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync();
            return View();
        }

        await using var tx = await _db.Database.BeginTransactionAsync();

        var purchase = new Purchase
        {
            SupplierId = supplier!.Id,
            SupplierInvoiceNo = string.IsNullOrWhiteSpace(supplierInvoiceNo) ? null : supplierInvoiceNo.Trim(),
            PurchaseDate = purchaseDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : purchaseDate,
            PaymentStatus = string.IsNullOrWhiteSpace(paymentStatus) ? "Paid" : paymentStatus,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedBy = _tp.UserName,
            TotalAmount = validLines.Sum(l => l.qty * l.cost)
        };

        foreach (var line in validLines)
        {
            var lineTotal = line.qty * line.cost;
            purchase.Items.Add(new PurchaseItem
            {
                ProductId = line.product.Id,
                ProductName = line.product.Name,
                Qty = line.qty,
                UnitCost = line.cost,
                LineTotal = lineTotal
            });

            line.product.Stock += line.qty;
            if (line.cost > 0) line.product.CostPrice = line.cost;
            line.product.UpdatedAt = DateTime.UtcNow;

            _db.StockMovements.Add(new StockMovement
            {
                ProductId = line.product.Id,
                Quantity = line.qty,
                Reason = "Purchase",
                Note = $"{supplier.Name}{(string.IsNullOrEmpty(purchase.SupplierInvoiceNo) ? "" : $" ({purchase.SupplierInvoiceNo})")}",
                CreatedBy = _tp.UserName
            });
        }

        _db.Purchases.Add(purchase);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Msg"] = $"Purchase saved. Stock updated for {validLines.Count} item(s).";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var purchase = await _db.Purchases
            .Include(p => p.Supplier)
            .Include(p => p.Items)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);
        return purchase == null ? NotFound() : View(purchase);
    }
}
