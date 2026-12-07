using Microsoft.AspNetCore.Mvc;

namespace StockPilot.Controllers;

public class BillingController : Controller
{
    // The POS screen loads its product list from /api/sync/products (cached for offline use).
    public IActionResult Index() => View();
}
