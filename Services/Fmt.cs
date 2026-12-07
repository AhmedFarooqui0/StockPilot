using System.Globalization;

namespace StockPilot.Services;

/// <summary>Display helpers: Indian number format and IST time.</summary>
public static class Fmt
{
    private static readonly CultureInfo In = new("en-IN");

    public static string Money(decimal v) => "₹" + v.ToString("#,##0.00", In);
    public static string Money0(decimal v) => "₹" + v.ToString("#,##0", In);

    public static DateTime ToIst(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(5.5);

    public static string Day(DateTime utc) =>
        ToIst(utc).ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    public static string Stamp(DateTime utc) =>
        ToIst(utc).ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture);
}
