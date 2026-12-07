using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Data;
using StockPilot.Models;

namespace StockPilot.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<AppUser> _hasher;

    public AccountController(AppDbContext db, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        User.Identity?.IsAuthenticated == true
            ? RedirectToAction("Index", "Dashboard")
            : View(new LoginVm { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Email == email && u.IsActive);

        if (user == null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Email or password is incorrect.");
            return View(vm);
        }

        await SignIn(user, vm.RememberMe);
        return LocalRedirect(Url.IsLocalUrl(vm.ReturnUrl) ? vm.ReturnUrl! : "/");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterVm());

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");
            return View(vm);
        }

        var tenant = new Tenant { Name = vm.BusinessName.Trim(), Phone = vm.Phone?.Trim() };
        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync();

        var user = new AppUser
        {
            TenantId = tenant.Id,
            FullName = vm.OwnerName.Trim(),
            Email = email,
            Role = Roles.Owner
        };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        _db.Users.Add(user);

        if (vm.LoadSamples)
            foreach (var p in Samples(tenant.Id)) _db.Products.Add(p);

        await _db.SaveChangesAsync();
        user.Tenant = tenant;
        await SignIn(user, true);
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    public IActionResult Denied() => View();

    private async Task SignIn(AppUser user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new("tid", user.TenantId.ToString()),
            new("biz", user.Tenant?.Name ?? "")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { IsPersistent = persistent });
    }

    private static IEnumerable<Product> Samples(int tid)
    {
        Product P(string name, string sku, string cat, decimal cost, decimal sell, decimal gst, int stock, int reorder) =>
            new() { TenantId = tid, Name = name, Sku = sku, Category = cat, CostPrice = cost, SellPrice = sell,
                    GstRate = gst, Stock = stock, ReorderLevel = reorder };

        return new[]
        {
            P("Basmati Rice 5 kg", "RICE-5", "Grocery", 410, 495, 5, 24, 8),
            P("Toor Dal 1 kg", "DAL-1", "Grocery", 128, 156, 0, 40, 10),
            P("Sunflower Oil 1 L", "OIL-1", "Grocery", 118, 142, 5, 6, 12),
            P("Sugar 1 kg", "SUG-1", "Grocery", 41, 48, 0, 60, 15),
            P("Tea Powder 250 g", "TEA-250", "Beverages", 96, 120, 5, 18, 6),
            P("Glucose Biscuits", "BIS-1", "Snacks", 8, 10, 18, 120, 30),
            P("Bath Soap", "SOAP-1", "Personal care", 29, 38, 18, 4, 10),
            P("Detergent Powder 1 kg", "DET-1", "Household", 88, 110, 18, 15, 6),
        };
    }
}
