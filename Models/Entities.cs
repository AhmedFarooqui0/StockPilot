using System.ComponentModel.DataAnnotations;

namespace StockPilot.Models;

public interface ITenantEntity { int TenantId { get; set; } }

public static class Roles
{
    public const string Owner = "Owner";
    public const string Manager = "Manager";
    public const string Cashier = "Cashier";
}

public class Tenant
{
    public int Id { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [StringLength(15)] public string? Gstin { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(20)] public string? Phone { get; set; }
    [StringLength(8)] public string InvoicePrefix { get; set; } = "INV";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AppUser
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    [Required, StringLength(80)] public string FullName { get; set; } = "";
    [Required, StringLength(160)] public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Owner;
    public bool IsActive { get; set; } = true;
}

public class Product : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(40)] public string? Sku { get; set; }
    [StringLength(40)] public string? Barcode { get; set; }
    [StringLength(12)] public string Unit { get; set; } = "pcs";
    [StringLength(60)] public string? Category { get; set; }

    // Optional business-specific fields (common to all shops)
    [StringLength(40)] public string? BatchNo { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(60)] public string? Variant { get; set; }

    [Range(0, 10000000)] public decimal CostPrice { get; set; }
    /// <summary>Selling price including GST (MRP style).</summary>
    [Range(0, 10000000)] public decimal SellPrice { get; set; }
    [Range(0, 28)] public decimal GstRate { get; set; }
    public int Stock { get; set; }
    [Range(0, 1000000)] public int ReorderLevel { get; set; } = 5;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class StockMovement : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    /// <summary>Signed: positive adds stock, negative removes it.</summary>
    public int Quantity { get; set; }
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
}

public class Sale : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    /// <summary>Generated on the device. Makes offline sync safe to retry.</summary>
    public Guid ClientId { get; set; }
    public int InvoiceSeq { get; set; }
    public string InvoiceNo { get; set; } = "";
    public string? CustomerName { get; set; }
    // Sale class ke andar CustomerName ke niche yeh line add karein:
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string PaymentMode { get; set; } = "Cash";
    public decimal Gross { get; set; }
    public decimal Discount { get; set; }
    /// <summary>GST contained in the total (prices are tax inclusive).</summary>
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    /// <summary>When the bill was made on the shop device (UTC).</summary>
    public DateTime CreatedAt { get; set; }
    public DateTime SyncedAt { get; set; } = DateTime.UtcNow;
    public bool WasOffline { get; set; }
    public string CreatedBy { get; set; } = "";
    public List<SaleItem> Items { get; set; } = new();
}

public class SaleItem : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int SaleId { get; set; }
    public Sale? Sale { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal GstRate { get; set; }
    public decimal LineTotal { get; set; }
}

public class Supplier : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [StringLength(80)] public string? ContactPerson { get; set; }
    [StringLength(20)] public string? Phone { get; set; }
    [StringLength(15)] public string? Gstin { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Purchase : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    [StringLength(50)] public string? SupplierInvoiceNo { get; set; }
    public DateOnly PurchaseDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string PaymentStatus { get; set; } = "Paid"; // Paid, Unpaid, Partial
    public decimal TotalAmount { get; set; }
    [StringLength(250)] public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
    public List<PurchaseItem> Items { get; set; } = new();
}

public class PurchaseItem : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public string ProductName { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}
public class Customer : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [StringLength(20)] public string? Phone { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(15)] public string? Gstin { get; set; }
    /// <summary>Positive means customer owes money (udhaar baaki).</summary>
    public decimal Balance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CustomerLedgerEntry : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SaleId { get; set; }
    /// <summary>Positive = Udhaar (Credit Sale), Negative = Jama (Payment Received).</summary>
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; } = "Cash";
    [StringLength(200)] public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
}