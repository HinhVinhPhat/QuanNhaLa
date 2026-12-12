namespace QuanNhaLa.Helpers;

using QuanNhaLa.Models;

/// <summary>Quy tắc tích điểm và voucher dùng chung toàn ứng dụng.</summary>
public static class Loyalty
{
    /// <summary>Cứ 10.000 ₫ chi tiêu được 1 điểm.</summary>
    public const int VndPerPoint = 10_000;

    /// <summary>Đổi 100 điểm lấy voucher 50.000 ₫.</summary>
    public const int RedeemPoints = 100;
    public const decimal RedeemValue = 50_000m;

    public static int PointsFor(decimal amount) =>
        amount <= 0 ? 0 : (int)Math.Floor(amount / VndPerPoint);

    public static string NewCode() =>
        "QNL-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    public static Voucher BirthdayVoucher(int customerId, DateTime birthday) => new()
    {
        CustomerId = customerId,
        Code = NewCode(),
        Title = "Voucher sinh nhật 10%",
        DiscountType = Models.DiscountTypes.Percent,
        Value = 10,
        MinSpend = 0,
        Status = Models.VoucherStatus.Active,
        Source = Models.VoucherSources.Birthday,
        IssuedAt = DateTime.Now,
        ExpiresAt = birthday.Date.AddDays(30),
        Note = "Tự phát khi tới gần sinh nhật khách",
    };

    public static Voucher RedeemVoucher(int customerId) => new()
    {
        CustomerId = customerId,
        Code = NewCode(),
        Title = $"Voucher {RedeemValue:N0} ₫",
        DiscountType = Models.DiscountTypes.Amount,
        Value = RedeemValue,
        MinSpend = 0,
        Status = Models.VoucherStatus.Active,
        Source = Models.VoucherSources.Points,
        IssuedAt = DateTime.Now,
        ExpiresAt = DateTime.Now.AddDays(90),
        Note = $"Đổi {RedeemPoints} điểm tích lũy",
    };
}
