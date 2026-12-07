using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Manager)]
public class ReportsController : Controller
{
    private readonly AppDbContext _db;
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");

    public ReportsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to)
    {
        var todayIst = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Ist));
        var startDate = from ?? new DateOnly(todayIst.Year, todayIst.Month, 1);
        var endDate = to ?? todayIst;
        if (endDate < startDate) endDate = startDate;

        var (utcStart, utcEnd) = ToUtcRange(startDate, endDate);

        var sales = await _db.Sales
            .Include(s => s.Items)
            .Where(s => s.CreatedAt >= utcStart && s.CreatedAt < utcEnd)
            .OrderByDescending(s => s.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

        var prodCosts = await _db.Products
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Id, p => p.CostPrice);

        decimal totalSales = sales.Sum(s => s.Total);
        decimal totalTax = sales.Sum(s => s.Tax);
        decimal totalDiscount = sales.Sum(s => s.Discount);
        decimal taxableValue = totalSales - totalTax;

        decimal totalCost = 0;
        var slabMap = new Dictionary<decimal, (decimal taxable, decimal tax)>();

        foreach (var s in sales)
        {
            var ratio = s.Gross > 0 ? (s.Total / s.Gross) : 1m;
            foreach (var item in s.Items)
            {
                if (prodCosts.TryGetValue(item.ProductId, out var cp))
                    totalCost += cp * item.Qty;

                var effectiveLine = item.LineTotal * ratio;
                var lineTax = Math.Round(effectiveLine * item.GstRate / (100m + item.GstRate), 2);
                var lineTaxable = effectiveLine - lineTax;

                if (!slabMap.ContainsKey(item.GstRate))
                    slabMap[item.GstRate] = (0, 0);

                var cur = slabMap[item.GstRate];
                slabMap[item.GstRate] = (cur.taxable + lineTaxable, cur.tax + lineTax);
            }
        }

        ViewBag.From = startDate.ToString("yyyy-MM-dd");
        ViewBag.To = endDate.ToString("yyyy-MM-dd");
        ViewBag.BillCount = sales.Count;
        ViewBag.TotalSales = totalSales;
        ViewBag.TaxableValue = taxableValue;
        ViewBag.TotalTax = totalTax;
        ViewBag.TotalDiscount = totalDiscount;
        ViewBag.TotalCost = totalCost;
        ViewBag.EstProfit = taxableValue - totalCost;

        ViewBag.ByMode = sales
            .GroupBy(s => s.PaymentMode)
            .Select(g => new { Mode = g.Key, Count = g.Count(), Amount = g.Sum(x => x.Total) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        ViewBag.GstSlabs = slabMap
            .OrderBy(k => k.Key)
            .Select(k => new { Rate = k.Key, Taxable = Math.Round(k.Value.taxable, 2), Tax = Math.Round(k.Value.tax, 2) })
            .ToList();

        return View(sales.Take(100).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(DateOnly from, DateOnly to)
    {
        if (to < from) to = from;
        var (utcStart, utcEnd) = ToUtcRange(from, to);

        var sales = await _db.Sales
            .Where(s => s.CreatedAt >= utcStart && s.CreatedAt < utcEnd)
            .OrderBy(s => s.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("InvoiceNo,DateIST,Customer,PaymentMode,Gross,Discount,TaxableValue,GST,NetTotal");

        foreach (var s in sales)
        {
            var istTime = TimeZoneInfo.ConvertTimeFromUtc(s.CreatedAt, Ist).ToString("yyyy-MM-dd HH:mm");
            var cust = (s.CustomerName ?? "Walk-in").Replace("\"", "\"\"");
            var taxable = s.Total - s.Tax;
            sb.AppendLine($"\"{s.InvoiceNo}\",\"{istTime}\",\"{cust}\",\"{s.PaymentMode}\",{s.Gross:F2},{s.Discount:F2},{taxable:F2},{s.Tax:F2},{s.Total:F2}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", $"StockPilot-Sales-{from:yyyyMMdd}-to-{to:yyyyMMdd}.csv");
    }

    private static (DateTime utcStart, DateTime utcEnd) ToUtcRange(DateOnly from, DateOnly to)
    {
        var startIst = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var endIst = DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return (TimeZoneInfo.ConvertTimeToUtc(startIst, Ist), TimeZoneInfo.ConvertTimeToUtc(endIst, Ist));
    }
}