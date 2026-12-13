using System.Globalization;
using System.Security.Claims;
using QuanNhaLa.Models;

namespace QuanNhaLa.Helpers;

public static class CustomerTier
{
    public const decimal VipSpent = 5_000_000m;
    public const int VipVisits = 10;
    public const int LoyalVisits = 4;

    public static string Of(int visits, decimal spent) =>
        spent >= VipSpent || visits >= VipVisits ? "VIP"
        : visits >= LoyalVisits ? "Thân thiết"
        : "Mới";

    public static string Badge(string tier) => tier switch
    {
        "VIP" => "text-bg-danger",
        "Thân thiết" => "text-bg-primary",
        _ => "text-bg-light border",
    };

    /// <summary>Lớp Tailwind cho nhãn hạng khách.</summary>
    public static string Tone(string tier) => tier switch
    {
        "VIP" => "bg-rose-50 text-rose-700 ring-1 ring-inset ring-rose-200",
        "Thân thiết" => "bg-brand-50 text-brand-700 ring-1 ring-inset ring-brand-200",
        _ => "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200",
    };
}

public static class Fmt
{
    static readonly CultureInfo Vi = new("vi-VN");

    public static string Money(decimal v) => v.ToString("N0", Vi) + " ₫";
    public static string Date(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "—";
    public static string Date(DateOnly? d) => d?.ToString("dd/MM/yyyy") ?? "—";
    public static string DateTimeText(DateTime? d) => d?.ToString("dd/MM/yyyy HH:mm") ?? "—";
}

public static class Stars
{
    /// <summary>Số sao để hiển thị: ★★★★☆. Chưa chấm thì trả về dấu gạch.</summary>
    public static string Of(int? rating)
    {
        if (rating is not (>= 1 and <= 5)) return "—";
        return new string('★', rating.Value) + new string('☆', 5 - rating.Value);
    }
}

public static class BirthdayHelper
{
    /// <summary>Ngày sinh nhật sắp tới (từ hôm nay trở đi). Người sinh 29/2 mừng vào 28/2 ở năm thường.</summary>
    public static DateTime Next(DateOnly birth, DateTime today)
    {
        var d = Build(birth, today.Year);
        return d < today.Date ? Build(birth, today.Year + 1) : d;
    }

    static DateTime Build(DateOnly birth, int year)
    {
        var day = birth.Month == 2 && birth.Day == 29 && !DateTime.IsLeapYear(year) ? 28 : birth.Day;
        return new DateTime(year, birth.Month, day);
    }
}

public static class UserExtensions
{
    public static int GetEmployeeId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static bool IsManager(this ClaimsPrincipal user) => user.IsInRole(Roles.Manager);
    public static bool IsCustomer(this ClaimsPrincipal user) => user.IsInRole(Roles.Customer);

    public static int GetCustomerId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
