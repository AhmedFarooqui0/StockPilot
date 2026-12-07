using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

public class DashboardController : Controller
{
    private readonly AppDbContext _db;
    public DashboardController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var istNow = Fmt.ToIst(DateTime.UtcNow);
        var todayStartUtc = istNow.Date.AddHours(-5.5);
        var weekStartUtc = todayStartUtc.AddDays(-6);

        var week = await _db.Sales.AsNoTracking()
            .Where(s => s.CreatedAt >= weekStartUtc)
            .Select(s => new { s.Id, s.CreatedAt, s.Total, s.Tax })
            .ToListAsync();

        var products = await _db.Products.AsNoTracking().Where(p => p.IsActive).ToListAsync();
        var prodCostMap = products.ToDictionary(p => p.Id, p => p.CostPrice);

        var low = products.Where(p => p.Stock <= p.ReorderLevel).OrderBy(p => p.Stock).ToList();
        var today = week.Where(s => s.CreatedAt >= todayStartUtc).ToList();

        // Today's estimated profit (taxable revenue minus item cost)
        var todaySaleIds = today.Select(s => s.Id).ToList();
        var todayItems = todaySaleIds.Count == 0
            ? new()
            : await _db.SaleItems.AsNoTracking()
                .Where(i => todaySaleIds.Contains(i.SaleId))
                .Select(i => new { i.ProductId, i.Qty })
                .ToListAsync();

        decimal todayCost = todayItems.Sum(i => prodCostMap.GetValueOrDefault(i.ProductId, 0m) * i.Qty);
        decimal todayTaxable = today.Sum(s => s.Total - s.Tax);
        ViewBag.TodayProfit = todayTaxable - todayCost;

        // Total pending customer udhaar (baaki)
        var dueBalances = await _db.Customers.AsNoTracking()
            .Where(c => c.IsActive && c.Balance > 0)
            .Select(c => c.Balance)
            .ToListAsync();
        ViewBag.TotalUdhaar = dueBalances.Sum();
        ViewBag.DueCustomerCount = dueBalances.Count;

        // Products expiring within 30 days (including already expired with stock > 0)
        var todayDate = DateOnly.FromDateTime(istNow);
        var limitDate = todayDate.AddDays(30);
        var expiring = products
            .Where(p => p.ExpiryDate.HasValue && p.ExpiryDate.Value <= limitDate && p.Stock > 0)
            .OrderBy(p => p.ExpiryDate!.Value)
            .ToList();
        ViewBag.Expiring = expiring.Take(8).ToList();
        ViewBag.ExpiringCount = expiring.Count;

        var vm = new DashboardVm
        {
            TodaySales = today.Sum(s => s.Total),
            TodayBills = today.Count,
            ProductCount = products.Count,
            LowStockCount = low.Count,
            StockValue = products.Sum(p => p.CostPrice * p.Stock),
            LowStock = low.Take(8).ToList(),
            Recent = await _db.Sales.AsNoTracking().OrderByDescending(s => s.Id).Take(6).ToListAsync(),
            Week = Enumerable.Range(0, 7).Select(i =>
            {
                var day = istNow.Date.AddDays(i - 6);
                var total = week.Where(s => Fmt.ToIst(s.CreatedAt).Date == day).Sum(s => s.Total);
                return new DayBar(day.ToString("ddd", CultureInfo.InvariantCulture), total);
            }).ToList()
        };
        return View(vm);
    }
}