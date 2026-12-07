using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

public class SalesController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public SalesController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    public async Task<IActionResult> Index() =>
        View(await _db.Sales.AsNoTracking().OrderByDescending(s => s.Id).Take(200).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var sale = await _db.Sales.AsNoTracking().Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id);
        if (sale == null) return NotFound();

        var noteKey = $"Return {sale.InvoiceNo}";
        var returnedMoves = await _db.StockMovements
            .AsNoTracking()
            .Where(m => m.Reason == "Return" && m.Note == noteKey)
            .ToListAsync();

        ViewBag.Biz = await _db.Tenants.AsNoTracking().FirstAsync(t => t.Id == _tp.TenantId);
        ViewBag.ReturnedByProduct = returnedMoves
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        ViewBag.ReturnedMoves = returnedMoves.OrderByDescending(m => m.CreatedAt).ToList();

        return View(sale);
    }

    [Authorize(Roles = Roles.Owner + "," + Roles.Manager), HttpPost]
    public async Task<IActionResult> ReturnItems(int id, int[] productIds, int[] qtys, string? note)
    {
        var sale = await _db.Sales.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id);
        if (sale == null) return NotFound();

        if (productIds == null || qtys == null || productIds.Length != qtys.Length)
        {
            TempData["Msg"] = "Invalid return request.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var noteKey = $"Return {sale.InvoiceNo}";
        var alreadyReturned = await _db.StockMovements
            .Where(m => m.Reason == "Return" && m.Note == noteKey)
            .GroupBy(m => m.ProductId)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(x => x.Quantity));

        var ratio = sale.Gross > 0 ? (sale.Total / sale.Gross) : 1m;
        decimal refundTotal = 0m;
        int totalReturnedQty = 0;

        await using var tx = await _db.Database.BeginTransactionAsync();

        for (int idx = 0; idx < productIds.Length; idx++)
        {
            int pid = productIds[idx];
            int reqQty = qtys[idx];
            if (reqQty <= 0) continue;

            var line = sale.Items.FirstOrDefault(i => i.ProductId == pid);
            if (line == null) continue;

            int prevRet = alreadyReturned.GetValueOrDefault(pid, 0);
            int maxAllowed = line.Qty - prevRet;
            if (reqQty > maxAllowed)
            {
                await tx.RollbackAsync();
                TempData["Msg"] = $"Cannot return more than {maxAllowed} of {line.ProductName}.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var prod = await _db.Products.FirstOrDefaultAsync(p => p.Id == pid);
            if (prod != null)
            {
                prod.Stock += reqQty;
                prod.UpdatedAt = DateTime.UtcNow;
            }

            _db.StockMovements.Add(new StockMovement
            {
                ProductId = pid,
                Quantity = reqQty,
                Reason = "Return",
                Note = noteKey,
                CreatedBy = _tp.UserName
            });

            var lineRefund = Math.Round(reqQty * line.UnitPrice * ratio, 2);
            refundTotal += lineRefund;
            totalReturnedQty += reqQty;
        }

        if (totalReturnedQty == 0)
        {
            await tx.RollbackAsync();
            TempData["Msg"] = "Enter at least 1 quantity to return.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // If the original bill was on Credit (Udhaar), automatically reduce customer's due balance.
        if (sale.PaymentMode == "Credit" && sale.CustomerId.HasValue && refundTotal > 0)
        {
            var cust = await _db.Customers.FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
            if (cust != null)
            {
                cust.Balance -= refundTotal;
                _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                {
                    CustomerId = cust.Id,
                    SaleId = sale.Id,
                    Amount = -refundTotal,
                    PaymentMode = "Return",
                    Note = string.IsNullOrWhiteSpace(note) ? $"Credit Note ({sale.InvoiceNo})" : $"Return {sale.InvoiceNo}: {note.Trim()}",
                    CreatedBy = _tp.UserName
                });
            }
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Msg"] = sale.PaymentMode == "Credit" && sale.CustomerId.HasValue
            ? $"Return recorded ({totalReturnedQty} items). ₹{refundTotal:N2} adjusted in customer khata."
            : $"Return recorded ({totalReturnedQty} items). Refund ₹{refundTotal:N2} ({sale.PaymentMode}) & stock restored.";

        return RedirectToAction(nameof(Details), new { id });
    }
}