using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using Xunit;

namespace QuanNhaLa.Tests;

public class LoyaltyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(9_999, 0)]
    [InlineData(10_000, 1)]
    [InlineData(25_999, 2)]
    [InlineData(250_000, 25)]
    public void PointsFor_OnePointPerTenThousand(decimal amount, int expected) =>
        Assert.Equal(expected, Loyalty.PointsFor(amount));

    [Fact]
    public void BirthdayVoucher_IsPercentAndExpiresAfterBirthday()
    {
        var birthday = new DateTime(2026, 8, 15);
        var voucher = Loyalty.BirthdayVoucher(7, birthday);

        Assert.Equal(7, voucher.CustomerId);
        Assert.Equal(DiscountTypes.Percent, voucher.DiscountType);
        Assert.Equal(10, voucher.Value);
        Assert.Equal(VoucherSources.Birthday, voucher.Source);
        Assert.Equal(VoucherStatus.Active, voucher.Status);
        Assert.Equal(birthday.AddDays(30), voucher.ExpiresAt);
    }

    [Fact]
    public void RedeemVoucher_MarksPointsSourceAndUsesRedeemValue()
    {
        var voucher = Loyalty.RedeemVoucher(3);

        Assert.Equal(VoucherSources.Points, voucher.Source);
        Assert.Equal(DiscountTypes.Amount, voucher.DiscountType);
        Assert.Equal(Loyalty.RedeemValue, voucher.Value);
        Assert.StartsWith("QNL-", voucher.Code);
    }

    [Theory]
    [InlineData(DiscountTypes.Amount, 50_000, "50.000 ₫")]
    [InlineData(DiscountTypes.Percent, 10, "10%")]
    public void DiscountText_FormatsAmountAndPercent(string type, decimal value, string expected) =>
        Assert.Equal(expected, Labels.DiscountText(type, value));
}

public class AuditDiffTests
{
    [Fact]
    public void Diff_OnlyIncludesActuallyChangedFields()
    {
        var diff = Audit.Diff(
            ("Họ tên", "An", "An"),
            ("SĐT", "0901", "0902"),
            ("Ghi chú", null, "mới"));

        Assert.Equal("SĐT: 0901 → 0902; Ghi chú: — → mới", diff);
    }

    [Fact]
    public void Diff_ReturnsNull_WhenNothingChanged() =>
        Assert.Null(Audit.Diff(("A", 1, 1), ("B", "x", "x")));
}

public class TwoFactorTests
{
    [Fact]
    public void RecoveryCodes_AreSingleUse_AndCaseInsensitiveForInput()
    {
        var codes = new[] { "ABCDE-12345", "FGHIJ-67890" };
        var stored = TwoFactorAuth.HashRecoveryCodes(codes);

        Assert.True(TwoFactorAuth.TryUseRecoveryCode(stored, "abcde 12345", out var left));
        Assert.False(TwoFactorAuth.TryUseRecoveryCode(left, "ABCDE-12345", out _));
        Assert.True(TwoFactorAuth.TryUseRecoveryCode(left, "FGHIJ-67890", out var empty));
        Assert.Null(empty);
    }

    [Fact]
    public void VerifyCode_RejectsMalformedInput()
    {
        var secret = TwoFactorAuth.NewSecret();

        Assert.False(TwoFactorAuth.VerifyCode(secret, null));
        Assert.False(TwoFactorAuth.VerifyCode(secret, "12345"));
        Assert.False(TwoFactorAuth.VerifyCode(secret, "abcdef"));
    }

    [Fact]
    public void FormatSecret_GroupsInFours()
    {
        Assert.Equal("ABCD EFGH IJ", TwoFactorAuth.FormatSecret("ABCDEFGHIJ"));
    }
}
