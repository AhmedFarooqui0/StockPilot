using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner)]
public class SettingsController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;
    private readonly IPasswordHasher<AppUser> _hasher;

    public SettingsController(AppDbContext db, ITenantProvider tp, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _tp = tp;
        _hasher = hasher;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tp.TenantId);
        return tenant == null ? NotFound() : View(tenant);
    }

    [HttpPost]
    public async Task<IActionResult> Index([Bind("Name,Gstin,Address,Phone,InvoicePrefix")] Tenant input)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tp.TenantId);
        if (tenant == null) return NotFound();

        tenant.Name = input.Name?.Trim() ?? "";
        tenant.Gstin = string.IsNullOrWhiteSpace(input.Gstin) ? null : input.Gstin.Trim().ToUpperInvariant();
        tenant.Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();
        tenant.Phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        tenant.InvoicePrefix = string.IsNullOrWhiteSpace(input.InvoicePrefix)
            ? "INV"
            : new string(input.InvoicePrefix.Trim().ToUpperInvariant().Where(char.IsLetterOrDigit).Take(8).ToArray());

        if (string.IsNullOrWhiteSpace(tenant.InvoicePrefix))
            tenant.InvoicePrefix = "INV";

        if (!ModelState.IsValid) return View(tenant);

        await _db.SaveChangesAsync();

        // Refresh the "biz" claim so the sidebar shows the updated shop name immediately.
        if (User.Identity is ClaimsIdentity id)
        {
            var oldClaim = id.FindFirst("biz");
            if (oldClaim != null) id.RemoveClaim(oldClaim);
            id.AddClaim(new Claim("biz", tenant.Name));
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id));
        }

        TempData["Msg"] = "Shop settings saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8)
        {
            TempData["Msg"] = "New password must be at least 8 characters.";
            return RedirectToAction(nameof(Index));
        }

        var email = User.FindFirstValue(ClaimTypes.Email);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.TenantId == _tp.TenantId && u.Email == email);
        if (user == null) return NotFound();

        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword ?? "") == PasswordVerificationResult.Failed)
        {
            TempData["Msg"] = "Current password is incorrect.";
            return RedirectToAction(nameof(Index));
        }

        user.PasswordHash = _hasher.HashPassword(user, newPassword);
        await _db.SaveChangesAsync();
        TempData["Msg"] = "Your password has been updated.";
        return RedirectToAction(nameof(Index));
    }
}