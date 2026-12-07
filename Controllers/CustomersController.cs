using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

public class CustomersController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public CustomersController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    public async Task<IActionResult> Index(string? q, bool dueOnly = false)
    {
        var query = _db.Customers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(c => c.Name.Contains(q) || (c.Phone != null && c.Phone.Contains(q)));
        }
        if (dueOnly) query = query.Where(c => c.Balance > 0);

        ViewBag.Q = q;
        ViewBag.DueOnly = dueOnly;
        var list = await query.OrderByDescending(c => c.Balance).ThenBy(c => c.Name).Take(500).ToListAsync();
        ViewBag.TotalDue = list.Where(c => c.Balance > 0).Sum(c => c.Balance);
        return View(list);
    }

    [HttpGet]
    public IActionResult Create() => View("Edit", new Customer());

    [HttpPost]
    public async Task<IActionResult> Create([Bind("Name,Phone,Address,Gstin,Balance,IsActive")] Customer c)
    {
        c.Name = c.Name?.Trim() ?? "";
        c.Phone = string.IsNullOrWhiteSpace(c.Phone) ? null : c.Phone.Trim();
        if (!ModelState.IsValid) return View("Edit", c);

        await using var tx = await _db.Database.BeginTransactionAsync();
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();

        if (c.Balance != 0)
        {
            _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
            {
                CustomerId = c.Id,
                Amount = c.Balance,
                PaymentMode = "Opening",
                Note = "Opening balance",
                CreatedBy = _tp.UserName
            });
            await _db.SaveChangesAsync();
        }
        await tx.CommitAsync();

        TempData["Msg"] = $"Customer {c.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        return c == null ? NotFound() : View(c);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, IFormCollection _)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c == null) return NotFound();

        // Balance is updated only through ledger entries (credit sales or payments).
        var ok = await TryUpdateModelAsync(c, "", x => x.Name, x => x.Phone, x => x.Address, x => x.Gstin, x => x.IsActive);
        c.Name = c.Name?.Trim() ?? "";
        if (!ok || !ModelState.IsValid) return View(c);

        await _db.SaveChangesAsync();
        TempData["Msg"] = $"Customer {c.Name} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Ledger(int id)
    {
        var c = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();

        var entries = await _db.CustomerLedgerEntries
            .Where(e => e.CustomerId == id)
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Take(200)
            .AsNoTracking()
            .ToListAsync();

        ViewBag.Entries = entries;
        ViewBag.ShopName = User.FindFirst("biz")?.Value ?? "our shop";
        return View(c);
    }

    [HttpPost]
    public async Task<IActionResult> RecordEntry(int customerId, string type, decimal amount, string paymentMode, string? note)
    {
        var c = await _db.Customers.FindAsync(customerId);
        if (c == null) return NotFound();
        if (amount <= 0)
        {
            TempData["Msg"] = "Amount must be greater than 0.";
            return RedirectToAction(nameof(Ledger), new { id = customerId });
        }

        // "Jama" reduces balance (-amount), "Udhaar" increases balance (+amount)
        var signed = type == "Udhaar" ? amount : -amount;

        await using var tx = await _db.Database.BeginTransactionAsync();
        c.Balance += signed;
        _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
        {
            CustomerId = c.Id,
            Amount = signed,
            PaymentMode = string.IsNullOrWhiteSpace(paymentMode) ? "Cash" : paymentMode,
            Note = string.IsNullOrWhiteSpace(note) ? (type == "Udhaar" ? "Manual udhaar" : "Payment received") : note.Trim(),
            CreatedBy = _tp.UserName
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Msg"] = type == "Udhaar"
            ? $"₹{amount:N2} udhaar added to {c.Name}."
            : $"₹{amount:N2} payment received from {c.Name}.";
        return RedirectToAction(nameof(Ledger), new { id = customerId });
    }
}