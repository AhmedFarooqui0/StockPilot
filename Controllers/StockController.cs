using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Manager)]
public class StockController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;

    public StockController(AppDbContext db, ITenantProvider tp)
    {
        _db = db;
        _tp = tp;
    }

    [HttpGet]
    public async Task<IActionResult> Adjust(int id)
    {
        var vm = await Load(id, new StockAdjustVm());
        return vm == null ? NotFound() : View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Adjust(int id, StockAdjustVm form)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        var signed = form.Direction == "out" ? -form.Quantity : form.Quantity;
        if (ModelState.IsValid && product.Stock + signed < 0)
            ModelState.AddModelError(nameof(form.Quantity), $"Only {product.Stock} in stock. You cannot remove more than that.");

        if (!ModelState.IsValid)
        {
            var back = await Load(id, form);
            return View(back);
        }

        product.Stock += signed;
        product.UpdatedAt = DateTime.UtcNow;
        _db.StockMovements.Add(new StockMovement
        {
            ProductId = id, Quantity = signed, Reason = form.Reason, Note = form.Note?.Trim(), CreatedBy = _tp.UserName
        });
        await _db.SaveChangesAsync();

        TempData["Msg"] = $"Stock updated. {product.Name} now has {product.Stock} {product.Unit}.";
        return RedirectToAction("Index", "Products");
    }

    private async Task<StockAdjustVm?> Load(int id, StockAdjustVm vm)
    {
        var p = await _db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return null;
        vm.Product = p;
        vm.Recent = await _db.StockMovements.AsNoTracking()
            .Where(m => m.ProductId == id).OrderByDescending(m => m.Id).Take(10).ToListAsync();
        return vm;
    }
}
