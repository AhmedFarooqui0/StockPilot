using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;
using StockPilot.Services;

namespace StockPilot.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Manager)]
public class StaffController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tp;
    private readonly IPasswordHasher<AppUser> _hasher;

    public StaffController(AppDbContext db, ITenantProvider tp, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _tp = tp;
        _hasher = hasher;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _db.Users
            .Where(u => u.TenantId == _tp.TenantId)
            .OrderBy(u => u.Role == Roles.Owner ? 0 : u.Role == Roles.Manager ? 1 : 2)
            .ThenBy(u => u.FullName)
            .AsNoTracking()
            .ToListAsync();
        return View(users);
    }

    [HttpGet]
    public IActionResult Create() => View();

    [HttpPost]
    public async Task<IActionResult> Create(string fullName, string email, string password, string role)
    {
        fullName = fullName?.Trim() ?? "";
        email = email?.Trim().ToLowerInvariant() ?? "";

        if (string.IsNullOrWhiteSpace(fullName)) ModelState.AddModelError("", "Name is required.");
        if (string.IsNullOrWhiteSpace(email)) ModelState.AddModelError("", "Email is required.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            ModelState.AddModelError("", "Password must be at least 6 characters.");

        if (role != Roles.Cashier && role != Roles.Manager)
            role = Roles.Cashier;

        if (!string.IsNullOrEmpty(email) && await _db.Users.AnyAsync(u => u.Email == email))
            ModelState.AddModelError("", "This email is already registered.");

        if (!ModelState.IsValid) return View();

        var user = new AppUser
        {
            TenantId = _tp.TenantId,
            FullName = fullName,
            Email = email,
            Role = role,
            IsActive = true
        };
        user.PasswordHash = _hasher.HashPassword(user, password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        TempData["Msg"] = $"{user.FullName} ({user.Role}) added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == _tp.TenantId);
        if (user == null) return NotFound();
        if (user.Role == Roles.Owner)
        {
            TempData["Msg"] = "Shop owner cannot be deactivated.";
            return RedirectToAction(nameof(Index));
        }

        user.IsActive = !user.IsActive;
        await _db.SaveChangesAsync();
        TempData["Msg"] = $"{user.FullName} is now {(user.IsActive ? "active" : "inactive")}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(int id, string newPassword)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == _tp.TenantId);
        if (user == null) return NotFound();
        if (user.Role == Roles.Owner && !User.IsInRole(Roles.Owner))
        {
            TempData["Msg"] = "Only the owner can change their own password.";
            return RedirectToAction(nameof(Index));
        }
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            TempData["Msg"] = "Password must be at least 6 characters.";
            return RedirectToAction(nameof(Index));
        }

        user.PasswordHash = _hasher.HashPassword(user, newPassword);
        await _db.SaveChangesAsync();
        TempData["Msg"] = $"Password updated for {user.FullName}.";
        return RedirectToAction(nameof(Index));
    }
}