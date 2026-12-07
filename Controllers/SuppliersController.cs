
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Manager)]
public class SuppliersController : Controller
{
    private readonly AppDbContext _db;

    public SuppliersController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q)
    {
        var query = _db.Suppliers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(s => s.Name.Contains(q) || (s.Phone != null && s.Phone.Contains(q)) || (s.ContactPerson != null && s.ContactPerson.Contains(q)));
        }
        ViewBag.Q = q;
        return View(await query.OrderBy(s => s.Name).Take(300).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View("Edit", new Supplier());

    [HttpPost]
    public async Task<IActionResult> Create([Bind("Name,ContactPerson,Phone,Gstin,Address,IsActive")] Supplier s)
    {
        s.Name = s.Name?.Trim() ?? "";
        if (!ModelState.IsValid) return View("Edit", s);

        _db.Suppliers.Add(s);
        await _db.SaveChangesAsync();
        TempData["Msg"] = $"Supplier {s.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.Suppliers.FindAsync(id);
        return s == null ? NotFound() : View(s);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, IFormCollection _)
    {
        var s = await _db.Suppliers.FindAsync(id);
        if (s == null) return NotFound();

        var ok = await TryUpdateModelAsync(s, "", x => x.Name, x => x.ContactPerson, x => x.Phone, x => x.Gstin, x => x.Address, x => x.IsActive);
        s.Name = s.Name?.Trim() ?? "";
        if (!ok || !ModelState.IsValid) return View(s);

        await _db.SaveChangesAsync();
        TempData["Msg"] = $"Supplier {s.Name} updated.";
        return RedirectToAction(nameof(Index));
    }
}