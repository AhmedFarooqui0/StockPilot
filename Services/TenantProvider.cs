using System.Security.Claims;

namespace StockPilot.Services;

public interface ITenantProvider
{
    int TenantId { get; }
    int UserId { get; }
    string UserName { get; }
}

public class TenantProvider : ITenantProvider
{
    private readonly IHttpContextAccessor _http;
    public TenantProvider(IHttpContextAccessor http) => _http = http;

    private ClaimsPrincipal? User => _http.HttpContext?.User;
    public int TenantId => int.TryParse(User?.FindFirstValue("tid"), out var id) ? id : 0;
    public int UserId => int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public string UserName => User?.Identity?.Name ?? "system";
}
