using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

[Route("api/sync")]
public class SyncController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public SyncController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    [HttpGet("token")]
    public IActionResult Token([FromServices] IAntiforgery af) =>
        Ok(new { token = af.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpGet("products")]
    public async Task<IActionResult> Products()
    {
        var list = await _db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.Sku, p.Barcode, p.Unit, Price = p.SellPrice, Gst = p.GstRate, p.Stock })
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("customers")]
    public async Task<IActionResult> Customers()
    {
        var list = await _db.Customers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Phone, c.Balance })
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost("sales")]
    public async Task<IActionResult> Sales([FromBody] List<SalePayload>? sales)
    {
        if (sales == null || sales.Count == 0) return BadRequest();

        var tenant = await _db.Tenants.FirstAsync(t => t.Id == _tp.TenantId);
        var results = new List<object>();

        foreach (var s in sales)
        {
            var existing = await _db.Sales.AsNoTracking().FirstOrDefaultAsync(x => x.ClientId == s.ClientId);
            if (existing != null)
            {
                results.Add(new { clientId = s.ClientId, status = "duplicate", invoiceNo = existing.InvoiceNo, saleId = existing.Id });
                continue;
            }

            var error = Validate(s);
            var ids = s.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await _db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            if (error == null && ids.Any(id => !products.ContainsKey(id))) error = "A product on this bill no longer exists.";

            Customer? customer = null;
            if (error == null && s.CustomerId.HasValue)
            {
                customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == s.CustomerId.Value);
                if (customer == null) error = "Selected customer was not found.";
            }
            if (error == null && s.PaymentMode == "Credit" && customer == null)
                error = "Select a customer from the list for a Credit (Udhaar) bill.";

            if (error != null)
            {
                results.Add(new { clientId = s.ClientId, status = "rejected", error });
                continue;
            }

            await using var tx = await _db.Database.BeginTransactionAsync();

            var gross = s.Items.Sum(i => i.Qty * i.UnitPrice);
            var discount = Math.Clamp(s.Discount, 0, gross);
            var total = gross - discount;
            var lineTax = s.Items.Sum(i => i.Qty * i.UnitPrice * products[i.ProductId].GstRate / (100 + products[i.ProductId].GstRate));
            var tax = gross == 0 ? 0 : Math.Round(lineTax * (total / gross), 2);

            var seq = (await _db.Sales.MaxAsync(x => (int?)x.InvoiceSeq) ?? 0) + 1;
            var created = s.CreatedAtUtc == default || s.CreatedAtUtc > DateTime.UtcNow ? DateTime.UtcNow : s.CreatedAtUtc;
            var mode = s.PaymentMode is "Cash" or "UPI" or "Card" or "Credit" ? s.PaymentMode : "Cash";

            var sale = new Sale
            {
                ClientId = s.ClientId,
                InvoiceSeq = seq,
                InvoiceNo = $"{tenant.InvoicePrefix}-{seq:D5}",
                CustomerId = customer?.Id,
                CustomerName = customer != null ? customer.Name : (string.IsNullOrWhiteSpace(s.CustomerName) ? null : s.CustomerName.Trim()),
                PaymentMode = mode,
                Gross = gross,
                Discount = discount,
                Tax = tax,
                Total = total,
                CreatedAt = DateTime.SpecifyKind(created, DateTimeKind.Utc),
                SyncedAt = DateTime.UtcNow,
                WasOffline = s.Offline,
                CreatedBy = _tp.UserName
            };

            foreach (var i in s.Items)
            {
                var p = products[i.ProductId];
                sale.Items.Add(new SaleItem
                {
                    ProductId = p.Id,
                    ProductName = p.Name,
                    Qty = i.Qty,
                    UnitPrice = i.UnitPrice,
                    GstRate = p.GstRate,
                    LineTotal = i.Qty * i.UnitPrice
                });
                p.Stock -= i.Qty;
                p.UpdatedAt = DateTime.UtcNow;
                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = p.Id,
                    Quantity = -i.Qty,
                    Reason = "Sale",
                    Note = sale.InvoiceNo,
                    CreatedBy = _tp.UserName
                });
            }

            _db.Sales.Add(sale);
            await _db.SaveChangesAsync();

            if (mode == "Credit" && customer != null && total > 0)
            {
                customer.Balance += total;
                _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                {
                    CustomerId = customer.Id,
                    SaleId = sale.Id,
                    Amount = total,
                    PaymentMode = "Credit",
                    Note = $"Bill {sale.InvoiceNo}",
                    CreatedBy = _tp.UserName
                });
                await _db.SaveChangesAsync();
            }

            await tx.CommitAsync();
            results.Add(new { clientId = s.ClientId, status = "ok", invoiceNo = sale.InvoiceNo, saleId = sale.Id });
        }

        return Ok(new { results });
    }

    private static string? Validate(SalePayload s)
    {
        if (s.ClientId == Guid.Empty) return "Bill has no id.";
        if (s.Items.Count == 0) return "Bill has no items.";
        if (s.Items.Any(i => i.Qty <= 0 || i.UnitPrice < 0)) return "Bill has an invalid quantity or price.";
        return null;
    }
}