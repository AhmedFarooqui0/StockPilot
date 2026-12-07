using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace StockPilot.Models;

public class LoginVm
{
    [Required(ErrorMessage = "Enter your email."), EmailAddress(ErrorMessage = "Enter a valid email.")]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; } = true;
    public string? ReturnUrl { get; set; }
}

public class RegisterVm
{
    [Required(ErrorMessage = "Enter your business name."), StringLength(120)]
    public string BusinessName { get; set; } = "";
    [Required(ErrorMessage = "Enter your name."), StringLength(80)]
    public string OwnerName { get; set; } = "";
    [Required(ErrorMessage = "Enter your email."), EmailAddress(ErrorMessage = "Enter a valid email.")]
    public string Email { get; set; } = "";
    [StringLength(20)] public string? Phone { get; set; }
    [Required(ErrorMessage = "Choose a password."), MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    public string Password { get; set; } = "";
    public bool LoadSamples { get; set; } = true;
}

public record DayBar(string Label, decimal Total);

public class DashboardVm
{
    public decimal TodaySales { get; set; }
    public int TodayBills { get; set; }
    public int ProductCount { get; set; }
    public int LowStockCount { get; set; }
    public decimal StockValue { get; set; }
    public List<Product> LowStock { get; set; } = new();
    public List<Sale> Recent { get; set; } = new();
    public List<DayBar> Week { get; set; } = new();
}

public class StockAdjustVm
{
    [BindNever, ValidateNever] public Product Product { get; set; } = new();
    [BindNever, ValidateNever] public List<StockMovement> Recent { get; set; } = new();
    public string Direction { get; set; } = "in";
    [Range(1, 1000000, ErrorMessage = "Enter a quantity of 1 or more.")]
    public int Quantity { get; set; } = 1;
    [Required] public string Reason { get; set; } = "Purchase";
    [StringLength(200)] public string? Note { get; set; }
}

// Offline sync payloads (sent by wwwroot/js/offline.js)
public class SalePayload
{
    public Guid ClientId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? PaymentMode { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public decimal Discount { get; set; }
    public bool Offline { get; set; }
    public List<SaleLinePayload> Items { get; set; } = new();
}

public class SaleLinePayload
{
    public int ProductId { get; set; }
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
}
